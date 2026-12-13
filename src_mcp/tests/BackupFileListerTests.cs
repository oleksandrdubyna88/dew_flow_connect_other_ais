using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4 of <c>research/PLAN_data_folder_backup.md</c> — the manifest builder's list: the set, minus the files that mean something only to a live process, each left out
/// with its reason (the coordinator's decision of 2026-12-11), the finished role jobs, and the links a backup never follows.
/// </summary>
public sealed class BackupFileListerTests
{
    private static BackupListing List(string data) => BackupFileLister.List(data);

    [Fact]
    public void OnlyTheSetIsListed_AndKeysServersAndSettingsNeverAre()
    {
        using var data = TempDir.For("bk-list-");
        BackupKit.Seed(data);

        var paths = List(data).Files.Select(file => file.Path).ToList();

        paths.Should().Contain(["sessions/a.json", "sessions/b.json", "usage.jsonl", "prompts/p.md"]);
        paths.Should().NotContain(path => path.StartsWith("keys/") || path.StartsWith("servers/") || path == "settings.json" || path.StartsWith("coai.db"));
    }

    [Theory]
    [InlineData("sessions/a.json.lock", BackupFileLister.LockFile)]
    [InlineData("sessions/deep/job.lock", BackupFileLister.LockFile)]
    [InlineData("consultations/x.turn", BackupFileLister.TurnFile)]
    [InlineData("sessions/lease", BackupFileLister.LeaseFile)]
    [InlineData("sessions/heartbeat", BackupFileLister.LeaseFile)]
    [InlineData("sessions/a.json.123.0123456789abcdef0123456789abcdef.tmp", BackupFileLister.TemporaryFile)]
    public void ALockOrLeaseOrTemporaryFileIsLeftOutByName_WithItsReason(string relative, string reason)
    {
        using var data = TempDir.For("bk-list-");
        BackupKit.Put(data, "sessions/keep.json", "{}");
        BackupKit.Put(data, relative, "x");

        var listing = List(data);

        listing.Files.Select(file => file.Path).Should().Contain("sessions/keep.json").And.NotContain(relative);
        listing.LeftOut.Should().ContainSingle(item => item.Path == relative).Which.Reason.Should().Be(reason);
    }

    [Theory]
    [InlineData("a.lock", BackupFileLister.LockFile)]
    [InlineData("A.LOCK", BackupFileLister.LockFile)]
    [InlineData("job.lock", BackupFileLister.LockFile)]
    [InlineData("a.turn", BackupFileLister.TurnFile)]
    [InlineData("lease", BackupFileLister.LeaseFile)]
    [InlineData("heartbeat", BackupFileLister.LeaseFile)]
    [InlineData("a.tmp", BackupFileLister.TemporaryFile)]
    [InlineData("a.json", "")]
    [InlineData("lease.json", "")]
    [InlineData("blocker", "")]
    public void TheReasonIsJudgedOnTheNameAlone(string name, string reason)
    {
        BackupFileLister.ReasonOf(name).Should().Be(reason);
    }

    [Fact]
    public void EveryReasonHasASentence()
    {
        foreach (var reason in new[] { BackupFileLister.LockFile, BackupFileLister.TurnFile, BackupFileLister.LeaseFile, BackupFileLister.TemporaryFile, BackupFileLister.JobNotOver, BackupFileLister.RunnerOnly, BackupFileLister.Link })
        {
            BackupFileLister.SentenceOf(reason).Should().NotBe(reason).And.NotBeEmpty();
        }
    }

    [Fact]
    public void OnlyAFinishedRoleJobIsListed_AndNeverItsLeaseHeartbeatLockOrEnvironment()
    {
        using var data = TempDir.For("bk-list-");
        const string over = "roles/jobs/r20261201000000-0123abcd";
        BackupKit.Put(data, $"{over}/job.json", "{\"state\":\"failed\"}");
        BackupKit.Put(data, $"{over}/result.json", "{}");
        BackupKit.Put(data, $"{over}/attempt-1/log.txt", "x");
        foreach (var name in new[] { "lease", "heartbeat", "job.lock", "env.json" })
        {
            BackupKit.Put(data, $"{over}/{name}", "x");
        }

        BackupKit.Put(data, "roles/jobs/r20261201000001-0123abce/job.json", "{\"state\":\"running\"}");
        BackupKit.Put(data, "roles/jobs/r20261201000002-0123abcf/result.json", "{}");
        BackupKit.Put(data, "roles/jobs/not-a-job/job.json", "{\"state\":\"succeeded\"}");

        var listing = List(data);

        listing.Files.Select(file => file.Path).Where(path => path.StartsWith("roles/")).Should().BeEquivalentTo(
            $"{over}/job.json", $"{over}/result.json", $"{over}/attempt-1/log.txt");
        listing.LeftOut.Select(item => item.Path).Should().Contain([
            $"{over}/lease", $"{over}/heartbeat", $"{over}/job.lock", $"{over}/env.json",
            "roles/jobs/r20261201000001-0123abce/", "roles/jobs/r20261201000002-0123abcf/", "roles/jobs/not-a-job/"]);
        listing.LeftOut.Single(item => item.Path == $"{over}/env.json").Reason.Should().Be(BackupFileLister.RunnerOnly);
        listing.LeftOut.Single(item => item.Path == "roles/jobs/r20261201000001-0123abce/").Reason.Should().Be(BackupFileLister.JobNotOver);
    }

