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
}
