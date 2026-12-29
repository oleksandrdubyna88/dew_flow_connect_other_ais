using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s4 t1 (spec F; scenarios P1, P5, P6, P7) — coai starts the code round of a coder branch through the same service method as the <c>review_code</c> tool, and reads what follows a resolve from the gate. FakeCli is the reviewer, git is real,
/// the data folders and the repository are temp folders. d2: the round leaves the same session files as the tool's; d3: the answer is one record, a refusal is an answer, <c>not_reviewed</c> says that nobody answered; d4: the service is built
/// in a process that is not the MCP server; d5: <c>AfterResolve</c> (advanced, the next round, gate-refused, findings-accepted).
/// </summary>
[Collection("fakecli-env")]
public sealed partial class ACodeRoundStartedByCoaiTests : IAsyncLifetime
{
    private const string JobId = "r20261201090000-1a2b3c4d";
    private const string Branch = "coder/" + JobId;

    private const string Scope = """
        # Scope: Make the gate start a round

        This change is one task of a work plan, made by a coder. It is judged against the task's own file as it was at the base commit: what the task must achieve, and the files it is meant to change.

        Task: Make the gate start a round (t1-task-gate)

        ## What must be true when it is done

        - d1: the app has its own file with a hundred lines
        """;

    private const string Clean = """{"findings": []}""";

    private const string TwoMajors = """
        {"findings": [
          {"severity": "major", "category": "reliability", "file": "app.cs", "line": 10, "title": "the retry is missing", "why": "the call has no retry at all", "fix": "retry once"},
          {"severity": "major", "category": "reliability", "file": "app.cs", "line": 20, "title": "the timeout is missing", "why": "the call can hang", "fix": "add a timeout"}
        ]}
        """;

    private readonly ProcessLauncher _launcher = new();
    private readonly TempDir _temp = TempDir.For("coai-gate-");
    private string _repo = string.Empty;
    private string _base = string.Empty;
    private string _head = string.Empty;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public async ValueTask InitializeAsync()
    {
        _repo = _temp.At("repo");
        Directory.CreateDirectory(_repo);
        await Git("init", "-b", "main");
        await Write("app.cs", "v1\n");
        await Git("add", ".");
        await Git("commit", "-m", "base");
        _base = await Git("rev-parse", "HEAD");
        await Git("checkout", "-b", Branch);
        await Write("app.cs", string.Concat(Enumerable.Repeat("line\n", 100)));
        await Git("add", ".");
        await Git("commit", "-m", "the coder's work");
        _head = await Git("rev-parse", "HEAD");
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Script(Clean);
    }

    public ValueTask DisposeAsync()
    {
        foreach (var name in (string[])["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_OUTFILE_TEXT", "FAKECLI_EXIT", "FAKECLI_STDERR"])
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _temp.Dispose();

        return ValueTask.CompletedTask;
    }

    // ---------- the scaffolding ----------

