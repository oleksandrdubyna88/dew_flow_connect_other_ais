using System.Runtime.CompilerServices;
using System.Text.Json;
using CoaiMcp.Core.Context;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>
/// The orchestrator behind every tool: sessions, fan-outs, verdicts. All RULES live in the core;
/// this class carries data between the wire, the runners and the state machine — and answers
/// every failure as a sentence in JSON, never as an exception up the stdio stack.
/// </summary>
public sealed partial class PanelService
{
    private readonly PanelSettings _settings;
    private readonly VaultKeys _keys;
    private readonly DateTime _vaultReadUtc;
    private readonly IProcessLauncher _launcher;
    private readonly Serilog.ILogger _log;

    private readonly Noticing _noticing;
    private readonly Func<string, string?> _environment;
    private readonly SessionStore _store;
    private readonly ArtifactStore _artifacts;
    private readonly WorktreeManager _worktrees;

    /// <summary>A test's own answer to "which commit is this branch at" — what proves a plan round runs on the commit the plan was read at.</summary>
    internal Func<string, string, Task<string>>? TipResolver { get; init; }

    private readonly ContextAssembler _context;
    private readonly RosterBuilder _roster;
    private readonly RoundEngine _engine;
    private readonly FeatureStage _feature;
    private readonly Store.Projection _projection;
    private readonly Runners.Processes.ProcessTracking _tracking;
    private readonly RemoteProbe _remote;
    private readonly ConsultationService _consultations;
    private readonly QuestionConsultService _questions;

    /// <summary>
    /// The host's stopping token — what a local round tells a stopping server's cancellation from a person's withdrawal by
    /// (decision D4). <c>default</c> never fires: a service built directly, as every
    /// test does, belongs to no host that stops.
    /// </summary>
    internal CancellationToken HostStopping { get; }

    public PanelService(
        PanelSettings settings,
        VaultKeys keys,
        DateTime vaultReadUtc,
        IProcessLauncher launcher,
        Serilog.ILogger log,
        Noticing noticing,
        Func<string, string?>? environment = null,
        CancellationToken hostStopping = default,
        TimeProvider? clock = null,
        ConsultationStore? consultationStore = null)
    {
        HostStopping = hostStopping;
        _settings = settings;
        _keys = keys;
        _vaultReadUtc = vaultReadUtc;
        _launcher = launcher;
        _log = log;
        _noticing = noticing;
        _gateClock = clock ?? TimeProvider.System;
        _environment = environment ?? Environment.GetEnvironmentVariable;
        // The store converts a held session it loads across the same boundary the migration uses: an answered hold is announced through the host's writer first.
        _store = new SessionStore(settings.DataDir, settings.Rounds.Catalog) { Notice = noticing.Settled, Log = log };
        _artifacts = new ArtifactStore(settings.DataDir);
        _worktrees = new WorktreeManager(
            launcher,
            settings.WorktreeRoot,
            message => log.Warning("worktrees: {Detail}", message));
        _gateCode = new Gates.GateCode(launcher, settings.WorktreeRoot, log);
        _gateRows = new Gates.GateProjection(settings.DataDir, log);
        var manualRows = new ManualTests.ManualProjection(settings.DataDir, log);
        _manual = new ManualTests.ManualGate(settings.DataDir, _store, launcher, _gateClock, _noticing.Offer, record => manualRows.Write(record));
        _context = new ContextAssembler(launcher);
        var scheduler = new BoundedScheduler(
            settings.GlobalConcurrency,
            settings.PerProviderConcurrency,
            settings.RateLimitBackoff,
            settings.LocalConcurrency,
            settings.RetryLadder);
        // Unparseable answers are kept beside the sessions, so "it would not parse" can be read
        // rather than guessed at.
        var executor = new ReviewerExecutor(
            launcher,
            Path.Combine(settings.DataDir, "unparseable"),
            // Its own directory beside that one: "it said nothing" and "it said something
            // I could not read" are different questions, and a person chasing one must not
            // have to wade through the other.
            Path.Combine(settings.DataDir, "empty"),
            // A failure to keep evidence is reported rather than swallowed. It cannot fail the
            // round — a review the vendor answered must not become a failure because a disk was
            // full — but an empty evidence directory that says nothing is one a reader later
            // takes as proof that no round was ever silent.
            problem => _log.Warning("evidence: {Problem}", problem));
        var prompts = new RolePrompts(settings.DataDir);
        var ledger = new UsageLedger(settings.DataDir);
        _projection = new Store.Projection(settings.DataDir, log);
        _consultations = new ConsultationService(
            settings, launcher, executor, _context, prompts, ledger, log,
            Environment.GetEnvironmentVariable, noticing, keys, clock, consultationStore);
        // The question consultant (S2): the `ask_consultants` tool's whole flow,
        // its own record store and its fan-out — kept out of this file, as the consultation is.
        _questions = new QuestionConsultService(
            settings, launcher, executor, _context, prompts, ledger, keys, log, Environment.GetEnvironmentVariable, noticing)
        {
            PlaceOf = PlaceOf,
        };
        // One client for every Team server this configuration names. A probe and a cancellation are
        // both short requests to the same handful of hosts, so a shared handler is the whole point.
        _remote = new RemoteProbe(new HttpClient());

        // The roster is dealt from the same settings, keys and prompts, and asks this service only
        // what it also answers for the round's exclusion sentence: can a vendor run, and on what.
        _roster = new RosterBuilder(
            settings, keys, prompts, new ReviewerPrompt(prompts), _remote, CanRun, RuntimeFor, () => PruneOldAnswerDirs(settings.ConsultantHomesRoot, log), log);

        // The engine every stage runs through. It is handed what only this service can say — who a stage excludes, and
        // the sentence for a round nobody could serve — and holds no reference back.
        _engine = new RoundEngine(
            settings, log, noticing, _store, _worktrees, scheduler, executor, ledger,
            _projection, _remote, new RoundAuthorsStep(settings, log, _store, environment), ExcludedFrom, NoReviewerRefusal, hostStopping);
        // The fourth gate, in a file of its own (S2.2b): its inputs, its refs and its pack, over the same
        // engine. The outliner is the in-process tree-sitter one the pack is measured with.
        _feature = new FeatureStage(settings, launcher, _engine, _roster, new Normalizer.TreeSitterOutliner(), log, noticing);

        // Rounds this server never finished cannot be running any more, whatever their file says.
        // A round left at "running" would sit in the panel forever; sweeping only rounds whose
        // recorded process is gone keeps a SECOND server sharing this directory out of the way.
        var swept = _store.SweepOrphanedRounds(ProcessLiveness.IsAlive);
        if (swept > 0)
        {
            _log.Warning("swept {Count} round(s) abandoned by a dead process", swept);
        }

        // The same sweep for consultations: one left `asking` by a dead server or past a turn's
        // deadline, one left open past its idle budget, one finished long ago. The repository lock,
        // not the pid, is what protects a live turn.
        var consultationsSwept = _consultations.Sweep(ProcessLiveness.IsAlive);
        if (consultationsSwept > 0)
        {
            _log.Warning("swept {Count} consultation(s): interrupted by a dead process or a passed turn deadline, idle past their budget, or expired", consultationsSwept);
        }

        // And the LOG catches up with the records, because the projection is allowed to fail: a
        // database locked or full when a consultation wrote its last state leaves that consultation
        // missing from the log for ever, since a terminal record is never written again. Bounded by
        // the same retention the sweep above applies, and idempotent — each row is recomputed from
        // its record rather than accumulated. (codex, story 4's plan round.)
        var reprojected = _consultations.Reproject();
        _log.Debug("re-projected {Count} consultation(s) into the rounds database", reprojected);

        // The question consultant's records on the same two roads (S2): a `consulting` record whose server
        // died — its heartbeat stale AND its pid gone (D14 d) — ends `interrupted`, the long finished go, and
        // the log catches up with the files for the same reason the consultations' does.
        var questionsSwept = _questions.Sweep(ProcessLiveness.IsAlive);
        if (questionsSwept > 0)
        {
            _log.Warning("swept {Count} question consultation(s): interrupted by a dead server, past retention, or over the file cap", questionsSwept);
        }

        _log.Debug("re-projected {Count} question consultation(s) into the rounds database", _questions.Reproject());
        _log.Debug("retired {Count} Kimi lock key(s)", SweepKimiLocks());

        // And the reviewers those rounds left RUNNING, which is the more expensive half of the
        // same failure. The timeout kill is performed by the parent, so a server that dies takes
        // no reviewers with it: reported from a macOS checkout, an Antigravity child started at
        // 00:03 was still alive at 10:00, hours after its round, its vendor removed from the
        // configuration, and its server long gone. A leaked directory costs disk; a leaked
        // reviewer holds a rate limit, a GPU, or a paid token budget.
        //
        // Startup is the right moment: a previous server's orphans are lying around exactly then.
        // Since the start runs in the background (StartingHost, 2026-10-06) this process may already
        // have children — the `creds` read, the consultants survey's probes — and they are safe for
        // the same reason a SECOND live server's reviewers are: `OrphanSweep` skips every record whose
        // owner is alive, this process included. The timing was never the protection.
        _tracking = new Runners.Processes.ProcessTracking(
            settings.DataDir,
            message => _log.Warning("process tracking: {Detail}", message));
        var killed = _tracking.Sweep();
        if (killed > 0)
        {
            _log.Warning("killed {Count} reviewer(s) left running by a server that is gone", killed);
        }
    }

    /// <summary>
    /// The settings this instance was built from — how a caller checks WHICH configuration is
    /// actually serving a call, now that <see cref="PanelServiceHost"/> can swap the instance
    /// underneath the tools when the panel rewrites its file.
    /// </summary>
    public PanelSettings Settings => _settings;

    /// <summary>The external-role jobs of this data directory, over this service's log and notice boundary (epoch 3 E1 s1) — the three role tools need nothing else of it.</summary>
    internal RoleJobs.RoleJobService RoleJobs() => new(_settings.DataDir, Roles.RolesMode.Layered(Environment.GetEnvironmentVariable), _log, _noticing.Offer) { Sessions = _store };

    /// <summary>The work runs of this data directory (epoch 3 E5 s5 t4): the three work tools need nothing else of the service. It shares the role-job road, the session store and the notice boundary.</summary>
    internal Work.WorkService Work() => new(_settings.DataDir, Roles.RolesMode.Layered(Environment.GetEnvironmentVariable), _log, _noticing.Offer, RoleJobs(), _store);

    /// <summary>
    /// The roster this service deals its rounds from — internal so a test can build a round's work
    /// without running it.
    /// </summary>
    internal RosterBuilder Roster => _roster;

    /// <summary>
    /// The engine this service's stages run through — internal so a test can ask it a round-time
    /// question without running a round.
    /// </summary>
    internal RoundEngine Engine => _engine;

    /// <summary>
    /// The session store this service reads — internal so a test can count what an idle beat reads
    /// (<see cref="SessionStore.HeldQuestionParses"/>).
    /// </summary>
    internal SessionStore Store => _store;

    /// <summary>Every sentence this round says instead of reviewing — see <see cref="RoundRefusals"/>.</summary>
    /// <remarks>
    /// A delegation rather than a field on the settings, because the catalog is per SESSION: the
    /// panel rewrites its settings file while this server runs, and a refusal built once at
    /// construction would name the roles that were configured at startup.
    /// </remarks>
    private RoundRefusals Refusals => new(_settings.Rounds.Catalog);

    internal string NoCodeRolesRefusal => Refusals.NoCodeRoles;

    internal string NoRolesRefusal(Stage stage) => Refusals.NoRoles(stage);

    internal string NoReviewerRefusal(Stage stage, RoundWork work) => Refusals.NoReviewer(
        stage,
        work.NotAsked.Select(r => $"{r.Role} was not asked: {r.Reason}"),
        work.Excluded.Select(e => $"{e.Role} could not go to {e.Provider}: {e.Reason}"));

    // ---------- providers ----------

    public async Task<string> ProvidersAsync(CancellationToken ct = default)
    {
        var statuses = new List<ProviderStatus>();
        foreach (var provider in _settings.Providers)
        {
            statuses.Add(await ProbeAsync(provider, ct));
        }

        return Json(new ProvidersAnswer(
            statuses,
            _vaultReadUtc == default ? "never" : _vaultReadUtc.ToString("O"),
            _keys.Available ? $"{_keys.Keys.Count} vendor key(s) loaded" : _keys.Unavailability,
                _settings.Unrecognised)
        {
            // NAMES only: `Keys` is the dictionary's key collection, which is the names; the values
            // it maps to never leave this process (S3.6).
            VaultKeyNames = [.. _keys.Keys.Keys.Order(StringComparer.Ordinal)],
            VaultRead = _keys.Available,
            // Which setting and which value, for the problems that have a kind (paths per side, E5.2).
            SettingProblems = _settings.SettingProblems,
            // Which settings file this service was built from (issue #1153); null for a service no settings read built.
            SettingsFile = _settings.SettingsSource.Path.Length > 0 ? _settings.SettingsSource : null,
        },
            ServerJsonContext.Default.ProvidersAnswer);
    }