    [Theory]
    [InlineData("succeeded", true)]
    [InlineData("failed", true)]
    [InlineData("cancelled", true)]
    [InlineData("lost", true)]
    [InlineData("running", false)]
    [InlineData("queued", false)]
    [InlineData("", false)]
    public void AJobIsOverOnlyWhenItsStateSaysSo(string state, bool listed)
    {
        using var data = TempDir.For("bk-list-");
        BackupKit.Put(data, "roles/jobs/r20261201000000-0123abcd/job.json", $"{{\"state\":\"{state}\"}}");

        List(data).Files.Any(file => file.Path.EndsWith("job.json", StringComparison.Ordinal)).Should().Be(listed);
    }

    [Fact]
    public void AJobWhoseRecordCannotBeReadIsNotOver()
    {
        using var data = TempDir.For("bk-list-");
        BackupKit.Put(data, "roles/jobs/r20261201000000-0123abcd/job.json", "{ not json");

        List(data).Files.Should().NotContain(file => file.Path.StartsWith("roles/"));
    }

    [Fact]
    public void ALedgerIsAppendOnly_AndAFolderOfFilesIsNot()
    {
        using var data = TempDir.For("bk-list-");
        BackupKit.Put(data, "usage.jsonl", "{}\n");
        BackupKit.Put(data, "sessions/a.json", "{}");
        BackupKit.Put(data, "logs/2026-12-01/run.log", "x");

        var files = List(data).Files.ToDictionary(file => file.Path);

        files["usage.jsonl"].AppendOnly.Should().BeTrue();
        files["logs/2026-12-01/run.log"].AppendOnly.Should().BeTrue();
        files["sessions/a.json"].AppendOnly.Should().BeFalse();
        files["sessions/a.json"].Size.Should().Be(2);
    }

    [Fact]
    public void TheNestedArchiveIsListed_AndItsParentsOwnFilesAreNot()
    {
        using var data = TempDir.For("bk-list-");
        BackupKit.Put(data, "migrations/v1-archive/cadence/x.json", "{}");
        BackupKit.Put(data, "migrations/v2.done", "x");
        BackupKit.Put(data, "migrations/v2.journal", "x");

        List(data).Files.Select(file => file.Path).Should().BeEquivalentTo("migrations/v1-archive/cadence/x.json");
    }

    [Fact]
    public void ALinkIsNeverFollowed_AFileLinkOrAFolderLink()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "symbolic links are made with the Linux call here");
        using var data = TempDir.For("bk-list-");
        using var outside = TempDir.For("bk-outside-");
        File.WriteAllText(outside.At("secret.txt"), "SECRET");
        BackupKit.Put(data, "sessions/a.json", "{}");
        File.CreateSymbolicLink(Path.Combine(data, "sessions", "link.json"), outside.At("secret.txt"));
        Directory.CreateSymbolicLink(Path.Combine(data, "sessions", "linked-folder"), outside.Path);
        Directory.CreateSymbolicLink(Path.Combine(data, "prompts"), outside.Path);

        var listing = List(data);

        listing.Files.Select(file => file.Path).Should().BeEquivalentTo("sessions/a.json");
        listing.LeftOut.Where(item => item.Reason == BackupFileLister.Link).Select(item => item.Path)
            .Should().BeEquivalentTo("sessions/link.json", "sessions/linked-folder", "prompts/");
    }

    [Fact]
    public void ABareDataFolderListsNothing()
    {
        using var data = TempDir.For("bk-list-");

        var listing = List(data);

        listing.Files.Should().BeEmpty();
        listing.LeftOut.Should().BeEmpty();
    }
}
