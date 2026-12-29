using System.Text.Json;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s3 t3 — the coder's first turn. The real runner, launcher, worktree, hardened git and report reader; FakeCli stands in for claude and edits files below its working folder, so no model is called and nothing is paid.
/// d1: the envelope (jobId, baseSha, headSha, branch, schemaValid, fixTurns, filesChanged from git alone). d2: ONE coai commit; ONE repair turn in the same session, then schemaValid false; <c>met</c> is a claim, not a green.
/// d3: the generation is compared before the commit and before the result; a cancel stops the child and leaves the worktree.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderFirstTurnTests
{
    private const string Session = "00000000-0000-0000-0000-000000000000";

    private static string[] Files(JsonElement envelope) =>
        [.. envelope.GetProperty("filesChanged").EnumerateArray().Select(entry => $"{entry.GetProperty("status").GetString()} {entry.GetProperty("path").GetString()}")];

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    [Fact]
    public async Task D2_AReportStillInvalidAfterTheOneRepairTurn_IsSchemaValidFalse_AndTheWorkIsStillCommitted()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", new CoderRig.Launch(CoderRig.Edits("src/thing.cs"), "this is prose, not a report"), new CoderRig.Launch(null, """{"status":"ok","dod":[],"notes":""}"""), new CoderRig.Launch(null, CoderRig.Report()));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        rig.Launches(job).Should().HaveCount(2, "ONE repair turn, never a second");
        var envelope = rig.Envelope(job);
        envelope.GetProperty("schemaValid").GetBoolean().Should().BeFalse();
        envelope.GetProperty("report").ValueKind.Should().Be(JsonValueKind.Null);
        Files(envelope).Should().Equal("A src/thing.cs");
        envelope.GetProperty("headSha").GetString().Should().NotBe(rig.Base);
    }

    // ---------- d3: the generation, the cancel ----------

    [Fact]
    public async Task D3_AStaleRunner_WritesNoCommit_AndNoResult_AndExits75()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());
        var job = rig.NewJob();

        var (exit, ended) = await rig.RunAsync(job, boundary: point =>
        {
            if (point == "before-commit")
            {
                rig.World.Store.BumpGeneration(job.JobId);
            }
        });

        exit.Should().Be(RoleRunner.NotTheWriter);
        ended.State.Should().Be(RoleJobStates.Running, "the stale runner wrote no terminal state");
        File.Exists(rig.World.Store.FolderOf(job.JobId)!.ResultFile).Should().BeFalse();
        (await rig.GitAsync(rig.Repo, "rev-parse", $"refs/heads/coder/{job.JobId}")).Should().Be(rig.Base, "no commit was made by the stale runner");
        Directory.Exists(rig.WorktreeOf(job)).Should().BeTrue("the worktree stays for the retention sweep");
    }

    [Fact]
    public async Task D3_ACancel_StopsTheCliChild_AndLeavesTheWorktree()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the child is a process started detached on a POSIX host");
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report(), sleepMs: 60_000);
        var job = rig.NewJob();
        var running = Task.Run(() => rig.RunAsync(job), TestContext.Current.CancellationToken);
        RoleJobWorld.WaitFor(() => rig.World.Store.Read(job.JobId)!.Child is not null, "the runner to start its CLI child");
        var child = rig.World.Store.Read(job.JobId)!.Child!;
        // The child is recorded the moment it starts; the fake writes its edit a moment later and then sleeps. A cancel before that kills it before it wrote anything.
        RoleJobWorld.WaitFor(() => File.Exists(Path.Combine(rig.WorktreeOf(job), "src", "thing.cs")), "the fake coder to write its edit");

        rig.World.Store.FolderOf(job.JobId)!.RequestCancel();
        var (exit, ended) = await running;

        exit.Should().Be(RoleRunner.Done);
        (ended.State, ended.Stop).Should().Be((RoleJobStates.Cancelled, "cancelled"));
        RoleJobWorld.WaitFor(() => !RoleJobWorld.IsAlive(child), "the CLI child to be gone");
        File.Exists(Path.Combine(rig.WorktreeOf(job), "src", "thing.cs")).Should().BeTrue("the worktree and what the coder wrote stay for the retention sweep");
        (await rig.GitAsync(rig.Repo, "rev-parse", $"refs/heads/coder/{job.JobId}")).Should().Be(rig.Base, "nothing was committed");
        File.Exists(rig.World.Store.FolderOf(job.JobId)!.ResultFile).Should().BeFalse();
    }
}
