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
}