    /// <summary>
    /// One vendor's health, through the library's probe — the same question the Team server asks of
    /// the same vendors, asked once rather than twice.
    /// </summary>
    private async Task<ProviderStatus> ProbeAsync(ProviderSettings provider, CancellationToken ct)
    {
        var health = await VendorProbe.RunAsync(
            _launcher,
            provider.Identity(),
            provider.Enabled,
            provider.ExecutablePath,
            provider.Model,
            _keys.Keys.ContainsKey(provider.KeyName),
            ct,
            // A Team server vendor is asked over HTTP, and only this binary can ask: the token is
            // on this machine. Passed as a delegate so the probe itself stays a process probe.
            remoteHealth: (vendor, enabled, token) =>
                _remote.RunAsync(vendor, enabled, _settings.DataDir, token));

        return new ProviderStatus(
            provider.Provider, health.Enabled, health.CliFound, health.Version, health.Auth, NoteOf(provider, health))
        {
            Api = ApiReportOf(provider),
            Fast = FastReportOf(provider),
            Warning = CardWarningOf(health, RuntimeFor(provider)),
            SurvivorMarker = SurvivorMarkerOf(RuntimeFor(provider)),
            MaxPromptKib = provider.PromptCap.IsSet ? provider.PromptCap.Kib : null,
        };
    }

    /// <summary>
    /// The row's warning on the wire — the health's (an unmeasured CLI version) and, for a Kimi row with <c>coai.kimiAllowNetworkSignIn</c> on, the one line about its network sign-in folder — joined; null when there is none,
    /// so the JSON reads as it did.
    /// </summary>
    private string? CardWarningOf(VendorHealth health, IReviewerRuntime? runtime) =>
        string.Join("; ", new[] { health.Warning, NetworkWarningOf(runtime) }.Where(warning => warning.Length > 0)) is { Length: > 0 } joined ? joined : null;

    private string NetworkWarningOf(IReviewerRuntime? runtime) =>
        runtime is Runners.Kimi.KimiRuntime kimi && _settings.KimiAllowNetworkSignIn ? kimi.NetworkSignInWarning() : string.Empty;

    /// <summary>
    /// The standing survivor marker of a Kimi row's sign-in, for the card's <i>Clear the stuck Kimi marker</i> button — null for every other runtime and when none stands, so the JSON reads as it did.
    /// </summary>
    internal static SurvivorMarkerReport? SurvivorMarkerOf(IReviewerRuntime? runtime) =>
        runtime is Runners.Kimi.KimiRuntime kimi && kimi.StandingMarker() is [var marker] ? new SurvivorMarkerReport(marker.Path, marker.Pids) : null;

    /// <summary>
    /// The health's sentence — and, for an Off codex row whose installed release refuses the standard tier, what its
    /// launches are sent instead, so the card does not claim a state the launch did not send.
    /// </summary>
    /// <remarks>
    /// Read off the version the health probe ALREADY asked for — one <c>--version</c> per row, as before — and in the note
    /// rather than a field of its own: the panel renders one note per row (<see cref="VendorHealth"/> says why ONE), and a
    /// field it does not read would say nothing to the person. <c>fast</c> itself stays the REQUESTED state.
    /// </remarks>
    private static string NoteOf(ProviderSettings provider, VendorHealth health) =>
        RefusesStandard(provider, health.Version) is { Length: > 0 } floor
            ? string.Join(" — ", ((string[])[health.Note, floor]).Where(part => part.Length > 0))
            : health.Note;

    /// <summary>What an Off codex row's launches carry on a release that refuses the standard tier — or empty when that is not this row.</summary>
    private static string RefusesStandard(ProviderSettings provider, string version) =>
        RuntimeFor(provider) is CodexRuntime codex && codex.TierDependsOnRelease(provider.Fast)
            && CodexTierSupport.OfVersion(version) is { RefusesStandard: true } tier
            ? $"fast mode Off: {tier.Reason}, so this release cannot be told the standard tier and its launches carry no tier at all — update codex to have Off enforced"
            : string.Empty;

    /// <summary>The fast mode a row with a tier REQUESTS, in the wire's own words — null for a row without one.</summary>
    private static string? FastReportOf(ProviderSettings provider) =>
        Core.Catalog.FeatureAvailability.Builtin.RowHasFastTier(RuntimeResolution.NameOf(provider.Identity()), provider.Model, provider.BaseUrl)
            ? provider.Fast.ToString().ToLowerInvariant()
            : null;

    /// <summary>
    /// The module's view of an <c>api</c> row for the panel — its capabilities, its calibrated defaults, what
    /// the row will run with, and the refusal if its own settings cannot be sent — or null for every other
    /// runtime, whose JSON then reads exactly as it did before the modules.
    /// </summary>
    private ApiRowReport? ApiReportOf(ProviderSettings provider) =>
        string.Equals(provider.Runtime, "api", StringComparison.OrdinalIgnoreCase)
            ? ApiRowView.Of(provider, _settings.ApiOverrides).Report()
            : null;

    /// <summary>
    /// How a vendor authenticates, and therefore whether it may review at all.
    /// </summary>
    /// <remarks>
    /// A delegation, and the tests still call it here because this is where they have always called
    /// it. The decision itself lives in <see cref="RuntimeResolution"/> — one answer for both
    /// binaries, after two separate incidents where a second copy of it was the one that was wrong.
    /// </remarks>
    private (string Auth, string Note) AuthFor(ProviderSettings provider) =>
        AuthOf(provider, _keys.Keys.ContainsKey(provider.KeyName), HasServerToken(provider));

    /// <param name="hasServerToken">
    /// Whether this machine has signed into the Team server this vendor points at. Only a
    /// <c>remote</c> vendor consults it, and it is a PARAMETER rather than a lookup so this stays
    /// static and pure — which is also why the tests that predate Team servers still call it with
    /// two arguments and still pass unedited.
    /// </param>
    internal static (string Auth, string Note) AuthOf(
        ProviderSettings provider, bool hasVaultKey, bool hasServerToken = false) =>
        RuntimeResolution.ReadinessOf(provider.Identity(), hasVaultKey, hasServerToken, provider.Model);

    /// <summary>Has this machine signed into the Team server this vendor points at?</summary>
    /// <remarks>
    /// A file check rather than a request: `providers` must answer whether or not a server is
    /// reachable, and "am I signed in" is a fact about this machine that no network call improves.
    /// </remarks>
    internal bool HasServerToken(ProviderSettings provider) =>
        TeamServerAuth.ReadToken(
            TeamServerAuth.TokenPath(_settings.DataDir, provider.BaseUrl)).Length > 0;

    internal static IReviewerRuntime? RuntimeFor(ProviderSettings provider) =>
        RuntimeResolution.For(provider.Identity());

    /// <summary>
    /// Can this vendor actually review — an adapter for its runtime, and a credential that exists?
    /// </summary>
    /// <remarks>
    /// ONE predicate, read from two directions. `BuildWork` asks who to deal work to;
    /// <see cref="ExcludedFrom"/> asks who was left out and why, so that a round can say it. Two
    /// predicates that agree today is how three copies of the runtime decision got away with it
    /// twice in this file's own history.
    /// </remarks>
    private bool CanRun(ProviderSettings provider) =>
        RuntimeFor(provider) is not null && AuthFor(provider).Auth != "unavailable" && RowRefusal(provider).Length == 0;

    /// <summary>What in the row itself keeps it out of the round — its prompt's size, then its effort — or nothing.</summary>
    private static string RowRefusal(ProviderSettings provider) =>
        PromptRefusal(provider) is { Length: > 0 } prompt ? prompt : EffortRefusal(provider);

    /// <summary>
    /// A CLI row's effort that its runtime does not take (shared/feature-availability.json): a level a `list` runtime does
    /// not list, or any effort on a runtime that takes none. An `unmeasured` runtime's (codex) is kept and not sent, a
    /// `probe` runtime's is judged per model — neither keeps the row out. An api row's is its module's to refuse.
    /// </summary>
    private static string EffortRefusal(ProviderSettings provider)
    {
        var runtime = RuntimeResolution.NameOf(provider.Identity());
        var row = Core.Catalog.FeatureAvailability.Builtin.EffortOf(runtime);

        return provider.CliEffort.Length == 0 || runtime == "api" ? string.Empty : EffortRefusal(provider.CliEffort, runtime, row);
    }

    private static string EffortRefusal(string effort, string runtime, Core.Catalog.EffortRow row) => row.Source switch
    {
        "list" when !row.Levels.Contains(effort, StringComparer.Ordinal) =>
            $"its effort '{effort}' is not one {runtime} takes ({string.Join(", ", row.Levels)})",
        "none" => $"its effort '{effort}' cannot be applied: {runtime} takes no effort",
        _ => string.Empty,
    };

    /// <summary>
    /// Why a row's system prompt keeps it out of the round — past <see cref="Core.Catalog.CatalogLimits.MaxPromptBytes"/>
    /// UTF-8 bytes — or nothing. The extension refuses it at save time; a hand-edited settings file reaches this side too.
    /// </summary>
    private static string PromptRefusal(ProviderSettings provider)
    {
        var bytes = System.Text.Encoding.UTF8.GetByteCount(provider.SystemPrompt);

        return bytes > Core.Catalog.CatalogLimits.MaxPromptBytes
            ? $"its system prompt is {bytes} bytes — at most {Core.Catalog.CatalogLimits.MaxPromptBytes}; shorten it"
            : string.Empty;
    }

    /// <summary>
    /// The reviewers the operator ENABLED for this stage that this round cannot run, each as
    /// <c>name: reason</c>.
    /// </summary>
    /// <remarks>
    /// <para>The stage filter runs FIRST, in both directions: a vendor turned off for plans has not
    /// been lost, and reporting it on every plan round would train a person to ignore the sentence —
    /// which is the one thing it cannot afford, because it exists to be read the once it matters.</para>
    /// <para>The reason is the vendor's own note, never a summary of it. "needs a key under 'x' and
    /// the vault holds none" and "not signed in to the Team server at …" have different cures, and
    /// the whole point of naming the exclusion is that somebody can act on it.</para>
    /// </remarks>
    internal IReadOnlyList<string> ExcludedFrom(Stage stage) =>
        [.. _settings.Providers
            .Where(p => p.Serves(stage))
            .Where(p => !CanRun(p))
            .Select(p => $"{p.Provider}: {ReasonFor(p)}")];

    /// <summary>
    /// Why a reviewer was left out, in words THIS side wrote.
    /// </summary>
    /// <remarks>
    /// Not the vendor's own note, and that is a security decision rather than an editorial one: the
    /// note can carry a remote server's text — <c>RemoteAsk.UnexpectedMessage</c> interpolates a
    /// response body — and this string travels into the round summary that reaches the calling AI. A
    /// remote service must not be able to put instruction-shaped text into an AI's instruction
    /// stream, and a review gate is precisely where that would be worth doing. The full note is
    /// still what <c>providers</c> answers and what the panel's card shows — the surfaces a PERSON
    /// reads. Raised on epic 3's code round.
    /// </remarks>
    private string ReasonFor(ProviderSettings provider) =>
        RuntimeFor(provider) is null
            ? RuntimeResolution.NoAdapterFor(provider.Identity())
            : RowRefusal(provider) is { Length: > 0 } refused
            ? refused
            : RuntimeResolution.ExclusionReason(
                provider.Identity(), _keys.Keys.ContainsKey(provider.KeyName), HasServerToken(provider), provider.Model);

    // ---------- open / status ----------

