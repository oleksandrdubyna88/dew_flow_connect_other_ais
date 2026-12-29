using System.Collections.Concurrent;
using System.Threading.Channels;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Normalizer;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Feature;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The turn loop (plan §4.9, story S3.2): a feature reviewer that asks for source is served it and asked
/// again — one reviewer, one conversation, one terminal outcome — through the REAL scheduler, the real
/// codex adapter's argv, the fake CLI switching its answer by turn, and a real repository the source is
/// read from.
/// </summary>
/// <remarks>
/// <para>The continuation is built here the way the roster builds it — the base prompt with the tail
/// appended for the launch, the base with the tail and the repair instruction for the repair — so what
/// is driven is the runners' whole loop and nothing of the server; the server's composition is held by
/// <c>AFeatureIsReviewedEndToEndTests</c>.</para>
/// <para>The fake CLI reads which turn it is off the prompt (<c>FAKECLI_TURN_MARKER</c>), never off a
/// counter: two reviewers of one round interleave on any counter, and the per-provider test runs three.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class AReviewerThatAsksForSourceIsAskedAgainTests : IAsyncLifetime
{
    private const string Base =
        "You review a feature.\n\n## What you have\n\nAn outline. Ask for source in `sourceRequests`.\n\n## The context\n\nan outline of src/Cart.cs\n";

    private const string Clean = """{"findings": [], "notes": "nothing to add", "sourceRequests": []}""";

    private const string AsksForAdd =
        """{"findings": [], "notes": "waiting", "sourceRequests": [{"file": "src/Cart.cs", "symbol": "Cart.Add", "startLine": null, "endLine": null, "why": "does Add check?"}]}""";

    private const string FindingAndAsk =
        """
        {"findings": [{"severity": "major", "category": "reliability", "file": "src/Cart.cs", "line": 28, "title": "Add never checks", "why": "it may not", "fix": "check"}],
         "notes": "one so far", "sourceRequests": [{"file": "src/Cart.cs", "symbol": "Cart.Add", "startLine": null, "endLine": null, "why": "to be sure"}]}
        """;

    /// <summary>
    /// What the fake writes to STDOUT: the usage the codex adapter reads there — and a clean review as
    /// well, so a bare invocation that answers from stdout (the reviewer queued behind a slot) parses.
    /// </summary>
    private const string OneThousandIn = """{"findings": [], "input_tokens": 1000, "output_tokens": 50}""";

    private const string TenIn = """{"findings": [], "input_tokens": 10, "output_tokens": 5}""";

    private readonly ProcessLauncher _launcher = new();
    private readonly ReviewerExecutor _executor = new(new ProcessLauncher());
    private readonly TempDir _dir = TempDir.For("coai-turns-");
    private TempGitRepo _git = null!;
    private string _head = string.Empty;
    private string _record = string.Empty;

    private static string CartSource =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "outline", "csharp.cs.txt")).ReplaceLineEndings("\n");

    public async ValueTask InitializeAsync()
    {
        _git = await TempGitRepo.InitAsync(_launcher, "coai-turns-repo-");
        Directory.CreateDirectory(Path.Combine(_git.Path, "src"));
        await _git.WriteAsync("src/Cart.cs", CartSource);
        // 400 lines of 350 bytes: one slice past the reviewer's whole allowance, so asking for it spends the budget.
        await _git.WriteAsync("src/Big.cs", string.Concat(Enumerable.Range(0, 400).Select(i => $"// {i} {new string('x', 340)}\n")));
        await _git.CommitAsync("the feature");
        _head = await _git.HeadAsync();
        _record = Directory.CreateDirectory(_dir.At("record")).FullName;

        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", _record);
        Environment.SetEnvironmentVariable("FAKECLI_TURN_MARKER", TurnTail.HeadingPrefix + "{n} of");
        Environment.SetEnvironmentVariable("FAKECLI_REPAIR_MARKER", "YOUR PREVIOUS ATTEMPT");
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", TenIn);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>().Where(n => n.StartsWith("FAKECLI_", StringComparison.Ordinal)))
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        await _git.DisposeAsync();
        _dir.Dispose();
    }

    // ---------- the fixture: the roster's composition, by hand ----------

    private static void Turn(int n, string answer, string stdout = "", int exit = 0, string stderr = "", int sleepMs = 0, bool repair = false)
    {
        var prefix = n == 1 && !repair ? "FAKECLI_" : $"FAKECLI_TURN{n}_{(repair ? "REPAIR_" : string.Empty)}";
        Environment.SetEnvironmentVariable(prefix + "OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable(prefix + "STDOUT", stdout.Length > 0 ? stdout : null);
        Environment.SetEnvironmentVariable(prefix + "EXIT", exit == 0 ? null : exit.ToString());
        Environment.SetEnvironmentVariable(prefix + "STDERR", stderr.Length > 0 ? stderr : null);
        Environment.SetEnvironmentVariable(prefix + "SLEEP_MS", sleepMs == 0 ? null : sleepMs.ToString());
    }

    private SourceResolver Resolver() =>
        new(new GitHistory(_launcher), new TreeSitterOutliner(), _git.Path, _head);

    /// <summary>One reviewer's work, composed as `RosterBuilder.Add` composes it: base + tail, and the repair from the same.</summary>
    private ReviewerWork Work(string provider = "codex", int followUps = 3, TimeSpan? timeout = null, SourceResolver? resolver = null)
    {
        var runtime = new CodexRuntime(provider);
        var settings = new ReviewerSettings(provider) { ExecutablePath = FakeCliInvocations.Exe, Timeout = timeout ?? TimeSpan.FromMinutes(1) };
        var schema = SchemaFile.Ensure(_dir, SchemaShape.Feature);
        var launchDir = Directory.CreateDirectory(_dir.At("launch-" + Guid.NewGuid().ToString("N")[..6])).FullName;
        var repairDir = Directory.CreateDirectory(_dir.At("repair-" + Guid.NewGuid().ToString("N")[..6])).FullName;
        var outputDir = Directory.CreateDirectory(_dir.At("out-" + Guid.NewGuid().ToString("N")[..6])).FullName;
        ReviewerWork Build(string tail) => new(
            runtime.Build(RoleCatalog.FeatureRole, Base + tail, launchDir, schema, outputDir, settings),
            runtime.Build(RoleCatalog.FeatureRole, Base + tail + RepairInstruction.Text, repairDir, schema, outputDir, settings),
            "feature-review",
            System.Text.Encoding.UTF8.GetByteCount(Base + tail));
        var turns = new SourceTurns.On(resolver ?? Resolver(), followUps);

        return Build(string.Empty) with { Continue = new SourceConversation(turns, Build) };
    }

    private async Task<(ReviewerOutcome Outcome, List<ReviewerProgress> Progress)> RunAsync(
        ReviewerWork work, BoundedScheduler? scheduler = null, CancellationToken ct = default)
    {
        var progress = new List<ReviewerProgress>();
        var results = await (scheduler ?? new BoundedScheduler()).RunAllAsync(
            [work], _executor, ct, p => { lock (progress) { progress.Add(p); } });

        return (results.Single().Outcome, progress);
    }

    /// <summary>Every recorded launch's prompt (the last NUL-separated field), oldest first.</summary>
    private IReadOnlyList<string> Prompts() =>
        [.. Directory.GetFiles(_record, "*.argv").OrderBy(File.GetCreationTimeUtc).Select(f => LaunchRecords.Read(f).Split('\0')[^1])];

    // ---------- the prefix, the served code, the note ----------

    [Fact]
    public async Task TheSecondTurnsPrompt_IsTheFirstTurnsPromptByteForByte_WithTheServedSymbolAppended()
    {
        Turn(1, AsksForAdd);
        Turn(2, Clean);

        var (outcome, _) = await RunAsync(Work(), ct: TestContext.Current.CancellationToken);

        var prompts = Prompts();
        prompts.Should().HaveCount(2, "a request buys one follow-up turn");
        prompts[1].Should().StartWith(prompts[0], "the base prompt is resent unchanged, so a vendor's prompt cache can reuse it (D25)");
        var tail = prompts[1][prompts[0].Length..];
        tail.Should().StartWith("\n\n" + TurnTail.HeadingPrefix + "2 of 4", "the turn count lives in the tail alone");
        tail.Should().Contain("### What you asked for").And.Contain("src/Cart.cs `Cart.Add` — does Add check?");
        tail.Should().Contain("### src/Cart.cs lines 28-35 of 49 @ " + _head + " — Add", "the symbol is served fenced with its path, lines and commit");
        tail.Should().Contain("secretAdd(item);", "the served text is the declaration's body");
        tail.Should().Contain(TurnTail.OnlyThisTurnCounts).And.Contain(TurnTail.AskAgain).And.NotContain("FINAL:");
        var ok = outcome.Should().BeOfType<ReviewerOutcome.Ok>().Subject;
        ok.Turns.Should().Be(2);
        ok.Served.Should().Contain("turn 2: served src/Cart.cs Add (28-35 of 49)");
        ok.Review.Notes.Should().Be("nothing to add", "the LAST turn's answer is the reviewer's answer");
    }

    // ---------- the three stops ----------

    [Fact]
    public async Task TheFollowUpCap_EndsTheConversation_AndTheLastTurnWasToldFinal()
    {
        Turn(1, AsksForAdd);
        Turn(2, AsksForAdd);
        Turn(3, AsksForAdd);
        Turn(4, AsksForAdd);

        var (outcome, progress) = await RunAsync(Work(followUps: 2), ct: TestContext.Current.CancellationToken);

        var prompts = Prompts();
        prompts.Should().HaveCount(3, "one turn plus two follow-ups, and a FINAL turn's requests are ignored");
        prompts[1].Should().NotContain(TurnTail.Final);
        prompts[2].Should().Contain(TurnTail.HeadingPrefix + "3 of 3").And.Contain(TurnTail.Final);
        outcome.Should().BeOfType<ReviewerOutcome.Ok>().Which.Turns.Should().Be(3);
        progress.Single(p => p.Outcome is not null).Note.Should().StartWith("3 turns; source:");
    }

    // ---------- usage survives a failed later turn ----------

    [Fact]
    public async Task AFailedSecondTurn_KeepsTheFirstTurnsCost_OnTheOutcomeAndInTheLedger()
    {
        Turn(1, AsksForAdd, stdout: OneThousandIn);
        Turn(2, Clean, exit: 1, stderr: "the model fell over");

        var (outcome, _) = await RunAsync(Work(), ct: TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.NonZeroExit>("a failed later turn is a failed reviewer");
        var earlier = outcome.EarlierTurns.Should().ContainSingle().Subject;
        earlier.Turn.Should().Be(1);
        earlier.Usage.TokensIn.Should().Be(1000, "turn 1 answered and was billed, whatever turn 2 did");
        outcome.EarlierUsage.TokensIn.Should().Be(1000);

        var ledger = new UsageLedger(_dir.At("ledger"));
        ledger.Record(new ReviewerInvocation("codex", RoleCatalog.FeatureRole, new ProcessRequest("x", [], ".")), outcome, "m", "FeatureReview", TimeSpan.FromSeconds(4));
        var lines = File.ReadAllLines(ledger.Path);
        lines.Should().HaveCount(2, "one ledger line per turn");
        lines[0].Should().Contain("\"tokensIn\":1000").And.Contain("\"outcome\":\"ok\"");
        // The fake's default stdout (ten tokens in) is what this failed launch REPORTED, and since
        // 2026-09-26 a failed launch keeps what it reported — see the next test for the whole claim.
        lines[1].Should().Contain("\"tokensIn\":10").And.Contain("exit 1");
    }

    [Fact]
    public async Task AFailedLaterTurn_IsAFailedReviewer_NeverAFallbackToTheFirstAnswer()
    {
        Turn(1, FindingAndAsk);
        Turn(2, Clean, exit: 1, stderr: "gone");

        var (outcome, _) = await RunAsync(Work(), ct: TestContext.Current.CancellationToken);

        outcome.Should().NotBeOfType<ReviewerOutcome.Ok>("turn 1's finding was made while waiting for source, and standing on it could give a false proceed");
        ReviewerSummaryFactory.From([(Work().Invocation, outcome)]).Sentence.Should().Contain("0 of 1");
    }

    private static readonly DateTimeOffset Epoch = new(2026, 10, 21, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A bound on the WAIT of a test, never a decision: a correct run reaches none of these, and a wrong one fails with the sentence of
    /// the thing it waited for instead of hanging (E4 plan §5.4 point 6).
    /// </summary>
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds(30);

    private const string SevenIn = """{"findings": [], "input_tokens": 7, "output_tokens": 1}""";

    /// <summary>
    /// The conversation's cap is <c>timeout × (1 + follow-ups)</c>, not one turn's timeout (E4 S5, C6 — the scheduler's half of the old
    /// end-to-end test): four 700 ms turns fit the 8 s a 2 s timeout earns with three follow-ups, and are cut by a 2 s cap set on the work.
    /// </summary>
    /// <remarks>
    /// Two conversations, each on its own manual clock, so no real time passes in either. Arm one: the stand-in's turns are 700 ms and the
    /// continuation stops after its follow-ups, so the conversation is four answered turns (2.8 s of the 8 s) — a cap of ONE turn's 2 s would
    /// have cut it at the third. Arm two: the work's own 2 s cap (<see cref="ReviewerWork.ConversationCap"/>) leaves 600 ms for a third launch,
    /// which <c>TurnLoop</c> makes anyway (a turn is launched whenever anything is left), the stand-in ends it timed out: two earlier turns,
    /// three launches, the clock moved exactly the 2 s. The deadline the ROUND derives from the same numbers is <c>RoundDeadlineTests</c>'s.
    /// </remarks>
    [Fact]
    public async Task AConversationIsCutAtTimeoutTimesItsTurns_NotAtOneTurnsTimeout()
    {
        var turn = new ReviewerWork(FakeCliInvocations.Invoke("gemini", [], timeout: TimeSpan.FromSeconds(2)));

        var wholeClock = new ManualClock(Epoch);
        var whole = new ClockedLauncher(TimeSpan.FromMilliseconds(700), SevenIn);
        var answered = await ConversationAsync(
            turn with { Continue = new Endless(turn, followUps: 3, stopsAtTheFollowUps: true) }, wholeClock, whole, [], TestContext.Current.CancellationToken);

        answered.Should().BeOfType<ReviewerOutcome.Ok>("an 8 s cap (a 2 s timeout with three follow-ups) holds four 700 ms turns")
            .Which.Turns.Should().Be(4, "the first turn and its three follow-ups");
        whole.Count.Should().Be(4);
        (wholeClock.GetUtcNow() - Epoch).Should().Be(TimeSpan.FromMilliseconds(2800), "four turns of exactly 700 ms");

        var cutClock = new ManualClock(Epoch);
        var cut = new ClockedLauncher(TimeSpan.FromMilliseconds(700), SevenIn);
        var capped = await ConversationAsync(
            turn with { Continue = new Endless(turn, followUps: 3, stopsAtTheFollowUps: true), ConversationCap = TimeSpan.FromSeconds(2) },
            cutClock, cut, [], TestContext.Current.CancellationToken);

        capped.Should().BeOfType<ReviewerOutcome.TimedOut>("a 2 s cap holds two 700 ms turns and cuts the third");
        capped.EarlierTurns.Should().HaveCount(2, "two turns answered before the cap");
        cut.Count.Should().Be(3, "the third launch is made with the 600 ms left and ended as timed out");
        cut.Timeouts.Should().Equal(
            [TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(1300), TimeSpan.FromMilliseconds(600)],
            "each launch is bounded by what is left of the 2 s");
        (cutClock.GetUtcNow() - Epoch).Should().Be(TimeSpan.FromSeconds(2), "700 + 700 + the 600 ms the third was allowed");
    }

    /// <summary>
    /// Runs one conversation on the manual clock through the stand-in: the scheduler (and so its loop) reads <paramref name="clock"/>, and
    /// the DRIVER — this test's thread, never the launcher's — moves it once per launch.
    /// </summary>
    private static async Task<ReviewerOutcome> ConversationAsync(
        ReviewerWork work, ManualClock clock, ClockedLauncher launcher, List<ReviewerProgress> progress, CancellationToken ct)
    {
        using var guard = CancellationTokenSource.CreateLinkedTokenSource(ct);
        guard.CancelAfter(Guard);
        var run = new BoundedScheduler(clock: clock).RunAllAsync(
            [work], new ReviewerExecutor(launcher), guard.Token, p => { lock (progress) { progress.Add(p); } });
        try
        {
            await launcher.DriveAsync(run, clock, guard.Token);
        }
        finally
        {
            launcher.ReleaseAll();
        }

        return (await run).Single().Outcome;
    }

    /// <summary>
    /// An in-process launcher that costs no time and spends none: it never advances the clock (§5.4 point 6 — an advance from the
    /// launcher's thread would run the clock's callbacks on it). Each launch records the request's timeout, signals ITS OWN handshake
    /// (a <see cref="ClockHandshake"/> is single-shot) and waits; the test's driver advances by what the launch would have been allowed to
    /// run, <c>min(turn, timeout)</c>, and releases it. Released, it answers the scripted text when the turn fits its timeout and
    /// <c>TimedOut</c> when it does not. Past <c>ceiling</c> launches it answers a failure naming the count, so a loop nothing ends
    /// finishes red instead of hanging.
    /// </summary>
    private sealed class ClockedLauncher(TimeSpan turn, string stdout, int ceiling = 20) : IProcessLauncher
    {
        private sealed record Arrival(ClockHandshake Handshake, TimeSpan Timeout);

        private readonly Channel<Arrival> _arrivals = Channel.CreateUnbounded<Arrival>();
        private readonly ConcurrentQueue<ClockHandshake> _handshakes = [];
        private readonly ConcurrentQueue<TimeSpan> _timeouts = [];
        private int _count;

        public int Count => Volatile.Read(ref _count);

        /// <summary>The timeout every launch was given, in launch order.</summary>
        public IReadOnlyList<TimeSpan> Timeouts => [.. _timeouts];

        public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            var launches = Interlocked.Increment(ref _count);
            if (launches > ceiling)
            {
                return new ProcessResult(1, string.Empty, $"the stand-in was launched {launches} times, past its ceiling of {ceiling}: nothing ended the conversation", TimedOut: false);
            }

            var handshake = new ClockHandshake();
            _handshakes.Enqueue(handshake);
            _timeouts.Enqueue(request.Timeout);
            _arrivals.Writer.TryWrite(new Arrival(handshake, request.Timeout));
            handshake.Signal();
            await handshake.WaitForReleaseAsync(ct);

            return turn <= request.Timeout
                ? new ProcessResult(0, stdout, string.Empty, TimedOut: false)
                : new ProcessResult(-1, string.Empty, string.Empty, TimedOut: true);
        }

        /// <summary>The test's side: for each launch, wait until it is there, move the clock by what it was allowed to run, release it — until the run is over.</summary>
        public async Task DriveAsync(Task run, ManualClock clock, CancellationToken ct)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try
            {
                while (!run.IsCompleted)
                {
                    var next = _arrivals.Reader.ReadAsync(stop.Token).AsTask();
                    if (await Task.WhenAny(run, next) == run)
                    {
                        return;
                    }

                    var arrival = await next;
                    await arrival.Handshake.Reached;
                    clock.Advance(TimeSpan.FromTicks(Math.Min(turn.Ticks, arrival.Timeout.Ticks)));
                    arrival.Handshake.Release();
                }
            }
            finally
            {
                await stop.CancelAsync();
            }
        }

        /// <summary>Lets every parked launch go — in the test's <c>finally</c>, so a failing test never leaves a product thread waiting.</summary>
        public void ReleaseAll()
        {
            foreach (var handshake in _handshakes)
            {
                handshake.Release();
            }
        }
    }

    /// <summary>
    /// A continuation that always asks for another turn — the same launch again — unless <paramref name="stopsAtTheFollowUps"/>, which makes it
    /// stop when its follow-ups are spent, as the feature stage's does: then the conversation ends by ITS count, not by the cap.
    /// </summary>
    private sealed class Endless(ReviewerWork again, int followUps, bool stopsAtTheFollowUps = false) : IReviewerContinuation
    {
        public int FollowUps => followUps;

        public Task<TurnDecision> AfterAsync(int turn, ReviewerOutcome.Ok answered, CancellationToken ct) =>
            Task.FromResult<TurnDecision>(stopsAtTheFollowUps && turn > followUps
                ? new TurnDecision.Stop("the follow-ups are spent")
                : new TurnDecision.Next(again with { Continue = this }, $"turn {turn + 1}: again"));
    }
}
