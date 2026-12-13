using System.IO.Compression;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4.T4 and T6 of <c>research/PLAN_data_folder_backup.md</c> — what one worker run does to the home (D5, D10): its own <c>.partial</c> folder, <c>manifest.json</c>, then
/// <c>complete.json</c> LAST, then the rename; a run stopped after any step leaves no restore point and the next run completes; a worker that is not known dead has its
/// folder quarantined; a worker that is superseded stops.
/// </summary>
public sealed class BackupWorkerTests
{
    private sealed class StopHere : Exception;

    private sealed record Bed(TempDir Data, TempDir Share, BackupSettings Settings) : IDisposable
    {
        public void Dispose()
        {
            Data.Dispose();
            Share.Dispose();
        }
    }

    private static async Task<Bed> Make(bool compressible = true)
    {
        var data = TempDir.For("bk-work-");
        var share = TempDir.For("bk-share-");
        BackupKit.Seed(data, compressible);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);

        return new Bed(data, share, settings);
    }

    private static BackupWorkerSeams StopAfter(string step, bool knownDead = true) =>
        new(At: name => { if (name == step) { throw new StopHere(); } }, IsCurrent: () => true, KnownDead: _ => knownDead);

    [Fact]
    public async Task ARunMakesOneRestorePointThatHoldsTheSetAndNothingElse()
    {
        using var bed = await Make();

        var result = await BackupKit.Work(bed.Settings, BackupKit.Id(1));

        result.Ok.Should().BeTrue(result.Sentence);
        BackupKit.Points(bed.Settings).Should().Equal(BackupKit.Id(1));
        BackupKit.FilesOf(bed.Settings, BackupKit.Id(1)).Should().BeEquivalentTo(
            "coai.db.gz", "sessions/a.json", "sessions/b.json", "usage.jsonl", "prompts/p.md",
            "roles/jobs/r20261201000000-0123abcd/job.json", "roles/jobs/r20261201000000-0123abcd/result.json");
        foreach (var path in BackupKit.FilesOf(bed.Settings, BackupKit.Id(1)).Where(path => path != "coai.db.gz"))
        {
            BackupKit.Sha(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "data", path)).Should().Be(BackupKit.Sha(Path.Combine(bed.Data, path)), path);
        }

        Directory.GetFileSystemEntries(bed.Settings.Home).Select(Path.GetFileName).Should().BeEquivalentTo(BackupHomeMarker.FileName, BackupKit.Id(1));
    }

    [Fact]
    public async Task TheManifestNamesEveryFile_AndEveryFileLeftOutWithItsReason()
    {
        using var bed = await Make();
        BackupKit.Put(bed.Data, "sessions/held.lock", "x");

        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        var manifest = BackupKit.PointOf(bed.Settings, BackupKit.Id(1)).Manifest;

        manifest.Files.Select(file => file.Path).Should().Contain(["coai.db", "sessions/a.json", "usage.jsonl"]);
        manifest.Files.Should().OnlyContain(file => file.In == BackupKit.Id(1) && file.Sha256.Length == 64);
        manifest.LeftOut.Should().Contain(item => item.Path == "sessions/held.lock" && item.Reason == BackupFileLister.LockFile);
        manifest.LeftOut.Should().Contain(item => item.Path == "roles/jobs/r20261201000000-0123abcd/lease" && item.Reason == BackupFileLister.RunnerOnly);
        manifest.LeftOut.Should().Contain(item => item.Path == "roles/jobs/r20261201000001-0123abce/" && item.Reason == BackupFileLister.JobNotOver);
        BackupKit.FilesOf(bed.Settings, BackupKit.Id(1)).Should().NotContain("sessions/held.lock");
    }

    [Fact]
    public async Task NeitherAKeyNorASignInNorASettingFileIsEverInARestorePoint()
    {
        using var bed = await Make();

        await BackupKit.Work(bed.Settings, BackupKit.Id(1));

        var everything = Directory.EnumerateFiles(bed.Settings.Home, "*", SearchOption.AllDirectories).Select(file => File.ReadAllText(file, System.Text.Encoding.Latin1));
        everything.Should().NotContain(text => text.Contains("SECRET", StringComparison.Ordinal));
        BackupKit.FilesOf(bed.Settings, BackupKit.Id(1)).Should().NotContain(path => path.StartsWith("keys/") || path.StartsWith("servers/") || path == "settings.json");
    }

    [Fact]
    public async Task TheManifestIsWrittenBeforeCompleteJson_AndCompleteJsonIsTheLastWriteBeforeTheRename()
    {
        using var bed = await Make();
        var steps = new List<string>();
        var seen = new Dictionary<string, (bool Manifest, bool Complete, bool Dated)>();
        var partial = Path.Combine(bed.Settings.Home, BackupIds.Partial(BackupKit.Id(1)));
        var seams = new BackupWorkerSeams(
            At: step =>
            {
                steps.Add(step);
                seen[step] = (File.Exists(Path.Combine(partial, "manifest.json")), File.Exists(Path.Combine(partial, "complete.json")), Directory.Exists(Path.Combine(bed.Settings.Home, BackupKit.Id(1))));
            },
            IsCurrent: () => true,
            KnownDead: _ => true);

        await BackupKit.Work(bed.Settings, BackupKit.Id(1), seams);

        steps.Where(step => !step.StartsWith("copied:")).Should().Equal("folder-checked", "cleaned", "snapshot", "listed", "planned", "partial-made", "manifest-written", "complete-written", "publish-start", "renamed", "local-saved", "pruned");
        steps.Count(step => step.StartsWith("copied:")).Should().BeGreaterThan(3);
        seen["copied:1"].Should().Be((false, false, false));
        seen["manifest-written"].Should().Be((true, false, false));
        seen["complete-written"].Should().Be((true, true, false));
        seen["renamed"].Should().Be((false, false, true));
    }

    [Theory]
    [InlineData("folder-checked")]
    [InlineData("cleaned")]
    [InlineData("snapshot")]
    [InlineData("listed")]
    [InlineData("planned")]
    [InlineData("partial-made")]
    [InlineData("copied:1")]
    [InlineData("copied:3")]
    [InlineData("manifest-written")]
    [InlineData("complete-written")]
    [InlineData("publish-start")]
    public async Task ARunStoppedAfterAnyStepLeavesNoRestorePoint_AndTheNextRunCompletes(string step)
    {
        using var bed = await Make();

        var stopped = async () => await BackupKit.Work(bed.Settings, BackupKit.Id(1), StopAfter(step));
        await stopped.Should().ThrowAsync<StopHere>();

        BackupKit.Points(bed.Settings).Should().BeEmpty($"a run stopped after {step} published nothing");
        var next = await BackupKit.Work(bed.Settings, BackupKit.Id(2));

        next.Ok.Should().BeTrue(next.Sentence);
        BackupKit.Points(bed.Settings).Should().Equal(BackupKit.Id(2));
        Directory.GetFileSystemEntries(bed.Settings.Home).Select(Path.GetFileName).Should().BeEquivalentTo(
            [BackupHomeMarker.FileName, BackupKit.Id(2)], "the dead run's folder was removed by the next one");
    }

    [Fact]
    public async Task AnUnfinishedFolderWhoseWorkerIsNotKnownDeadIsQuarantinedNotRemoved()
    {
        using var bed = await Make();
        var stopped = async () => await BackupKit.Work(bed.Settings, BackupKit.Id(1), StopAfter("copied:2", knownDead: false));
        await stopped.Should().ThrowAsync<StopHere>();

        var next = await BackupKit.Work(bed.Settings, BackupKit.Id(2), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));

        next.Ok.Should().BeTrue(next.Sentence);
        Directory.Exists(Path.Combine(bed.Settings.Home, BackupIds.Quarantine(BackupKit.Id(1)))).Should().BeTrue();
        Directory.Exists(Path.Combine(bed.Settings.Home, BackupIds.Partial(BackupKit.Id(1)))).Should().BeFalse();
        BackupKit.Points(bed.Settings).Should().Equal(BackupKit.Id(2));
    }

    [Fact]
    public async Task AQuarantinedFolderGoesWhenItsWorkerIsKnownDead_AndNotBefore()
    {
        using var bed = await Make();
        var recent = BackupIds.Next(DateTimeOffset.UtcNow.AddHours(-1), string.Empty);
        var quarantined = Path.Combine(bed.Settings.Home, BackupIds.Quarantine(recent));
        Directory.CreateDirectory(quarantined);

        await BackupKit.Work(bed.Settings, BackupKit.Id(2), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));
        Directory.Exists(quarantined).Should().BeTrue("its worker is not known dead and it is a day old at most");

        await BackupKit.Work(bed.Settings, BackupKit.Id(3), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true));
        Directory.Exists(quarantined).Should().BeFalse();
    }

    [Fact]
    public async Task AQuarantinedFolderOlderThanAWeekGoesWhoseWorkerIsNotKnownDeadEither()
    {
        using var bed = await Make();
        var old = Path.Combine(bed.Settings.Home, BackupIds.Quarantine(BackupIds.Next(DateTimeOffset.UtcNow.AddDays(-8), string.Empty)));
        Directory.CreateDirectory(old);

        await BackupKit.Work(bed.Settings, BackupKit.Id(2), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));

        Directory.Exists(old).Should().BeFalse();
    }

    [Fact]
    public async Task AWorkerThatWasSupersededMidRunStopsBeforeItWritesMore_AndPublishesNothing()
    {
        using var bed = await Make();
        var current = true;
        var seams = new BackupWorkerSeams(At: step => { if (step == "copied:2") { current = false; } }, IsCurrent: () => current, KnownDead: _ => true);

        var result = await BackupKit.Work(bed.Settings, BackupKit.Id(1), seams);

        result.Ok.Should().BeFalse();
        result.Reason.Should().Be(BackupWorker.Superseded);
        BackupKit.Points(bed.Settings).Should().BeEmpty();
        File.Exists(Path.Combine(bed.Settings.Home, BackupIds.Partial(BackupKit.Id(1)), "complete.json")).Should().BeFalse();
    }

    [Fact]
    public async Task ASupersededWorkerResumedLateCannotDisturbTheRunThatReplacedIt()
    {
        using var bed = await Make();
        using var paused = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        var current = true;
        var late = new BackupWorkerSeams(
            At: step =>
            {
                if (step == "copied:2")
                {
                    paused.Set();
                    resume.Wait(TimeSpan.FromSeconds(60));
                }
            },
            IsCurrent: () => current,
            KnownDead: _ => true);
        var first = Task.Run(() => BackupKit.Work(bed.Settings, BackupKit.Id(1), late));
        paused.Wait(TimeSpan.FromSeconds(60)).Should().BeTrue();

        var second = await BackupKit.Work(bed.Settings, BackupKit.Id(2), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));
        current = false;
        resume.Set();
        var lateResult = await first;

        second.Ok.Should().BeTrue(second.Sentence);
        lateResult.Reason.Should().Be(BackupWorker.Superseded);
        BackupKit.Points(bed.Settings).Should().Equal(BackupKit.Id(2));
        BackupKit.PointOf(bed.Settings, BackupKit.Id(2)).Manifest.Files.Should().OnlyContain(file => file.In == BackupKit.Id(2));
        foreach (var file in BackupKit.PointOf(bed.Settings, BackupKit.Id(2)).Manifest.Files.Where(file => file.Encoding is null))
        {
            BackupKit.Sha(Path.Combine(bed.Settings.Home, BackupKit.Id(2), "data", file.Path)).Should().Be(file.Sha256, file.Path);
        }
    }

    [Fact]
    public async Task AScheduledRunOnAnEmptiedShareIsHomeVanished_AndTheShareStaysEmpty()
    {
        using var bed = await Make();
        Directory.Delete(Path.Combine(bed.Share, BackupHome.SeriesFolder), recursive: true);

        var result = await BackupKit.Work(bed.Settings, BackupKit.Id(1));

        result.Ok.Should().BeFalse();
        result.Reason.Should().Be(BackupHomeGuard.HomeVanished);
        Directory.GetFileSystemEntries(bed.Share).Should().BeEmpty();
    }

    [Fact]
    public async Task ACopyThatDoesNotReadBackEqualEndsVerifyFailed_AndNoRestorePointExists()
    {
        using var bed = await Make();
        var copy = new BackupCopySeams(AfterWrite: path => { if (path.EndsWith("a.json", StringComparison.Ordinal)) { File.WriteAllText(path, "{\"damaged\":true}"); } });
        var seams = new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true, Copy: copy);

        var result = await BackupKit.Work(bed.Settings, BackupKit.Id(1), seams);

        result.Ok.Should().BeFalse();
        result.Reason.Should().Be("verify-failed");
        BackupKit.Points(bed.Settings).Should().BeEmpty();
    }

    [Fact]
    public async Task AFileThatVanishedAfterTheListWasMadeIsNotInThePointAndIsNoFailure()
    {
        using var bed = await Make();
        var seams = new BackupWorkerSeams(At: step => { if (step == "planned") { File.Delete(Path.Combine(bed.Data, "sessions", "b.json")); } }, IsCurrent: () => true, KnownDead: _ => true);

        var result = await BackupKit.Work(bed.Settings, BackupKit.Id(1), seams);

        result.Ok.Should().BeTrue(result.Sentence);
        BackupKit.PointOf(bed.Settings, BackupKit.Id(1)).Manifest.Files.Select(file => file.Path).Should().NotContain("sessions/b.json").And.Contain("sessions/a.json");
    }

    [Fact]
    public async Task ACompressibleDatabaseIsStoredAsGzip_AndTheManifestSaysSoWithBothHashes()
    {
        using var bed = await Make(compressible: true);

        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        var entry = BackupKit.PointOf(bed.Settings, BackupKit.Id(1)).Manifest.Files.Single(file => file.Path == "coai.db");

        entry.Encoding.Should().Be("gzip");
        entry.StoredPath.Should().Be("coai.db.gz");
        entry.PlainSha256.Should().HaveLength(64);
        entry.PlainSize.Should().BeGreaterThan(entry.Size * 2 - 1);
        BackupKit.Sha(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "data", "coai.db.gz")).Should().Be(entry.Sha256);
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(File.OpenRead(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "data", "coai.db.gz")), CompressionMode.Decompress))
        {
            gzip.CopyTo(plain);
        }

        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(plain.ToArray())).Should().Be(entry.PlainSha256);
    }

    [Fact]
    public async Task AnIncompressibleDatabaseIsStoredPlain_AndTheManifestSaysSo()
    {
        using var bed = await Make(compressible: false);

        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        var entry = BackupKit.PointOf(bed.Settings, BackupKit.Id(1)).Manifest.Files.Single(file => file.Path == "coai.db");

        entry.Encoding.Should().BeNull();
        entry.PlainSha256.Should().BeNull();
        BackupKit.Sha(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "data", "coai.db")).Should().Be(entry.Sha256);
    }

    [Fact]
    public async Task ARunWritesItsProgressAndItsOwnResultInItsLocalFile_NeverTheStateFile()
    {
        using var bed = await Make();

        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        var progress = BackupStateStore.ReadProgress(new BackupLayout(bed.Data), BackupKit.Id(1))!;

        progress.Result!.Ok.Should().BeTrue();
        progress.Files.Should().BeGreaterThan(3);
        progress.BytesDone.Should().BeGreaterThan(0);
        File.Exists(new BackupLayout(bed.Data).State).Should().BeFalse("only the supervisor writes state.json");
    }

    [Fact]
    public async Task AnAdoptedSeriesContinuesInTheHomeAnotherDataFolderLeft()
    {
        using var bed = await Make();
        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        var identity = BackupStateStore.ReadIdentity(new BackupLayout(bed.Data))!;
        File.Delete(new BackupLayout(bed.Data).Identity);

        var answer = await BackupSeries.AdoptAsync(bed.Settings, new BackupLayout(bed.Data), BackupKit.Seams(), TimeProvider.System, CancellationToken.None);

        answer.Should().BeOfType<BackupSeriesAnswer.Started>().Which.Id.Should().Be(identity.Id);
        (await BackupKit.Work(bed.Settings, BackupKit.Id(2))).Ok.Should().BeTrue();
        BackupKit.Points(bed.Settings).Should().Equal(BackupKit.Id(2), BackupKit.Id(1));
    }

    [Fact]
    public async Task AHomeWhoseOnlyRestorePointLostItsCompleteJsonCannotBeAdopted()
    {
        using var bed = await Make();
        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        File.Delete(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "complete.json"));
        File.Delete(new BackupLayout(bed.Data).Identity);

        var answer = await BackupSeries.AdoptAsync(bed.Settings, new BackupLayout(bed.Data), BackupKit.Seams(), TimeProvider.System, CancellationToken.None);

        answer.Should().BeOfType<BackupSeriesAnswer.Refused>();
        File.Exists(new BackupLayout(bed.Data).Identity).Should().BeFalse();
    }
}
