using System.Text;
using CoaiMcp.Core.Coder;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s6 t2 (SPEC G, L1 to L5): the no-progress stop. <see cref="FixProgress"/> is pure: a red round whose fingerprint set equals the set of the red round before it is one repeat, a different set puts the count back to 0, two repeats in a row end the job with <c>no-progress</c>. A fix turn after which coai
/// has nothing to commit is one repeat, and the checks are NOT run again on the same commit; the next fix prompt says so. A selected round and a full round are never equal; a model switch puts the count back to 0; a cut digest is compared by the items it kept; the stop never fails over; the envelope has
/// <c>noProgress</c> {repeats, turn}. The real coder rig for the loop; FakeCli stands in for claude.
/// </summary>
[Collection("fakecli-env")]
public sealed class ANoProgressStopsTheLoopTests
{
    // ---------- d1: the pure rule (L1, L2) ----------

    private static FixProgress After(params (string[] Set, string Scope)[] rounds) =>
        rounds.Aggregate(FixProgress.Start, (progress, round) => progress.Seen(round.Set, round.Scope));

    [Fact]
    public void L1_TheSameSetThreeTimes_IsTwoRepeats_AndStops_R0RedF_Fix1_R1RedF_Fix2_R2RedF()
    {
        var one = After((["f"], "full"));
        var two = One(one, ["f"]);
        var three = One(two, ["f"]);

        (one.Repeats, one.Stopped).Should().Be((0, false), "R0 has nothing before it");
        (two.Repeats, two.Stopped).Should().Be((1, false), "R1 equals R0: one repeat, a second fix turn is still allowed");
        (three.Repeats, three.Stopped).Should().Be((2, true), "R2 equals R1: two repeats in a row stop the loop");
    }

    private static FixProgress One(FixProgress progress, string[] set, string scope = "full") => progress.Seen(set, scope);

    [Fact]
    public void L2_ADifferentSet_PutsTheCountBackToZero_ANewFailureEachTurnNeverStops()
    {
        var progress = After((["f"], "full"), (["f"], "full"));
        progress.Repeats.Should().Be(1);

        progress = progress.Seen(["g"], "full");

        progress.Repeats.Should().Be(0, "a different set is progress");
        Enumerable.Range(0, 50).Aggregate(FixProgress.Start, (state, n) => state.Seen([$"failure-{n}"], "full")).Stopped.Should().BeFalse("a new failure each turn ends at the cap, never at no-progress");
    }

    [Fact]
    public void TheSets_AreComparedAsSets_OrderAndDuplicatesDoNotMatter()
    {
        After((["a", "b", "c"], "full"), (["c", "a", "b", "a"], "full")).Repeats.Should().Be(1);
        After((["a", "b"], "full"), (["a", "b", "c"], "full")).Repeats.Should().Be(0, "one more failure is a different set");
        After((["a", "b"], "full"), (["a"], "full")).Repeats.Should().Be(0, "one fewer failure is progress");
    }

    [Fact]
    public void ARedRoundWithNoFingerprint_IsNeverARepeat_NothingProvesItIsTheSameFailure()
    {
        After(([], "full"), ([], "full"), ([], "full")).Repeats.Should().Be(0);
    }

    [Fact]
    public void L4_ASelectedRoundAndAFullRound_AreNeverEqual_EvenWithTheSameFingerprints()
    {
        After((["f"], "selected"), (["f"], "full")).Repeats.Should().Be(0);
        After((["f"], "full"), (["f"], "selected")).Repeats.Should().Be(0);
        After((["f"], "selected"), (["f"], "selected")).Repeats.Should().Be(1, "two selected rounds of one failure are a repeat");
    }

    [Fact]
    public void L4_AModelSwitch_PutsTheCountBackToZero_AndTheNextRoundIsNotComparedWithTheOldModelsLast()
    {
        var progress = After((["f"], "full"), (["f"], "full"));
        progress.Repeats.Should().Be(1);

        var switched = progress.ModelSwitched();

        switched.Repeats.Should().Be(0);
        switched.Seen(["f"], "full").Repeats.Should().Be(0, "the new model's turn 0 is the first round it has");
    }