    /// <param name="callerModel">
    /// The model the CALLING AI says it is running — <c>claude-opus-5</c>, <c>codex-astra</c>.
    /// </param>
    /// <param name="client">
    /// What the client called itself in the MCP handshake, and its version. Passed as plain strings
    /// rather than the SDK's <c>Implementation</c> so this service stays testable without a wire.
    /// </param>
    /// <remarks>
    /// Re-stamped on EVERY open of the same repo and branch, which is the whole reason the model is
    /// declared per call: a <c>/model</c> switch mid-session reaches the next round rather than
    /// leaving the log naming the model somebody stopped using.
    /// </remarks>
    public async Task<string> OpenAsync(
        string repoPath,
        string branch,
        string callerModel = "",
        string client = "",
        string clientVersion = "",
        CancellationToken ct = default)
    {
        if (!Directory.Exists(repoPath))
        {
            return Error($"'{repoPath}' is not a directory on this machine");
        }

        try
        {
            await _worktrees.ResolveShaAsync(repoPath, branch);
            await _worktrees.PruneOursAsync(repoPath);
        }
        catch (WorktreeException e)
        {
            return Error(e.Message);
        }

        var session = _store.Load(repoPath, branch)
            ?? new PersistedSession(
                new SessionState(Guid.NewGuid().ToString("N")[..8], repoPath, branch, _settings.Rounds),
                [])
            {
                // Stamped once, here, and carried by every later save. It bounds the first round's
                // window over the caller's transcript, and the file system cannot be asked for it:
                // a save moves a scratch file over this one.
                OpenedUtc = DateTime.UtcNow,
                // Present and empty: this session owes its consultations (issue #1266). One an older version opened has no list and owes none.
                Duties = [],
            };
        var caller = CallerDeclaration.From(CallerIdentity.Current(), client, clientVersion, callerModel);
        session = await InheritingAsync(session with { Caller = caller }, ct);
        _store.Save(session);
        _log.Information(
            "session {SessionId} open for {Branch}, asked by {Caller}",
            session.State.SessionId, branch, caller.Phrase);
        return Json(await WithManualTestsAsync(SessionAnswerFor(session), session), ServerJsonContext.Default.SessionAnswer);
    }

    /// <summary>
    /// A coder job's branch takes the plan proceed of the feature it was started under (epoch 3 E2 s5): when <see cref="CoderPlanBinding"/> proves the binding from the job's own record, the session starts its code stage with
    /// that plan and the plan's text; in every other case — no coder job made this branch, or the binding does not hold — the session is left exactly as it was, and <c>review_code</c> says why when it is asked.
    /// </summary>
    private async Task<PersistedSession> InheritingAsync(PersistedSession session, CancellationToken ct) =>
        await CoderPlanBinding.CheckAsync(_settings.DataDir, _store, session.State.RepoPath, session.State.Branch, _log, ct) is PlanBindingOutcome.Bound bound
            ? session with
            {
                State = RoundMachine.InheritPlan(session.State, bound.Plan),
                PlanText = session.PlanText.Length > 0 ? session.PlanText : bound.PlanText,
            }
            : session;

    /// <param name="document">
    /// Which document's review, when the session is one: the same <c>documentPath</c> or
    /// <c>documentName</c> that was passed to <c>review_document</c>. Empty asks about the BRANCH's
    /// own session, which is what every caller before plan 4 meant and still means.
    /// </param>
    public Task<string> StatusAsync(string repoPath, string branch, string document = "") =>
        StatusAsync(repoPath, branch, document, string.Empty, HostStopping);

    /// <param name="feature">
    /// Which plan's FEATURE review, when the session is one: the same <c>planPath</c> that was passed to
    /// <c>review_feature</c>. The branch is then not read — a feature session is keyed by its plan.
    /// </param>
    public async Task<string> StatusAsync(string repoPath, string branch, string document, string feature = "", CancellationToken ct = default)
    {
        if (Both(document, feature) is { Length: > 0 } both)
        {
            return Error(both);
        }

        var at = AddressOf(repoPath, branch, document, feature);
        var session = _store.Load(repoPath, at.Branch, at.Document, at.Feature);
        if (session is null)
        {
            return Error(NoSession(document, feature));
        }

        return Json(await WithManualTestsAsync(SessionAnswerFor(session), session), ServerJsonContext.Default.SessionAnswer);
    }

    /// <summary>
    /// The session identity a caller's <paramref name="document"/> means — the LATEST review of it.
    /// </summary>
    /// <remarks>
    /// <para>A caller passes what they passed to <c>review_document</c>: a path, or the name they
    /// gave raw text. It has to become the SAME identity, which is why the resolution is
    /// <see cref="DocumentReader.IdentityOf"/> and not a second copy of it — a rooted-paths-only,
    /// no-symlinks, wrong-case reconstruction lived here for one code round, and the consequence was
    /// that a caller who passed a relative path could never resolve their own round. Five findings
    /// across two vendors.</para>
    /// <para>The NEWEST review of that document is the one they mean: asking somebody to remember an
    /// ordinal they never typed would be asking them to know how this file numbers things.</para>
    /// </remarks>
    private string DocumentKeyFor(string repoPath, string branch, string document)
    {
        var identity = DocumentReader.IdentityOf(repoPath, document);

        return identity.Length == 0
            ? string.Empty
            : DocumentSessions.Which(identity, newReview: false, id => _store.Exists(repoPath, branch, id));
    }

    private static string NoSession(string document, string feature = "") =>
        feature.Trim().Length > 0
            ? $"no feature review of '{feature}' in this repository — call review_feature for it first, "
              + "and pass the same issue, or the same planPath, here as feature"
            : document.Trim().Length == 0
            ? "no session for this repo+branch — call open first"
            : $"no review of '{document}' on this branch — call review_document for it first. If you "
            + "meant the branch's own session, leave document empty.";

    /// <summary>
    /// The session a caller's arguments name — a FEATURE review's when <paramref name="feature"/> is set,
    /// keyed by the plan's identity through the same <see cref="DocumentReader.IdentityOf"/> the review was
    /// opened with (D13), under the constant branch no git ref can spell; otherwise the branch's or a
    /// document's, exactly as before.
    /// </summary>
    private SessionAddress AddressOf(string repoPath, string branch, string document, string feature) =>
        feature.Trim().Length > 0
            ? new SessionAddress(SessionKey.FeatureBranch, string.Empty,
                Core.Feature.FeatureIssue.IdentityOf(feature) is { Length: > 0 } issue ? issue : DocumentReader.IdentityOf(repoPath, feature))
            : new SessionAddress(branch, DocumentKeyFor(repoPath, branch, document), string.Empty);

    /// <summary>A document review and a feature review are two different sessions — naming both is naming neither.</summary>
    internal static string Both(string document, string feature) =>
        document.Trim().Length > 0 && feature.Trim().Length > 0
            ? "pass document OR feature, not both — a document review and a feature review are separate sessions"
            : string.Empty;
    // ---------- the two review stages ----------

    /// <summary>
    /// The plan gate — one reviewer per provider, over the document and NOTHING ELSE.
    /// </summary>
    /// <remarks>
    /// <para><b>No worktree here, and that is the fix for a ten-minute plan round.</b> This stage
    /// used to hand each reviewer a full checkout, exactly as the code stage does. Given a
    /// repository and a plan that mentions files, an agentic CLI goes and reads them — measured at
    /// eight minutes and still running, for a 15 KB document. The role is to judge the DOCUMENT;
    /// the repository is what the code stage is for.</para>
    /// <para>What that costs, said plainly: a reviewer can no longer check that a `file.cs:line`
    /// reference in the plan is real. That verification was never in the plan-critique prompt, and
    /// buying it back at an order of magnitude in wall-clock is the wrong trade for a gate anybody
    /// is expected to sit through.</para>
    /// </remarks>
    public Task<string> ReviewPlanAsync(string repoPath, string branch, string planText, CancellationToken ct = default) =>
        ReviewPlanAsync(repoPath, branch, new PlanInput(planText, string.Empty, string.Empty), ct);

    /// <summary>The same gate for a plan named either way: its text, or a committed file the server reads itself.</summary>
    /// <remarks>
    /// A refusal of the input is answered HERE, before the claim, the begin and any round number — see <see cref="PlanInputs"/>.
    /// </remarks>
    internal async Task<string> ReviewPlanAsync(string repoPath, string branch, PlanInput input, CancellationToken ct = default)
    {
        // The item the call is for: refused HERE, before the claim, a number or a reviewer, like every refusal of the input.
        var (workItem, workItemRefusal) = WorkItems.Check(input.WorkItem);
        if (workItemRefusal.Length > 0)
        {
            return Error(workItemRefusal);
        }

        // The same guard the code stage has had, for the same reason: a round that launches no
        // reviewer is not an empty round, it is an unresolved one, and it sits open for ever. It
        // became reachable here when the plan roster started coming from the catalog.
        if (_settings.Rounds.EnabledRolesOf(Stage.PlanReview).Count == 0)
        {
            _log.Warning("review_plan refused: every plan role is switched off");
            return Error(NoRolesRefusal(Stage.PlanReview));
        }

        // A feature folder is validated with the limits of THIS device — the environment over the settings file of this data directory, which `validate_work` reads the same way.
        var prepared = await PlanInputs.PrepareAsync(
            input with { WorkItem = workItem }, repoPath, branch, TipResolver ?? _worktrees.ResolveShaAsync, _launcher, ct,
            limits: () => DeviceLimits.From(DeviceLimits.Layered(_settings.DataDir, _environment)));
        if (prepared is not PlanInputOutcome.Ready plan)
        {
            return Error(((PlanInputOutcome.Refused)prepared).Sentence);
        }

        // The two declaration lines (issue #1174) decide which gates follow the plan stage. A plan without them is refused here,
        // before the claim and any round: read as "no" they would let a plan skip both gates by omission.
        // A feature folder's pack fences every file, so its lines are read from inside the files.
        var (declarations, undeclared) = plan.Source is { Origin: Core.Rounds.PlanOrigin.Folder }
            ? PlanDeclarationReader.ReadPack(plan.Text)
            : PlanDeclarationReader.Read(plan.Text);
        if (declarations is null)
        {
            _log.Warning("review_plan refused before any reviewer: the declaration lines are missing or malformed");
            return Error(undeclared);
        }

        // Asked last of the refusals, so a plan that could not be reviewed anyway is not sent to the consultants first.
        if (PlanRefusal(repoPath, branch) is { Length: > 0 } notConsulted)
        {
            return Error(notConsulted);
        }

        // No floor here on purpose. A three-line plan is a BAD plan, and saying so is the reviewers'
        // job — refusing it at the gate does their work for them and takes away the one round that
        // would have told the person why. The floor belongs to the code stage, where the scope has
        // something to be checked against.
        return await _engine.RunStageAsync(repoPath, branch, plan.Text, new StageRun(
            state => RoundMachine.BeginPlanRound(state) switch
            {
                Transition.Moved { State: var begun } => new Transition.Moved(begun with { Declarations = declarations }),
                var refused => refused,
            },
            NeedsWorktree: false, Stage: Stage.PlanReview, ReadsCheckout: false,
            async (session, workingDir, _, roundToken) =>
            {
                // The rules a PLAN is judged against, from `repoPath` and never from `workingDir` —
                // this stage runs `NeedsWorktree: false`, so its working directory is an empty
                // scratch folder on purpose, and collecting from it would gather nothing while
                // looking like it worked. `Collect` reads the WORKING TREE, which is the honest
                // input at plan time: the plan under review describes work about to happen in it.
                // The repository's OWN written rules, in the order the code stage reads them; the shared
                // conventions come from coai's own copy (ConventionsCopy), handed per reviewer by the roster.
                var rules = RuleFiles.Collect(repoPath, RuleOrder.ForBranch(branch));
                var shared = await SharedConventionsAsync(roundToken);

                _log.Information(
                    "context for review: plan {PlanBytes} bytes (id {TextId}); rules {RulesBytes} bytes, "
                    + "{Omitted} omitted, {Missing} mount(s) not in the tree",
                    System.Text.Encoding.UTF8.GetByteCount(plan.Text),
                    plan.TextId,
                    rules.Bytes,
                    rules.Omitted.Count,
                    rules.MissingMounts.Count);

                // A plan round skips no role for a RULE's sake: it has one, and there is nothing for
                // a rule file to decide about it. What BuildWork itself could not ask — a role
                // whose prompt has no text — travels on the work it returns.
                //
                // The roster comes from the CATALOG, as the code stage's has since story B1. It was
                // a hardcoded `[PlanRole]` here, so a plan-stage role a person added was composed,
                // given its own budget and its own enable switch — the one the shipped plan role
                // deliberately does not have — and then never asked anything. (gemini, twice on
                // story B2's code round.)
                var round = session.State.RoundsRunThisStage + 1;
                var roles = _settings.Rounds.RolesForRound(Stage.PlanReview, round);
                // Asked before the roster is built, every round: an Off codex row on 0.110–0.130 must be sent no tier.
                var tiers = await _roster.CodexTiersAsync(_launcher, roundToken);

                return RoundConventions.Stamped(WithNothingSkippedByRule(
                    _roster.BuildWork(
                        roles, workingDir,
                        RulesText.Section(rules, shared.Usable)
                            + PlanSection.Compose(plan.Text, plan.SourceLine, plan.TextId),
                        round,
                        stage: Stage.PlanReview, readsCheckout: false,
                        seed: StableSeed(session.State.SessionId, round),
                        codexTiers: tiers,
                        // The round's own scratch (D17's homes); a plan round mounts no checkout, so no snapshot.
                        scratch: await _roster.ScratchAsync(_launcher, Stage.PlanReview, workingDir, readsCheckout: false, commit: string.Empty, roundToken),
                        shared: shared)).WithUnreviewed(plan.Unreviewed + NotHeardBeforeThePlan(session)), shared, session.Rounds);
            })
        {
            // The ONE commit the plan was read at: the engine resolves this, so the plan and the record agree.
            Head = plan.Head,
            PlanSource = plan.Source,
            RolesPerVendor = 1,
            WorkItem = workItem,
        },
            ct);
    }

