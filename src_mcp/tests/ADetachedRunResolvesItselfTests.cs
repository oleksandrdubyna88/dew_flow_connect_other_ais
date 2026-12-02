using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s4 t5 (spec F and G; scenarios X1 to X5, X9, P8) — a detached run resolves itself: the grace, three attempts, one clock, then <c>good_enough</c> with the open findings named and a notice, and the main AI can still be first. The real gate over real
/// git with FakeCli as the reviewers; the clock is a <see cref="ManualClock"/> (no test waits ten real minutes). X1 runs the real resolver role through the real runner with FakeCli as the model; the timing scenarios (X2, X3, X5, X9) use a controlled job
/// seam, because they must decide WHEN a job ends, which a model cannot be told.
/// </summary>
[Collection("fakecli-env")]
public sealed partial class ADetachedRunResolvesItselfTests : IAsyncLifetime
{
    private const string Task = "epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task-gate";
    private const string JobId = "r20261201090000-1a2b3c4d";
    private const string Branch = "coder/" + JobId;
    private const string Scope = "# Scope: Make the gate start a round\n\nThe coder must start the round, and the findings of the reviewers are resolved by the run itself when no main AI is there. When it is done: a pending resolution is on the disk before anything waits, the resolver decides each finding, and the task is good enough after three failed attempts or ten minutes. Constraint: the main AI can still resolve first.";
    private const string Clean = """{"findings": []}""";
    private const string TwoMajors = """
        {"findings": [
          {"severity": "major", "category": "reliability", "file": "app.cs", "line": 10, "title": "the retry is missing", "why": "the call has no retry at all", "fix": "retry once"},
          {"severity": "major", "category": "reliability", "file": "app.cs", "line": 20, "title": "the timeout is missing", "why": "the call can hang", "fix": "add a timeout"}
        ]}
        """;

    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly string[] Route = ["claude/fable", "codex/astra"];

    private RoleFailoverRig _rig = null!;
    private ManualClock _clock = null!;
    private string _base = string.Empty;
    private PanelService _service = null!;
    private TaskGate _gate = null!;
    private PendingResolutions _store = null!;
    private string _runJobId = string.Empty;
    private readonly List<ServerNotice> _notices = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private string Data => _rig.World.DataDir;

    private string Repo => _rig.Repo;

    public async ValueTask InitializeAsync()
    {
        _rig = await RoleFailoverRig.CreateAsync();
        _clock = new ManualClock(Start);
        _rig.Says("fable", FakeRoleAnswers.Crash());
        _base = await _rig.Git.HeadAsync();
        await _rig.Git.GitAsync("checkout", "-b", Branch);
        await _rig.Git.WriteAsync("app.cs", string.Concat(Enumerable.Repeat("line\n", 100)));
        await _rig.Git.CommitAsync("the coder's work");
        _service = new PanelService(
            new PanelSettings
            {
                Providers = [new("codex") { ExecutablePath = FakeCliExe }],
                Rounds = PanelConfig.Uniform(3, 1),
                DataDir = Data,
                ReviewerTimeout = TimeSpan.FromSeconds(30),
                RateLimitBackoff = TimeSpan.FromMilliseconds(5),
            },
            VaultKeys.None("no vault in tests"),
            default,
            new ProcessLauncher(),
            Logger.None,
            Noticing.None);
        await _service.OpenAsync(Repo, Branch);
        Script(Clean);
        await _service.ReviewPlanAsync(Repo, Branch, "a plan nobody objects to");
        await _service.ResolveAsync(Repo, Branch, "[]");
        _gate = new TaskGate(_service, Data, new GitHistory(new ProcessLauncher()));
        var run = _rig.World.NewJob();
        _runJobId = run.JobId;
        _store = new PendingResolutions(_rig.World.Store.FolderOf(run.JobId)!.Location, _clock);
    }

    public async ValueTask DisposeAsync() => await _rig.DisposeAsync();

    // ---------- the scaffolding ----------