    [Fact]
    public void L3_ATurnThatChangedNoFile_IsOneRepeat_AndTwoInARowStop()
    {
        var one = FixProgress.Start.Seen(["f"], "full").NothingChanged();
        var two = one.NothingChanged();

        (one.Repeats, one.Stopped).Should().Be((1, false));
        (two.Repeats, two.Stopped).Should().Be((2, true));
    }

    [Fact]
    public void L3_ARepeatOfTheTurnAndARepeatOfTheRound_AddUp()
    {
        FixProgress.Start.Seen(["f"], "full").NothingChanged().Seen(["f"], "full").Stopped.Should().BeTrue("one turn that changed nothing, then a round with the same failure: two repeats in a row");
    }

    [Fact]
    public void L5_ACutDigest_IsComparedByTheItemsItKept()
    {
        var kept = Enumerable.Range(0, 40).Select(n => $"item-{n}").ToArray();

        After((kept, "full"), (kept.Reverse().ToArray(), "full")).Repeats.Should().Be(1);
        After((kept, "full"), ([.. kept.Take(39), "another"], "full")).Repeats.Should().Be(0);
    }

    // ---------- the loop (L1 to L5 over the rig) ----------

    private const string Ignore = ".flaky/\n";

    /// <summary>A test step whose failure says what <c>src/thing.cs</c> holds: a new text is a new failure.</summary>
    private static string ChangingFailure() =>
        ToolchainFixture.Shell("echo built", "if grep -rq 'state: red' src 2>/dev/null; then echo \"FAILED thing: $(head -n 1 src/thing.cs)\"; exit 1; fi; echo tested");

    private static CoderRig.Launch Writes(string text, params (string Path, string Text)[] more) =>
        new(new Dictionary<string, string>(more.ToDictionary(file => file.Path, file => file.Text)) { [CoderRig.StateFile] = text + "\n" }, CoderRig.Report());

    private static CoderRig.Launch WritesNothing() => new(null, CoderRig.Report());

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    private static System.Text.Json.JsonElement NoProgress(System.Text.Json.JsonElement envelope) => envelope.GetProperty("noProgress");

