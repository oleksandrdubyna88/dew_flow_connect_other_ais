using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Plan gate finding 3 (D5 of <c>research/PLAN_data_folder_backup.md</c>): a worker that lost its lease cannot publish. The check of "am I current" and the rename that publishes are two steps,
/// so a worker stopped exactly between them could resume after a new run started and publish its folder. A later run now FENCES every earlier run's folder whose worker is not known dead
/// by making a file at the dated name, before it does anything else; a rename onto a name that is taken fails in the file system, so the late rename cannot win a race it has lost.
/// </summary>
public sealed class BackupFencedPublicationTests
{
    private sealed record Bed(TempDir Data, TempDir Share, BackupSettings Settings) : IDisposable
    {
        public void Dispose()
        {
            Data.Dispose();
            Share.Dispose();
        }
    }

    private static async Task<Bed> Make()
    {
        var data = TempDir.For("bk-fence-");
        var share = TempDir.For("bk-fshare-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);

        return new Bed(data, share, settings);
    }

    [Fact]
    public async Task AWorkerBlockedExactlyInTheFinalRename_CannotPublishAfterANewRunStarted_EvenWhenTheShareRefusedTheQuarantine()
    {
        using var bed = await Make();
        var (first, second) = (BackupIds.Next(DateTimeOffset.UtcNow.AddHours(-2), string.Empty), BackupIds.Next(DateTimeOffset.UtcNow.AddHours(-1), string.Empty));
        using var paused = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        var stopped = new BackupWorkerSeams(
            At: step =>
            {
                if (step == "publish-start")
                {
                    paused.Set();
                    resume.Wait(TimeSpan.FromSeconds(60));
                }
            },
            IsCurrent: () => true,
            KnownDead: _ => true);
        var oldRun = Task.Run(() => BackupKit.Work(bed.Settings, first, stopped));
        paused.Wait(TimeSpan.FromSeconds(60)).Should().BeTrue("the worker passed its last check and waits at the rename");
        var refused = Path.Combine(bed.Settings.Home, BackupIds.Quarantine(first));
        Directory.CreateDirectory(refused);
        File.WriteAllText(Path.Combine(refused, "taken"), "the share will not rename onto a folder that is there");

        var newRun = await BackupKit.Work(bed.Settings, second, new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));
        resume.Set();
        var late = await oldRun;

        newRun.Ok.Should().BeTrue(newRun.Sentence);
        late.Ok.Should().BeFalse("the run lost its lease; it must not publish");
        late.Reason.Should().Be(BackupWorker.Superseded);
        Directory.Exists(Path.Combine(bed.Settings.Home, first)).Should().BeFalse("no dated folder was made by the late rename");
        BackupKit.Points(bed.Settings).Should().Equal(second);
        BackupRestore.List(bed.Settings.Home).Skipped.Should().BeEmpty("a fence is no dated folder and no restore point");
        BackupKit.PointOf(bed.Settings, second).Manifest.Files.Should().OnlyContain(file => file.In == second);
    }

    [Fact]
    public async Task ARunThatFindsAWorkerThatHasAlreadyPublished_LeavesItsRestorePointAlone()
    {
        using var bed = await Make();
        (await BackupKit.Work(bed.Settings, BackupKit.Id(1))).Ok.Should().BeTrue();

        var next = await BackupKit.Work(bed.Settings, BackupKit.Id(2), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));

        next.Ok.Should().BeTrue(next.Sentence);
        BackupKit.Points(bed.Settings).Should().Equal(BackupKit.Id(2), BackupKit.Id(1));
        Directory.Exists(Path.Combine(bed.Settings.Home, BackupKit.Id(1))).Should().BeTrue();
    }

    [Fact]
    public async Task AFenceGoesWhenItsWorkerIsKnownDead_AndNotBefore_AndAWeekLaterRegardless()
    {
        using var bed = await Make();
        var recent = BackupIds.Next(DateTimeOffset.UtcNow.AddHours(-1), string.Empty);
        var old = BackupIds.Next(DateTimeOffset.UtcNow.AddDays(-10), string.Empty);
        var recentFence = Path.Combine(bed.Settings.Home, recent);
        var oldFence = Path.Combine(bed.Settings.Home, old);
        File.WriteAllText(recentFence, "fenced");
        File.WriteAllText(oldFence, "fenced");

        await BackupKit.Work(bed.Settings, BackupKit.Id(2), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));
        File.Exists(recentFence).Should().BeTrue("its worker is not known dead and the fence is an hour old");
        File.Exists(oldFence).Should().BeFalse("a fence older than a week is removed whoever its worker is");

        await BackupKit.Work(bed.Settings, BackupKit.Id(3), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true));
        File.Exists(recentFence).Should().BeFalse();
        BackupKit.Points(bed.Settings).Should().Equal(BackupKit.Id(3), BackupKit.Id(2));
    }

    [Fact]
    public async Task ARetentionPruneNeverTakesAFenceAway()
    {
        using var bed = await Make();
        var fence = Path.Combine(bed.Settings.Home, BackupIds.Next(DateTimeOffset.UtcNow.AddHours(-1), string.Empty));
        File.WriteAllText(fence, "fenced");
        (await BackupKit.Work(bed.Settings, BackupKit.Id(1), new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false))).Ok.Should().BeTrue();

        BackupRetention.Prune(new BackupLayout(bed.Settings.DataDir), bed.Settings.Home, TimeProvider.System);

        File.Exists(fence).Should().BeTrue("only the next run's tidy ends a fence, by the rule of the quarantine");
    }
}
