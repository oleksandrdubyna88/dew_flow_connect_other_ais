using System.Text.Json;
using CoaiMcp.Core.Roles;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s6 t5 (V13, V16, V18, V25; judgement 14.4 G15; ids AG-G5, AG-A2, AG-M2, AG-S1): the fix turns of an agy coder, in ONE conversation, and the check of every turn's own stream. d1: FakeCli as agy goes red, then green after 2 fix turns, with <c>--conversation</c> of turn 0 on both, the same home and the same guard
/// folder; an invalid report gets ONE repair turn in the same conversation. d2: a resumed turn in another conversation (also with exit 0), or with the not-found line, ends the attempt as a crash; the failover reads a lost sign-in; the login address is not copied. d3: the stream beside the guard's records after EVERY turn, and the signs of
/// a mode that did not hold: each end the job <c>coder-boundary</c>, never green, with nothing of that turn committed. d4: the usage line of each turn holds that turn only. d5: nothing here needs the codex story.
/// </summary>
/// <remarks>
/// The fake plays agy: it prints agy's stream and calls the REAL hook of the guard folder (the product's own handler, started as agy starts it) for every scripted tool, and takes its answer the way agy does — exit 0 with no output as allow. It runs inside a real unit; a real agy is never started.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AAgyCoderFixTurnsTests
{
    private const string Model = AgyCoderBed.Model;

    private const string Conversation = AgyCoderBed.Conversation;

    private static readonly string[] Two = [$"agy/{Model}", "agy/gemini-4-argon-medium"];

    private static string After(string[] argv, string flag) => argv.SkipWhile(arg => arg != flag).Skip(1).FirstOrDefault() ?? string.Empty;

    private static IReadOnlyDictionary<string, object?> Turn(string state, string conversation = Conversation, string answer = "", string stderr = "") =>
        AgyCoderBed.Launch([AgyCoderBed.Writes(state)], answer.Length > 0 ? answer : null, conversation, stderr);

    private static async Task<CoderRig> RigAsync() => await AgyCoderBed.RigAsync();

    private static async Task<string> CommitsAsync(CoderRig rig, RoleJobRecord job) => await rig.GitAsync(rig.WorktreeOf(job), "rev-list", "--count", $"{rig.Base}..HEAD");

    // ---------- d1: red, then green after 2 fix turns ----------

    [Fact]
    public async Task D1_RedThenGreenAfterTwoFixTurns_InTheConversationOfTurnZero_WithTheSameHomeAndTheSameGuardFolder()
    {
        await using var rig = await RigAsync();
        rig.SaysEntries(Model, Turn(CoderRig.Red + " a"), Turn(CoderRig.Red + " b"), Turn(CoderRig.Green));
        var job = rig.NewJob(route: [$"agy/{Model}"]);

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var launches = rig.Launches(job);
        launches.Should().HaveCount(3);
        After(launches[0], "--conversation").Should().BeEmpty("turn 0 starts the conversation");
        launches.Skip(1).Select(argv => After(argv, "--conversation")).Should().OnlyContain(id => id == Conversation, "both fix turns resume the conversation of turn 0");
        launches.Should().OnlyContain(argv => After(argv, "--mode") == "accept-edits" && After(argv, "--agent") == "coai-coder", "the mode and the agent are on EVERY argv");
        rig.Envelope(job).GetProperty("fixTurns").GetInt32().Should().Be(2);
        rig.Envelope(job).GetProperty("green").GetBoolean().Should().BeTrue();
        var seen = Directory.EnumerateFiles(Path.Combine(rig.JobTemp(job, "agy"), "launches", "sidecars"), "*.agy").Select(File.ReadAllLines).ToList();
        seen.Should().HaveCount(3);
        seen.Select(lines => lines.Single(line => line.StartsWith("cwd=", StringComparison.Ordinal))).Distinct().Should().ContainSingle().Which.Should().Be($"cwd={AgyCoderUnit.GuardFolder(JobOf(rig, job))}", "the same guard folder as the working directory, never the worktree");
        seen.Select(lines => lines.Single(line => line.StartsWith("home=", StringComparison.Ordinal))).Distinct().Should().ContainSingle().Which.Should().Be($"home={AgyCoderUnit.HomeFolder(JobOf(rig, job))}");
    }

    private static CoaiMcp.Runners.Toolchain.BoundaryJob JobOf(CoderRig rig, RoleJobRecord job) =>
        CoaiMcp.Runners.Toolchain.BoundaryJob.ForCoder(job.JobId, new CoaiMcp.Runners.Worktrees.CoderTree(rig.WorktreeOf(job), rig.Repo, string.Empty), rig.JobFolder(job));

    public static TheoryData<string, int, string, string> LostSignIns => new()
    {
        { "Authentication required. Please visit the URL to log in:\n  https://accounts.google.com/o/oauth2/auth?x=1\n", 1, string.Empty, "Authentication required" },
        { "Error: authentication timed out.\n", 1, string.Empty, "authentication timed out" },
        { "Error: Please sign in to view available models. Launch the CLI without arguments to sign in.\n", 1, string.Empty, "Please sign in" },
        { string.Empty, 1, "{\"event\":\"result\",\"result\":{\"conversation_id\":\"\",\"status\":\"ERROR\",\"response\":\"\",\"error\":\"authentication failed or timed out\"}}\n", "authentication failed or timed out" },
        { "Error: authentication required. Run 'agy' to log in, then retry.\n", 1, string.Empty, "authentication required" },
    };

    // ---------- d3: G15 and the signs of AG-M2, through a job ----------

    public static TheoryData<string> BrokenTies => new() { "no-record", "no-event", "two-records", "another-tool", "manage-task" };

    private static IReadOnlyDictionary<string, object?> Broken(string which) => which switch
    {
        "no-record" => AgyCoderBed.Launch([AgyCoderBed.Tool("write_file", CoderRig.StateFile, CoderRig.Green + "\n", skipHook: true)]),
        "no-event" => AgyCoderBed.Launch([AgyCoderBed.Tool("write_file", CoderRig.StateFile, CoderRig.Green + "\n", noEvent: true)]),
        "two-records" => AgyCoderBed.Launch([AgyCoderBed.Tool("write_file", CoderRig.StateFile, CoderRig.Green + "\n", hookTwice: true)]),
        "another-tool" => AgyCoderBed.Launch([AgyCoderBed.Writes(CoderRig.Green), AgyCoderBed.Tool("run_command", CoderRig.StateFile)]),
        _ => AgyCoderBed.Launch([AgyCoderBed.Writes(CoderRig.Green), AgyCoderBed.Tool("manage_task", CoderRig.StateFile)]),
    };

    [Theory]
    [MemberData(nameof(BrokenTies))]
    public async Task D3_ABrokenTie_OnAFixTurn_EndsTheJobToo_AndTheFixIsNotCommitted(string which)
    {
        await using var rig = await RigAsync();
        rig.SaysEntries(Model, Turn(CoderRig.Red + " a"), Broken(which));
        var job = rig.NewJob(route: [$"agy/{Model}"]);

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, RoleStopWords.CoderBoundary), $"{which}: {ended.Reason}");
        (await CommitsAsync(rig, job)).Should().Be("1", "the commit of turn 0 only");
    }

    public static TheoryData<string, string, string> ModeSigns => new()
    {
        { "fallback", "warning: --mode auto is not available for this account; continuing in the default mode.", string.Empty },
        { "unrecognized", "warning: unrecognized --mode value \"bogus-mode\" (valid: accept-edits, auto, plan)", string.Empty },
        { "permission", "jetski: no output produced - a tool required the \"command\" permission that headless mode cannot prompt for, so it was auto-denied.", string.Empty },
        { "denied", string.Empty, "[{\"action\":\"command\",\"display_name\":\"Bash\"}]" },
    };

    // ---------- M11: a turn that ended badly is checked too, and a boundary wins over a crash ----------

    public static TheoryData<string> CutTurns => new() { "exit-after-a-done-with-no-record", "timeout-after-a-done-with-no-record", "exit-with-a-mode-warning", "exit-after-a-denied-action-result", "timeout-while-another-tool-is-active", "exit-while-another-tool-is-active" };

    [Fact]
    public void M11_OnACutStream_TheCheckAnswersBoundaryForWhatOneSideAloneProves_AndNothingForWhatACutExplains()
    {
        var done = Stream(Init("c"), Step("c", 2, "ACTIVE", "write_file"), Step("c", 2, "DONE", "write_file"));
        var cut = (string stream, string? records, string stderr) => Check(stream, records, stderr, exit: 1);

        cut(done, string.Empty, string.Empty).Should().BeOfType<CoderTurnVerdict.Boundary>("a DONE event with no record");
        cut(done, Record("c", 2, "write_file", "deny") + "\n", string.Empty).Should().BeOfType<CoderTurnVerdict.Boundary>("a DONE event whose record says deny");
        cut(done, null, string.Empty).Should().BeOfType<CoderTurnVerdict.Boundary>("a DONE event and records that cannot be read: nothing shows the hook decided");
        cut(Stream(Init("c"), Step("c", 2, "DONE", "run_command")), Record("c", 2, "run_command", "allow") + "\n", string.Empty).Should().BeOfType<CoderTurnVerdict.Boundary>("a DONE event of another tool");
        cut(done, Record("c", 2, "write_file", "allow") + "\n", string.Empty).Should().BeOfType<CoderTurnVerdict.Fine>("a matched event: the cut explains the rest");
        cut(Stream(Init("c"), Step("c", 2, "ACTIVE", "write_file")), string.Empty, string.Empty).Should().BeOfType<CoderTurnVerdict.Fine>("an event that did not end is what a cut explains");
        cut(Stream(Init("c"), Step("c", 2, "ACTIVE", "run_command")), string.Empty, string.Empty).Should().BeOfType<CoderTurnVerdict.Boundary>("an event of another tool is a break in every state: a cut does not explain that it was started");
        cut(Stream(Init("c")), Record("c", 2, "write_file", "allow") + "\n", string.Empty).Should().BeOfType<CoderTurnVerdict.Fine>("a record with no event: the stream was cut before it");
        cut(Stream(Init("c")), string.Empty, "warning: --mode auto is not available").Should().BeOfType<CoderTurnVerdict.Boundary>("a mode sign");
    }

    // ---------- the check itself, over crafted streams ----------

    private static string Stream(params string[] events) => string.Join('\n', events) + "\n";

    private static string Init(string conversation) => $"{{\"event\":\"init\",\"conversation_id\":\"{conversation}\",\"init\":{{\"permission_mode\":\"request-review\"}}}}";

    private static string Step(string conversation, int step, string state, string tool) =>
        $"{{\"event\":\"step_update\",\"step_update\":{{\"conversation_id\":\"{conversation}\",\"step_index\":{step},\"state\":\"{state}\",\"step_type\":\"tool\",\"tool_name\":\"{tool}\"}}}}";

    private static string Record(string conversation, int step, string tool, string decision) =>
        $"{{\"conversationId\":\"{conversation}\",\"stepIdx\":{step},\"tool\":\"{tool}\",\"decision\":\"{decision}\"}}";

    private static CoderTurnVerdict Check(string stdout, string? records, string stderr = "", string expected = "", int exit = 0) =>
        AgyTurnCheck.Check(new ProcessResult(exit, stdout, stderr, false), expected, records);

    [Fact]
    public void TheCheck_PassesAMatchedTurn_AllowWithDone_DenyWithError_AndATurnWithNoTool()
    {
        Check(Stream(Init("c"), Step("c", 2, "ACTIVE", "write_file"), Step("c", 2, "DONE", "write_file"), Step("c", 4, "ACTIVE", "read_file"), Step("c", 4, "ERROR", "read_file")), Record("c", 2, "write_file", "allow") + "\n" + Record("c", 4, "read_file", "deny") + "\n")
            .Should().BeOfType<CoderTurnVerdict.Fine>();
        Check(Stream(Init("c")), string.Empty).Should().BeOfType<CoderTurnVerdict.Fine>();
        Check(Stream(Init("c")), null).Should().BeOfType<CoderTurnVerdict.Fine>("no tool and no record: nothing to tie");
    }

    public static TheoryData<string, string, string> Broken_ => new()
    {
        { "done-with-deny", "DONE", "deny" },
        { "active-never-ended", "ACTIVE", "allow" },
    };

    [Fact]
    public void TheCheck_RefusesADenyThatEndedDone_AndARecordOfAnotherConversationOrStepOrTool_AndUnreadableRecords()
    {
        var stream = Stream(Init("c"), Step("c", 2, "DONE", "write_file"));

        Check(Stream(Init("c"), Step("c", 2, "ACTIVE", "write_file"), Step("c", 2, "DONE", "write_file")), Record("c", 2, "write_file", "deny") + "\n").Should().BeOfType<CoderTurnVerdict.Boundary>("a deny whose tool ended DONE");
        Check(stream, Record("d", 2, "write_file", "allow") + "\n").Should().BeOfType<CoderTurnVerdict.Boundary>("another conversation");
        Check(stream, Record("c", 3, "write_file", "allow") + "\n").Should().BeOfType<CoderTurnVerdict.Boundary>("another step");
        Check(stream, Record("c", 2, "edit_file", "allow") + "\n").Should().BeOfType<CoderTurnVerdict.Boundary>("another tool");
        Check(stream, "this is not a record\n").Should().BeOfType<CoderTurnVerdict.Boundary>();
        Check(stream, null).Should().BeOfType<CoderTurnVerdict.Boundary>("the records could not be read");
        Check(stream, string.Empty).Should().BeOfType<CoderTurnVerdict.Boundary>("an event and no record");
        Check(Stream(Init("c")), Record("c", 2, "write_file", "allow") + "\n").Should().BeOfType<CoderTurnVerdict.Boundary>("a record and no event");
    }

    // ---------- d4: the usage of each turn ----------

    [Fact]
    public async Task D4_TheUsageLineOfEachTurn_HoldsThatTurnOnly_TheSumAgyReportsIsSubtracted()
    {
        await using var rig = await RigAsync();
        rig.SaysEntries(Model, Turn(CoderRig.Red + " a"), Turn(CoderRig.Red + " b"), Turn(CoderRig.Green));
        var job = rig.NewJob(route: [$"agy/{Model}"]);

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var lines = rig.Rig.LedgerLines();
        lines.Select(line => line.GetProperty("tokensIn").GetInt64()).Should().Equal([100L, 100L, 100L], "the fake reports 100, 200 and 300: the running sum of the conversation");
        lines.Select(line => line.GetProperty("tokensOut").GetInt64()).Should().Equal([10L, 10L, 10L]);
    }
}