    /// <summary>
    /// The code gate — three reviewers per provider, over the branch in a read-only tree, and
    /// never over a bare diff.
    /// </summary>
    /// <remarks>
    /// <para>An empty <c>planText</c> used to be accepted in silence. That quietly narrowed every
    /// reviewer's job from "is this what was asked for" to "is this diff reasonable" — two
    /// different questions, and only the first catches a change that solved the wrong problem
    /// well.</para>
    /// <para>The plan stage's own text is reused when the caller sends none: it is the same scope,
    /// it was already agreed by both halves, and asking for it twice is how a caller ends up
    /// sending nothing.</para>
    /// </remarks>
    public Task<string> ReviewCodeAsync(
        string repoPath, string branch, string baseRef, string planText, bool again = false, CancellationToken ct = default) =>
        ReviewCodeAsync(repoPath, branch, baseRef, planText, again, string.Empty, ct);

    /// <summary>The code gate for a call that names the plan item it is for (<see cref="WorkItems"/>); `workItem` empty is the old call.</summary>
    public async Task<string> ReviewCodeAsync(
        string repoPath, string branch, string baseRef, string planText, bool again, string workItem, CancellationToken ct = default)
    {
        var (item, itemRefusal) = WorkItems.Check(workItem);
        if (itemRefusal.Length > 0)
        {
            return Error(itemRefusal);
        }

        // Before the scope check and before anything is built, because it needs nothing to be true:
        // a code round with every role switched off would launch no reviewer, and that is not an
        // empty round — the session counts a round nobody answered as unresolved, so it would sit
        // open for ever and the next `review_code` would be refused for the wrong reason.
        if (_settings.Rounds.EnabledRolesOf(Stage.CodeReview).Count == 0)
        {
            // Named in the log as well as in the answer. The caller gets a sentence about the panel;
            // whoever is reading a log afterwards is usually holding a `mcpServers` block instead,
            // and "which four" is the question they have.
            _log.Warning(
                "review_code refused: every code role is switched off ({Roles})",
                string.Join(", ", PanelConfig.CodeRoleNames));
            return Error(NoCodeRolesRefusal);
        }

        // A coder job's branch inherits its feature's plan proceed — proved from the job's record each time it is asked, never trusted from an earlier call. A binding that does not hold is refused here with its reason.
        var binding = await CoderPlanBinding.CheckAsync(_settings.DataDir, _store, repoPath, branch, _log, ct);
        if (binding is PlanBindingOutcome.Refused refusedBinding)
        {
            return Error(refusedBinding.Sentence);
        }

        var inherited = binding as PlanBindingOutcome.Bound;
        var scope = Scope(repoPath, branch, planText);
        scope = scope.Length == 0 && inherited is not null ? inherited.PlanText : scope;
        var before = _store.Load(repoPath, branch);
        // Only once the stage itself is reachable. "The plan stage has not passed" is the more
        // useful sentence for a caller who skipped it, and telling them to send a scope for a
        // round that could not have run either way sends them to fix the wrong thing.
        if ((before is { State.PlanProceeded: true } || inherited is not null) && !ReviewScope.IsSubstantial(scope))
        {
            // Refused before any worktree, any launcher, any token: nothing has to run to know it.
            return Error(ReviewScope.Refusal);
        }

        return await _engine.RunStageAsync(repoPath, branch, scope, new StageRun(
            Inheriting(again ? RoundMachine.BeginCodeRoundAgain : RoundMachine.BeginCodeRound, inherited?.Plan),
            NeedsWorktree: true, Stage: Stage.CodeReview, ReadsCheckout: true,
            async (session, workingDir, sha, roundToken) =>
            {
                var collected = await _context.CollectAsync(repoPath, baseRef, sha, ct: roundToken);
                var shaped = DiffShaper.Shape(collected.Files);
                var measured = await RoundSizer.MeasureAsync(_context, repoPath, sha, collected, shaped, session.Rounds, _log, roundToken);
                // The variants chosen at the gates (issue #1174) ride with the scope, so a reviewer can say when the code does not follow them.
                var choices = RoundMachine.ChoicesForTheScope(session.State) is { Length: > 0 } own ? own : inherited?.Choices ?? string.Empty;
                var bundle = new ReviewBundle(choices.Length > 0 ? scope + "\n\n" + choices : scope, branch, baseRef, sha, shaped);

                // WHICH commit this round is a diff of, said out loud. Findings re-read a week later
                // cannot be re-checked without it — and each fallback is worth its own sentence,
                // because those are the states in which the base's own commits can still arrive as
                // deletions the branch never made.
                _log.Information(
                    collected.Kind switch
                    {
                        DiffBase.MergeBase =>
                            "diffed against the merge base {Against} of {BaseRef} and {Sha}",
                        DiffBase.ShallowHistory =>
                            "diffed against {Against} directly: {BaseRef} and {Sha} share no ancestor IN THIS CHECKOUT, "
                            + "which is shallow — deepen it, or this diff can show the base's commits as deletions",
                        _ =>
                            "diffed against {Against} directly: {BaseRef} and {Sha} have no common ancestor, "
                            + "so this diff can show the base's own commits as deletions",
                    },
                    collected.ComparedAgainst, baseRef, sha);

                // The project's OWN written conventions, read from the worktree so they are the
                // rules as of the commit under review rather than as of this afternoon. Without
                // them a reviewer can call a change well written by its own standards while it
                // breaks four rules the project enforces on its humans — and its silence reads as
                // approval, because a reviewer cannot flag what it was never told.
                // Ordered FOR THIS BRANCH. The tier fills the budget, so a fixed order would show a
                // fixed set and the rest of the corpus to nobody; rotating the tail by the branch
                // keeps every rule reachable across a team's work while this branch's own answer
                // never changes between the rounds of one fix — which is the whole point.
                var rules = RuleFiles.Collect(workingDir, RuleOrder.ForBranch(branch));
                var shared = await SharedConventionsAsync(roundToken);
                // A repository with no rule files of its own is still held to the shared conventions it is handed.
                var hasRules = RosterBuilder.HasWrittenRules(rules, shared);
                var context =
                    $"## The plan this change implements\n\n{bundle.PlanText}\n\n" +
                    RulesText.Section(rules, shared.Usable) +
                    // The resolved base is named to the REVIEWER as well as to the log. Two reviewers
                    // asked for it on the plan round, and the reason is theirs: a reviewer that
                    // checks the branch against the tip of `main` sees a diff that does not match,
                    // and the discrepancy is indistinguishable from the phantom deletions this whole
                    // change exists to stop.
                    $"## The change ({bundle.Branch} over {bundle.BaseRef}, at {bundle.Sha}; "
                    + $"compared against {collected.ComparedAgainst})\n\n"
                    // And when there is no common ancestor, the reviewer is TOLD, not left to
                    // discover it: this is the one state in which a deletion in the diff below may
                    // be somebody else's commit rather than anything this branch did, and a reviewer
                    // reading it cannot tell the two apart on its own.
                    + (collected.Kind == DiffBase.MergeBase
                        ? string.Empty
                        : "> The base and this branch share no common ancestor that could be found, so what follows "
                          + "compares the two tips. Deletions in it may be commits the base has and this branch "
                          + "never removed — weigh them accordingly.\n\n")
                    + bundle.Diff.Text;
                _log.Information(
                    "rules for review: {Count} file(s), {Bytes} bytes, {Omitted} omitted, {Missing} mount(s) not in the tree",
                    rules.Files.Count, rules.Bytes, rules.Omitted.Count, rules.MissingMounts.Count);
                // What the reviewers were actually sent, which the line above says nothing about.
                // The diff IS a reviewer's world at this stage, and on 2026-09-08 eight of them
                // answered with nothing while the only way to ask whether they had seen the change
                // was to subtract this rules byte count from a token total in the ledger. Every
                // number here was already computed and thrown away.
                //
                // UTF-8 bytes throughout, so a diff of Cyrillic identifiers and one of ASCII are
                // measured the same way — and `elided` because a partial view is exactly the state
                // in which a reviewer's silence means nothing at all.
                _log.Information(
                    "context for review: diff {DiffBytes} bytes over {DiffFiles} file(s), {Elided} elided; "
                    + "plan {PlanBytes} bytes; rules {RulesBytes} bytes",
                    System.Text.Encoding.UTF8.GetByteCount(bundle.Diff.Text),
                    bundle.Diff.TotalFiles,
                    bundle.Diff.Elided.Length,
                    System.Text.Encoding.UTF8.GetByteCount(bundle.PlanText),
                    rules.Bytes);
                // Only the roles whose OWN budget reaches this round. The stage counts rounds once
                // and a role stops taking part when its rounds are spent, so architecture can be
                // worth two passes while performance is worth one.
                var round = session.State.RoundsRunThisStage + 1;
                var scheduled = _settings.Rounds.RolesForRound(Stage.CodeReview, round);

                var roles = RosterBuilder.RolesWithRulesInMind(scheduled, hasRules);
                // Each with the reason its own rule gives it — see `RolesNotAsked`, which is where a
                // second rule would put a second reason rather than inheriting this one.
                var notAsked = RosterBuilder.RolesNotAsked(scheduled, hasRules);
                if (notAsked.Count > 0)
                {
                    _log.Warning(
                        "round {Round}: the Conventions reviewers are skipped — {Reason} ({Sources})",
                        round, RosterBuilder.NoWrittenRules, string.Join(", ", RuleFiles.SourceNames));
                }
                _log.Information("round {Round} runs {Count} role(s): {Roles}", round, roles.Count, string.Join(", ", roles));
                // The reviewers' codex rows.
                var tiers = await _roster.CodexTiersAsync(_launcher, roundToken);
                var built = WithSkippedByRule(
                    _roster.BuildWork(roles, workingDir, context, round,
                        stage: Stage.CodeReview, readsCheckout: true,
                        seed: StableSeed(session.State.SessionId, round),
                        codexTiers: tiers,
                        // The round's own scratch: D17's homes, and the sanitised snapshot of the pinned tree for the reviewers
                        // that read files (issue #1201) — made here, once, because BuildWork cannot await.
                        scratch: await _roster.ScratchAsync(_launcher, Stage.CodeReview, workingDir, readsCheckout: true, sha, roundToken),
                        shared: shared),
                    notAsked);
                built = RoundConventions.Stamped(built, shared, session.Rounds);

                // The RESOLVED base, not `baseRef`: when the two differ the reviewers are told so a
                // few lines above, and it is the resolved one the diff was actually taken against.
                // Recorded here because this local is the only place it exists — by the time the
                // round is written down the call that computed it has returned.
                return built with
                {
                    BaseRef = collected.ComparedAgainst,
                    Size = measured.Size,
                    Gitlinks = measured.Gitlinks,
                    Unreviewed = NothingToReview.UnreviewedTail(await _context.UncommittedAsync(repoPath, sha, roundToken)) + built.CodeNotSeen,
                };
            })
        {
            RolesPerVendor = PanelConfig.CodeRoleNames.Length,
            // Nothing to review is SAID, never passed. Asked from the resolved commit before any
            // tree or reviewer exists, so a refusal costs two numstats and leaves the session as it
            // was — `again` included: its reopening is in memory until a round actually completes.
            //
            // What `again` would reopen a finished code stage FOR is the last code round's commit, read
            // from the session as it stands UNDER the claim — never from a read taken before it, which
            // a round finishing in between would make stale (code round, gemini). Only a finished stage
            // is compared: asking again of a stage still open changes nothing.
            WorkItem = item,
            RefuseBeforeBuilding = async (loaded, sha) =>
                await NothingSince(repoPath, sha, again ? SinceWhenFinished(loaded) : NoCodeRound, ct) is { Length: > 0 } unchanged
                    ? unchanged
                    : await NothingOver(repoPath, branch, baseRef, sha, ct) is { Length: > 0 } empty
                        ? empty
                        : string.Empty,
        },
            ct);
    }

    /// <summary>The code gate's begin, after the plan the session inherits (when it does) is put into the state it begins from.</summary>
    private static Func<SessionState, Transition> Inheriting(Func<SessionState, Transition> begin, InheritedPlan? plan) =>
        plan is null ? begin : state => begin(RoundMachine.InheritPlan(state, plan));

    /// <summary>A code round's number and the commit it reviewed; number 0 is "none".</summary>
    private sealed record CodeRound(int Number, string Sha);

