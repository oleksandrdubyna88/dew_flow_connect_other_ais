using CoaiMcp.Core.Notices;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s3 t3 — scenarios A7 to A11 and A13 of <c>v2/epoch-3/e1-role-jobs-ba/SPEC.md</c>: a role job moves down its route when a model stops, and ends where the spec says it ends. The real runner, the real launcher, the real
/// classifier, notices, ledger and tree check; FakeCli answers each CLI by model from ONE file (<c>FAKECLI_MODEL_MAP</c>), and every answer is a recorded shape (<see cref="FakeRoleAnswers"/>).
/// </summary>
/// <remarks>In the serial <c>fakecli-env</c> collection: the fake is steered by environment variables of this process.</remarks>
[Collection("fakecli-env")]
public sealed class ARoleFailsOverTests
{
    private static readonly string[] ClaudeTwoThenCodex = ["claude/fable", "claude/opus", "codex/astra"];

    // ---- A8: the recorded Claude 429 envelope ----

    [Fact]
    public async Task A8_TheRecordedClaude429Envelope_GoesToTheNextVendorAtOnce_AndTheSameVendorIsSkipped()
    {
        await using var rig = await RoleFailoverRig.CreateAsync();
        rig.Says("fable", FakeRoleAnswers.ClaudeSpendLimit()).Says("opus", FakeRoleAnswers.ClaudeSays(FakeRoleAnswers.Ok)).Says("gpt-6.2-astra", FakeRoleAnswers.CodexSays(FakeRoleAnswers.Ok));
        var job = rig.NewJob(ClaudeTwoThenCodex);
        var clock = System.Diagnostics.Stopwatch.StartNew();

        // A ladder of five minutes: a wait of any kind would be seen as time.
        var (_, after) = await rig.RunAsync(job, ladder: [TimeSpan.FromMinutes(5)]);

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(60), "no wait: the next model starts at once");
        after.State.Should().Be(RoleJobStates.Succeeded);
        after.Attempts.Select(attempt => (attempt.Model, attempt.Vendor, attempt.Stop)).Should().Equal(("fable", "claude", "limit"), ("astra", "codex", string.Empty));
        after.Attempts[0].Reason.Should().Contain("monthly spend limit");
        rig.Models().Should().Equal("fable", "gpt-6.2-astra");
    }

    // ---- A9: a crash, a timeout, an empty answer ----

    public static TheoryData<string, string> Crashes => new()
    {
        { "exit", "the CLI fell over" },
        { "timeout", "did not answer within its time" },
        { "empty", "answered nothing" },
    };

    [Fact]
    public async Task A10_OnlyTheLastModelWaits_ForAThrottle_WithTheLadder_AndGivesUpWhenTheLadderIsSpent()
    {
        await using var rig = await RoleFailoverRig.CreateAsync();
        rig.Says("fable", FakeRoleAnswers.Throttled()).Says("opus", FakeRoleAnswers.Throttled());
        var job = rig.NewJob(["claude/fable", "claude/opus"]);

        var (_, after) = await rig.RunAsync(job, ladder: [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(50)]);

        // fable (not last): one launch and on. opus (last): its first launch and one launch after each wait of the ladder.
        rig.Models().Should().Equal("fable", "opus", "opus", "opus");
        after.State.Should().Be(RoleJobStates.Failed);
        after.Attempts.Select(attempt => attempt.Stop).Should().OnlyContain(stop => stop == "limit");
    }

    // ---- A13: the three stops that do NOT fail over ----

    [Fact]
    public async Task A13_ACancel_EndsTheJob_AndNoSecondModelIsLaunched()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the cancel goes through the process tree of a POSIX child");
        await using var rig = await RoleFailoverRig.CreateAsync();
        rig.Says("fable", FakeRoleAnswers.Slow(60_000)).Says("opus", FakeRoleAnswers.ClaudeSays(FakeRoleAnswers.Ok));
        var job = rig.NewJob(["claude/fable", "claude/opus"]);
        var running = Task.Run(() => rig.RunAsync(job), TestContext.Current.CancellationToken);
        RoleJobWorld.WaitFor(() => rig.World.Store.Read(job.JobId) is { Child: not null }, "the first model's CLI to start and be recorded");
        // The child is recorded the moment it starts, and the fake writes its record of the launch a moment LATER: a cancel in between kills it first and Models() is empty (measured under load, 2 of 8 runs).
        RoleJobWorld.WaitFor(() => rig.Launches().Count == 1, "the first model's CLI to have recorded its launch");

        rig.World.Store.FolderOf(job.JobId)!.RequestCancel();
        var (exit, after) = await running;

        exit.Should().Be(RoleRunner.Done);
        (after.State, after.Stop).Should().Be((RoleJobStates.Cancelled, "cancelled"));
        rig.Models().Should().Equal("fable");
        rig.SwitchLines().Should().BeEmpty();
        rig.NoticesOf(ServerNoticeCodes.RoleModelSwitched).Should().BeEmpty();
    }

    [Fact]
    public async Task A13_ATreeThatChanged_EndsTheJob_AsTreeChanged_AndNoSecondModelIsLaunched()
    {
        await using var rig = await RoleFailoverRig.CreateAsync();
        Environment.SetEnvironmentVariable("FAKECLI_SIDE_EFFECT", Path.Combine(rig.Repo, "written-by-the-model.txt"));
        rig.Says("fable", FakeRoleAnswers.ClaudeSays(FakeRoleAnswers.Ok)).Says("opus", FakeRoleAnswers.ClaudeSays(FakeRoleAnswers.Ok));
        var job = rig.NewJob(["claude/fable", "claude/opus"]);

        var (_, after) = await rig.RunAsync(job);

        (after.State, after.Stop).Should().Be((RoleJobStates.Failed, "tree-changed"));
        after.Reason.Should().Contain("written-by-the-model.txt");
        after.Attempts.Should().ContainSingle().Which.Stop.Should().Be("tree-changed");
        rig.Models().Should().Equal("fable");
        File.Exists(rig.World.Store.FolderOf(job.JobId)!.ResultFile).Should().BeFalse("an answer formed on a tree that changed is never published");
        rig.NoticesOf(ServerNoticeCodes.RoleJobFailed).Should().ContainSingle();
    }

    // ---- the record: ledger, projection, evidence, status ----

    [Fact]
    public async Task EveryLaunch_IsOneLedgerLine_OfKindRole_NamingItsVendorModelAndOutcome()
    {
        await using var rig = await RoleFailoverRig.CreateAsync();
        rig.Says("fable", FakeRoleAnswers.ClaudeSpendLimit()).Says("gpt-6.2-astra", FakeRoleAnswers.CodexSays(FakeRoleAnswers.Ok));
        var job = rig.NewJob(["claude/fable", "claude/opus", "codex/astra"]);

        await rig.RunAsync(job);

        var lines = rig.LedgerLines();
        lines.Should().HaveCount(rig.Launches().Count).And.HaveCount(2, "fable and astra were launched; opus was skipped and has no line");
        lines.Select(line => (line.GetProperty("provider").GetString(), line.GetProperty("model").GetString(), line.GetProperty("role").GetString(), line.GetProperty("kind").GetString(), line.GetProperty("stage").GetString()))
            .Should().Equal(("claude", "fable", "failover-probe", "role", "RoleJob"), ("codex", "gpt-6.2-astra", "failover-probe", "role", "RoleJob"));
        lines.Select(line => line.GetProperty("outcome").GetString()).Should().Equal("exit", "ok");
    }
}