    private static void Script(string answer, string exit = "0", string stderr = "")
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", exit);
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", stderr.Length == 0 ? null : stderr);
    }

    private async Task<string> Git(params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args], _repo), Ct);
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");

        return result.StdOut.Trim();
    }

    private Task Write(string path, string text) => File.WriteAllTextAsync(Path.Combine(_repo, path), text, Ct);

    private PanelService Service(string data) =>
        new(
            new PanelSettings
            {
                Providers = [new("codex") { ExecutablePath = FakeCliExe }],
                Rounds = PanelConfig.Uniform(3, 1),
                DataDir = data,
                ReviewerTimeout = TimeSpan.FromSeconds(30),
                RateLimitBackoff = TimeSpan.FromMilliseconds(5),
            },
            VaultKeys.None("no vault in tests"),
            default,
            _launcher,
            Logger.None,
            Noticing.None);

    /// <summary>The plan stage of the branch, passed: what a coder job's session inherits, made here by the tool's own calls so both data folders start alike.</summary>
    private async Task<PanelService> PlannedAsync(string data)
    {
        var service = Service(data);
        await service.OpenAsync(_repo, Branch);
        Script(Clean);
        await service.ReviewPlanAsync(_repo, Branch, Declared.Plan("a plan nobody objects to"));
        await service.ResolveAsync(_repo, Branch, "[]");

        return service;
    }

    private TaskGate GateOver(PanelService service, string data) => new(service, data, new GitHistory(_launcher));

    private TaskGateRequest Request(bool again = false, string? baseSha = null, string? scope = null) => new(_repo, JobId, baseSha ?? _base, scope ?? Scope, "v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t1-task-gate", again);

    private PersistedSession Session(string data) => new SessionStore(data).Load(_repo, Branch)!;

    private static string Decisions(params (int Finding, string Action, string Reason)[] items) =>
        JsonSerializer.Serialize(items.Select(item => new DecisionDto(item.Finding, item.Action, item.Reason)).ToList(), ServerJsonContext.Default.ListDecisionDto);

    // ---------- d3: the answer is one record ----------

    [Fact]
    public async Task D3_TheAnswer_HoldsTheSession_TheRound_TheCommitAndItsTree_TheVerdict_TheFindings_AndThatAResolveIsAwaited()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        Script(TwoMajors);

        var answer = await gate.RunRoundAsync(Request(), Ct);

        answer.Refused.Should().BeFalse(answer.Sentence);
        answer.Sentence.Should().BeEmpty();
        answer.Session.Should().Be(Session(data).State.SessionId).And.NotBeEmpty();
        answer.Round.Should().Be(1);
        answer.Commit.Should().Be(_head);
        answer.Tree.Should().Be(await Git("rev-parse", _head + "^{tree}"));
        answer.Verdict.Should().Be("revise");
        answer.Findings.Select(f => (f.Id, f.Severity, f.Title)).Should().Equal(("f1", "major", "the retry is missing"), ("f2", "major", "the timeout is missing"));
        answer.ResolveAwaited.Should().BeTrue();
        answer.NoReviewerAnswered.Should().BeFalse();
        answer.Findings.Should().HaveCount(Session(data).Pending.Count);
        gate.IsAwaitingResolve(_repo, JobId).Should().BeTrue();
    }

    [Fact]
    public async Task P5_NotReviewed_IsAnAnswer_ThatSaysThatNoReviewerAnswered_AndTheTaskCanGoOn()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        Script(string.Empty, exit: "1", stderr: "the reviewer fell over");

        var answer = await gate.RunRoundAsync(Request(), Ct);

        answer.Refused.Should().BeFalse(answer.Sentence);
        answer.Verdict.Should().Be("not_reviewed");
        answer.NoReviewerAnswered.Should().BeTrue();
        answer.Sentence.Should().Contain("no reviewer answered");
        answer.ResolveAwaited.Should().BeTrue();
        (await gate.ResolveAsync(_repo, JobId, [], Request(), Ct)).Should().BeOfType<TaskGateNext.Advanced>("not_reviewed advances the stage, as the gate's rule says");
    }

    [Fact]
    public async Task P6_AnAcceptedFinding_AndTheStageDidNotAdvance_IsFindingsAccepted_WithTheFindingsNamed()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        Script(TwoMajors);
        var round = await gate.RunRoundAsync(Request(), Ct);
        round.Verdict.Should().Be("revise");

        var next = await gate.ResolveAsync(_repo, JobId, [new("f1", "accept", string.Empty), new("f2", "reject", "the timeout is set by the caller")], Request(), Ct);

        var accepted = next.Should().BeOfType<TaskGateNext.FindingsAccepted>().Subject;
        accepted.Accepted.Select(f => (f.Id, f.Title)).Should().Equal(("f1", "the retry is missing"));
        Session(data).State.Stage.Should().Be(Stage.CodeReview, "the stage did not advance");
        Session(data).Rounds.Count(r => r.Stage == nameof(Stage.CodeReview)).Should().Be(1, "no next round was asked for");
    }

    [Fact]
    public async Task P7_AllRejected_AndTheStageDidNotAdvance_TheNextRoundIsAskedFor()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        Script(TwoMajors);
        await gate.RunRoundAsync(Request(), Ct);

        var next = await gate.ResolveAsync(_repo, JobId, [new("f1", "reject", "the retry is the caller's"), new("f2", "reject", "the timeout is the caller's")], Request(), Ct);

        var again = next.Should().BeOfType<TaskGateNext.NextRound>().Subject.Answer;
        again.Refused.Should().BeFalse(again.Sentence);
        again.Round.Should().Be(2);
        again.Commit.Should().Be(_head);
        Session(data).Rounds.Count(r => r.Stage == nameof(Stage.CodeReview)).Should().Be(2);
    }

    // ---------- d5: a round the main AI resolved with the tool ----------

    /// <summary>The pending resolution of a round as the run writes it (E5-M11: what the main AI accepted is read for THAT round, by fingerprint).</summary>
    private static PendingResolution Named(TaskGateAnswer round) => PendingResolutionOf.From(round, "epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task-gate", JobId, Scope, DateTimeOffset.UtcNow);

    [Fact]
    public async Task D5_ARoundThatIsStillAwaitingItsResolve_IsNotApplied_NothingWasResolved()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        var round = await gate.RunRoundAsync(Request(), Ct);

        var next = await gate.AfterExternalResolveAsync(_repo, JobId, Named(round), Request(), Ct);

        next.Should().BeOfType<TaskGateNext.NotApplied>().Which.Sentence.Should().Contain("awaits");
        gate.IsAwaitingResolve(_repo, JobId).Should().BeTrue();
    }

    private static Dictionary<string, string?> Reviewers(params object[] rows) => new()
    {
        ["COAI_VENDORS"] = JsonSerializer.Serialize(rows),
    };

    [Fact]
    public async Task D4_TheSettingsFileOfTheDataFolder_IsUsed_WhenTheProcessHasNoneInItsEnvironment()
    {
        using var world = new RoleJobWorld();
        File.WriteAllText(Path.Combine(world.DataDir, "settings.json"), JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["COAI_VENDORS"] = JsonSerializer.Serialize(new[] { new Dictionary<string, string> { ["id"] = "codex", ["runtime"] = "codex", ["executablePath"] = FakeCliExe } }),
        }));
        var planned = Service(world.DataDir);
        await planned.OpenAsync(_repo, Branch);
        await planned.ReviewPlanAsync(_repo, Branch, Declared.Plan("a plan nobody objects to"));
        await planned.ResolveAsync(_repo, Branch, "[]");
        Script(TwoMajors);
        var env = new Dictionary<string, string?> { ["COAI_DATA_DIR"] = world.DataDir };

        var gate = await TaskGateFactory.CreateAsync(name => env.GetValueOrDefault(name), world.Log, Ct);
        var answer = await gate.RunRoundAsync(Request(), Ct);

        answer.Refused.Should().BeFalse(answer.Sentence);
        answer.Findings.Should().HaveCount(2, "the reviewer the data folder's file names answered");
        gate.DataDir.Should().Be(world.DataDir);
    }

    // ---------- helpers: the session files, normalised ----------

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})?")]
    private static partial Regex Moment();

    [GeneratedRegex(@"""(sessionId|runnerPid|key|durationMs|elapsedMs|tokensIn|tokensOut|seconds)"":\s*""?[^,}\n]*")]
    private static partial Regex Volatile();

    /// <summary>The files of the sessions folder by name, each with its text made equal across two runs: the moments, the session id, the process id.</summary>
    private static Dictionary<string, string> Normal(string data)
    {
        var folder = Path.Combine(data, "sessions");
        var files = new Dictionary<string, string>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            var text = Moment().Replace(File.ReadAllText(file), "<moment>");
            files[Path.GetFileName(file)] = Volatile().Replace(text, "\"$1\": <x>");
        }

        return files;
    }
}
