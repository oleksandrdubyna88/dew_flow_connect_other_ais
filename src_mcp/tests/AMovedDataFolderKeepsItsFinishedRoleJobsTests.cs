using System.Collections;
using System.Text.Json;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The code gate of PR #1037 (2026-11-30): when a person moves the data folder, the folders of the FINISHED role jobs (request, result, the evidence of each attempt, the manifest) must travel, or
/// <c>role_status</c> and <c>--role-delta</c> lose them; a job that is still live must not, and what a runner holds only while it runs — <c>lease</c>, <c>heartbeat</c>, <c>job.lock</c>, <c>env.json</c> —
/// never does. The copy itself is the extension's (<c>src_vs_code/src/roleJobsMove.ts</c>, its own suite); this suite holds the OTHER half of the promise: what the rule of <c>shared/data-inventory.json</c>
/// copies is a folder this server reads.
/// </summary>
/// <remarks>
/// The rule is READ from the inventory entry <c>roles/jobs/</c> (<c>only: finished</c>, <c>leave</c>) and applied here to a real data directory, so the C# half and the TypeScript half are bound to one
/// text rather than to two lists. The live job's lease is held by the test itself, through the store's own door (<c>TryTake</c>).
/// </remarks>
public sealed class AMovedDataFolderKeepsItsFinishedRoleJobsTests
{
    private sealed record Rule(IReadOnlyList<string> Leave, string Only);

    private static Rule RuleOfTheInventory()
    {
        using var inventory = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "data-inventory.json")));
        var entry = inventory.RootElement.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("path").GetString() == "roles/jobs/");
        entry.GetProperty("move").GetBoolean().Should().BeTrue("the finished jobs travel");
        entry.GetProperty("clash").GetBoolean().Should().BeFalse("a job id is unique, so a destination that has jobs of its own loses nothing");

        return new Rule([.. entry.GetProperty("leave").EnumerateArray().Select(name => name.GetString()!)], entry.GetProperty("only").GetString()!);
    }

    /// <summary>The copy as the rule says it: only the folders of finished jobs, and in each every file but the ones left behind (top level of the folder).</summary>
    private static void MoveLikeTheExtension(string from, string to, Rule rule)
    {
        rule.Only.Should().Be("finished");
        var jobs = Path.Combine(from, "roles", "jobs");
        foreach (var folder in Directory.EnumerateDirectories(jobs).Where(folder => IsFinished(folder)))
        {
            CopyFolder(folder, Path.Combine(to, "roles", "jobs", Path.GetFileName(folder)), rule.Leave, top: true);
        }
    }

    private static bool IsFinished(string folder)
    {
        using var job = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "job.json")));

        return job.RootElement.GetProperty("state").GetString() is "succeeded" or "failed" or "cancelled" or "lost";
    }

    private static void CopyFolder(string from, string to, IReadOnlyList<string> leave, bool top)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from).Where(file => !top || !leave.Contains(Path.GetFileName(file))))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)), leave, top: false);
        }
    }

    private static RoleJobService ServiceOver(RoleJobWorld world) =>
        new(world.DataDir, name => name == "COAI_ROLE_LAUNCHER" ? "setsid" : null, world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
            EnvironmentSource = new Hashtable(),
        };

    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    [Fact]
    public async Task AFinishedJob_IsAtTheNewPlaceAndReadByRoleStatus_ALiveJobsLeaseIsNotCopied()
    {
        using var old = new RoleJobWorld();
        using var moved = new RoleJobWorld();

        // A finished job, with everything a finished job holds - and the heartbeat its runner left.
        var finished = old.NewJob();
        using (var lease = old.Store.TryTake(finished.JobId)!)
        {
            lease.Publish("""{"ok":true,"said":"the plan"}""", current => current with { State = RoleJobStates.Succeeded, EndedUtc = DateTime.UtcNow }).Should().BeOfType<RoleJobWrite.Written>();
        }

        var folder = old.Store.FolderOf(finished.JobId)!;
        Directory.CreateDirectory(Path.Combine(folder.Location, "attempts", "1"));
        File.WriteAllText(Path.Combine(folder.Location, "attempts", "1", "answer.txt"), "the evidence of attempt 1");
        File.WriteAllText(Path.Combine(folder.Location, "ba-manifest.json"), """{"files":[]}""");
        File.WriteAllText(folder.HeartbeatFile, "{}");
        File.WriteAllText(folder.EnvFile, "{}");

        // A live job: running, its lease held (by this test, released before the folders go: a child process holding a file kept a Windows run from removing its folder).
        var live = old.NewJob("sleep");
        using var liveLease = old.Store.TryTake(live.JobId)!;
        liveLease.Write(current => current with { State = RoleJobStates.Running }).Should().BeOfType<RoleJobWrite.Written>();
        File.Exists(old.Store.FolderOf(live.JobId)!.LeaseFile).Should().BeTrue("the live job has its lease file");

        MoveLikeTheExtension(old.DataDir, moved.DataDir, RuleOfTheInventory());

        var arrived = moved.Store.FolderOf(finished.JobId)!;
        File.Exists(arrived.RequestFile).Should().BeTrue();
        File.Exists(arrived.JobFile).Should().BeTrue();
        File.ReadAllText(arrived.ResultFile).Should().Be("""{"ok":true,"said":"the plan"}""");
        File.ReadAllText(Path.Combine(arrived.Location, "attempts", "1", "answer.txt")).Should().Be("the evidence of attempt 1");
        File.Exists(Path.Combine(arrived.Location, "ba-manifest.json")).Should().BeTrue();
        File.Exists(arrived.LeaseFile).Should().BeFalse();
        File.Exists(arrived.HeartbeatFile).Should().BeFalse();
        File.Exists(arrived.LockFile).Should().BeFalse();
        File.Exists(arrived.EnvFile).Should().BeFalse();

        Directory.EnumerateFileSystemEntries(moved.DataDir, "*", SearchOption.AllDirectories)
            .Should().NotContain(path => Path.GetFileName(path) == live.JobId, "a job that is still live stays where its runner is")
            .And.NotContain(path => Path.GetFileName(path) == "lease" && path.Contains(live.JobId));

        var status = JsonDocument.Parse(await ServiceOver(moved).StatusAsync(finished.JobId, 0, TestContext.Current.CancellationToken)).RootElement;
        status.TryGetProperty("error", out _).Should().BeFalse("role_status finds the finished job at the new data directory");
        status.GetProperty("state").GetString().Should().Be(RoleJobStates.Succeeded);
        status.GetProperty("result").ToString().Should().Contain("the plan");
    }
}
