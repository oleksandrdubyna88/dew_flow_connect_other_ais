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

    // ---------- the loop (L1 to L5 over the rig) ----------

    private const string Ignore = ".flaky/\n";

    /// <summary>A test step whose failure says what <c>src/thing.cs</c> holds: a new text is a new failure.</summary>
    private static string ChangingFailure() =>
        ToolchainFixture.Shell("echo built", "if grep -rq 'state: red' src 2>/dev/null; then echo \"FAILED thing: $(head -n 1 src/thing.cs)\"; exit 1; fi; echo tested");

    private static CoderRig.Launch Writes(string text, params (string Path, string Text)[] more) =>
        new(new Dictionary<string, string>(more.ToDictionary(file => file.Path, file => file.Text)) { [CoderRig.StateFile] = text + "\n" }, CoderRig.Report());

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    private static System.Text.Json.JsonElement NoProgress(System.Text.Json.JsonElement envelope) => envelope.GetProperty("noProgress");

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
