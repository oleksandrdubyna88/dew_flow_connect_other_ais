using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// Asks a consultant whether it answers, with one word and no tools, and remembers what came (issue #1266). The same launch a question row
/// without file access takes, so it sees nothing of this machine.
/// </summary>
internal sealed class HelloDesk(
    PanelSettings settings, IProcessLauncher launcher, ReviewerExecutor executor, UsageLedger ledger, VaultKeys keys, Serilog.ILogger log, TimeProvider? clock = null)
{
    private const string Hello = "Say hello in one word. Use no tools and read nothing.";

    private static readonly TimeSpan LookAgain = TimeSpan.FromMilliseconds(200);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public HelloStore Store { get; } = new(settings.DataDir, problem => log.Warning("{Problem}", problem));

    /// <summary>How long a hello may take: never longer than the silence a person allows a consultant.</summary>
    private TimeSpan Limit => settings.ConsultIdle > TimeSpan.Zero && settings.ConsultIdle < HelloPace.Limit ? settings.ConsultIdle : HelloPace.Limit;

    public TimeSpan Every => settings.ConsultHelloEvery;

    public bool On => Every > TimeSpan.Zero;

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    public HelloWorth Worth(HelloState? state) => HelloPace.Worth(state, Every, Now);

    public bool Due(HelloSeat seat) => HelloPace.Due(Store.Read(seat), Every, Now);

    /// <summary>The consultants of one kind of caller that can be launched here, each program, account and model once.</summary>
    public static IReadOnlyList<HelloSeat> Seats(PanelSettings settings, string callerKind) =>
        [.. ConsultantRouting.AllFor(settings.Consultants, callerKind).Select(choice => SeatOf(settings, callerKind, choice)).OfType<HelloSeat>().DistinctBy(seat => seat.Key)];

    public static HelloSeat? SeatOf(PanelSettings settings, string callerKind, ConsultantChoice choice) =>
        ConsultantResolver.Resolve(choice, callerKind, settings.Providers) is ResolvedConsultant.Definition { Vendor: var row } && Admitted(row) is not null
            ? new HelloSeat(ConsultantRouting.NameOf(choice), row)
            : null;

    /// <summary>
    /// Why this consultant is not to be called now, or nothing when it may be. A fresh result is read and costs nothing; an old or missing
    /// one is asked for first, so a program that is down costs a minute once and never a whole turn.
    /// </summary>
    /// <param name="kin">Other seats already asked in the background: what one of them says of the ACCOUNT holds for this one too, so a row of
    /// <c>consask</c> on the same account with another model is not asked a hello of its own.</param>
    /// <param name="helloFirst">False reads what is known and launches nothing.</param>
    public async Task<HelloState?> RefusedAsync(HelloSeat seat, CancellationToken ct, IReadOnlyList<HelloSeat>? kin = null, bool helloFirst = true)
    {
        if (!On)
        {
            return null;
        }

        var known = KnownOf(seat, kin ?? []);

        return Worth(known) switch
        {
            HelloWorth.Answers => null,
            HelloWorth.Refuses => known,
            _ when !helloFirst => null,
            _ => await AskedOnceAsync(seat, ct) is { Answers: false } refused ? refused : null,
        };
    }

    /// <summary>The hello of whoever asks first: a second caller, in this server or in another one, waits for that result.</summary>
    private async Task<HelloState> AskedOnceAsync(HelloSeat seat, CancellationToken ct)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var hold = Store.Alone(seat);
            using var held = (hold as Hold.Taken)?.Stream;
            if (Store.Read(seat) is { } known && Worth(known) != HelloWorth.Unknown)
            {
                return known;
            }

            if (hold is not Hold.Busy || waited.Elapsed >= Limit)
            {
                return await AskAsync(seat, ct);
            }

            await Task.Delay(LookAgain, ct);
        }
    }

    private HelloState? KnownOf(HelloSeat seat, IReadOnlyList<HelloSeat> kin)
    {
        var own = Store.Read(seat);

        return Worth(own) != HelloWorth.Unknown
            ? own
            : kin.Where(other => other.Account == seat.Account).Select(Store.Read).FirstOrDefault(SaysOfTheAccount) ?? own;
    }

    private bool SaysOfTheAccount(HelloState? state) => Worth(state) switch
    {
        HelloWorth.Answers => true,
        HelloWorth.Refuses => state!.Reason is ConsultReasons.SignIn or ConsultReasons.Disabled or ConsultReasons.MissingProgram,
        _ => false,
    };

    /// <summary>The seat of a row, or nothing where its program has no launch without tools: that one is called without a hello.</summary>
    public static HelloSeat? SeatOf(string name, ProviderSettings row) => Admitted(row) is null ? null : new HelloSeat(name, row);

    /// <summary>The sentence of a consultant that was not called, for the reply.</summary>
    public static string Sentence(HelloState refused) =>
        $"not called: it does not answer ({refused.Reason}) since {refused.SinceUtc}"
        + (refused.ResetUtc.Length > 0 ? $", the vendor names {refused.ResetUtc} as the end" : string.Empty)
        + (refused.Said.Length > 0 ? $" — {refused.Said}" : string.Empty);

    /// <summary>Says hello and keeps the result. Cancelled by the caller, it keeps nothing and throws.</summary>
    public async Task<HelloState> AskAsync(HelloSeat seat, CancellationToken ct)
    {
        var started = Now;
        ReviewerLaunch? final = null;
        var rows = new QuestionRowLaunch(executor, ledger, log, launcher, settings.ConsultantHomesRoot)
        {
            Landed = launch => final = launch,
            AsSent = AsAConsultation,
            Books = new RowBooks(ConsultantRoles.Hello, UsageKinds.Consult, "Hello"),
        };
        var ended = await rows.RunAsync(Input(seat), Row(seat), ct);
        ct.ThrowIfCancellationRequested();

        var state = StateOf(seat, started, ended, final);
        new CoaiMcp.Store.Projection(settings.DataDir, log).Write(
            db => CoaiMcp.Store.ConsultCallsTable.CountHello(db, Now, state.Consultant, state.Model, state.Answers), "the hello");

        return Keep(seat, state);
    }

    /// <summary>Remembers a result. The one of a check a person asked for is kept here too, for it says more than a hello; the log does not count it as one.</summary>
    public HelloState Keep(HelloSeat seat, HelloState state)
    {
        var kept = Store.Keep(seat, state);
        ConsultantsFile.RefreshHello(settings.DataDir, kept, HelloReport.Of(kept, settings, Now), problem => log.Warning("{Problem}", problem));

        return kept;
    }

    private HelloState StateOf(HelloSeat seat, DateTime started, QuestionRowRecord ended, ReviewerLaunch? final) =>
        ended.Answered
            ? State(seat, started, answers: true)
            : State(seat, started, answers: false) with
            {
                Reason = ReasonOf(seat, ended, final),
                Said = ended.Reason,
                ResetUtc = final is null ? string.Empty : ConsultantTurnBooks.StatedResetOf(final),
            };

    internal HelloState State(HelloSeat seat, DateTime started, bool answers) => new()
    {
        Consultant = seat.Name,
        Model = seat.Row.Model,
        Answers = answers,
        SinceUtc = ConsultationStore.Stamp(Now),
        StartedUtc = ConsultationStore.Stamp(started),
        CheckedUtc = ConsultationStore.Stamp(Now),
    };

    /// <summary>A hello that ran out of its minute is "no answer" and not "time limit": the limit is this module's, not the one a person set.</summary>
    private static string ReasonOf(HelloSeat seat, QuestionRowRecord ended, ReviewerLaunch? final) =>
        ended.Status == RowOutcomes.TimedOut ? ConsultReasons.NoAnswer
        : final is not null && ConsultantResolution.For(seat.Row.Identity()) is { } runtime
            ? ConsultReasons.Of(ConsultFailures.Classify(runtime, final, RuntimeResolution.NameOf(seat.Row.Identity()), new ConsultFailure.Timeout()))
            : ConsultReasons.OfWords(ended.Reason);

    private RowLaunchInput Input(HelloSeat seat)
    {
        var answers = ConsultHealthPaths.AnswersDirectory(settings.DataDir);
        Directory.CreateDirectory(answers);

        return new RowLaunchInput(
            Admitted(seat.Row)!,
            Hello,
            ConsultantTurnInputs.Settings(seat.Row, seat.Row.Model, Limit, settings, keys) with { Timeout = Limit },
            settings.DataDir,
            answers,
            ConsultSchemaFile.Ensure(Path.Combine(settings.DataDir, "schemas")).Path,
            Limit)
        {
            ChangesSoFar = _ => Task.FromResult<IReadOnlyList<TreeChange>>([]),
        };
    }

    private static RowAdmission.Admitted? Admitted(ProviderSettings row) =>
        ConsultantResolution.For(row.Identity()) is { } runtime
        && ConfinementPlanner.Plan(RuntimeResolution.NameOf(row.Identity()), CapabilityGrant.None) is Confinement.Planned plan
            ? new RowAdmission.Admitted(
                new QuestionRow("hello", row.Provider, string.Empty, row.Model, row.BaseUrl, row.ExecutablePath, string.Empty, "hello", Enabled: true),
                new QuestionPromptDefinition("hello", "Hello", Capability.None, Hello, Shipped: true), row, runtime, plan)
            : null;

    private static QuestionRowRecord Row(HelloSeat seat) =>
        new("hello", seat.Row.Provider, seat.Row.Model, RuntimeResolution.NameOf(seat.Row.Identity()), "hello", "Hello", Capability.None.Spelled(), string.Empty);

    /// <summary>
    /// The launch with the environment a real consultation has, or a sign-in kept in a variable would read as missing, and for claude with
    /// no session left behind: codex's plan already says so, agy has no such switch.
    /// </summary>
    private static ReviewerInvocation AsAConsultation(ReviewerInvocation sent, IConsultantRuntime runtime) => sent with
    {
        Request = sent.Request with
        {
            InheritsEnvironment = true,
            Arguments = runtime is ClaudeConsultant ? [.. sent.Request.Arguments, "--no-session-persistence"] : sent.Request.Arguments,
        },
    };
}

/// <summary>A remembered hello as <c>--consultants</c> reports it.</summary>
public sealed record HelloReport(string State, string Reason, string SinceUtc, string CheckedUtc, string ResetUtc)
{
    public const string Answers = "answers";
    public const string Refuses = "refuses";
    public const string Unknown = "unknown";
    public const string Resting = "resting";
    public const string Off = "off";

    internal static HelloReport Of(HelloState? state, PanelSettings settings, DateTime nowUtc)
    {
        if (settings.ConsultHelloEvery <= TimeSpan.Zero || !settings.ConsultEnabled)
        {
            return new HelloReport(Off, string.Empty, string.Empty, string.Empty, string.Empty);
        }

        return state is null
            ? new HelloReport(Unknown, string.Empty, string.Empty, string.Empty, string.Empty)
            : new HelloReport(Word(state, settings.ConsultHelloEvery, nowUtc), state.Reason, state.SinceUtc, state.CheckedUtc, state.ResetUtc);
    }

    private static string Word(HelloState state, TimeSpan every, DateTime nowUtc) =>
        HelloPace.Resting(state, every, nowUtc) ? Resting : state.Answers ? Answers : Refuses;
}