    private static void Script(string answer)
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
    }

    private TaskGateRequest Request() => new(Repo, JobId, _base, Scope);

    /// <summary>The round of the coder branch with two findings, and its pending resolution on the disk at the time of the clock.</summary>
    private async Task<TaskGateAnswer> PendingRoundAsync()
    {
        Script(TwoMajors);
        var answer = await _gate.RunRoundAsync(Request(), Ct);
        answer.Refused.Should().BeFalse(answer.Sentence);
        answer.Findings.Should().HaveCount(2);
        _store.Write(PendingResolutionOf.From(answer, Task, JobId, Scope, _clock.GetUtcNow())).Should().BeEmpty();

        return answer;
    }

    private SelfResolution SelfWith(IResolverJobs jobs, ResolutionSettings? settings = null) =>
        new(_runJobId, Repo, _store, _gate, jobs, notice => { _notices.Add(notice); return true; }, _clock, settings ?? ResolutionSettings.Default, _ => Request())
        {
            PollEvery = TimeSpan.FromSeconds(2),
        };

    private PersistedSession Session() => new SessionStore(Data).Load(Repo, Branch)!;

    private static string Decisions(params (string Id, string Decision)[] items) =>
        JsonSerializer.Serialize(new { decisions = items.Select(item => new { id = item.Id, decision = item.Decision, reason = $"the reason for {item.Id}" }) });

    private static string Valid() => Decisions(("f1", "accept"), ("f2", "reject"));

    private IReadOnlyList<ServerNotice> Good() => [.. _notices.Where(notice => notice.Code == ServerNoticeCodes.WorkTaskGoodEnough)];

    private void Seconds(int seconds) => _clock.Advance(TimeSpan.FromSeconds(seconds));

    private async Task<SelfStep> StepAfter(SelfResolution self, int seconds)
    {
        Seconds(seconds);

        return await self.StepAsync(Task, Ct);
    }

    /// <summary>A resolver job seam the test controls: starts answer in order, a job ends when the test says so, a cancel is recorded.</summary>
    private sealed class ControlledJobs(PendingResolutions store) : IResolverJobs
    {
        public List<string> Started { get; } = [];

        public List<string> Cancelled { get; } = [];

        public int CapRefusals { get; set; }

        public int Asked { get; private set; }

        public Action<string>? OnCancel { get; set; }

        /// <summary>Told the job id and how many reads of that job were made so far (this one included): a test makes something happen inside the read of a job.</summary>
        public Action<string, int>? OnRead { get; set; }

        /// <summary>Told when a start is made, before it answers: a test makes something happen between the start of a job and the write of its attempt.</summary>
        public Action? OnStart { get; set; }

        private readonly Dictionary<string, ResolverJobView> _views = [];
        private readonly Dictionary<string, int> _reads = [];

        public Task<ResolverStart> StartAsync(string repoPath, string runJobId, string task, CancellationToken ct)
        {
            Asked++;
            OnStart?.Invoke();
            if (CapRefusals > 0)
            {
                CapRefusals--;

                return System.Threading.Tasks.Task.FromResult<ResolverStart>(new ResolverStart.RefusedByCap($"2 role jobs are already running here and the cap is 2 ({RoleJobSettings.JobsMaxKey})"));
            }

            var id = RoleJobIds.New(TimeProvider.System);
            Started.Add(id);
            _views[id] = new ResolverJobView(true, false, string.Empty, string.Empty, string.Empty);

            return System.Threading.Tasks.Task.FromResult<ResolverStart>(new ResolverStart.Started(id));
        }

        public Task<ResolverJobView> ReadAsync(string jobId, CancellationToken ct)
        {
            _reads[jobId] = _reads.GetValueOrDefault(jobId) + 1;
            OnRead?.Invoke(jobId, _reads[jobId]);

            return System.Threading.Tasks.Task.FromResult(_views.TryGetValue(jobId, out var view) ? view : new ResolverJobView(true, false, string.Empty, string.Empty, string.Empty));
        }

        public Task CancelAsync(string jobId, CancellationToken ct)
        {
            Cancelled.Add(jobId);
            OnCancel?.Invoke(jobId);
            _views[jobId] = new ResolverJobView(false, false, "cancelled", "cancelled by role_cancel", string.Empty);

            return System.Threading.Tasks.Task.CompletedTask;
        }

        public void Answer(string jobId, string resultJson) => _views[jobId] = new ResolverJobView(false, true, string.Empty, string.Empty, resultJson);

        public void Fail(string jobId) => _views[jobId] = new ResolverJobView(false, false, "output-invalid", "duplicate-id: the id 'f1' is decided 2 times", string.Empty);

        public string Last => Started[^1];

        public PendingResolutions Store => store;
    }

    // ---------- X1: no client, the real resolver role ----------

    private static RoleDescriptor ResolverDescriptor() =>
        new(RoleDescriptors.Resolver, "the resolver", () => new ResolverWork { AttemptTimeout = TimeSpan.FromSeconds(30), Ladder = [TimeSpan.FromMinutes(5)] }, RouteAs: "orchestrator", Check: ResolverBrief.Refusal, NeedsBrief: true);

    /// <summary>The real runner and the real resolver work in this process, FakeCli as the model: the job is made the way a start makes it, and runs on its own thread.</summary>
    private sealed class InProcessJobs(RoleFailoverRig rig) : IResolverJobs
    {
        public List<Task> Runs { get; } = [];

        public Task<ResolverStart> StartAsync(string repoPath, string runJobId, string task, CancellationToken ct)
        {
            var job = rig.NewBriefJob(RoleDescriptors.Resolver, Route, ResolverBrief.For(runJobId, task));
            Runs.Add(System.Threading.Tasks.Task.Run(() => rig.RunAsync(job, [ResolverDescriptor()]), CancellationToken.None));

            return System.Threading.Tasks.Task.FromResult<ResolverStart>(new ResolverStart.Started(job.JobId));
        }

        public Task<ResolverJobView> ReadAsync(string jobId, CancellationToken ct)
        {
            var job = rig.World.Store.Read(jobId)!;

            return System.Threading.Tasks.Task.FromResult(new ResolverJobView(!job.Terminal, job.State == RoleJobStates.Succeeded, job.Stop, job.Reason, rig.World.Store.FolderOf(jobId)!.ReadResult()));
        }

        public Task CancelAsync(string jobId, CancellationToken ct)
        {
            rig.World.Store.FolderOf(jobId)!.RequestCancel();

            return System.Threading.Tasks.Task.CompletedTask;
        }
    }

    [Fact]
    public async Task X1_WithNoClient_TheResolverJobIsStarted_ItsValidAnswerIsAppliedThroughTheGate_AndThePendingFileIsClosedWithResolver()
    {
        await PendingRoundAsync();
        _rig.Says("fable", FakeRoleAnswers.ClaudeSays(Valid()));
        var jobs = new InProcessJobs(_rig);
        var self = SelfWith(jobs);

        (await self.StepAsync(Task, Ct)).Should().BeOfType<SelfStep.Waiting>("the grace is not over: a main AI that is there can still be first");
        Seconds(60);
        (await self.StepAsync(Task, Ct)).Should().BeOfType<SelfStep.Waiting>("the resolver job was started");
        await jobs.Runs.Should().ContainSingle().Subject;
        var step = await self.StepAsync(Task, Ct);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("resolver");
        closed.Record.Decisions.Select(d => (d.Id, d.Decision)).Should().Equal(("f1", "accept"), ("f2", "reject"));
        closed.Next.Should().BeOfType<TaskGateNext.FindingsAccepted>().Which.Accepted.Select(f => f.Id).Should().Equal("f1");
        Session().State.AwaitingResolve.Should().BeFalse("the resolve of the gate was made");
        Session().State.Rejections.Should().ContainSingle().Which.Reason.Should().Be("the reason for f2");
        File.Exists(_store.PendingFile(Task)).Should().BeFalse();
        File.Exists(_store.ResolvedFile(Task, 1)).Should().BeTrue();
        _rig.World.Store.JobIds().Select(id => _rig.World.Store.Read(id)!).Count(job => job.Role == RoleDescriptors.Resolver).Should().Be(1);
        Good().Should().BeEmpty("a resolver that answered is no good_enough");
        (await self.StepAsync(Task, Ct)).Should().BeOfType<SelfStep.Gone>();
    }

    // ---------- X4 and X5: the main AI first ----------

    [Fact]
    public async Task X4_AMainAiThatResolvesInsideTheGrace_MakesNoResolverJob()
    {
        var round = await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        (await self.StepAsync(Task, Ct)).Should().BeOfType<SelfStep.Waiting>();
        Seconds(30);
        await _service.ResolveAsync(Repo, Branch, Decisions(round));

        var step = await self.StepAsync(Task, Ct);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("main");
        closed.Record.Decisions.Select(d => (d.Id, d.Decision, d.Reason)).Should().Equal(new[] { ("f1", "accept", string.Empty), ("f2", "reject", "the caller sets the timeout") }, "the record of a round that the main AI resolved holds the decisions that the session shows (E5-M11)");
        closed.Next.Should().BeOfType<TaskGateNext.FindingsAccepted>();
        jobs.Asked.Should().Be(0);
        jobs.Started.Should().BeEmpty("no resolver job is made");
        _rig.World.Store.JobIds().Select(id => _rig.World.Store.Read(id)!.Role).Should().OnlyContain(role => role != RoleDescriptors.Resolver);
        File.Exists(_store.PendingFile(Task)).Should().BeFalse();
        (await StepAfter(self, 600)).Should().BeOfType<SelfStep.Gone>();
        jobs.Asked.Should().Be(0);
    }

    private static string Decisions(TaskGateAnswer round) =>
        JsonSerializer.Serialize(round.Findings.Select((finding, index) => index == 0 ? new { finding = index, action = "accept", reason = string.Empty } : new { finding = index, action = "reject", reason = "the caller sets the timeout" }));

    [Fact]
    public async Task X5_AnAnswerThatArrivesAfterTheRoundWasResolved_IsNotApplied()
    {
        var round = await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        Seconds(60);
        await self.StepAsync(Task, Ct);
        jobs.Started.Should().ContainSingle();
        await _service.ResolveAsync(Repo, Branch, Decisions(round));
        var rejectionsBefore = Session().State.Rejections;
        jobs.Answer(jobs.Last, Decisions(("f1", "reject"), ("f2", "reject")));

        var step = await StepAfter(self, 5);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("main", "the first valid write wins");
        closed.Record.Decisions.Select(d => d.Reason).Should().NotContain(reason => reason.StartsWith("the reason for", StringComparison.Ordinal), "the resolver's decisions are not in the record: it holds the decisions of the main AI, which the session shows");
        Session().State.Rejections.Select(r => r.Reason).Should().Equal(rejectionsBefore.Select(r => r.Reason), "the resolver's two rejects were not applied");
        closed.Next.Should().BeOfType<TaskGateNext.FindingsAccepted>("the main AI accepted a finding");
        jobs.Cancelled.Should().BeEmpty("the job had ended");
    }

    // ---------- X2, X3: good enough ----------

    [Fact]
    public async Task X2_AfterThreeFailedAttempts_TheTaskIsGoodEnough_WithEachOpenFindingNamed_TheRoundClosedWithTheFixedSentence_AndOneNotice()
    {
        var round = await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        (await StepAfter(self, 60)).Should().BeOfType<SelfStep.Waiting>();
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            jobs.Started.Should().HaveCount(attempt);
            jobs.Fail(jobs.Last);
            var step = await StepAfter(self, 20);
            if (attempt < 3)
            {
                step.Should().BeOfType<SelfStep.Waiting>();
                (await StepAfter(self, 2)).Should().BeOfType<SelfStep.Waiting>("the next attempt is asked for");
            }
            else
            {
                var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
                closed.Record.By.Should().Be("good_enough");
                closed.Record.Open.Select(f => (f.Id, f.Title)).Should().Equal(round.Findings.Select(f => (f.Id, f.Title)), "each open finding is named");
                closed.Record.Decisions.Should().BeEmpty("the record lists the findings as open and never as rejected");
                closed.Next.Should().BeNull("a good_enough task goes to the lane; no next round is asked for");
            }
        }

        jobs.Started.Should().HaveCount(3, "three attempts at most");
        Session().State.AwaitingResolve.Should().BeFalse("the round is closed through resolve");
        Session().State.Rejections.Select(r => r.Reason).Should().Equal(SelfResolution.OpenSentence, SelfResolution.OpenSentence);
        SelfResolution.OpenSentence.Should().Be("not resolved by the detached run, the finding is open");
        File.Exists(_store.PendingFile(Task)).Should().BeFalse();
        var notice = Good().Should().ContainSingle().Subject;
        notice.Subject.Should().Be($"{_runJobId}/{Task}");
        notice.Detail.Should().Contain("f1").And.Contain("the retry is missing").And.Contain("f2").And.Contain("the timeout is missing").And.Contain("OPEN");
        (await StepAfter(self, 5)).Should().BeOfType<SelfStep.Gone>();
        Good().Should().HaveCount(1, "the notice is written one time for the task");
    }

    [Fact]
    public async Task X3_AResolverThatSaysNothing_EndsAtTheClock_TheLiveJobIsCancelledFirst_ThenTheTaskIsGoodEnough()
    {
        await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        await StepAfter(self, 60);
        var first = jobs.Last;
        var seenAtCancel = (Pending: true, Record: false);
        jobs.OnCancel = _ => seenAtCancel = (File.Exists(_store.PendingFile(Task)), File.Exists(_store.ResolvedFile(Task, 1)));

        (await StepAfter(self, 599)).Should().BeOfType<SelfStep.Waiting>("one second before the end of the clock the live attempt is still waited for");
        jobs.Cancelled.Should().BeEmpty();
        var step = await StepAfter(self, 1);

        step.Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("good_enough");
        jobs.Cancelled.Should().Equal([first], "a resolver job that is still live at the end of the clock is cancelled");
        seenAtCancel.Should().Be((true, false), "the cancel is made before the task goes on: nothing was closed yet");
        jobs.Started.Should().ContainSingle("one clock from the first ask, not one for each attempt");
        Good().Should().ContainSingle();
        Session().State.Rejections.Should().HaveCount(2);
    }

    [Fact]
    public async Task X3_TheClockIsOneClock_AFailedAttemptDoesNotRestartIt()
    {
        await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        await StepAfter(self, 60);
        jobs.Fail(jobs.Last);
        await StepAfter(self, 100);
        await StepAfter(self, 2);
        jobs.Started.Should().HaveCount(2);

        var step = await StepAfter(self, 500);

        step.Should().BeOfType<SelfStep.Closed>("600 seconds after the first ask the clock is over, with the second attempt live");
        jobs.Cancelled.Should().Equal(jobs.Started[1]);
    }

    // ---------- X9: the cap ----------

    [Fact]
    public async Task X9_AStartTheCapRefused_IsNotAnAttempt_AndIsAskedAgainInsideTheClock()
    {
        await PendingRoundAsync();
        var jobs = new ControlledJobs(_store) { CapRefusals = 5 };
        var self = SelfWith(jobs);
        await StepAfter(self, 60);
        for (var i = 0; i < 4; i++)
        {
            await StepAfter(self, 10);
        }

        jobs.Asked.Should().Be(5);
        jobs.Started.Should().BeEmpty();
        _store.Read(Task)!.Resolver.Attempts.Should().BeEmpty("a refusal by the cap is not an attempt");
        _store.Read(Task)!.Resolver.FirstAskedAt.Should().NotBeEmpty("the clock began at the first try");

        await StepAfter(self, 10);
        jobs.Started.Should().ContainSingle("the cap cleared and the resolver was started");
        _store.Read(Task)!.Resolver.Attempts.Should().ContainSingle();
        jobs.Answer(jobs.Last, Valid());
        (await StepAfter(self, 5)).Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("resolver");
    }

    [Fact]
    public async Task X9_ACapThatNeverClears_IsWaitedForUntilTheEndOfTheClock_ThenGoodEnough_WithNoAttemptMade()
    {
        await PendingRoundAsync();
        var jobs = new ControlledJobs(_store) { CapRefusals = int.MaxValue };
        var self = SelfWith(jobs);
        await StepAfter(self, 60);
        (await StepAfter(self, 599)).Should().BeOfType<SelfStep.Waiting>();

        var step = await StepAfter(self, 1);

        step.Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("good_enough");
        jobs.Started.Should().BeEmpty();
        jobs.Cancelled.Should().BeEmpty();
        Good().Should().ContainSingle();
    }

    [Fact]
    public async Task X9_AnotherRefusalOfTheStart_IsAFailedAttempt()
    {
        await PendingRoundAsync();
        var jobs = new RefusingJobs();
        var self = SelfWith(jobs);
        await StepAfter(self, 60);
        for (var i = 0; i < 2; i++)
        {
            await StepAfter(self, 2);
        }

        var step = await StepAfter(self, 2);

        step.Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("good_enough", "three refused starts are three failed attempts");
        jobs.Asked.Should().Be(3);
    }

    private sealed class RefusingJobs : IResolverJobs
    {
        public int Asked { get; private set; }

        public Task<ResolverStart> StartAsync(string repoPath, string runJobId, string task, CancellationToken ct)
        {
            Asked++;

            return System.Threading.Tasks.Task.FromResult<ResolverStart>(new ResolverStart.Refused("no model is set for role 'orchestrator'; set COAI_ROLES_MODELS"));
        }

        public Task<ResolverJobView> ReadAsync(string jobId, CancellationToken ct) => throw new InvalidOperationException("no job was started");

        public System.Threading.Tasks.Task CancelAsync(string jobId, CancellationToken ct) => throw new InvalidOperationException("no job was started");
    }

    // ---------- P8 for the run: a process that ends in the middle ----------

    [Fact]
    public async Task P8_AProcessThatEndedAfterTheGateTookTheGoodEnoughClose_AndBeforeTheRecord_IsClosedGoodEnoughByTheRestart_WithTheOpenFindings_AndOneNotice()
    {
        var round = await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var first = SelfWith(jobs);
        await StepAfter(first, 60);
        jobs.Started.Should().ContainSingle();
        // the run asked at the end of the clock, marked the close, the gate took it — and the process ended before the record was written
        Seconds(600);
        _store.Update(Task, current => current with { Resolver = current.Resolver with { LastAnswer = "good-enough: clock" } }).Should().BeTrue();
        (await _gate.ResolveOnlyAsync(Repo, JobId, [.. round.Findings.Select(f => new ResolvedDecision(f.Id, "reject", SelfResolution.OpenSentence))], Ct)).Should().BeOfType<TaskGateResolve.Applied>();
        File.Exists(_store.ResolvedFile(Task, 1)).Should().BeFalse();

        var restarted = SelfWith(new ControlledJobs(_store));
        var step = await restarted.StepAsync(Task, Ct);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("good_enough");
        closed.Record.Open.Select(f => f.Id).Should().Equal("f1", "f2");
        closed.Next.Should().BeNull();
        Good().Should().ContainSingle();
        Session().State.Rejections.Should().HaveCount(2, "the round was resolved one time");
        (await restarted.StepAsync(Task, Ct)).Should().BeOfType<SelfStep.Gone>();
        Good().Should().ContainSingle();
    }

    [Fact]
    public async Task P8_AProcessThatEndedAfterTheGateTookTheResolversAnswer_IsClosedResolverByTheRestart_AndNothingIsAppliedTwice()
    {
        var round = await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var first = SelfWith(jobs);
        await StepAfter(first, 60);
        jobs.Answer(jobs.Last, Valid());
        // the run marked the answer as being applied, the gate took it, and the process ended before the record
        _store.Update(Task, current => current with { Resolver = current.Resolver with { Attempts = [.. current.Resolver.Attempts.Select(a => a with { EndedAt = Start.ToString("O"), Outcome = "applying" })] } }).Should().BeTrue();
        (await _gate.ResolveOnlyAsync(Repo, JobId, [new("f1", "accept", "the reason for f1"), new("f2", "reject", "the reason for f2")], Ct)).Should().BeOfType<TaskGateResolve.Applied>();
        var rejections = Session().State.Rejections;

        var restarted = SelfWith(jobs);
        var step = await StepAfter(restarted, 1);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("resolver");
        closed.Record.Decisions.Select(d => d.Id).Should().Equal("f1", "f2");
        closed.Next.Should().BeOfType<TaskGateNext.FindingsAccepted>();
        Session().State.Rejections.Select(r => r.Reason).Should().Equal(rejections.Select(r => r.Reason));
        Good().Should().BeEmpty();
        round.Findings.Should().HaveCount(2);
    }

    // ---------- the run loop, the pending file, the product's jobs ----------

    [Fact]
    public async Task D4_TheLoop_RunsToGoodEnough_OnTheClocksOwnSeam_InNoRealTime()
    {
        await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var run = self.RunAsync(Task, Ct);

        while (!run.IsCompleted)
        {
            await System.Threading.Tasks.Task.WhenAny(run, _clock.WhenTimersAsync(1, TimeSpan.FromSeconds(20)));
            if (!run.IsCompleted)
            {
                _clock.Advance(TimeSpan.FromSeconds(2));
            }
        }

        var step = await run;
        step.Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("good_enough");
        (_clock.GetUtcNow() - Start).Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(660), "the grace and the clock ran, on the manual clock");
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromMinutes(1), "no test waits ten real minutes");
        jobs.Cancelled.Should().ContainSingle();
    }

    [Fact]
    public async Task P3_ThePendingFile_IsOnTheDisk_BeforeTheRunLooksAtIt_AndAStepOverAFileThatDoesNotParseNamesIt()
    {
        await PendingRoundAsync();
        File.Exists(_store.PendingFile(Task)).Should().BeTrue();
        var self = SelfWith(new ControlledJobs(_store));
        var other = "epoch-3/e5-work-scheduler/s4-gate-and-resolver/t2-pending-resolutions";
        File.WriteAllText(_store.PendingFile(other), "{ broken");

        var step = await self.StepAsync(other, Ct);

        step.Should().BeOfType<SelfStep.NotReadable>().Which.Name.Should().Be(Path.GetFileName(_store.PendingFile(other)));
        File.ReadAllText(_store.PendingFile(other)).Should().Be("{ broken", "a file that does not parse is never dropped");
        (await self.StepAsync("not a task", Ct)).Should().BeOfType<SelfStep.Gone>();
        (await self.StepAsync("epoch-3/e5-work-scheduler/s4-gate-and-resolver/t9-nothing", Ct)).Should().BeOfType<SelfStep.Gone>();
    }

    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            System.Threading.Tasks.Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    [Fact]
    public async Task D2_TheProductsJobs_StartReadAndCancelAResolverRoleJob_ThroughTheOneRoleJobService()
    {
        var service = new RoleJobService(Data, name => name == "COAI_ROLES_MODELS" ? """{"orchestrator":[{"model":"fable","vendor":"claude"},{"model":"astra","vendor":"codex"}]}""" : name == "COAI_ROLE_LAUNCHER" ? "setsid" : null, _rig.World.Log, _ => true)
        {
            Clock = _rig.World.Clock,
            Launcher = new DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
        };
        var jobs = new ResolverJobs(service);

        var started = await jobs.StartAsync(Repo, _runJobId, Task, Ct);

        var id = started.Should().BeOfType<ResolverStart.Started>().Subject.JobId;
        var job = _rig.World.Store.Read(id)!;
        job.Role.Should().Be("resolver");
        _rig.World.Store.ReadRequest(id)!.Brief.Should().Be(ResolverBrief.For(_runJobId, Task));
        var live = await jobs.ReadAsync(id, Ct);
        live.Live.Should().BeTrue();
        await jobs.CancelAsync(id, Ct);
        var ended = await jobs.ReadAsync(id, Ct);
        ended.Live.Should().BeFalse();
        ended.Succeeded.Should().BeFalse();
        ended.Stop.Should().Be("cancelled");
        (await jobs.ReadAsync("r20200101000000-00000000", Ct)).Live.Should().BeFalse("a job that is not there is not live");
    }

    [Fact]
    public async Task X9_TheProductsJobs_SaysARefusalByTheCapIsTheCap_AndAnEmptyOrchestratorListIsAFailedStart()
    {
        var capped = new RoleJobService(Data, name => name switch { "COAI_ROLE_JOBS_MAX" => "2", "COAI_ROLE_LAUNCHER" => "setsid", "COAI_ROLES_MODELS" => """{"orchestrator":[{"model":"fable","vendor":"claude"},{"model":"astra","vendor":"codex"}]}""", _ => null }, _rig.World.Log, _ => true)
        {
            Clock = _rig.World.Clock,
            Launcher = new DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
        };
        var jobs = new ResolverJobs(capped);
        (await jobs.StartAsync(Repo, _runJobId, Task, Ct)).Should().BeOfType<ResolverStart.Started>();

        var second = await jobs.StartAsync(Repo, _runJobId, Task, Ct);

        second.Should().BeOfType<ResolverStart.RefusedByCap>().Which.Sentence.Should().Contain("COAI_ROLE_JOBS_MAX");
        var empty = new ResolverJobs(new RoleJobService(Data, name => name == "COAI_ROLES_MAIN_AI" ? "codex" : null, _rig.World.Log, _ => true) { Clock = _rig.World.Clock });
        (await empty.StartAsync(Repo, _runJobId, Task, Ct)).Should().BeOfType<ResolverStart.Refused>().Which.Sentence.Should().Contain("COAI_ROLES_MODELS");
    }
}
