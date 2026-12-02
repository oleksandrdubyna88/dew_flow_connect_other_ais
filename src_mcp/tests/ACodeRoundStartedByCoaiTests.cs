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
        await service.ReviewPlanAsync(_repo, Branch, "a plan nobody objects to");
        await service.ResolveAsync(_repo, Branch, "[]");

        return service;
    }

    private TaskGate GateOver(PanelService service, string data) => new(service, data, new GitHistory(_launcher));

    private TaskGateRequest Request(bool again = false, string? baseSha = null, string? scope = null) => new(_repo, JobId, baseSha ?? _base, scope ?? Scope, "v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t1-task-gate", again);

    private PersistedSession Session(string data) => new SessionStore(data).Load(_repo, Branch)!;

    private static string Decisions(params (int Finding, string Action, string Reason)[] items) =>
        JsonSerializer.Serialize(items.Select(item => new DecisionDto(item.Finding, item.Action, item.Reason)).ToList(), ServerJsonContext.Default.ListDecisionDto);

    // ---------- d2: P1, the same service method, the same session files ----------

    [Fact]
    public async Task P1_ARoundStartedByTheGate_LeavesTheSameSessionFilesAsTheRoundTheToolStartsOnTheSameBranch()
    {
        var byTool = _temp.At("data-tool");
        var byGate = _temp.At("data-gate");
        var tool = await PlannedAsync(byTool);
        var coai = await PlannedAsync(byGate);
        Script(TwoMajors);

        var toolReply = await tool.ReviewCodeAsync(_repo, Branch, _base, Scope, false, Request().WorkItem, Ct);
        var answer = await GateOver(coai, byGate).RunRoundAsync(Request(), Ct);

        answer.Refused.Should().BeFalse(answer.Sentence);
        JsonDocument.Parse(toolReply).RootElement.TryGetProperty("error", out _).Should().BeFalse();
        Normal(byGate).Should().BeEquivalentTo(Normal(byTool), "one service method: the files of the sessions are the same, but for the moments, the ids and the process");
        Normal(byGate).Keys.Should().NotBeEmpty();
    }

    [Fact]
    public async Task P1_AgainIsPassedForACandidate_TheRoundAfterAFinishedCodeStageIsTheToolsOwnAgain()
    {
        var byTool = _temp.At("data-tool");
        var byGate = _temp.At("data-gate");
        var tool = await PlannedAsync(byTool);
        var coai = await PlannedAsync(byGate);
        var gate = GateOver(coai, byGate);
        Script(Clean);
        await tool.ReviewCodeAsync(_repo, Branch, _base, Scope, false, Request().WorkItem, Ct);
        await tool.ResolveAsync(_repo, Branch, "[]");
        await gate.RunRoundAsync(Request(), Ct);
        (await gate.ResolveAsync(_repo, JobId, [], Request(), Ct)).Should().BeOfType<TaskGateNext.Advanced>();
        await Write("app.cs", string.Concat(Enumerable.Repeat("line\n", 100)) + "the fix\n");
        await Git("add", ".");
        await Git("commit", "-m", "the fixer's commit");

        var withoutAgain = await gate.RunRoundAsync(Request(again: false), Ct);
        var again = await gate.RunRoundAsync(Request(again: true), Ct);
        await tool.ReviewCodeAsync(_repo, Branch, _base, Scope, true, Request().WorkItem, Ct);

        withoutAgain.Refused.Should().BeTrue("a finished code stage is reopened only by again");
        withoutAgain.Sentence.Should().Contain("again: true");
        again.Refused.Should().BeFalse(again.Sentence);
        again.Round.Should().Be(2);
        Normal(byGate).Should().BeEquivalentTo(Normal(byTool));
    }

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
    public async Task D3_ACleanRound_IsProceed_WithNoFinding_ButAResolveIsStillAwaited()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);

        var answer = await gate.RunRoundAsync(Request(), Ct);

        answer.Verdict.Should().Be("proceed");
        answer.Findings.Should().BeEmpty();
        answer.ResolveAwaited.Should().BeTrue("the stage advances when the round is resolved");
    }

    [Theory]
    [InlineData("a scope")]
    [InlineData("")]
    public async Task D3_ARefusalOfTheGate_IsAnAnswerWithTheGatesSentence_NeverAnException(string scope)
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);

        var answer = await gate.RunRoundAsync(Request(scope: scope), Ct);

        answer.Refused.Should().BeTrue();
        answer.Sentence.Should().Be(ReviewScope.Refusal, "the gate's own sentence, as the tool would say it");
        answer.Session.Should().BeEmpty();
        answer.Round.Should().Be(0);
        answer.Findings.Should().BeEmpty();
        answer.ResolveAwaited.Should().BeFalse();
    }

    [Fact]
    public async Task D3_ABranchWithNoPlanRound_IsRefused_WithTheGatesSentence_AndAnUnreadableRepositoryIsAnAnswerToo()
    {
        var data = _temp.At("data");
        var gate = GateOver(Service(data), data);

        var noPlan = await gate.RunRoundAsync(Request(), Ct);
        var noRepo = await gate.RunRoundAsync(Request() with { RepoPath = _temp.At("not-a-repo") }, Ct);

        noPlan.Refused.Should().BeTrue();
        noPlan.Sentence.Should().Contain("plan round", "the gate's own sentence for a branch whose plan has not proceeded (the run opens the branch's session first, as the tool's caller does, so it is no longer the sentence of a missing session)");
        noRepo.Refused.Should().BeTrue();
        noRepo.Sentence.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("not a job id")]
    [InlineData("../r20261201090000-1a2b3c4d")]
    [InlineData("r20261201090000-1a2b3c4dZ")]
    public async Task D3_AJobIdThatIsNotOfTheStrictShape_IsRefusedBeforeTheGateIsAsked(string jobId)
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);

        var answer = await gate.RunRoundAsync(Request() with { JobId = jobId }, Ct);

        answer.Refused.Should().BeTrue();
        answer.Sentence.Should().Contain("job id");
        new SessionStore(data).Exists(_repo, "coder/" + jobId).Should().BeFalse();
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

    // ---------- d5: what follows a resolve is read from the gate ----------

    [Fact]
    public async Task D5_TheStageAdvanced_ReadFromTheGatesAnswer()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        await gate.RunRoundAsync(Request(), Ct);

        var next = await gate.ResolveAsync(_repo, JobId, [], Request(), Ct);

        next.Should().BeOfType<TaskGateNext.Advanced>().Which.Stage.Should().Be("Done");
        gate.IsAwaitingResolve(_repo, JobId).Should().BeFalse();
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

    [Fact]
    public async Task P7_TheNextRoundIsRefusedByTheGate_TheTaskEndsGateRefused_WithTheGatesSentence()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        Script(TwoMajors);
        await gate.RunRoundAsync(Request(), Ct);

        // the next round is asked for over the head itself: nothing is left to review over that base
        var next = await gate.ResolveAsync(_repo, JobId, [new("f1", "reject", "the retry is the caller's"), new("f2", "reject", "the timeout is the caller's")], Request(baseSha: _head), Ct);

        var refused = next.Should().BeOfType<TaskGateNext.GateRefused>().Subject;
        refused.Sentence.Should().NotBeEmpty().And.Contain("nothing");
    }

    [Fact]
    public async Task D5_AResolveThatNothingAwaited_IsNotApplied_WithTheGatesSentence()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        await gate.RunRoundAsync(Request(), Ct);
        (await gate.ResolveAsync(_repo, JobId, [], Request(), Ct)).Should().BeOfType<TaskGateNext.Advanced>();

        var second = await gate.ResolveAsync(_repo, JobId, [], Request(), Ct);

        second.Should().BeOfType<TaskGateNext.NotApplied>().Which.Sentence.Should().Contain("no completed round awaiting decisions");
    }

    [Fact]
    public async Task D5_ADecisionForAFindingThatIsNotInTheRound_IsNotApplied_AndTheRoundStaysOpen()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        Script(TwoMajors);
        await gate.RunRoundAsync(Request(), Ct);

        var next = await gate.ResolveAsync(_repo, JobId, [new("f1", "reject", "r"), new("f7", "reject", "r")], Request(), Ct);

        next.Should().BeOfType<TaskGateNext.NotApplied>();
        gate.IsAwaitingResolve(_repo, JobId).Should().BeTrue();
    }

    // ---------- d5: a round the main AI resolved with the tool ----------

    /// <summary>The pending resolution of a round as the run writes it (E5-M11: what the main AI accepted is read for THAT round, by fingerprint).</summary>
    private static PendingResolution Named(TaskGateAnswer round) => PendingResolutionOf.From(round, "epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task-gate", JobId, Scope, DateTimeOffset.UtcNow);

    [Fact]
    public async Task D5_TheMainAiResolvedWithTheTool_AndTheStageAdvanced_IsReadFromTheSession()
    {
        var data = _temp.At("data");
        var service = await PlannedAsync(data);
        var gate = GateOver(service, data);
        var round = await gate.RunRoundAsync(Request(), Ct);
        await service.ResolveAsync(_repo, Branch, "[]");

        var next = await gate.AfterExternalResolveAsync(_repo, JobId, Named(round), Request(), Ct);

        next.Should().BeOfType<TaskGateNext.Advanced>().Which.Stage.Should().Be("Done");
    }

    [Fact]
    public async Task P6_TheMainAiAcceptedAFindingWithTheTool_AndTheStageDidNotAdvance_IsFindingsAccepted_ByWhatTheSessionKept()
    {
        var data = _temp.At("data");
        var service = await PlannedAsync(data);
        var gate = GateOver(service, data);
        Script(TwoMajors);
        var round = await gate.RunRoundAsync(Request(), Ct);
        await service.ResolveAsync(_repo, Branch, Decisions((0, "accept", string.Empty), (1, "reject", "the caller sets the timeout")));

        var next = await gate.AfterExternalResolveAsync(_repo, JobId, Named(round), Request(), Ct);

        next.Should().BeOfType<TaskGateNext.FindingsAccepted>().Which.Accepted.Select(f => f.Id).Should().Equal("f1");
    }

    [Fact]
    public async Task P7_TheMainAiRejectedEveryFindingWithTheTool_TheNextRoundIsAskedFor()
    {
        var data = _temp.At("data");
        var service = await PlannedAsync(data);
        var gate = GateOver(service, data);
        Script(TwoMajors);
        var round = await gate.RunRoundAsync(Request(), Ct);
        await service.ResolveAsync(_repo, Branch, Decisions((0, "reject", "the caller retries"), (1, "reject", "the caller sets the timeout")));

        var next = await gate.AfterExternalResolveAsync(_repo, JobId, Named(round), Request(), Ct);

        next.Should().BeOfType<TaskGateNext.NextRound>().Which.Answer.Round.Should().Be(2);
    }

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

    [Fact]
    public async Task D5_ResolveOnly_TakesTheDecisions_AndAsksForNoNextRound_WhateverTheVerdict()
    {
        var data = _temp.At("data");
        var gate = GateOver(await PlannedAsync(data), data);
        Script(TwoMajors);
        await gate.RunRoundAsync(Request(), Ct);

        var resolved = await gate.ResolveOnlyAsync(_repo, JobId, [new("f1", "reject", "r1"), new("f2", "reject", "r2")], Ct);

        resolved.Should().BeOfType<TaskGateResolve.Applied>().Which.Stage.Should().Be("CodeReview");
        Session(data).Rounds.Count(r => r.Stage == nameof(Stage.CodeReview)).Should().Be(1, "no next round was asked for");
        gate.IsAwaitingResolve(_repo, JobId).Should().BeFalse();
        (await gate.ResolveOnlyAsync(_repo, JobId, [], Ct)).Should().BeOfType<TaskGateResolve.NotApplied>();
    }

    // ---------- d4: a process that is not the MCP server ----------

    /// <summary>A test-only role: its work builds the gate by the factory, from the settings the runner hands it, runs one round and writes the answer as its result.</summary>
    private sealed class GateRoundWork(string jobId, string baseSha, string scope) : IRoleWork
    {
        public async Task<RoleWorkOutcome> RunAsync(IRoleRun run, CancellationToken ct)
        {
            var gate = await TaskGateFactory.CreateAsync(run.Settings, run.Log, ct);
            var answer = await gate.RunRoundAsync(new TaskGateRequest(run.Request.RepoPath, jobId, baseSha, scope), ct);

            return new RoleWorkOutcome.Succeeded(JsonSerializer.Serialize(new
            {
                answer.Refused,
                answer.Sentence,
                answer.Session,
                answer.Round,
                answer.Commit,
                answer.Tree,
                answer.Verdict,
                Findings = answer.Findings.Select(f => f.Title),
                answer.ResolveAwaited,
                answer.NoReviewerAnswered,
            }));
        }
    }

    private async Task<(JsonElement Result, int CodeRounds, IReadOnlyList<ReviewerState> Rows)> RunnerRoundAsync(IReadOnlyDictionary<string, string?> settings)
    {
        using var world = new RoleJobWorld();
        var env = new Dictionary<string, string?>(settings) { ["COAI_DATA_DIR"] = world.DataDir };
        var descriptor = new RoleDescriptor("gate-round", "a test-only role that runs one code round", () => new GateRoundWork(JobId, _base, Scope));
        var store = world.ProjectedStore();
        var job = store.Create(new RoleJobRequest { JobId = RoleJobIds.New(world.Clock), Role = "gate-round", RepoPath = _repo, TimeoutMinutes = 5 }, new RoleJobPlan([], 0, false));
        // the plan stage of the branch was passed in the data folder the process will read, by the tool's own calls
        var planned = Service(world.DataDir);
        await planned.OpenAsync(_repo, Branch);
        await planned.ReviewPlanAsync(_repo, Branch, "a plan nobody objects to");
        await planned.ResolveAsync(_repo, Branch, "[]");
        Script(Clean);
        var runner = new RoleRunner(store, [descriptor], TimeProvider.System, _ => { }, world.Log)
        {
            WatchEvery = TimeSpan.FromMilliseconds(100),
            HeartbeatEvery = TimeSpan.FromMilliseconds(100),
            SettingsOf = () => name => env.GetValueOrDefault(name),
        };

        await runner.RunAsync(job.JobId, Ct);

        var ended = store.Read(job.JobId)!;
        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var result = JsonDocument.Parse(store.FolderOf(job.JobId)!.ReadResult()).RootElement.Clone();

        var session = new SessionStore(world.DataDir).Load(_repo, Branch)!;
        var round = session.Rounds.Last(r => r.Stage == nameof(Stage.CodeReview));

        return (result, session.Rounds.Count(r => r.Stage == nameof(Stage.CodeReview)), [.. round.ReviewerStates]);
    }

    private static Dictionary<string, string?> Reviewers(params object[] rows) => new()
    {
        ["COAI_VENDORS"] = JsonSerializer.Serialize(rows),
    };

    [Fact]
    public async Task D4_ARoundRunsFromARoleRunnerProcess_ByTheFactoryTheServerUses_FromTheSettingsOfTheDataFolder()
    {
        var (result, codeRounds, _) = await RunnerRoundAsync(Reviewers(new Dictionary<string, string> { ["id"] = "codex", ["runtime"] = "codex", ["executablePath"] = FakeCliExe }));

        result.GetProperty("Refused").GetBoolean().Should().BeFalse(result.GetProperty("Sentence").GetString());
        result.GetProperty("Verdict").GetString().Should().Be("proceed");
        result.GetProperty("Round").GetInt32().Should().Be(1);
        result.GetProperty("Commit").GetString().Should().Be(_head);
        result.GetProperty("ResolveAwaited").GetBoolean().Should().BeTrue();
        codeRounds.Should().Be(1, "the round is the data folder's own");
    }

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
        await planned.ReviewPlanAsync(_repo, Branch, "a plan nobody objects to");
        await planned.ResolveAsync(_repo, Branch, "[]");
        Script(TwoMajors);
        var env = new Dictionary<string, string?> { ["COAI_DATA_DIR"] = world.DataDir };

        var gate = await TaskGateFactory.CreateAsync(name => env.GetValueOrDefault(name), world.Log, Ct);
        var answer = await gate.RunRoundAsync(Request(), Ct);

        answer.Refused.Should().BeFalse(answer.Sentence);
        answer.Findings.Should().HaveCount(2, "the reviewer the data folder's file names answered");
        gate.DataDir.Should().Be(world.DataDir);
    }

    [Fact]
    public async Task D4_ARowThatNeedsWhatTheProcessDoesNotHave_FailsByItself_AndTheRoundGoesOn()
    {
        // an api row needs a key from the vault, and this process has none; an agy row has no CLI here.
        var rows = Reviewers(
            new Dictionary<string, string> { ["id"] = "codex", ["runtime"] = "codex", ["executablePath"] = FakeCliExe },
            new Dictionary<string, string> { ["id"] = "deepseek", ["runtime"] = "api", ["baseUrl"] = "https://api.invalid/v1", ["model"] = "deepseek-chat" },
            new Dictionary<string, string> { ["id"] = "antigravity", ["runtime"] = "antigravity", ["executablePath"] = "/nonexistent/agy" });

        var (result, _, states) = await RunnerRoundAsync(rows);

        result.GetProperty("Refused").GetBoolean().Should().BeFalse(result.GetProperty("Sentence").GetString());
        result.GetProperty("Round").GetInt32().Should().Be(1, "the round was held with the rows that could run");
        states.Should().NotBeEmpty();
        TestContext.Current.SendDiagnosticMessage("D4 rows seen: " + string.Join(" | ", states.Select(s => $"{s.Provider}/{s.Role}={s.Status}{(s.Note.Length > 0 ? " (" + s.Note + ")" : string.Empty)}").Distinct()));
        states.Where(s => s.Provider == "codex").Should().OnlyContain(s => s.Status == ReviewerState.Done, "the CLI row answered");
        states.Where(s => s.Provider != "codex").Should().OnlyContain(s => s.Status != ReviewerState.Done, "a row that needs what the process lacks failed by itself");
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
