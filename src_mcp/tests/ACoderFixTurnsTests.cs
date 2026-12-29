using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s4 t2 — fix turns. When the checks of a coder job are red, the failure digest goes back to the SAME claude session (<c>--resume</c> with the handle of turn 0, bound to the job and the worktree), up to <c>COAI_FIX_ROUNDS</c> times (default 3);
/// every fix turn is one coai commit and is checked again; the whole job stays inside <c>timeoutMinutes</c>. The real runner, worktree, hardened git, OS layer and check boundary; FakeCli stands in for claude and its edits flip a REAL tiny build and test
/// (<see cref="CoderRig.DefaultToolchain"/>). No model is called.
/// d1: red, then green after two fix turns, in one session. d2: always red stops at the cap with the last digest; the setting is read by one rule. d3: a turn or a check that passes the budget is stopped and the job ends <c>timeout</c> with its commits kept.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderFixTurnsTests
{

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    private static CoderRig.Launch Writes(string text, string session = "") =>
        new(new Dictionary<string, string> { [CoderRig.StateFile] = text + "\n" }, CoderRig.Report(), Session: session);

    private static string[] States(JsonElement envelope) =>
        [.. envelope.GetProperty("rounds").EnumerateArray().Select(round => $"{round.GetProperty("turn").GetInt32()}:{round.GetProperty("state").GetString()}")];

    [Fact]
    public async Task D1_TheFailureDigestIsThePrompt_AndEveryTurnIsOneCoaiCommit_CheckedOnItsOwnHead()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", Writes(CoderRig.Red + " a"), Writes(CoderRig.Red + " b"), Writes(CoderRig.Green));
        var job = rig.NewJob();

        await rig.RunAsync(job);

        var launches = rig.Launches(job);
        var prompt = launches[1][^1];
        prompt.Should().Contain("\"step\":\"test\"").And.Contain("the state is red", "the digest is what the failed step printed, as {step,file,line,code,message}");
        prompt.Should().Contain("WHOLE JSON report", "a fix turn answers with the report again, as the repair turn does");
        prompt.Should().NotContain(CoderRig.Green);
        var envelope = rig.Envelope(job);
        var head = envelope.GetProperty("headSha").GetString()!;
        (await rig.GitAsync(rig.Repo, "rev-list", "--count", $"{rig.Base}..{head}")).Should().Be("3", "one coai commit per turn: turn 0 and each fix turn");
        (await rig.GitAsync(rig.Repo, "log", "--format=%s", $"{rig.Base}..{head}")).Split('\n').Should().Equal($"coder {job.JobId}: {CoderRig.TaskId} fix 2", $"coder {job.JobId}: {CoderRig.TaskId} fix 1", $"coder {job.JobId}: {CoderRig.TaskId}");
        var checkedHeads = envelope.GetProperty("rounds").EnumerateArray().Select(round => round.GetProperty("headSha").GetString()).ToArray();
        checkedHeads.Should().OnlyHaveUniqueItems("each round checked the commit of its own turn").And.EndWith(head);
        (await rig.GitAsync(rig.WorktreeOf(job), "status", "--porcelain")).Should().BeEmpty();
        rig.Rig.LedgerLines().Should().HaveCount(3, "every launch of the model is a line of the usage ledger, the fix turns included");
    }

    [Fact]
    public async Task D1_AFixTurn_GoesThroughTheCoderOsLayer_LikeTurnZero()
    {
        await using var rig = await CoderRig.CreateAsync();
        var inMain = Path.Combine(rig.Repo, "written-by-a-fix-turn.txt");
        rig.Says("sonnet", Writes(CoderRig.Red), new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report(), TryWrites: [inMain]));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, RoleStopWords.CoderBoundary), "a fix turn the layer had to stop did not do its work");
        ended.Reason.Should().Contain(inMain);
        File.Exists(inMain).Should().BeFalse("the main checkout is read-only to a fix turn, as to turn 0");
        File.ReadAllText(Path.Combine(rig.WorktreeOf(job), CoderRig.StateFile)).Should().Contain(CoderRig.Green, "CONTROL: the same fix turn's write into its worktree landed");
        rig.Launches(job).Should().HaveCount(2);
    }

    // ---------- d2: the cap, the setting ----------

    [Fact]
    public async Task D2_AlwaysRed_IsExactlyThreeFixTurns_ThenFailedNotGreen_WithTheLastDigestInTheResult()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", Writes(CoderRig.Red + " 0"), Writes(CoderRig.Red + " 1"), Writes(CoderRig.Red + " 2"), Writes(CoderRig.Red + " 3"), Writes(CoderRig.Red + " 4"));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "not-green"));
        rig.Launches(job).Should().HaveCount(4, "turn 0 and exactly three fix turns, never a fourth");
        ended.Reason.Should().Contain("3 fix turn").And.Contain("the state is red");
        var envelope = rig.Envelope(job);
        envelope.GetProperty("fixTurns").GetInt32().Should().Be(3);
        envelope.GetProperty("green").GetBoolean().Should().BeFalse();
        States(envelope).Should().Equal("0:failed", "1:failed", "2:failed", "3:failed");
        envelope.GetProperty("lastDigest").EnumerateArray().Select(item => item.GetProperty("message").GetString()).Should().Contain(message => message!.Contains("the state is red"));
        envelope.GetProperty("fixRounds").GetProperty("cap").GetInt32().Should().Be(3);
        (await rig.GitAsync(rig.Repo, "rev-list", "--count", $"{rig.Base}..refs/heads/coder/{job.JobId}")).Should().Be("4", "the branch and every commit of every turn are kept");
        envelope.GetProperty("headSha").GetString().Should().Be(await rig.GitAsync(rig.Repo, "rev-parse", $"refs/heads/coder/{job.JobId}"));
    }
}