    [Fact]
    public async Task L1_TheSameFailureThreeTimes_EndsNoProgress_AfterTwoFixTurns_WithACapOfThree()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", Writes(CoderRig.Red, ("a.txt", "one\n")), Writes(CoderRig.Red, ("a.txt", "two\n")), Writes(CoderRig.Red, ("a.txt", "three\n")), Writes(CoderRig.Green));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "no-progress"), ended.Reason);
        rig.Launches(job).Should().HaveCount(3, "turn 0 and two fix turns; the third fix turn was not paid for");
        var envelope = rig.Envelope(job);
        envelope.GetProperty("fixTurns").GetInt32().Should().Be(2);
        (NoProgress(envelope).GetProperty("repeats").GetInt32(), NoProgress(envelope).GetProperty("turn").GetInt32()).Should().Be((2, 2));
        envelope.GetProperty("lastDigest").GetRawText().Should().Contain("the state is red", "the last digest stays in the result");
        ended.Reason.Should().Contain("no-progress").And.Contain("2");
    }

    [Fact]
    public async Task L2_ANewFailureEachTurn_EndsAtTheCap_NotGreen()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: ChangingFailure());
        rig.Says("sonnet", Writes(CoderRig.Red + " a"), Writes(CoderRig.Red + " b"), Writes(CoderRig.Red + " c"), Writes(CoderRig.Red + " d"), Writes(CoderRig.Green));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "not-green"), ended.Reason);
        rig.Launches(job).Should().HaveCount(4, "turn 0 and the three fix turns of the cap");
        NoProgress(rig.Envelope(job)).GetProperty("repeats").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task L3_ATurnThatWritesNothing_IsOneRepeat_NoNewRoundRuns_AndTheNextFixPromptSaysSo()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", Writes(CoderRig.Red), WritesNothing(), Writes(CoderRig.Green));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var launches = rig.Launches(job);
        launches.Should().HaveCount(3);
        launches[1][^1].Should().NotContain("changed no file", "the first fix turn follows a round that ran");
        launches[2][^1].Should().Contain("changed no file", "the second fix turn is told that the last turn left the worktree as it was");
        var envelope = rig.Envelope(job);
        envelope.GetProperty("rounds").GetArrayLength().Should().Be(2, "no round of checks ran on the commit the empty turn left: round 0 (red) and the round of the last fix turn");
        envelope.GetProperty("fixTurns").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task L3_TwoTurnsThatWriteNothing_EndNoProgress_WithOneRoundOnly()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", Writes(CoderRig.Red), WritesNothing());
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "no-progress"), ended.Reason);
        var envelope = rig.Envelope(job);
        envelope.GetProperty("rounds").GetArrayLength().Should().Be(1, "the checks never ran again on the same commit");
        (NoProgress(envelope).GetProperty("repeats").GetInt32(), envelope.GetProperty("fixTurns").GetInt32()).Should().Be((2, 2));
        rig.Launches(job).Should().HaveCount(3);
    }

    [Fact]
    public async Task L4_AModelSwitch_PutsTheCountBackToZero_AndTheCapOfFixTurnsStaysTheJobs()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Rig.Setting("COAI_FIX_ROUNDS", "4");
        rig.Says("sonnet", Writes(CoderRig.Red, ("a.txt", "one\n")), Writes(CoderRig.Red, ("a.txt", "two\n")), new CoderRig.Launch(null, string.Empty, Exit: 1, Stderr: "the CLI fell over: boom"));
        rig.Says("opus", Writes(CoderRig.Red, ("b.txt", "one\n")), Writes(CoderRig.Green));
        var job = rig.NewJob(route: ["claude/sonnet", "claude/opus"]);

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, "without the reset the new model's red round would be the second repeat and end the job: " + ended.Reason);
        rig.Envelope(job).GetProperty("fixTurns").GetInt32().Should().Be(3, "fix 1 and fix 2 (the crash) of the first model count, and so does the one fix turn of the second");
    }

    [Fact]
    public async Task L5_ADigestCutAtFortyItems_IsComparedByTheItemsItKept_AndTheSameFortyEndNoProgress()
    {
        var failing = new StringBuilder("if grep -rq 'state: red' src 2>/dev/null; then ");
        foreach (var n in Enumerable.Range(1, 45))
        {
            failing.Append($"echo 'failed Many.Tests.Case{n} (3ms)'; ");
        }

        failing.Append("echo; echo 'Test run summary: Failed!'; echo '  total: 50'; echo '  failed: 45'; echo '  succeeded: 5'; echo '  skipped: 0'; exit 2; fi; echo tested");
        var toolchain = new StringBuilder("version: 1\nprojects:\n  - path: \".\"\n    adapter: dotnet\n    build:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"echo built\"\n    test:\n      - \"/bin/sh\"\n      - \"-c\"\n")
            .Append("      - ").Append(ToolchainFixture.Quote(failing.ToString())).Append('\n').ToString();
        await using var rig = await CoderRig.CreateAsync(toolchain: toolchain, extra: new Dictionary<string, string> { [".gitignore"] = Ignore });
        rig.Rig.Setting("COAI_FLAKY_RERUNS", "0");
        rig.Says("sonnet", Writes(CoderRig.Red, ("a.txt", "one\n")), Writes(CoderRig.Red, ("a.txt", "two\n")), Writes(CoderRig.Red, ("a.txt", "three\n")), Writes(CoderRig.Green));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "no-progress"), ended.Reason);
        System.Text.Json.JsonDocument.Parse(rig.Envelope(job).GetProperty("lastDigest").GetRawText()).RootElement.GetArrayLength().Should().Be(40, "the digest kept 40 of the 45 failures, and those 40 are what was compared");
    }

    [Fact]
    public async Task TheStopNeverFailsOver_TheNextModelOfTheRouteIsNeverLaunched()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", Writes(CoderRig.Red, ("a.txt", "one\n")), Writes(CoderRig.Red, ("a.txt", "two\n")), Writes(CoderRig.Red, ("a.txt", "three\n")));
        rig.Says("opus", Writes(CoderRig.Green));
        var job = rig.NewJob(route: ["claude/sonnet", "claude/opus"]);

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "no-progress"), ended.Reason);
        rig.Launches(job).Should().OnlyContain(argv => argv.Any(item => item == "sonnet"), "no-progress, like not-green, is the coder's own stop");
        rig.Launches(job).Select(Resumed).Skip(1).Should().OnlyContain(session => session.Length > 0, "the fix turns resumed the session of turn 0");
        new RoleStop("no-progress", "x", "no-progress", false, false).FailsOver.Should().BeFalse();
    }
}