    private static readonly CodeRound NoCodeRound = new(0, string.Empty);

    /// <summary>
    /// The code round `again` is measured from: the last one, once the code stage finished — at `Done`, or with the tests
    /// stage open after it (issue #1136), which `again` reopens from as well.
    /// </summary>
    private static CodeRound SinceWhenFinished(PersistedSession session) =>
        session.State.Stage is Stage.Done or Stage.TestsReview ? LastCodeRound(session) : NoCodeRound;

    private static CodeRound LastCodeRound(PersistedSession session) =>
        session.Rounds.LastOrDefault(r => r.Stage == nameof(Stage.CodeReview)) is { } last
            ? new CodeRound(last.Number, last.Sha)
            : NoCodeRound;

    /// <summary>
    /// Why `again` has nothing new to review, or an empty sentence: the same commit as the last code
    /// round, or new commits that changed only files a reviewer is never shown (plan round, codex).
    /// A round with no recorded commit — one from before the field existed — proves nothing, so it
    /// never refuses.
    /// </summary>
    private async Task<string> NothingSince(string repoPath, string sha, CodeRound since, CancellationToken ct)
    {
        if (since.Sha.Length == 0)
        {
            return string.Empty;
        }

        if (sha.Equals(since.Sha, StringComparison.OrdinalIgnoreCase))
        {
            return NothingToReview.NoNewCommit(since.Number, sha);
        }

        var change = await _context.ReviewableAsync(repoPath, since.Sha, sha, ct: ct);
        return change.IsEmpty ? NothingToReview.NothingSince(since.Number, change.ChangedButExcluded) : string.Empty;
    }

    /// <summary>
    /// The tests gate (issue #1136): after the code stage, over the same change, with the caller's test inventory, definition
    /// of done and acceptance checks — the inputs, the count rule included, refused before the claim and any reviewer.
    /// </summary>
    public async Task<string> ReviewTestsAsync(
        string repoPath, string branch, string baseRef, string tests, string definitionOfDone, string acceptance,
        string planText, string workItem, CancellationToken ct = default)
    {
        var (item, itemRefusal) = WorkItems.Check(workItem);
        if (itemRefusal.Length > 0)
        {
            return Error(itemRefusal);
        }

        if (_settings.Rounds.EnabledRolesOf(Stage.TestsReview).Count == 0)
        {
            _log.Warning("review_tests refused: the tests role is switched off");
            return Error(NoRolesRefusal(Stage.TestsReview));
        }

        var (parsed, refusal) = Core.TestsGate.TestsInputs.Parse(tests, definitionOfDone, acceptance);
        if (parsed is not { } inputs)
        {
            _log.Warning("review_tests refused before any reviewer: {Refusal}", refusal);
            return Error(refusal);
        }

        if (ManualRefusal(repoPath, branch, inputs.Person) is { Length: > 0 } leftOut)
        {
            return Error(leftOut);
        }

        var scope = Scope(repoPath, branch, planText);

        return await _engine.RunStageAsync(repoPath, branch, scope, new StageRun(
            RoundMachine.BeginTestsRound, NeedsWorktree: true, Stage: Stage.TestsReview, ReadsCheckout: true,
            async (session, workingDir, sha, roundToken) =>
            {
                var collected = await _context.CollectAsync(repoPath, baseRef, sha, ct: roundToken);
                var shaped = DiffShaper.Shape(collected.Files);
                var rules = RuleFiles.Collect(workingDir, RuleOrder.ForBranch(branch));
                var shared = await SharedConventionsAsync(roundToken);
                var afterCode = AfterTheCodeRound(LastCodeRound(session), sha);
                var context =
                    $"## The plan this change implements\n\n{scope}\n\n"
                    + RulesText.Section(rules, shared.Usable)
                    + inputs.Section()
                    + (afterCode.Length > 0 ? $"## Not code-reviewed\n\n{afterCode.TrimStart(';', ' ')}\n\n" : string.Empty)
                    + $"## The change ({branch} over {baseRef}, at {sha}; compared against {collected.ComparedAgainst})\n\n"
                    + shaped.Text;
                _log.Information(
                    "context for tests review: {Critical} critical, {Additional} additional, {Checks} acceptance check(s); diff {DiffBytes} bytes",
                    inputs.Critical, inputs.Additional, inputs.Acceptance.Count, System.Text.Encoding.UTF8.GetByteCount(shaped.Text));
                var round = session.State.RoundsRunThisStage + 1;
                var tiers = await _roster.CodexTiersAsync(_launcher, roundToken);
                var built = WithNothingSkippedByRule(
                    _roster.BuildWork(_settings.Rounds.RolesForRound(Stage.TestsReview, round), workingDir, context, round,
                        stage: Stage.TestsReview, readsCheckout: true,
                        seed: StableSeed(session.State.SessionId, round),
                        codexTiers: tiers,
                        scratch: await _roster.ScratchAsync(_launcher, Stage.TestsReview, workingDir, readsCheckout: true, sha, roundToken),
                        shared: shared));
                built = RoundConventions.Stamped(built, shared, session.Rounds);

                return built with
                {
                    BaseRef = collected.ComparedAgainst,
                    Unreviewed = NothingToReview.UnreviewedTail(await _context.UncommittedAsync(repoPath, sha, roundToken)) + built.CodeNotSeen + afterCode,
                };
            })
        {
            WorkItem = item,
            Person = inputs.Person,
            // Every enabled tests role runs one after another per vendor, so the round's deadline is sized for all of them, as
            // the feature stage sizes its own.
            RolesPerVendor = Math.Max(1, _settings.Rounds.EnabledRolesOf(Stage.TestsReview).Count),
            RefuseBeforeBuilding = async (_, sha) => await NothingOver(repoPath, branch, baseRef, sha, ct),
        },
            ct);
    }

