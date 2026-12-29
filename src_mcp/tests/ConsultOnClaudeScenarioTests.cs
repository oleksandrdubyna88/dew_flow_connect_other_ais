using System.Collections.Concurrent;
using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A claude consultation asks the INSTALLED claude whether it knows <c>--restricted</c> before every turn, and the
/// turn's argv follows the answer — and a claude that refuses the flag anyway is told to update.
/// </summary>
/// <remarks>
/// <para>E3.2 of PLAN_the_consultant_works_on_every_vendor.md. Measured 2026-10-02
/// (research/RESULTS_claude_consultant_confinement.md): claude 2.1.258 is confined by <c>--restricted</c> 9 of 9, and
/// claude 2.1.197 refuses any launch that carries it (<c>error: unknown option '--restricted'</c>, exit 1). A server
/// that always sent it would lose every consultation on the older CLI; one that never sent it would leave the newer
/// one unconfined.</para>
/// <para>The whole <c>consult</c> flow through the real service and the real launcher; only the claude CLI's own
/// processes are answered by the test (<see cref="ConsultScenarioBase.TurnLauncher"/>), with the REAL help texts of
/// both versions (<c>fixtures/claude/</c>). git runs for real.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ConsultOnClaudeScenarioTests : ConsultScenarioBase
{
    private const string Session = "67289235-65f7-40b5-9532-e63515d90f30";

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> OnClaude = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
    {
        [CallerIdentity.Claude] = [new("claude", Runtime: "claude", ExecutablePath: FakeCliExe)],
    };

    private static string Help(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", name));

    private static ProcessResult Answered(string advice) =>
        new(0, $$"""{"type":"result","subtype":"success","is_error":false,"result":"{{advice}}","session_id":"{{Session}}"}""", string.Empty, TimedOut: false);

    private static bool IsHelp(ProcessRequest request) => request.Arguments is ["--help"];

    /// <summary>The claude CLI as the test plays it: <paramref name="help"/> for <c>--help</c>, <paramref name="turn"/> for a turn.</summary>
    private sealed class PlayedClaude(string help, ProcessResult turn)
    {
        public ConcurrentQueue<ProcessRequest> Asked { get; } = new();

        public string Help { get; set; } = help;

        /// <summary>The exit code <c>--help</c> answers with — non-zero is a help that did not come back.</summary>
        public int HelpExit { get; set; }

        public IReadOnlyList<ProcessRequest> Turns => [.. Asked.Where(request => !IsHelp(request))];

        public int HelpsAsked => Asked.Count(IsHelp);

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct)
        {
            Asked.Enqueue(request);

            return Task.FromResult(IsHelp(request) ? new ProcessResult(HelpExit, Help, string.Empty, TimedOut: false) : turn);
        }
    }

    private PanelService OnThis(PlayedClaude claude, Serilog.ILogger? log = null) =>
        Service(providers: [], consultants: OnClaude, launcher: new TurnLauncher(_launcher) { Consultant = claude.RunAsync }, log: log);

    private JsonElement RecordFile() =>
        JsonDocument.Parse(File.ReadAllText(Directory.EnumerateFiles(Path.Combine(_data, "consultations"), "*.json").Single())).RootElement;

    private JsonElement HealthFile(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(_data, "consultations", "health", name))).RootElement;

    private static string Field(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    [Theory]
    [InlineData("help-2.1.258-windows.txt", "restricted")]
    [InlineData("help-2.1.197-wsl.txt", "no-restricted")]
    public async Task TheInstalledClaudesHelp_DecidesTheArgv_AndTheTurnRecordsWhatWasSent(string help, string sent)
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var sink = new ListSink();
        var claude = new PlayedClaude(Help(help), Answered(Advice));

        var reply = await Consult(OnThis(claude, new Serilog.LoggerConfiguration().WriteTo.Sink(sink).CreateLogger()), "why is the count wrong");

        reply.TryGetProperty("error", out var error).Should().BeFalse(error.ToString());
        Advise(reply).Should().Contain("separator");
        var argv = claude.Turns.Should().ContainSingle().Subject.Arguments;
        argv.Contains("--restricted").Should().Be(sent == "restricted",
            sent == "restricted" ? "claude 2.1.258 declares --restricted, and it is what confined the consultant 9 of 9"
                                 : "claude 2.1.197 refuses any launch carrying --restricted");
        argv.Should().ContainInOrder(["--tools", "Read,Glob,Grep"], "the allowlist rides either way");

        // What was SENT is what is recorded — on the turn, the record and the caller kind's health file — so a
        // later reader shows what ran, not what a fresh probe says now (epic 3's code round).
        var record = RecordFile();
        Field(record, "confinement").Should().Be(sent);
        Field(record.GetProperty("turns")[0], "confinement").Should().Be(sent);
        Field(HealthFile("claude.answer.json"), "confinement").Should().Be(sent);
        sink.Lines.Should().Contain(line => line.Contains($"launches {sent}:", StringComparison.Ordinal),
            "every turn's capability and the reason for it are logged");
    }

    [Fact]
    public async Task AClaudeWhoseHelpNeverAnswers_IsAskedTwice_ThenREFUSED_AndNothingIsLaunched()
    {
        // The security half of epic 3's code round: a --help that does not come back says nothing about the flag.
        // The first version launched without --restricted on it — unconfined, on a claude that may well have the
        // flag. Now: asked once more, then the turn is refused, classified, and told why.
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var sink = new ListSink();
        var claude = new PlayedClaude(Help("help-2.1.258-windows.txt"), Answered(Advice)) { HelpExit = 1 };

        var reply = await Consult(OnThis(claude, new Serilog.LoggerConfiguration().WriteTo.Sink(sink).CreateLogger()), "why is the count wrong");

        claude.Turns.Select(turn => string.Join(' ', turn.Arguments)).Should().BeEmpty("nothing may be launched when its confinement cannot be told");
        claude.HelpsAsked.Should().Be(2, "asked once more before giving up");
        var refused = Refusal(reply);
        refused.Should().Contain("(failure: vendor-refused)");
        refused.Should().Contain("will not launch it unconfined").And.Contain("claude --help");
        // Nothing was launched, so no consultation was opened (the whole-branch review, E) — the health file says it.
        Directory.EnumerateFiles(Path.Combine(_data, "consultations"), "*.json").Should().BeEmpty("a consultation nothing was sent to was never opened");
        Field(HealthFile("claude.failure.json"), "kind").Should().Be("vendor-refused");
        Field(HealthFile("claude.failure.json"), "confinement").Should().BeEmpty("nothing was sent");
        sink.Events.Select(e => e.Level).Zip(sink.Lines).Should().Contain(
            said => said.First == Serilog.Events.LogEventLevel.Warning && said.Second.Contains("not launched", StringComparison.Ordinal),
            "a refused turn is a warning in the log");
    }
}