    /// <summary>
    /// The commits a tests round reads that no code round read — said on the reviewer line and to the reviewers, never
    /// refused: a production change made while fixing tests is named rather than passed in silence (issue #1136).
    /// </summary>
    private static string AfterTheCodeRound(CodeRound code, string sha) =>
        code.Sha.Length == 0 || code.Sha.Equals(sha, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : $"; commits {Short(code.Sha)}..{Short(sha)} came after the last code round and were NOT code-reviewed — "
              + "if they change production code, call review_code with again: true";

    private static string Short(string sha) => sha.Length > 12 ? sha[..12] : sha;

    /// <summary>Why the branch has nothing to review over its base, or an empty sentence (S1).</summary>
    private async Task<string> NothingOver(string repoPath, string branch, string baseRef, string sha, CancellationToken ct)
    {
        var change = await _context.ReviewableAsync(repoPath, baseRef, sha, ct: ct);
        return change.IsEmpty
            ? NothingToReview.Refusal(
                branch, baseRef, sha, change.ChangedButExcluded, await _context.UncommittedAsync(repoPath, sha, ct))
            : string.Empty;
    }

    /// <summary>
    /// The document gate — the roles a person wrote, over a document rather than a diff.
    /// </summary>
    /// <remarks>
    /// <para>What plans 1, 2 and 3 were building towards, and what the person who asked for this
    /// series actually wanted: they are not a programmer, their work product is a specification or a
    /// policy, and what they want is several vendors' models reading it independently.</para>
    /// <para><b>It opens its own session</b>, keyed by the document rather than by the branch — a
    /// person with ten documents does not have ten branches. <c>open</c> is still required first,
    /// because a document review happens IN a repository and the branch session is what proves the
    /// caller named a real checkout.</para>
    /// <para><b>No plan gate before it.</b> There is no plan before a document; the document is the
    /// work. Requiring one would be asking a person to write a plan about the thing they wanted
    /// read.</para>
    /// </remarks>
    /// <param name="purposeText">
    /// What the document is FOR. Required, and held to the same substantiality rule a code round's
    /// scope is: a specification can be clear, complete, internally consistent and about the wrong
    /// project, and only the purpose catches that.
    /// </param>
    /// <param name="newReview">
    /// Start a FRESH review of this document rather than continuing the current one. Never automatic
    /// — see <see cref="DocumentSessions"/>.
    /// </param>
    public Task<string> ReviewDocumentAsync(
        string repoPath,
        string branch,
        string purposeText,
        string? documentPath = null,
        string? documentText = null,
        string? documentName = null,
        bool newReview = false,
        CancellationToken ct = default) =>
        ReviewDocumentAsync(repoPath, branch, purposeText, documentPath, documentText, documentName, newReview, string.Empty, ct);

    /// <summary>The document gate for a call that names the plan item it is for (<see cref="WorkItems"/>); `workItem` empty is the old call.</summary>
    public Task<string> ReviewDocumentAsync(
        string repoPath,
        string branch,
        string purposeText,
        string? documentPath,
        string? documentText,
        string? documentName,
        bool newReview,
        string workItem,
        CancellationToken ct = default)
    {
        var (item, itemRefusal) = WorkItems.Check(workItem);
        if (itemRefusal.Length > 0)
        {
            return Task.FromResult(Refused(itemRefusal));
        }

        // Before anything is read, resolved or written: a round with no reviewer in it is not an
        // empty round, it is an unresolved one that sits open for ever. The same guard the other two
        // stages have, for the same reason.
        // Read ONCE, and carried: the guard and the deadline both need the roster, and reading it
        // twice is how the two could come to disagree about whether it is empty.
        var roles = _settings.Rounds.EnabledRolesOf(Stage.DocumentReview).Count;

        return WhatToReview(repoPath, purposeText, roles, new DocumentRequest(documentPath, documentText, documentName)) switch
        {
            DocumentOutcome.Refused no => Task.FromResult(Refused(no.Sentence)),
            DocumentOutcome.Ready document =>
                ReviewTheDocumentAsync(repoPath, branch, purposeText, document, roles, newReview, item, ct),
            _ => throw new InvalidOperationException("the union is closed"),
        };
    }

    /// <summary>The guards that need nothing on disk, then the document itself.</summary>
    private DocumentOutcome WhatToReview(string repoPath, string purposeText, int roles, DocumentRequest request) =>
        WhyNotADocumentRound(purposeText, roles) is { } no
            ? new DocumentOutcome.Refused(no)
            : DocumentReader.Read(repoPath, request);

    private Task<string> ReviewTheDocumentAsync(
        string repoPath,
        string branch,
        string purposeText,
        DocumentOutcome.Ready document,
        int roles,
        bool newReview,
        string workItem,
        CancellationToken ct) =>
        OpenDocumentSession(repoPath, branch, document, purposeText, newReview) switch
        {
            DocumentTurn.Refused no => Task.FromResult(Refused(no.Sentence)),
            DocumentTurn.Open open => RunDocumentStageAsync(
                repoPath, branch, purposeText, document, open.Session, roles, workItem, ct),
            _ => throw new InvalidOperationException("the union is closed"),
        };

    /// <summary>
    /// A refusal a person may have to act on is worth a line in the log as well.
    /// </summary>
    /// <remarks>
    /// It forwards its OWN caller. Without that, every refusal that comes through this wrapper is
    /// written down as <c>Refused</c> — one subject for every document refusal there is, which is the
    /// single collapsed row story 2.2 introduced <c>[CallerMemberName]</c> to avoid. (CodeRabbit, on
    /// the pull request.)
    /// </remarks>
    private string Refused(string sentence, [CallerMemberName] string from = "")
    {
        _log.Warning("review_document refused: {Why}", sentence);

        return Error(sentence, from);
    }

    /// <summary>Why this cannot be a document round at all, or null.</summary>
    private string? WhyNotADocumentRound(string purposeText, int roles) =>
        roles == 0
            ? NoRolesRefusal(Stage.DocumentReview)
            : ReviewScope.IsSubstantial(purposeText) ? null : ReviewScope.DocumentRefusal;

    /// <summary>
    /// The document session this call is about, or the sentence saying why there is none.
    /// </summary>
    /// <remarks>
    /// A closed union rather than two nullable fields, which is how every other outcome in this
    /// codebase says the same thing — <c>Transition</c>, <c>ParseOutcome</c>, <c>DocumentOutcome</c>.
    /// Two nullables can be BOTH null or both set, and neither state means anything; a union has no
    /// way to spell them. (codex, the code round.)
    /// </remarks>
    private abstract record DocumentTurn
    {
        public sealed record Open(PersistedSession Session) : DocumentTurn;

        public sealed record Refused(string Sentence) : DocumentTurn;

        private DocumentTurn() { }
    }

    private DocumentTurn OpenDocumentSession(
        string repoPath, string branch, DocumentOutcome.Ready document, string purposeText, bool newReview)
    {
        if (_store.Load(repoPath, branch) is null)
        {
            return new DocumentTurn.Refused("no session for this repo+branch — call open first");
        }

        if (DocumentSessions.Reserved(document.Id) is { } reserved)
        {
            return new DocumentTurn.Refused(reserved);
        }

        if (newReview && WhyNotAFreshReview(repoPath, branch, document.Id) is { } why)
        {
            return new DocumentTurn.Refused(why);
        }

        var identity = DocumentSessions.Which(
            document.Id, newReview, id => _store.Exists(repoPath, branch, id));

        return identity.Length == 0
            ? new DocumentTurn.Refused(DocumentSessions.TooMany(document.Id))
            : ContinuingOrNew(repoPath, branch, identity, purposeText);
    }

    /// <summary>
    /// Why a FRESH review of this document may not start beside the current one, or null.
    /// </summary>
    /// <remarks>
    /// <para>Not over a round nobody has decided on: the old session would sit awaiting a resolve that now has no way to reach it,
    /// which is the orphaning this whole design was rewritten to prevent — one ordinal further along. (codex, the code round.)</para>
    /// </remarks>
    private string? WhyNotAFreshReview(string repoPath, string branch, string document)
    {
        var identity = DocumentSessions.Which(document, newReview: false, id => _store.Exists(repoPath, branch, id));

        return _store.Load(repoPath, branch, identity) switch
        {
            null => null,
            { State.AwaitingResolve: true } => DocumentSessions.StillOpen(document),
            _ => null,
        };
    }

    /// <summary>
    /// The session at this identity: the one that is there, or a new one.
    /// </summary>
    /// <remarks>
    /// The load is repeated rather than carried down from the caller, and deliberately: between the
    /// two, another server sharing this data directory may have created it. Losing that race writes
    /// a fresh session over somebody's open round, and re-reading here narrows the window to the
    /// width of one call. (codex, on concurrent claims.)
    /// </remarks>
    private DocumentTurn ContinuingOrNew(string repoPath, string branch, string identity, string purposeText) =>
        _store.Load(repoPath, branch, identity) is { } existing
            ? Continuing(existing, purposeText)
            : new DocumentTurn.Open(NewDocumentSession(repoPath, branch, identity, purposeText));

    /// <summary>
    /// A purpose that has changed is a different review, not a second round of this one.
    /// </summary>
    /// <remarks>
    /// The same document read for "check the security controls" and later for "check it is
    /// complete" is two questions. Carrying round 1's scope into round 2 silently is what the first
    /// draft of the plan would have done, and codex named it: the second round's reviewers would
    /// have been told to answer the first round's question with the second one's rounds.
    /// </remarks>
    private static DocumentTurn Continuing(PersistedSession session, string purposeText) =>
        string.Equals(session.PlanText.Trim(), purposeText.Trim(), StringComparison.Ordinal)
            ? new DocumentTurn.Open(session)
            : new DocumentTurn.Refused(
                "this review of the document was opened with a different purpose, and a different "
              + "purpose is a different review rather than another round of this one. Pass the "
              + "original purposeText to continue, or newReview: true to start a fresh review.");

    /// <param name="purposeText">
    /// Written at CREATION, not only after the first round completes. It used to be empty until the
    /// round's own save, so a round interrupted before that — a crash, a cancelled tool call — left a
    /// session whose stored purpose was blank; the retry then compared blank against the same purpose
    /// the caller sent again and refused it as a DIFFERENT one. A trap that only fires after
    /// something else has already gone wrong. (gemini, the code round.)
    /// </param>
    private PersistedSession NewDocumentSession(string repoPath, string branch, string identity, string purposeText)
    {
        var session = new PersistedSession(
            new SessionState(Guid.NewGuid().ToString("N")[..8], repoPath, branch, _settings.Rounds)
            {
                Document = identity,
                // Its own stage from the first moment. A document session never passes through the
                // plan stage — there is nothing to plan — and leaving it at the default would make
                // its first round refuse for a reason that is not true about it.
                Stage = Stage.DocumentReview,
            },
            [])
        {
            OpenedUtc = DateTime.UtcNow,
            PlanText = purposeText,
        };
        _store.Save(session);
        _log.Information(
            "session {SessionId} open for document {Document} on {Branch}",
            session.State.SessionId, identity, branch);

        return session;
    }

    private Task<string> RunDocumentStageAsync(
        string repoPath,
        string branch,
        string purposeText,
        DocumentOutcome.Ready document,
        PersistedSession session,
        int roles,
        string workItem,
        CancellationToken ct)
    {
        // The snapshot is kept BEFORE the round, so a round that is then killed still leaves the
        // text somebody can open. It never fails the round: the review is the product and the
        // snapshot is a record of it.
        if (_artifacts.Keep(document.ArtifactId, document.Text) is { } notKept)
        {
            _log.Warning("{Sentence}", notKept);
        }

        return _engine.RunStageAsync(repoPath, branch, purposeText,
            // A document reviewer is served by the vendor's PLAN switch — a person who set a vendor
            // to read documents rather than diffs ticked that one — and is handed no checkout,
            // because its job is the document it was given. Neither says it is the plan stage.
            new StageRun(RoundMachine.BeginDocumentRound,
                NeedsWorktree: false, Stage: Stage.DocumentReview, ReadsCheckout: false,
                async (running, workingDir, _, roundToken) =>
                {
                    // From `repoPath`, not `workingDir` — this stage is handed no checkout on
                    // purpose, so its working directory is empty and collecting there would gather
                    // nothing while looking like it worked.
                    var rules = RuleFiles.Collect(repoPath, RuleOrder.ForBranch(branch));
                    var shared = await SharedConventionsAsync(roundToken);

                    // The same sentence the other stages write, carrying this one's own numbers.
                    _log.Information(
                        "context for review: document {Name} ({DocumentBytes} bytes, snapshot {Artifact}), "
                        + "purpose {PurposeBytes} bytes; rules {RulesBytes} bytes, "
                        + "{Omitted} omitted, {Missing} mount(s) not in the tree",
                        document.Name,
                        System.Text.Encoding.UTF8.GetByteCount(document.Text),
                        document.ArtifactId,
                        System.Text.Encoding.UTF8.GetByteCount(purposeText),
                        rules.Bytes,
                        rules.Omitted.Count,
                        rules.MissingMounts.Count);

                    var round = running.State.RoundsRunThisStage + 1;
                    var roles = _settings.Rounds.RolesForRound(Stage.DocumentReview, round);
                    // As every review stage does before it builds.
                    var tiers = await _roster.CodexTiersAsync(_launcher, roundToken);

                    return RoundConventions.Stamped(WithNothingSkippedByRule(
                        _roster.BuildWork(
                            roles, workingDir, DocumentContext(purposeText, document, rules, shared.Usable), round,
                            stage: Stage.DocumentReview, readsCheckout: false,
                            seed: StableSeed(running.State.SessionId, round),
                            codexTiers: tiers,
                            // The round's own scratch (D17's homes); a document round mounts no checkout.
                            scratch: await _roster.ScratchAsync(_launcher, Stage.DocumentReview, workingDir, readsCheckout: false, commit: string.Empty, roundToken),
                            shared: shared)), shared, running.Rounds);
                })
            {
                Document = session.State.Document,
                // The real number, not the plan stage's one: a document round runs one reviewer per
                // document ROLE per vendor, and a deadline derived from one would be short. It is
                // the count the GUARD read, passed down rather than read again — an empty roster is
                // refused before this line, and a second read is how that could stop being true.
                RolesPerVendor = roles,
                WorkItem = workItem,
            },
            ct);
    }

    /// <summary>
    /// What a document reviewer is handed: the purpose FIRST, then the document.
    /// </summary>
    /// <remarks>
    /// The order is deliberate and it is the one thing about this prompt worth arguing over. A model
    /// reading a long document before it is told what to look for spends the document forming its
    /// own idea of what the document is for — which is exactly the judgement the purpose exists to
    /// replace.
    /// </remarks>
    /// <remarks>
    /// The rules sit between the purpose and the document, where the code stage puts them: what a
    /// thing is judged against comes before the thing under review, so one reader learns one shape
    /// whichever stage they are looking at.
    /// </remarks>
    private static string DocumentContext(string purposeText, DocumentOutcome.Ready document, RuleBundle rules, bool shared) =>
        $"## What this document is for\n\n{purposeText}\n\n"
        + RulesText.Section(rules, shared)
        + $"## The document under review — {document.Name}\n\n{document.Text}";

    /// <summary>The shared conventions a round of any stage reads — from this data directory, with this panel's environment.</summary>
    private Task<SharedConventions> SharedConventionsAsync(CancellationToken ct) =>
        RoundConventions.ReadAsync(_settings.DataDir, _environment, _launcher, _log, ct);

    /// <summary>
    /// A seed that is the same on every replay of one round, and different for the next.
    /// </summary>
    /// <remarks>
    /// FNV over the session id and the round number, not <c>string.GetHashCode</c>: that one is
    /// randomised per process, so the same round would deal a different hand on a restart and the
    /// audit log would name a seed nobody could reuse.
    /// </remarks>
    internal static int StableSeed(string sessionId, int round)
    {
        var hash = 2166136261u;
        foreach (var c in $"{sessionId}:{round}")
        {
            hash = (hash ^ c) * 16777619u;
        }

        return (int)(hash & 0x7FFFFFFF);
    }

    /// <summary>What the caller sent, or what the plan stage already agreed — in that order.</summary>
    private string Scope(string repoPath, string branch, string planText) =>
        planText.Trim().Length > 0 ? planText : _store.Load(repoPath, branch)?.PlanText ?? string.Empty;

    /// <summary>
    /// Which prompt each role gets THIS round — the panel's choice, the rotation, or the
    /// universal one. Resolved per round rather than per session, which is the whole point:
    /// round two can ask a different question instead of the same one louder.
    /// </summary>
    /// <summary>
    /// Removes yesterday's answer directories.
    /// </summary>
    /// <remarks>
    /// Each round takes a temp directory for the vendors' `-o` files and nothing ever removed it:
    /// an audit of this machine found 1384 of them, each holding review answers on disk with no
    /// expiry. Worktrees and the plan scratch were already leased properly; this was the one that
    /// leaked. Pruned on the way IN rather than in a finally, so a killed round is cleaned up by
    /// the next one instead of never.
    /// </remarks>
    /// <summary>
    /// Every temp directory a round creates, so the sweep cannot know one of them and miss two.
    /// </summary>
    /// <remarks>
    /// The answers directory was the one that leaked visibly (1384 of them on this machine) and so
    /// the only one the sweep knew. A round takes two more empty ones: the repair launch always,
    /// and — since Fast became the default — the review launch as well, which is now every code
    /// round rather than an opt-in. Empty directories are cheap; an unbounded count of them is not.
    /// </remarks>
    private static readonly string[] ScratchPrefixes =
        ["coai-answers-*", "coai-repair-*", "coai-noworkspace-*", "coai-question-*", "coai-conventions-*"];

    /// <summary>Deletes a directory that git has been in — <see cref="Runners.Files.GitScratch"/> says why that needs care.</summary>
    private static void DeleteEvenIfReadOnly(string dir) => Runners.Files.GitScratch.DeleteEvenIfReadOnly(dir);

    /// <summary>A downloaded server kept under its version — not scratch, and not ours to remove.</summary>
    private static bool VersionCache(string dir) =>
        Path.GetFileName(dir) is { Length: > 5 } name && char.IsDigit(name["coai-".Length]);

    /// <summary>A version cache, or a directory whose name starts with one of <paramref name="except"/>.</summary>
    private static bool Kept(string dir, IReadOnlyList<string> except) =>
        VersionCache(dir) || except.Any(owned => Path.GetFileName(dir).StartsWith(owned, StringComparison.Ordinal));

    /// <summary>How often one process will walk the temp directory looking for its own leftovers.</summary>
    /// <remarks>
    /// <para><b>A sweep is cheap and a WALK is not, and this used to pay the walk on every
    /// <c>BuildWork</c>.</b> The cost is the number of directories in temp, which on a machine
    /// running this suite grows all day: measured here 2026-09-13, <b>81,986</b> <c>coai-*</c>
    /// directories, and <c>SubmissionOrderTests</c> — which calls <c>BuildWork</c> a hundred times in
    /// a loop — went from 8 seconds to over four minutes and read, from the outside, as a deadlock in
    /// whatever had just been changed.</para>
    /// <para>Ten minutes is far below the six-hour window it sweeps, so nothing survives longer than
    /// it did; what changes is that a round pays for the walk at most once every ten minutes instead
    /// of twice per reviewer.</para>
    /// </remarks>
    private static readonly TimeSpan SweepEvery = TimeSpan.FromMinutes(10);

    private static DateTime _sweptUtc = DateTime.MinValue;

    /// <summary>
    /// Sweeps this product's leftovers, at most once per <see cref="SweepEvery"/> per process.
    /// </summary>
    /// <remarks>
    /// The clock is read and written under a lock rather than with <c>Interlocked</c> on purpose: two
    /// rounds starting in the same millisecond should produce ONE walk, and a compare-and-swap on a
    /// <c>DateTime</c> is not a thing this runtime offers without a struct wider than a word.
    /// </remarks>
    internal static void PruneOldAnswerDirs(string homesRoot) => PruneOldAnswerDirs(homesRoot, Serilog.Log.Logger);

    internal static void PruneOldAnswerDirs(string homesRoot, Serilog.ILogger log)
    {
        lock (SweepLock)
        {
            var now = DateTime.UtcNow;
            if (now - _sweptUtc < SweepEvery)
            {
                return;
            }

            _sweptUtc = now;
        }

        PruneOldScratchDirs(Path.GetTempPath(), DateTime.UtcNow.AddHours(-6), warn: loss => log.Warning("scratch sweep: {Loss}", loss));
        // The one-shot Vibe homes: never a folder somebody still holds.
        VibeHomes.SweepOneShot(homesRoot, DateTime.UtcNow.AddHours(-6), warning => log.Warning("{Note}", warning));
    }

    private static readonly System.Threading.Lock SweepLock = new();

    /// <summary>Lets a test drive the throttle rather than wait ten minutes for it.</summary>
    internal static void ForgetTheLastSweep()
    {
        lock (SweepLock)
        {
            _sweptUtc = DateTime.MinValue;
        }
    }

    /// <summary>
    /// Removes leftover scratch directories created before <paramref name="cutoff"/>.
    /// </summary>
    /// <remarks>
    /// The prefixes are a parameter because the TEST suite leaks the same way and for the same
    /// reason — a directory whose delete lost a race with a file still held open — and a second
    /// sweeper would be a second thing to get wrong. Measured on this machine, 2026-09-05: the
    /// product's own three prefixes had 3,395 directories and NOT ONE older than its six-hour
    /// window, while the test prefixes had 6,220 with the oldest at five days.
    /// <para><paramref name="except"/> is for the test sweep, which matches <c>coai-*</c> on a ten-minute
    /// window and must leave the product's own working directories alone — a live chat's can sit for an
    /// hour with nothing written into it (<c>shared/temp-sweep.json</c>).</para>
    /// <para><paramref name="warn"/> hears the one failure that is never "fine": a folder a link in a scratch pointed at — a Kimi
    /// home's <c>credentials</c> — lost a file while the link was removed, and the deletion stopped
    /// (<see cref="Runners.Files.LinkTargetLostException"/>). The product
    /// passes its logger; the test sweep passes nothing.</para>
    /// </remarks>
    internal static void PruneOldScratchDirs(
        string tempRoot, DateTime cutoff, IReadOnlyList<string>? prefixes = null, IReadOnlyList<string>? except = null, Action<string>? warn = null)
    {
        try
        {
            foreach (var dir in (prefixes ?? ScratchPrefixes).SelectMany(p => Directory.EnumerateDirectories(tempRoot, p)))
            {
                SweepOne(dir, cutoff, except ?? [], warn);
            }
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    /// <summary>One scratch directory: deleted when due; every failure but a lost link target is "fine" and silent.</summary>
    private static void SweepOne(string dir, DateTime cutoff, IReadOnlyList<string> except, Action<string>? warn)
    {
        try
        {
            DeleteIfDue(dir, cutoff, except, warn);
        }
        catch (Runners.Files.LinkTargetLostException e)
        {
            // A folder a link in the scratch pointed at lost a file during the unlink, and the deletion stopped (E4.1 of
            // the "vibe and kimi runtimes E4" plan): the one IOException that is never "fine" — said, not swallowed.
            warn?.Invoke(e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // In use by another server, or gone already. Either is fine.
        }
    }

    /// <summary>
    /// The LAST WRITE, not the creation: Windows file tunnelling hands a recreated name its predecessor's creation time, so a
    /// directory made this minute under a name used yesterday reads as a day old — and, the other way round, a long campaign's
    /// directory looks fresh for as long as anything writes into it.
    /// </summary>
    private static void DeleteIfDue(string dir, DateTime cutoff, IReadOnlyList<string> except, Action<string>? warn)
    {
        if (Directory.GetLastWriteTimeUtc(dir) >= cutoff || Kept(dir, except))
        {
            return;
        }

        if (IsAQuestionRowScratch(dir))
        {
            // A row's budget has no upper bound, so age cannot say it is dead: it holds a lock for its whole life (D8 of
            // the "vibe reads a folder of repositories" plan), and a scratch whose lock cannot be taken is kept — the one keep-test
            // the one-shot Vibe homes use.
            Runners.Files.FolderLock.RemoveIfFree(dir, QuestionRowLaunch.LockName, Runners.Files.GitScratch.DeleteEntry, () => KimiHomesDisposed(dir, warn));
        }
        else if (KimiHomesDisposed(dir, warn))
        {
            DeleteEvenIfReadOnly(dir);
        }
    }

    /// <summary>A question row's own scratch folder (<see cref="QuestionRowLaunch.ScratchPrefix"/>), whose live owner holds a lock in it.</summary>
    private static bool IsAQuestionRowScratch(string dir) =>
        Path.GetFileName(dir).StartsWith(QuestionRowLaunch.ScratchPrefix, StringComparison.Ordinal);

    /// <summary>
    /// D19's order for a Kimi home in a due scratch (E4.4 review B1): the folder's own home and every <c>kh-*</c> child have their <c>credentials</c> junction
    /// removed by its own name, the person's folder verified, UNDER NO LIVE TREE — before anything else of the folder is deleted. The folder's last-write
    /// time cannot say a <c>kimi</c> is still running (writes deep inside a home never move it), so the per-home hold is asked, as the round's scratch and
    /// <c>ConsultantHomeSweep</c> ask it. A stop is said and the folder is KEPT this beat; the next one finishes it.
    /// </summary>
    private static bool KimiHomesDisposed(string dir, Action<string>? warn)
    {
        var stopped = false;
        Runners.Kimi.KimiHome.DisposeAllUnder(dir, said =>
        {
            stopped = true;
            warn?.Invoke($"scratch sweep: {dir} is kept this beat: {said}");
        });

        return !stopped;
    }

    /// <summary>
    /// A round's work with the roles a RULE decided not to ask for added to the ones the build
    /// itself could not.
    /// </summary>
    /// <remarks>
    /// Two different reasons a role is absent, from two different places: the conventions pass is
    /// dropped because the repository wrote no rules, and a role a person added is dropped because
    /// its prompt has no text. Both reach the caller through one list, and neither is allowed to
    /// overwrite the other — which is what a plain `new RoundWork(work, notAsked)` was doing.
    /// </remarks>
    private static RoundWork WithSkippedByRule(RoundWork built, IReadOnlyList<SkippedRole> byRule) =>
        built with { NotAsked = [.. byRule, .. built.NotAsked] };

    /// <summary>The same, for a stage where no rule skips anything.</summary>
    private static RoundWork WithNothingSkippedByRule(RoundWork built) => built;

    // ---------- the feature stage ----------

    /// <summary>
    /// The feature gate — once a whole plan of three or more epics is built, before release: the plan,
    /// the epics, the implementer's lessons, the gate's history of this work, and an outline of every
    /// changed file with the changed hunks, to the vendors ticked to review features.
    /// </summary>
    /// <remarks>
    /// A thin delegation to <see cref="FeatureStage"/>, which owns the inputs, the refs and the pack. It
    /// needs no <c>open</c>: the session is keyed by the plan and made under the engine's own claim, and
    /// the caller is recorded from this call's handshake as <c>open</c> would record it.
    /// </remarks>
    /// <param name="head">
    /// Optional, and never a choice of what is reviewed: the head reviewed is the checkout's HEAD. When a
    /// caller names one, it must resolve to that commit or the call is refused naming both — so a caller
    /// on the wrong checkout is told, rather than handed a clean review of the wrong tree (§9.30). Empty
    /// is the old call, unchanged.
    /// </param>
    public Task<string> ReviewFeatureAsync(
        string repoPath,
        string planPath,
        string baseRef,
        string epics,
        string lessons,
        bool again = false,
        string callerModel = "",
        string client = "",
        string clientVersion = "",
        string head = "",
        CancellationToken ct = default) =>
        ReviewFeatureAsync(repoPath, planPath, baseRef, epics, lessons, again, callerModel, client, clientVersion, head, string.Empty, ct);

    /// <summary>The feature gate for a call that names the plan item it is for (<see cref="WorkItems"/>); `workItem` empty is the old call.</summary>
    public Task<string> ReviewFeatureAsync(
        string repoPath,
        string planPath,
        string baseRef,
        string epics,
        string lessons,
        bool again,
        string callerModel,
        string client,
        string clientVersion,
        string head,
        string workItem,
        CancellationToken ct = default,
        string issue = "",
        string planText = "")
    {
        var (item, itemRefusal) = WorkItems.Check(workItem);
        if (itemRefusal.Length > 0)
        {
            return Task.FromResult(Error(itemRefusal));
        }

        return _feature.ReviewAsync(
            new FeatureRequest(repoPath, planPath, baseRef, epics, lessons, again,
                CallerDeclaration.From(CallerIdentity.Current(), client, clientVersion, callerModel))
            {
                Head = head,
                WorkItem = item,
                Issue = issue,
                PlanText = planText,
            },
            ct);
    }

    // ---------- resolve ----------

    /// <param name="document">
    /// Which document's review is being resolved, when the round was a document round: the same
    /// <c>documentPath</c> or <c>documentName</c> that was passed to <c>review_document</c>. Empty
    /// resolves the BRANCH's session, which is what plan and code rounds have always meant.
    /// </param>
    /// <param name="feature">
    /// Which feature review is being resolved: the same <c>issue</c> or <c>planPath</c> passed to
    /// <c>review_feature</c>. The branch is then not read.
    /// </param>
    public Task<string> ResolveAsync(
        string repoPath, string branch, string decisionsJson, string document = "", string feature = "")
    {
        if (Both(document, feature) is { Length: > 0 } both)
        {
            return Task.FromResult(Error(both));
        }

        // One mutating call per session (S4): a resolve decides the pending list a running round of
        // another call is about to replace. The body is synchronous, so the claim covers all of it.
        var at = AddressOf(repoPath, branch, document, feature);
        using var claim = SessionClaim.TryTake(_settings.DataDir, repoPath, at.Branch, at.Document, at.Feature);
        return claim is null
            ? Task.FromResult(Error(SessionClaim.Busy(branch)))
            : ResolveUnderClaim(repoPath, at, decisionsJson, NoSession(document, feature));
    }

    private Task<string> ResolveUnderClaim(
        string repoPath, SessionAddress at, string decisionsJson, string noSession)
    {
        var session = _store.Load(repoPath, at.Branch, at.Document, at.Feature);
        if (session is null)
        {
            return Task.FromResult(Error(noSession));
        }

        List<DecisionDto>? dtos;
        try
        {
            dtos = JsonSerializer.Deserialize(decisionsJson, ServerJsonContext.Default.ListDecisionDto);
        }
        catch (JsonException e)
        {
            return Task.FromResult(Error($"decisions is not valid JSON: {e.Message}"));
        }

        if (dtos is null or [])
        {
            return Task.FromResult(session.Pending.Count == 0
                ? Finish(session, [])
                : Error($"{session.Pending.Count} finding(s) await a decision — pass one per finding index"));
        }

        // Each decision keeps the NUMBER the caller made it by. The projection used to take that
        // number from the decision's position here, which is the same number only while the caller
        // resolves top to bottom — and nothing makes it.
        var decisions = new List<DecisionAt>();
        // One decision per finding. Two entries for the same index used to pass every check and
        // then disagree with themselves: the projection wrote both in order, so the LAST one won
        // silently, while RecordClosing counted both — a round with one finding closing as one
        // accepted and one rejected. (Code round, codex and gemini.)
        var decided = new HashSet<int>();
        foreach (var dto in dtos)
        {
            if (dto.Finding < 0 || dto.Finding >= session.Pending.Count)
            {
                // "this round reported 0" is a true sentence and a useless one: when there is
                // nothing pending at all, the caller is almost never holding a bad index — they are
                // holding the right findings and the WRONG session, because a document round lives
                // in its own. Say that instead of sending them to recount.
                return Task.FromResult(Error(session.Pending.Count == 0
                    ? "this session has no findings awaiting decisions. If you are resolving a "
                      + "DOCUMENT round, pass its document: a document review is its own session, "
                      + "keyed by the document rather than by the branch. A FEATURE round is keyed by its "
                      + "plan: pass the planPath as feature."
                    : $"finding index {dto.Finding} does not exist — this round reported {session.Pending.Count}"));
            }

            if (!decided.Add(dto.Finding))
            {
                return Task.FromResult(Error(
                    $"finding {dto.Finding} was decided twice in one call — pass one entry per finding index"));
            }

            var action = dto.Action.ToLowerInvariant();
            if (action is not ("accept" or "reject"))
            {
                return Task.FromResult(Error($"action '{dto.Action}' is neither accept nor reject"));
            }

            // The factory reads the finding OUT of Pending by this number, so the number and the
            // finding cannot disagree. The range was checked above for the sentence it produces;
            // this is what makes an inconsistent pair unconstructible anywhere.
            var made = action == "accept"
                ? DecisionAt.Accept(session.Pending, dto.Finding)
                : DecisionAt.Reject(session.Pending, dto.Finding, dto.Reason);
            if (made is null)
            {
                return Task.FromResult(Error($"finding index {dto.Finding} does not exist"));
            }

            decisions.Add(made);
        }

        return Task.FromResult(Finish(session, decisions));
    }

    /// <summary>
    /// A write to the projection, which is never allowed to matter.
    /// </summary>
    /// <remarks>
    /// The session files are the source of truth and the round is what somebody is waiting for. A
    /// database that is locked, full or corrupt is a line in the log, not a failed review.
    /// </remarks>
    private void Project(Action<Store.RoundsDb> write) => _projection.Write(write);

    private string Finish(PersistedSession session, List<DecisionAt> decisions)
    {
        // The state machine judges DECISIONS and has no use for the numbers they were made by; the
        // projection needs both. One projection here rather than two lists carried side by side.
        var judged = decisions.Select(d => d.Decision).ToList();
        switch (RoundMachine.Resolve(session.State, judged))
        {
            case Transition.Refused refused:
                return Error(refused.Sentence);
            case Transition.Moved moved:
                // A feature review's round-1 decisions are kept for its second round (D23): the reviewers
                // that answered are not asked again, and what was decided about their findings rides on
                // round 2's verdict. Empty for every other resolve.
                var settled = session with
                {
                    State = moved.State,
                    Pending = [],
                    Carried = FeatureSecondRound.CarriedFrom(session.State, moved.State, judged),
                    Manual = EndsTheTests(session.State, moved.State) ? ManualTests.ManualRecords.Settled(session.Manual, judged) : session.Manual,
                };
                _store.Save(settled);
                // How the caller closed this gate: how many findings it took, which it argued with
                // and why. The one thing this data is for — an accepted finding is something the
                // caller had not seen and then agreed was worth having.
                Project(db => db.RecordDecisions(
                    session.State.SessionId,
                    session.Rounds.Count == 0 ? session.State.Stage.ToString() : session.Rounds[^1].Stage,
                    session.Rounds.Count == 0 ? 0 : session.Rounds[^1].Number,
                    decisions));
                // A stage that ADVANCED says so in its own words — the stage that just completed
                // owns the sentence. It read `Done => "The code stage is complete"`, which told a
                // document review a code round had finished (§9.2 of the feature-review plan).
                // A stage that advances INTO a gate (issue #1174) names the drawing; a gate round stays in its gate.
                var instruction = moved.State.Stage != session.State.Stage
                    ? GateSentences.Entering(moved.State.Stage) is { Length: > 0 } entering ? entering + LanguageNote() + "\n\n" + GateDrawPrompt.Text : Stages.Of(session.State.Stage).CompletedSentence
                    : RoundMachine.GateOf(session.State.Stage) is not null
                        ? "Decisions recorded. " + (OwedStep(session with { State = moved.State }) is { Length: > 0 } owed ? "Fix the accepted findings in the file. " + owed : "Now " + GateSentences.FixThenShow + ".")
                        : "Decisions recorded. Apply the accepted findings, then run the review again.";
                return Json(new ResolveAnswer(moved.State.Stage.ToString(), moved.State.AwaitingResolve, decisions.Count, instruction + ManualLine(session.State, settled)),
                    ServerJsonContext.Default.ResolveAnswer);
            default:
                return Error("unexpected transition — this is a bug, report it");
        }
    }

    /// <summary>
    /// The ninth tool: another vendor's model, consulted about the LIVE working tree. What this service adds to the consultation is the step
    /// of the work it belongs to, which only the session knows (<c>PanelService.Consultations.cs</c>).
    /// </summary>
    public Task<string> ConsultAsync(string repoPath, string problem, string suspectedFiles, string consultationId, CancellationToken ct = default) =>
        ConsultAsync(new ConsultCallInput(repoPath, problem, suspectedFiles, consultationId), ct);

    /// <summary><c>cons</c> for a call that names the plan item it is for (<see cref="WorkItems"/>), written on the consultation's record; `workItem` empty is the old call.</summary>
    public Task<string> ConsultAsync(string repoPath, string problem, string suspectedFiles, string consultationId, string workItem, CancellationToken ct = default) =>
        ConsultAsync(new ConsultCallInput(repoPath, problem, suspectedFiles, consultationId) { WorkItem = workItem }, ct);

    /// <summary>Whether a consultation could be had right now — what the consultants report asks.</summary>
    public ConsultPreflight ConsultPreflight() => _consultations.Preflight();

    /// <summary>The consultation records, for the tests that read what was written.</summary>
    public ConsultationStore Consultations => _consultations.Store;

    /// <summary>
    /// The consultation sweep the constructor runs, for <see cref="ConsultationSweeper"/> to run while the
    /// server serves: without it an idle consultation read <c>open</c> until the next start.
    /// </summary>
    public int SweepConsultations() => _consultations.Sweep(ProcessLiveness.IsAlive);

    /// <summary>
    /// The product's scratch sweep (<see cref="PruneOldAnswerDirs"/>: the <c>coai-answers-*</c> and sibling directories in
    /// temp older than six hours, at most once every ten minutes per process), for <see cref="ConsultationSweeper"/>'s beat.
    /// </summary>
    /// <remarks>
    /// The round's build path was the only caller, so a crashed <c>consult</c> followed by no round left its scratch
    /// directory — and the sanitised snapshot inside it — in temp
    /// for ever (plan gate, codex, 2026-10-12). One sweep, two callers; the throttle is the same static clock, so a beat a
    /// minute after a round's build walks nothing.
    /// </remarks>
    public void SweepScratch() => PruneOldAnswerDirs(_settings.ConsultantHomesRoot, _log);

    /// <summary>
    /// The Kimi lock files of a sign-in folder that is gone or is another folder now, retired (DL7 / F15 of the "kimi and vibe on linux" plan): at server start and on every beat. Linux only — elsewhere
    /// <see cref="Runners.Kimi.KimiLockRetirement.Sweep"/> answers 0 at once — and it never throws: a key it cannot decide about is left and logged.
    /// </summary>
    public int SweepKimiLocks() => Runners.Kimi.KimiLockRetirement.Sweep(Runners.Kimi.KimiCredentialsLock.Root, note => _log.Debug("{Note}", note));

    /// <summary>
    /// The twelfth tool (S2): the question consultant — every active row answers
    /// in parallel before the person is asked. A delegation, like `consult`; what this service adds is which
    /// SESSION the question is filed under, which only it can resolve.
    /// </summary>
    public Task<string> AskConsultantsAsync(string repoPath, string question, string context, string document = "", string feature = "", CancellationToken ct = default) =>
        AskConsultantsAsync(repoPath, question, context, document, feature, string.Empty, ct);

    /// <summary><c>consask</c> for a call that names the plan item it is for (<see cref="WorkItems"/>), written on the question's record; `workItem` empty is the old call.</summary>
    public Task<string> AskConsultantsAsync(string repoPath, string question, string context, string document, string feature, string workItem, CancellationToken ct = default)
    {
        if (Both(document, feature) is { Length: > 0 } both)
        {
            return Task.FromResult(Error(both));
        }

        var (item, itemRefusal) = WorkItems.Check(workItem);

        return itemRefusal.Length > 0
            ? Task.FromResult(Error(itemRefusal))
            : _questions.AskAsync(repoPath, question, context, document, feature, SessionIdOf, ct, item);
    }

    /// <summary>The session a question's arguments name, or <c>no-session</c> — the record's reference, never a precondition.</summary>
    private string SessionIdOf(string repoPath, string branch, string document, string feature)
    {
        var at = AddressOf(repoPath, branch, document, feature);

        return _store.Load(repoPath, at.Branch, at.Document, at.Feature)?.State.SessionId ?? "no-session";
    }

    /// <summary>The question consultant's sweep, for <see cref="ConsultationSweeper"/>'s beat beside the consultations'.</summary>
    public int SweepQuestionConsults() => _questions.Sweep(ProcessLiveness.IsAlive);

    /// <summary>The question records, for the tests that read what was written.</summary>
    public QuestionConsultStore QuestionConsults => _questions.Store;

    /// <summary>
    /// The tenth tool: how a consultation ENDED, recorded by whoever knows.
    /// </summary>
    /// <remarks>
    /// Its counterpart above opens and continues one; nothing closed one until this existed, so a
    /// consultation sat at <c>open</c> until a sweep took it and nothing anywhere said whether the
    /// advice had worked. (issue #309.)
    /// </remarks>
    public Task<string> CloseConsultAsync(string repoPath, string consultationId, string outcome, string note, CancellationToken ct = default) =>
        _consultations.CloseAsync(repoPath, consultationId, outcome, note, byPerson: false, ct);

    /// <summary>The PERSON closing one from the panel, through the one-shot CLI mode.</summary>
    /// <remarks>
    /// Not subject to the caller check, deliberately: this runs on their own machine against their
    /// own data directory, which is a stronger position than another AI's rather than a weaker one.
    /// A consultation whose session has gone is exactly the one nobody else can close. (issue #309.)
    /// </remarks>
    public Task<string> CloseConsultByHandAsync(string repoPath, string consultationId, string outcome, string note, CancellationToken ct = default) =>
        _consultations.CloseAsync(repoPath, consultationId, outcome, note, byPerson: true, ct);


    // ---------- plumbing ----------

    private SessionAnswer SessionAnswerFor(PersistedSession session) => new(
        session.State.SessionId,
        session.State.Stage.ToString(),
        session.State.RoundsRunThisStage,
        session.State.AwaitingResolve,
        session.State.PlanProceeded,
        _settings.Rounds.For(session.State.Stage).Threshold,
        _settings.Rounds.For(session.State.Stage).MaxRounds,
        // Without the authors snapshot (E5.S1: its rows would cost the calling AI up to several KB of context per round, on every reply;
        // the session file and the rounds page keep it) and without the members a newer server wrote (the session-file guard, #868).
        WithoutUnknownMembers(session.Rounds.Select(round => round with { Authors = null })))
    {
        Consultations = _consultations.OpenIn(session.State.RepoPath),
        Pending = session.State.AwaitingResolve ? session.Pending : [],
        Inherited = session.State.Inherited,
        NextStep = OwedStep(session) is { Length: > 0 } owed ? owed : null,
        Gates = session.State.Declarations is { } declared && (declared.Ui || declared.Architecture)
            ? new GateStatus(declared, session.State.ArchitectureTrack, session.State.DesignTrack, NextAtTheGate(session.State))
            : null,
    };

    /// <summary>
    /// The rounds as THIS server knows them: the members a newer server wrote (<c>RoundRecord.Unknown</c>, and each reviewer row's)
    /// belong to the session file, which keeps them, and not to the answer — the extension reads only the members it was built for.
    /// </summary>
    private static IReadOnlyList<RoundRecord> WithoutUnknownMembers(IEnumerable<RoundRecord> rounds) =>
    [
        .. rounds.Select(r => r with
        {
            Unknown = null,
            ReviewerStates = [.. r.ReviewerStates.Select(v => v with { Unknown = null })],
        }),
    ];

    private static string Json<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) =>
        JsonSerializer.Serialize(value, type);

    /// <summary>
    /// A refusal, through the ONE place the wire shape is built.
    /// </summary>
    /// <remarks>
    /// <para>It used to build its own <c>ErrorAnswer</c>, and so did the other service — two
    /// boundaries for one promise. Story 2.1 made it one; story 2.2 writes the notice there, so this
    /// is a two-line wrapper in front of the instrumented point rather than a road past it.</para>
    /// <para><b>It is an instance method and takes a caller name, and neither cost a call site.</b>
    /// The logger is what says a notice was LOST — <c>Append</c> answers false for anything the disk
    /// gave, and a run where that happens otherwise looks exactly like one where it did not. The
    /// caller name becomes the notice's <c>subject</c>: the extension keys repeats on
    /// <c>(code, subject)</c>, so one <c>refused</c> code for every site would collapse every reason
    /// into a single row. The compiler fills it at each site, so nothing below changed.</para>
    /// </remarks>
    private string Error(string sentence, [CallerMemberName] string from = "") =>
        Refusal.Answer(sentence, _noticing, from);
}
