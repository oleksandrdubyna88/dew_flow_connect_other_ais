using System.Reflection;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CoaiMcp;

/// <summary>
/// <c>coai-mcp</c> — the MCP half of ConnectOtherAIs.
/// </summary>
/// <remarks>
/// <para>An MCP client (Claude Code, and others) starts this as its own child process and speaks
/// JSON-RPC to it over stdio. <b>stdout carries the protocol</b>: one stray line on it corrupts
/// the stream, and the failure looks like a protocol bug rather than a logging one — so every
/// diagnostic goes to stderr, and nothing here ever writes to stdout except the transport and
/// <c>--help</c>. That is also why the server is built by hand rather than on the SDK's generic
/// host, whose default logging goes to stdout (measured in creds, 2026-08-27).</para>
/// </remarks>
internal static class Program
{
    /// <summary>
    /// What this program calls itself — defined where the code that READS its stderr can see it.
    /// </summary>
    /// <remarks>
    /// It was a private constant here, so the tag in front of every note this process writes was
    /// unknowable to <c>BoundedScheduler</c>, which reads that stream to explain a failure. Two
    /// things needed it on 2026-09-08: anchoring a progress recogniser, and knowing which lines are
    /// OURS and therefore worth quoting whole. See <see cref="Runners.Reviewers.ShimNotes"/>.
    /// </remarks>
    private const string AppName = Runners.Reviewers.ShimNotes.AppName;

    /// <summary>The server's own identity; the CLIENT config key is `coai`, and that shorter
    /// name is what prefixes the tools (`mcp__coai__review_plan`).</summary>
    private const string ServerName = "connect-other-ais";

    internal static void Note(string message) =>
        Console.Error.WriteLine($"{Runners.Reviewers.ShimNotes.Prefix}{message}");

    /// <summary>What this process was started to do, before any of it happens.</summary>
    internal enum Startup
    {
        /// <summary>Print the help and leave.</summary>
        Help,

        /// <summary>Print the version and leave.</summary>
        /// <remarks>
        /// It exists because the EXTENSION could not tell what it had installed. The panel used to
        /// remember the number it downloaded, in `globalState` — which VS Code shares between a
        /// local window and a remote one while the binary itself is per side. Measured 2026-09-03:
        /// a WSL side running 0.12.1 was told by its own panel that 0.12.2 was installed and that
        /// there was nothing to update. A binary that can state its own version ends that class of
        /// question: the panel asks the file it is about to describe.
        /// </remarks>
        Version,

        /// <summary>
        /// Answers one agy <c>PreToolUse</c> hook call: the payload on stdin, allow <c>view_file</c> or <c>read_file</c> (agy 1.5.9's name for it) or deny, on stdout.
        /// </summary>
        /// <remarks>agy starts it, through the read-only folder's script, for every tool call an agy launch makes — so it
        /// reads no settings, opens no vault and writes no log.</remarks>
        AgyHook,

        /// <summary>
        /// Answers one Claude Code <c>PreToolUse</c> hook call of <c>AskUserQuestion</c> (epoch 4 E1): the payload on stdin, one JSON object on stdout or nothing, exit 0 always.
        /// </summary>
        /// <remarks>Claude Code starts it from the project folder. It FAILS OPEN — every fault is an empty stdout and exit 0, so the person gets the native widget — and it has its own rule for
        /// a missing named data root (<c>Hooks.AskHookMode</c>: nothing printed, exit 0), not the writers' 74.</remarks>
        AskHook,

        /// <summary>Sends the pairs a person kept. The only mode that leaves this machine.</summary>
        UploadPairs,

        /// <summary>Clears every send refusal, so a repaired normaliser can offer them again.</summary>
        RequeueRefused,

        /// <summary>The collected pairs, for the review page to render.</summary>
        Pairs,

        /// <summary>A batch of keep/drop decisions, file-in as `--findings-many` takes its keys.</summary>
        PairsKeep,

        /// <summary>Keeps AND comments, in one write — `Collecting.PairsDecideMode`.</summary>
        PairsDecide,

        /// <summary>One pair's method as it really was, at both commits — a VIEW for the page, never a payload.</summary>
        /// <remarks>
        /// The collector computes the real text and throws it away; nothing stores it, and nothing
        /// should. So the page asks for it per opened row, and this mode re-runs the collector's own
        /// locate over the same two commits and answers on stdout, writing nothing. Every way the
        /// repository can have changed since — a commit pruned, a file gone, a checkout deleted — is
        /// an ANSWER naming which, never an exit code. (Story 2.3 of the review-page plan.)
        /// </remarks>
        RealMethod,

        /// <summary>One pair's FILE as it was at the commit the reviewers read — a VIEW for the page, never a payload.</summary>
        /// <remarks>
        /// The review page offers <i>Open at &lt;sha&gt;</i>; the extension spawns no git of its own, so
        /// the read is this mode: <c>git show &lt;sha&gt;:&lt;path&gt;</c> against the object database,
        /// which is what makes an orphaned commit — 55.7 % of recorded heads — still readable. Every
        /// coordinate comes from the row the id names; nothing on argv can redirect it. (Story 3.1 of
        /// the review-page plan.)
        /// </remarks>
        FileAt,

        /// <summary>
        /// The whole repository at the commit the reviewers read, checked out where a person can open
        /// it. Same door as <see cref="FileAt"/> and the same rule about coordinates; what differs is
        /// that this one CREATES something durable, which is why it is capped and never evicts.
        /// (Story 3.2a of the review-page plan.)
        /// </summary>
        TreeAt,

        /// <summary>
        /// Every review tree this machine holds, and giving one back. Not a one-PAIR mode: they
        /// take no <c>--id</c>, because a tree outlives the row that made it. (Story 3.2b.)
        /// </summary>
        Trees,

        /// <summary>One tree, by OUR name for it, and never by a path. (Story 3.2b.)</summary>
        TreeRemove,

        /// <summary>An argument this binary does not take.</summary>
        Usage,

        /// <summary>Speak the protocol.</summary>
        Serve,

        /// <summary>
        /// Ask one local model one question and print the answer — the reviewer "CLI" for an engine
        /// that has none.
        /// </summary>
        /// <remarks>
        /// A mode rather than a second binary: the release publishes one file per platform, and a
        /// reviewer that needed a companion executable beside it would be a reviewer that breaks the
        /// moment somebody copies the one they were told to install.
        /// </remarks>
        AskLocal,

        /// <summary>One review, sent to a Team server instead of a CLI on this machine.</summary>
        AskRemote,

        /// <summary>
        /// One review, sent to a hosted OpenAI-compatible API with a key from the environment — the
        /// reviewer "CLI" for a vendor that has none. Story S1.2 of the "feature review" plan.
        /// </summary>
        AskApi,

        /// <summary>
        /// One turn of an ACP agent (Kimi Code over <c>kimi acp</c>), this process the client that refuses every
        /// write and bounds every read — D15 of the "vibe and kimi runtimes" plan. See <see cref="Acp.AskAcpMode"/>.
        /// </summary>
        AskAcp,

        /// <summary>
        /// The card's *Clear the stuck Kimi marker*: reads ONE survivor marker under the Kimi lock root and deletes it only when every process it names is gone — never ends a process.
        /// See <see cref="Acp.KimiClearMarkerMode"/> (DL9, S-K18).
        /// </summary>
        KimiClearMarker,

        /// <summary>
        /// The host's facts in one JSON line — host kind, kernel banner, each runtime's admission answer, the keyring-session facts as recorded facts — read-only, no home, no lock, no network, no data folder.
        /// See <see cref="HostFactsMode"/>.
        /// </summary>
        HostFacts,

        /// <summary>
        /// The Claude mod's band, in one JSON object: <c>{phrases[], consultations[], failures[]}</c>, read from the local data folder — read-only, never makes the data directory.
        /// See <see cref="BandJsonMode"/> (v2 E3.S4).
        /// </summary>
        BandJson,

        /// <summary>
        /// Every prompt coai sends to another model, in one JSON object: shipped text, effective text, override, editable, sizes — read from the data folder's <c>prompts/</c>, read-only, never makes the data directory.
        /// See <see cref="PromptsJsonMode"/> (epoch 4 E4 s2).
        /// </summary>
        PromptsJson,

        /// <summary>
        /// Every text coai gives to the main AI (server instructions, tool descriptions, the cons prompt, the roles hook text, the codex block), in one JSON object — read-only, never makes the data directory.
        /// See <see cref="CommandsJsonMode"/> (epoch 4 E4 s2).
        /// </summary>
        CommandsJson,

        /// <summary>
        /// What each item of a plan cost the gate and the consultants, in one JSON object: <c>--plan-report &lt;feature-dir&gt; --json</c>, read from the rounds database — read-only, never makes the data directory.
        /// See <see cref="PlanReportMode"/> (v2 E3.S8).
        /// </summary>
        PlanReport,

        /// <summary>
        /// The whole tree of a plan with the status, the counts and the report of each item, in one JSON object: <c>--plan-tree &lt;feature-dir&gt; --json</c> — reads the working tree and the rounds database read-only, never makes the data directory.
        /// See <see cref="PlanTreeMode"/> (v2 epoch 4 E5 s1).
        /// </summary>
        PlanTree,

        /// <summary>
        /// A work plan (the YAML folder tree of <c>shared/work-method.md</c>) checked against the work-plan contract, in one JSON object: <c>--validate-work &lt;feature-dir&gt;</c> — reads the working tree, never makes the data directory.
        /// See <see cref="ValidateWorkMode"/> (epoch 3 E1 s2).
        /// </summary>
        ValidateWork,

        /// <summary>
        /// The roles table in one JSON object (<c>--format json</c>; the retired <c>--format claude-hook</c> prints nothing) — read-only, never makes the data directory.
        /// See <see cref="Roles.RolesMode"/> (v2 E3.S7).
        /// </summary>
        Roles,

        /// <summary>
        /// The path of coai's local copy of the shared conventions on stdout — <c>--conventions-path</c>; exit 1 and the reason on stderr when there is
        /// none. Reads the copy only, never fetches. See <see cref="Conventions.ConventionsAnswer"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c>. Exit 0 a path, 1 no copy, 65 any argument — never 64.</remarks>
        ConventionsPath,

        /// <summary>
        /// Finds claude, codex and agy on this side and writes the <c>coai</c> MCP entry through each one's own command — a backup first, nothing changed when it is already right — and prints ONE JSON object.
        /// See <see cref="Install.SetupClientsMode"/> (v2 E3.S6). Not a writer of the data directory: its state is <c>~/.local/state/coai</c>.
        /// </summary>
        SetupClients,

        /// <summary>The same engine as <see cref="SetupClients"/> under the name the install line uses (v2 E3.S6; <c>--shared</c> is epoch 2).</summary>
        Install,

        /// <summary>
        /// The measurement behind a vendor dialect: the vault read the product's way, <c>GET /models</c>,
        /// and the S0.5 request matrix, printed as an allowlist of fields.
        /// </summary>
        ProbeApi,

        /// <summary>
        /// Print the rounds database as JSON and leave.
        /// </summary>
        /// <remarks>
        /// For the panel, which owns no SQLite of its own and should not have to: the alternative
        /// was a WebAssembly build in the VSIX or a native module per platform, to ask questions of
        /// a file this binary already writes and whose schema it owns. A read-only mode costs
        /// nothing and keeps every query beside its table.
        /// </remarks>
        Log,

        /// <summary>
        /// Print every provider's health as JSON and leave — what the `providers` tool answers.
        /// </summary>
        /// <remarks>
        /// For the PANEL, which badges a reviewer this server cannot run. It reads this the same way
        /// it already reads <c>--log</c>, and the alternative — deciding availability again in
        /// TypeScript — is the second copy of a decision this repository has twice paid for.
        /// </remarks>
        Providers,

        /// <summary>
        /// Record how a consultation ended, for the panel, and leave — what `close_consult` does.
        /// </summary>
        /// <remarks>
        /// The panel has no other way to ask: it never speaks MCP to this binary, only these modes.
        /// Without it the close control on a consultation card is a button with nothing behind it.
        /// (issue #309, named on the plan round.)
        /// </remarks>
        CloseConsult,

        /// <summary>
        /// Print, per caller kind, the consultant it resolves to and what is known of it — and write the same answer
        /// to <c>consultations/health/consultants.json</c>. See <see cref="Server.ConsultantsReadMode"/>.
        /// </summary>
        Consultants,

        /// <summary>
        /// One real, paid turn of a caller kind's consultant in a scratch repository, and one JSON document saying what
        /// came of it. See <see cref="Server.ConsultantCheckMode"/>.
        /// </summary>
        CheckConsultant,

        /// <summary>
        /// The capabilities this build has, as JSON, so the extension sends a catalog field only when it is listed.
        /// See <see cref="Server.FeaturesMode"/>.
        /// </summary>
        Features,

        /// <summary>The gate files of this data folder for the sidebar (issue #1174). See <see cref="Server.Gates.GatesMode.List"/>.</summary>
        GatesJson,

        /// <summary>A person's choice at a gate (issue #1174): 0 recorded, 65 a bad request, 75 stale. See <see cref="Server.Gates.GatesMode.Choose"/>.</summary>
        GateChoose,

        /// <summary>The same with screenshots in the note (issue #1255). See <see cref="Server.Gates.GatesMode.ChooseWithImages"/>.</summary>
        GateChooseImages,

        /// <summary>The stored page of a gate file, for a window on another side (issue #1217). See <see cref="Server.Gates.GatesMode.Page"/>.</summary>
        GatePage,

        /// <summary>A round of manual tests for its page (issue #1264). See <see cref="Server.ManualTests.ManualTestsMode.Json"/>.</summary>
        ManualTestsJson,

        /// <summary>What the person answered to a round of manual tests. See <see cref="Server.ManualTests.ManualTestsMode.Answer"/>.</summary>
        ManualTestsAnswer,

        /// <summary>One picture of a sent round of manual tests. See <see cref="Server.ManualTests.ManualTestsMode.Image"/>.</summary>
        ManualTestsImage,

        /// <summary>
        /// ONE paid check of a catalog row read on stdin — the consultant's check, of any row. See
        /// <see cref="Server.ConsultantCheckMode.AnswerModelAsync"/>.
        /// </summary>
        CheckModel,

        /// <summary>
        /// Print ONE round's findings as JSON and leave — what an opened row of the log asks for.
        /// </summary>
        /// <remarks>
        /// It exists so the LIST does not have to carry them. Measured before it was written:
        /// <c>--log</c> answered 3.83 MB, of which 3.78 MB was findings for rounds nobody had
        /// opened.
        /// </remarks>
        Findings,
        FindingsMany,

        /// <summary>
        /// Print the accepted findings as corpus material, with the funnel that produced them.
        /// </summary>
        /// <remarks>
        /// <para>The same reasoning as <see cref="Log"/> — the panel owns no SQLite — for a different
        /// question. <c>--log</c> answers "what happened in this round"; this answers "which defects
        /// are worth keeping", which filters on things the log has no opinion about.</para>
        /// <para>It MIGRATES before it reads, unlike the other read-only modes, because it is the
        /// first thing that asks for the collector's columns and a person may well run it before the
        /// server has opened the database with a build that has them.</para>
        /// </remarks>
        Bugs,

        /// <summary>
        /// Read methods out of source and rewrite them so nothing of this project is left in them.
        /// </summary>
        /// <remarks>
        /// <para>A MODE rather than the sidecar it was first planned as. The release publishes one
        /// file per platform, and a companion executable beside it is one somebody eventually copies
        /// without — the reasoning that already made <see cref="AskLocal"/> a mode. tree-sitter
        /// reaches its grammars by P/Invoke, which Native AOT carries without complaint, so a second
        /// binary would have bought a second release line and nothing else.</para>
        /// <para>Files in, files out, and batched: a method's source is too big for an argument and
        /// the answers are bigger, and the cost here is the process rather than the parse.</para>
        /// </remarks>
        Normalize,

        /// <summary>
        /// Print one file's body-free outline and leave — the feature review's reader, run by hand.
        /// </summary>
        /// <remarks>
        /// For measurement and debugging (plan §4.7): the budget of the feature review was calibrated
        /// by running exactly this over three shipped features (plan §6, S0.2). The feature stage
        /// itself calls the outliner in-process; this is the same code behind a door a person can use.
        /// </remarks>
        Outline,

        /// <summary>Decide what became of every unprocessed candidate, and write it down.</summary>
        /// <remarks>
        /// The half that makes the rest real: a classifier that never persists leaves every
        /// candidate unprocessed in the shipped product however well it classifies.
        /// </remarks>
        Collect,

        /// <summary>
        /// Rounds per vendor row over the trailing 5 h / 24 h / 7 d, by stage, from the rounds database —
        /// the local counter the Spending tab reads.
        /// </summary>
        /// <remarks>
        /// Its own <c>args[0]</c> for the reason <c>--findings-many</c> is: a flag on <c>--log</c> would
        /// be accepted by an older binary and answered with a log, and the extension would draw a count
        /// of nought where it should say the server is too old. See <see cref="Server.RoundCountsMode"/>.
        /// </remarks>
        RoundCounts,

        /// <summary>
        /// The same counter over THIS side's rounds database and the snapshots the other side's coai-mcp wrote, as one population keyed by
        /// <c>round_key</c>.
        /// </summary>
        /// <remarks>
        /// Its own <c>args[0]</c> for the reason <c>--round-counts</c> is: a server too old for it must answer 64 so the extension falls back to
        /// the single-store counter, and a flag on <c>--round-counts</c> would be accepted by that older binary and answered with ONE store's count.
        /// See <see cref="Server.RoundCountsMergedMode"/>.
        /// </remarks>
        RoundCountsMerged,

        /// <summary>How often each stop of the map of the gates ran (issue #1274). See <see cref="Server.GateCountsMode"/>.</summary>
        GateCounts,

        /// <summary>
        /// Who wrote the code a round reviewed, and what the reviewers found, as additive sums over the rounds database
        /// — read-only, one document of JSON or a table.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c> for the reason <c>--round-counts</c> is. See <see cref="Server.RoundAuthorsMode"/>.</remarks>
        RoundAuthors,

        /// <summary>
        /// Gives every settled plan or code round the authors and the size the live path would have written, from what is on disk — one run per side, over
        /// that side's own store, behind a verified backup and a dry run (E7). See <see cref="Server.BackfillAuthorsMode"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c> and a WRITER mode: a named data folder that is missing is refused before it runs.</remarks>
        BackfillAuthors,

        /// <summary>
        /// One verified backup of this side's data folder to the backup folder a person chose: a supervised run, the same detached,
        /// the two presses that start or adopt a series, and the worker the supervisor starts. See <see cref="Server.BackupMode"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c> and a WRITER mode: a named data folder that is missing is refused before it runs. Never exits 64.</remarks>
        Backup,

        /// <summary>The schedule, the folder, the home, whether a backup is due, the last success and attempt, and a live or interrupted run — from local files only. See <see cref="Server.BackupStatusMode"/>. Read-only; never exits 64.</summary>
        BackupStatus,

        /// <summary>Restores a restore point of a backup home into a new folder, lists the points, or only verifies one. See <see cref="Server.BackupRestoreMode"/>. Never reaches the data folder; never exits 64.</summary>
        BackupRestore,

        /// <summary>
        /// The v2 data migration of this side's data folder: held sessions leave their hold, open cards are withdrawn and archived, the cadence and question
        /// phase stores and the removed settings keys move to an archive (E1.S4). Without <c>--apply</c> it is a dry run that creates nothing. See
        /// <see cref="Server.Migrations.MigrateV2Mode"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c> and a WRITER mode: a named data folder that is missing is refused before it runs. Never exits 64.</remarks>
        MigrateV2,

        /// <summary>
        /// The detached runner of one external-role job: <c>--role-run &lt;jobId&gt; [--data-dir &lt;folder&gt;]</c> takes the job's lease, runs the role's work and writes its result (epoch 3 E1 s1). Started by a role start
        /// through <see cref="Runners.Detach.DetachedLauncher"/>, never by a person; speaks no JSON-RPC and prints nothing on stdout. See <see cref="Server.RoleJobs.RoleRunMode"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c> and a WRITER mode: a named data folder that is missing is refused before it runs (74). An unknown job is 65, never 64.</remarks>
        RoleRun,

        /// <summary>
        /// How much of what a BA job wrote the orchestrator changed: <c>--role-delta &lt;jobId&gt; --at &lt;commit&gt;</c>, in one JSON object — read-only, never makes the data directory (epoch 3 E1 s4). See <see cref="RoleDeltaMode"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c>. Exit 0 measured, 65 a wrong argument or no such job or commit, 74 a read that fails — never 64.</remarks>
        RoleDelta,

        /// <summary>
        /// The claude key pool of this device: <c>--keys list|add|import|relabel|disable|enable|remove|scan|sync</c> (epoch 3 E2 s7, KEY_POOL_SPEC.md). A key text is ONE line on stdin, never an argument; the answers carry no text.
        /// See <see cref="Server.Keys.KeysMode"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c> and a WRITER mode: a named data folder that is missing is refused before it runs (74). Exit 0, 65 wrong arguments or data, 74 the store cannot be used, 75 the pool is busy — never 64.</remarks>
        Keys,

        /// <summary>
        /// The checks a coder job would run in a repository, as ONE JSON object: <c>--validate-toolchain &lt;repo&gt; [--base &lt;sha&gt;] [--head &lt;sha&gt;]</c> (epoch 3 E4 s7). Read-only: git reads of the objects, no step, no working tree, no data directory. See <see cref="ValidateToolchainMode"/>.
        /// </summary>
        /// <remarks>Its own <c>args[0]</c>. Exit 0 resolved, 1 not_configured or toolchain_refused, 65 a wrong argument or a repository or commit that is not there, 74 git did not answer — never 64.</remarks>
        ValidateToolchain,
    }

    /// <summary>
    /// The modes a PERSON starts that write under the data directory (the "names and a missing root" plan, story
    /// 3.1): the paid checks through their lock, <c>--probe-api</c> through its usage line, <c>--consultants</c> through its
    /// survey file (<c>consultations/health/consultants.json</c> — the extension guards its own launch, but a terminal or an
    /// older extension made the folder; the code round's own review), and the rest through
    /// <c>RoundsDb.Open</c>. Each stops before it starts while the NAMED data root is confirmed absent —
    /// <c>AWriterModeRefusesAMissingNamedRootTests</c> runs every one. Measured and NOT here: <c>--close-consult</c> (finds no
    /// record under a missing root and refuses, 65) and <c>--tree-remove</c> (the review root, never the data directory) —
    /// <c>AReaderModeNeverMakesTheDataDirectoryTests</c> pins both.
    /// </summary>
    internal static readonly IReadOnlySet<Startup> WriterModes = new HashSet<Startup>
    {
        Startup.CheckConsultant, Startup.CheckModel, Startup.Collect, Startup.PairsKeep, Startup.PairsDecide,
        Startup.UploadPairs, Startup.RequeueRefused, Startup.ProbeApi, Startup.Consultants, Startup.BackfillAuthors, Startup.Backup, Startup.MigrateV2, Startup.RoleRun, Startup.Keys,
    };

    /// <summary>Why <paramref name="startup"/> may not run here — empty when it may (not a writer, or its root is there).</summary>
    internal static string MissingRootRefusal(Startup startup, Func<string, string?> env, Func<string, FileAttributes> attributesOf) =>
        WriterModes.Contains(startup) && Server.PanelSettings.NamedRootMissing(env, attributesOf) is { Length: > 0 } missing
            ? missing + Server.PanelSettings.WriterCure
            : string.Empty;

    /// <summary>Every first argument this binary knows, and the mode it starts: one table for <see cref="Classify"/>, not a switch of 68 arms. <c>--help</c> names each one (<c>TheHelpNamesEveryModeTests</c>).</summary>
    internal static readonly IReadOnlyDictionary<string, Startup> Modes = new Dictionary<string, Startup>(StringComparer.Ordinal)
    {
        { "--help", Startup.Help },
        { "-h", Startup.Help },
        { "help", Startup.Help },
        { "--version", Startup.Version },
        { "-v", Startup.Version },
        { "version", Startup.Version },
        { "--ask-local", Startup.AskLocal },
        { "--ask-remote", Startup.AskRemote },
        { Runners.Reviewers.AntigravityReadOnly.HookArgument, Startup.AgyHook },
        { Hooks.AskHookMode.Argument, Startup.AskHook },
        { "--ask-api", Startup.AskApi },
        { "--ask-acp", Startup.AskAcp },
        { "--kimi-clear-marker", Startup.KimiClearMarker },
        { "--host-facts", Startup.HostFacts },
        { "--band-json", Startup.BandJson },
        { "--prompts-json", Startup.PromptsJson },
        { "--commands-json", Startup.CommandsJson },
        { "--plan-report", Startup.PlanReport },
        { "--plan-tree", Startup.PlanTree },
        { "--validate-work", Startup.ValidateWork },
        { "--roles", Startup.Roles },
        { "--conventions-path", Startup.ConventionsPath },
        { "--setup-clients", Startup.SetupClients },
        { "--install", Startup.Install },
        { "--probe-api", Startup.ProbeApi },
        { "--log", Startup.Log },
        { "--round-counts", Startup.RoundCounts },
        { "--round-counts-merged", Startup.RoundCountsMerged },
        { Server.GateCountsMode.Mode, Startup.GateCounts },
        { "--round-authors", Startup.RoundAuthors },
        { "--backfill-authors", Startup.BackfillAuthors },
        { "--backup", Startup.Backup },
        { "--backup-status", Startup.BackupStatus },
        { "--backup-restore", Startup.BackupRestore },
        { "--findings", Startup.Findings },
        { "--findings-many", Startup.FindingsMany },
        { "--bugs-json", Startup.Bugs },
        { "--normalize", Startup.Normalize },
        { "--outline", Startup.Outline },
        { "--collect-bugs", Startup.Collect },
        { "--pairs-json", Startup.Pairs },
        { "--pairs-keep", Startup.PairsKeep },
        { "--pairs-decide", Startup.PairsDecide },
        { "--real-method", Startup.RealMethod },
        { "--file-at", Startup.FileAt },
        { "--tree-at", Startup.TreeAt },
        { "--trees", Startup.Trees },
        { "--tree-remove", Startup.TreeRemove },
        { "--upload-pairs", Startup.UploadPairs },
        { "--requeue-refused", Startup.RequeueRefused },
        { "--providers", Startup.Providers },
        { "--close-consult", Startup.CloseConsult },
        { "--consultants", Startup.Consultants },
        { "--check-consultant", Startup.CheckConsultant },
        { "--features", Startup.Features },
        { "--gates-json", Startup.GatesJson },
        { "--gate-choose", Startup.GateChoose },
        { "--gate-choose-images", Startup.GateChooseImages },
        { "--gate-page", Startup.GatePage },
        { "--manual-tests-json", Startup.ManualTestsJson },
        { "--manual-tests-answer", Startup.ManualTestsAnswer },
        { "--manual-tests-image", Startup.ManualTestsImage },
        { "--check-model", Startup.CheckModel },
        { "--migrate-v2", Startup.MigrateV2 },
        { "--role-run", Startup.RoleRun },
        { "--role-delta", Startup.RoleDelta },
        { "--keys", Startup.Keys },
        { "--validate-toolchain", Startup.ValidateToolchain },
    };

    /// <summary>Which mode this invocation is. Pure, so it is a unit test.</summary>
    internal static Startup Classify(string[] args) =>
        args.Length == 0 ? Startup.Serve : Modes.GetValueOrDefault(args[0], Startup.Usage);

    /// <summary>
    /// Every mode, under the one catch that stops an exception leaving this process through the runtime.
    /// </summary>
    /// <remarks>
    /// The runtime's own report is unredacted and goes to stderr, which an MCP client keeps as this
    /// server's log. <c>ServeAsync</c> has the first layer, where a logger exists; this is the second,
    /// for a throw before there is one. (Story 3.2; <see cref="HostCrash.Unlogged"/> says the rest.)
    /// </remarks>
    private static async Task<int> Main(string[] args)
    {
        try
        {
            return await RunAsync(args);
        }
        catch (Exception crash)
        {
            return HostCrash.Unlogged(crash, Console.Error, HostCrash.Redacted);
        }
    }

    /// <summary>The gates' one-shot modes: the list, the choice and the page (0; 65 a bad request; 74 the folder or the page cannot be read, or the pictures cannot be written; 75 stale; never 64). A sentence goes to stderr.</summary>
    private static int Gates(Startup startup, string[] args)
    {
        // First of all: the notices below, like the settings, read the data folder of this process.
        var (rest, ofClaude, refusal) = Server.Gates.GatesMode.Folder(args[1..], Environment.GetEnvironmentVariable);
        if (refusal.Length > 0)
        {
            Note(refusal);
            return Server.Gates.GatesMode.NotRead;
        }

        if (startup == Startup.GatePage)
        {
            using var page = Console.OpenStandardOutput();
            return Server.Gates.GatesMode.Page(rest, Environment.GetEnvironmentVariable, page, Note);
        }

        var notices = MigrationNotices(Environment.GetEnvironmentVariable, NoticeWriter.Shared, Serilog.Core.Logger.None, RunIds.New());

        // One JSON object on stdout; the list turns a pick that cannot finish any more to waiting on the way, with its notice.
        return startup switch
        {
            Startup.GatesJson => Server.Gates.GatesMode.List(
                ofClaude, rest.Contains(Server.Gates.GatesMode.HistoryFlag), Environment.GetEnvironmentVariable, Console.Out, TimeProvider.System, notices),
            Startup.ManualTestsJson => Server.ManualTests.ManualTestsMode.Json(rest, Environment.GetEnvironmentVariable, Console.Out, Note),
            Startup.ManualTestsImage => Server.ManualTests.ManualTestsMode.Image(rest, Environment.GetEnvironmentVariable, Console.Out, Note),
            Startup.ManualTestsAnswer => Server.ManualTests.ManualTestsMode.Answer(
                rest, Environment.GetEnvironmentVariable, Console.OpenStandardInput, Console.Out, Note, TimeProvider.System),
            Startup.GateChooseImages => Server.Gates.GatesMode.ChooseWithImages(
                rest, Environment.GetEnvironmentVariable, Console.OpenStandardInput, Console.Out, Note, TimeProvider.System, notices),
            _ => Server.Gates.GatesMode.Choose(rest, Environment.GetEnvironmentVariable, Console.OpenStandardInput, Console.Out, Note, TimeProvider.System, notices),
        };
    }

    internal static async Task<int> RunAsync(string[] args)
    {
        var startup = Classify(args);
        if (MissingRootRefusal(startup, Environment.GetEnvironmentVariable, File.GetAttributes) is { Length: > 0 } refused)
        {
            Note(refused);
            return 74; // EX_IOERR — the extension words 74 as "could not use its data directory"
        }

        switch (startup)
        {
            case Startup.Help:
                // `--help` on stdout: a person running this by hand is not speaking the protocol.
                Console.Out.WriteLine(HelpText);
                return 0;

            case Startup.Version:
                // Same sanction as `--help`, and for the same reason: this mode never speaks the
                // protocol, so stdout is a person's terminal. One line, parseable by a machine.
                Console.Out.WriteLine($"{AppName} {VersionText}");
                return 0;

            case Startup.Usage:
                Note($"unknown argument '{args[0]}' — this binary takes none; an MCP client speaks to it over stdin.");
                return 64; // EX_USAGE

            case Startup.AskLocal:
                return await AskLocalAsync(args);

            case Startup.AskRemote:
                return await AskRemote.RunAsync(Flags(args), Note, Console.Out);

            case Startup.AgyHook:
                // Started by agy from the folder of hooks.json: the guard's own file there says whether this is a coder's guard (epoch 3 E3 s6 t2); without one it is the read-only handler of the consultants, as it was.
                return Runners.Reviewers.AntigravityCoderGuard.RunHook(Console.In, Console.Out, Directory.GetCurrentDirectory());

            case Startup.AskHook:
                // Started by Claude Code from the project folder, the payload on stdin. SIGTERM and SIGINT reach the deadline's token, so the rows' process trees are killed before this ends.
                // Every road, also one that fails before the mode starts, ends with exit 0: the mode owns the catch, so Main's crash exit (70) is never reached from here.
                // The handler names the data folder on its command line: Claude Code starts a hook without the environment of the MCP entry (issue #1206).
                return await Hooks.AskHookMode.StartAsync(
                    Note, Console.OpenStandardInput, () => Console.Out, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory, TimeProvider.System, Hooks.AskHookMode.ProcessAge,
                    prepare: () => Install.DataFolder.FromArgs(args)?.IntoThisProcess());

            case Startup.AskApi:
                // The key is read from THIS process's environment inside the mode, never from argv.
                return await Api.AskApiMode.RunAsync(args, Note, Console.Out, Environment.GetEnvironmentVariable);

            case Startup.AskAcp:
                // The prompt is stdin to its end — the launcher closes it after writing — and the agent is this
                // process's own child, started only after the prompt is whole.
                // SIGTERM and SIGINT reach the shim's token (S-K16): its own finally ends the agent's tree, which the runtime's default exit on a signal would skip. This process is also the
                // child subreaper of that tree (DL9) — the first thing the mode does.
                using (var stopping = new CancellationTokenSource())
                using (Runners.Processes.StopSignals.Into(stopping))
                {
                    return await Acp.AskAcpMode.RunAsync(args, Console.In, Note, Console.Out, Runners.Processes.LinuxSubreaper.Become, ct: stopping.Token);
                }

            case Startup.KimiClearMarker:
                return await Acp.KimiClearMarkerMode.RunAsync(args, Note, Console.Out);

            case Startup.HostFacts:
                // One line on stdout, read-only (no home, lock, network or data folder), exit 0 — never 64.
                return HostFactsMode.Run(Console.Out);

            case Startup.BandJson:
                // One object on stdout, read-only, exit 0; a wrong argument is 65, never 64.
                return BandJsonMode.Run(args, Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System);

            case Startup.PromptsJson:
                // One object on stdout, read-only, exit 0; a wrong argument is 65, never 64.
                return PromptsJsonMode.Run(args, Environment.GetEnvironmentVariable, Console.Out, Note);

            case Startup.CommandsJson:
                // One object on stdout, read-only, exit 0; a wrong argument is 65, never 64.
                return CommandsJsonMode.Run(args, Environment.GetEnvironmentVariable, Console.Out, Note);

            case Startup.PlanReport:
                // One object on stdout, read-only, exit 0; a wrong argument or a folder outside a checkout is 65, never 64.
                return PlanReportMode.Run(args, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Note);

            case Startup.PlanTree:
                // One object on stdout, read-only, exit 0 (also for a plan with errors: they are in the answer); a wrong argument, a folder with no feature.yaml or one outside a checkout is 65, a read the disk refuses 74, never 64.
                return PlanTreeMode.Run(args, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Note);

            case Startup.ValidateWork:
                // One object on stdout, read-only, exit 0 valid or 1 invalid; a wrong argument or a folder with no feature.yaml is 65, a read the disk refuses 74, never 64.
                return ValidateWorkMode.Run(args, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Note);

            case Startup.Roles:
                // One object on stdout, read-only, exit 0; a wrong argument is 65, never 64. A hook calls this, so nothing here may take a session down.
                return Roles.RolesMode.Run(args[1..], Environment.GetEnvironmentVariable, Console.Out, Note);

            case Startup.ConventionsPath:
                // The path on stdout, exit 0; no copy is 1 with the reason on stderr; an argument is 65, never 64.
                return await Conventions.ConventionsAnswer.RunAsync(
                    args[1..],
                    Conventions.ConventionsCopy.For(Server.SettingsFile.DataDirFrom(Environment.GetEnvironmentVariable).Path, new Runners.Processes.ProcessLauncher(), Serilog.Core.Logger.None),
                    Console.Out, Note);

            case Startup.SetupClients:
            case Startup.Install:
                // One object on stdout; a bad argument is 65, never 64. The state folder is the installer's own — the data directory is never opened.
                return await Install.SetupClientsMode.RunAsync(
                    startup == Startup.Install ? "install" : "setup-clients", args[1..], Install.SetupDependencies.ForThisProcess(VersionText), Console.Out, Note);

            case Startup.ProbeApi:
                // The vault is read the way `--providers` reads it: `creds config`, the one child this
                // mode ever starts. Every HTTP call it then makes is in-process, under its own timeout.
                return await Api.ProbeApiMode.RunAsync(
                    args, Note, Console.Out, Environment.GetEnvironmentVariable, new Runners.Processes.ProcessLauncher());

            case Startup.Log:
                return LogJson(args);

            case Startup.RoundCounts:
                // The clock is the system's here and a `--now` in a test; the data directory is
                // resolved exactly as `--log` resolves it, and the read is read-only.
                return Server.RoundCountsMode.Run(args, Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System);

            case Startup.GateCounts:
                return Server.GateCountsMode.Run(args, Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System);

            case Startup.RoundCountsMerged:
                // Read-only, like the counter: this side's database is opened read-only, a snapshot is only read, and the data directory is
                // resolved exactly as `--round-counts` resolves it.
                return Server.RoundCountsMergedMode.Run(args, Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System);

            case Startup.RoundAuthors:
                // Read-only, like the counter: the data directory is resolved as `--round-counts` resolves it, and an `--add` file is read with
                // File.ReadAllText, which honours a byte-order mark (a report redirected by Windows PowerShell 5.1 is UTF-16).
                return Server.RoundAuthorsMode.Run(args, Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System, File.ReadAllText);

            case Startup.BackfillAuthors:
                // A one-shot WRITER: the summary on stdout and nothing else, a refusal's sentence on stderr. It makes its own verified backup before it opens
                // the store for writing, and deletes nothing.
                return await Server.BackfillAuthorsMode.RunAsync(args, Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System);

            case Startup.Backup:
                // One JSON object on stdout, a sentence for a person on stderr; 0 done / nothing due / started / a series made, 65 a wrong argument, 74 failed, 75 the lease is held,
                // 78 nothing to run with these settings — never 64. A stop signal ends the run (its tree is killed by the launcher); the lease is the kernel's and frees itself.
                using (var stopping = new CancellationTokenSource())
                using (Runners.Processes.StopSignals.Into(stopping))
                {
                    // The faults of a look at the backup folder that was given up on are told through the product's logger (beside the sessions), never to the console.
                    using var backupLog = ServiceDefaults.CoaiLogging.CreateDewFlowLogger(
                        AppName, consoleToStdErr: true, logsRoot: ServiceDefaults.CoaiLogPath.RootFor(SettingsFile.DataDirFrom(Environment.GetEnvironmentVariable).Path));

                    return await Server.BackupMode.RunAsync(
                        args[1..], Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System, stopping.Token, new Server.BackupModeSeams(Folder: Server.BackupFolderSeams.RealWith(backupLog)));
                }

            case Startup.BackupStatus:
                // Local files only (the settings, state.json, identity.json and one probe of the lease): never the backup folder, and nothing is made on disk.
                return Server.BackupStatusMode.Run(args[1..], Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System);

            case Startup.BackupRestore:
                // One JSON object on stdout, a sentence for a person on stderr; 0 restored / verified / listed, 65 a wrong argument, 74 a refusal or a failure — never 64. It writes only the new folder it is
                // told to (through a staging folder beside it) and never reaches the data folder; a stop signal removes the staging folder.
                using (var stopping = new CancellationTokenSource())
                using (Runners.Processes.StopSignals.Into(stopping))
                {
                    return await Server.BackupRestoreMode.RunAsync(args[1..], Environment.GetEnvironmentVariable, Console.Out, Note, TimeProvider.System, stopping.Token);
                }

            case Startup.Findings:
                return FindingsJson(args);

            case Startup.FindingsMany:
                return FindingsManyJson(args);

            case Startup.Bugs:
                return BugsJson(args);

            case Startup.Normalize:
                return NormalizeJson(args);

            case Startup.Outline:
                return Normalising.OutlineMode.Run(args, Console.Out, Note);

            case Startup.Collect:
                return await CollectBugsAsync(args);

            case Startup.Pairs:
                return PairsJson(args);

            case Startup.PairsKeep:
                return PairsKeep(args);

            case Startup.PairsDecide:
                return Collecting.PairsDecideMode.Run(args);

            case Startup.RealMethod:
                return await RealMethodAsync(args);

            case Startup.FileAt:
                return await FileAtAsync(args);

            case Startup.TreeAt:
                return await TreeAtAsync(args);

            case Startup.Trees:
                return await TreesAsync();

            case Startup.TreeRemove:
                return await TreeRemoveAsync(args);

            case Startup.UploadPairs:
                return await UploadPairsAsync(args);

            case Startup.RequeueRefused:
                return RequeueRefused();

            case Startup.Providers:
                return await ProvidersJsonAsync();

            case Startup.CloseConsult:
                return await CloseConsultAsync(args);

            case Startup.Consultants:
                return await Server.ConsultantsReadMode.RunAsync(args, Server.Noticing.None);

            case Startup.CheckConsultant:
                return await Server.ConsultantCheckMode.RunAsync(args, Server.Noticing.None);

            case Startup.Features:
                return await Server.FeaturesMode.RunAsync();

            case Startup.GatesJson:
            case Startup.GateChoose:
            case Startup.GateChooseImages:
            case Startup.GatePage:
            case Startup.ManualTestsJson:
            case Startup.ManualTestsAnswer:
            case Startup.ManualTestsImage:
                return Gates(startup, args);

            case Startup.CheckModel:
                return await Server.ConsultantCheckMode.RunAsync(args, Server.Noticing.None);

            case Startup.MigrateV2:
                // A one-shot WRITER (with --apply): ONE JSON object on stdout whenever it runs, its sentences on stderr, never 64.
                return Server.Migrations.MigrateV2Mode.Run(
                    args, Environment.GetEnvironmentVariable, Console.Out, Note,
                    MigrationNotices(Environment.GetEnvironmentVariable, NoticeWriter.Shared, Serilog.Core.Logger.None, RunIds.New()));

            case Startup.RoleRun:
                // The detached runner of one role job: stdout stays empty, its sentences go to stderr and to its own log file; 0 terminal state reached, 65 wrong argument or no such job, 70 fault, 75 not the writer — never 64.
                // SIGTERM and SIGINT reach the work's token, so a stopped unit ends its child and writes its state instead of leaving the job at running.
                using (var stopping = new CancellationTokenSource())
                using (Runners.Processes.StopSignals.Into(stopping))
                {
                    return await Server.RoleJobs.RoleRunMode.RunAsync(args, Environment.GetEnvironmentVariable, Note, stopping.Token);
                }

            case Startup.RoleDelta:
                // One object on stdout, read-only, exit 0 whatever the share; a wrong argument, no such job or commit is 65, a read that fails 74 — never 64.
                return await RoleDeltaMode.RunAsync(args, Environment.GetEnvironmentVariable, Console.Out, Note);

            case Startup.Keys:
                // The claude key pool: the answer on stdout, a sentence on stderr, a key text only ever ONE line on stdin; 0, 65 wrong arguments or data, 74 the store cannot be used, 75 the pool is busy — never 64.
                return Server.Keys.KeysProcess.Run(args[1..], Note);

            case Startup.ValidateToolchain:
                // One object on stdout, read-only (git reads of the objects only, no step, no working tree, no data directory); 0 resolved, 1 not_configured or toolchain_refused, 65 a wrong argument, a folder that is not a repository or a commit that is not in it, 74 git did not answer — never 64.
                return await ValidateToolchainMode.RunAsync(args, Environment.GetEnvironmentVariable, Directory.GetCurrentDirectory(), Console.Out, Note);

            default:
                return await ServeAsync();
        }
    }

    /// <summary>
    /// One completion against a local OpenAI-compatible endpoint, written where the executor looks.
    /// </summary>
    /// <remarks>
    /// <para><b>Everything goes to a FILE, in both directions.</b> The prompt arrives as a path and
    /// the answer leaves as one. A review prompt is thousands of characters of diff and schema
    /// carrying quotes, newlines and backticks, and every shell-quoting failure this project has had
    /// came from text on a command line.</para>
    /// <para><b>The tokens are printed on stdout as JSON</b>, which is safe here and only here: this
    /// mode does not speak the protocol, so stdout is free. `LocalRuntime.ReadUsage` reads exactly
    /// that shape.</para>
    /// <para>Exit 0 with no answer file is not possible: a failure exits non-zero AND says why on
    /// stderr, so the round reports the reason rather than "the vendor returned an empty answer".</para>
    /// </remarks>
    /// <summary>
    /// The rounds database on stdout, as JSON. Never the protocol, so stdout is a person's terminal.
    /// </summary>
    /// <remarks>
    /// An empty log — no database yet, or one that cannot be read — is an empty result and exit 0,
    /// not an error: a panel asking a machine that has never run a round is asking a fair question
    /// and deserves an answer it can render.
    /// </remarks>
    /// <summary>
    /// Every configured provider's health, as the `providers` tool answers it, on stdout.
    /// </summary>
    /// <remarks>
    /// <para>A one-shot CLI mode: selected from <c>args[0]</c> before any transport is opened, so it
    /// never speaks JSON-RPC and its stdout is its entire interface. The stdout non-negotiable in
    /// CLAUDE.md is about the PROTOCOL path, and names this flag among the modes that legitimately
    /// write there.</para>
    /// <para>It exists so the panel can BADGE a reviewer the server cannot run without deciding
    /// availability for itself. That decision has one author — <c>RuntimeResolution.AuthOf</c> — and
    /// this repository has twice paid for a second copy of it. The panel already reads
    /// <c>--log</c> exactly this way.</para>
    /// </remarks>
    private static async Task<int> ProvidersJsonAsync()
    {
        try
        {
            return await ProvidersJsonCoreAsync();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
                                       or System.Text.Json.JsonException or InvalidOperationException)
        {
            // A settings file that will not open, a vault read that threw. The panel reads a
            // non-zero exit as "asked and could not answer", which is right — but a person at a
            // terminal deserves a sentence rather than a stack trace. Raised on epic 3's code round.
            Note($"could not read this machine's provider configuration: {e.Message}");

            return 74; // EX_IOERR
        }
    }

    /// <summary>
    /// Records how a consultation ended, for the PANEL — which has no other way to ask.
    /// </summary>
    /// <remarks>
    /// <para><b>Why a one-shot mode at all.</b> The extension never speaks MCP to this binary; it
    /// drives modes selected from <c>args[0]</c> before any transport opens — the same door
    /// <c>--log</c>, <c>--findings-many</c> and <c>--providers</c> use. The close control on a
    /// consultation card would otherwise be a button with nothing behind it. (issue #309, named on
    /// the plan round.)</para>
    /// <para><b>This door is the PERSON's</b>, so it is not subject to the caller check: it runs on
    /// their own machine against their own data directory, which is a stronger position than another
    /// AI's rather than a weaker one. The record keeps which door was used.</para>
    /// <para>The answer is JSON on stdout — safe here and only here, because this mode does not speak
    /// the protocol — and the exit code is what the panel reads: 0 recorded, 65 refused with a
    /// sentence — and a malformed request is 65 too, never 64: that code means "this binary has
    /// never heard of that mode" and is how the panel detects a server too old for a feature.</para>
    /// </remarks>
    private static async Task<int> CloseConsultAsync(string[] args)
    {
        var flags = Flags(args);
        flags.TryGetValue("--repo", out var repo);
        flags.TryGetValue("--id", out var id);
        flags.TryGetValue("--outcome", out var outcome);
        flags.TryGetValue("--note", out var note);
        if (string.IsNullOrWhiteSpace(repo) || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(outcome))
        {
            Note("--close-consult needs --repo <path> --id <consultation> --outcome <solved|not_solved|abandoned> [--note <text>]");

            // 65, NOT 64. The rule names 64 and only 64 for "never heard of that mode", because that
            // is how a caller detects an old binary — a known mode answering it would send the panel
            // to tell a person their server is too old when the request was simply malformed.
            // `--upload-pairs` answers 65 for a missing `--server` and this is the same fault.
            return 65; // EX_DATAERR
        }

        try
        {
            var configuration = Server.SettingsFile.Layer(
                Server.SettingsFile.DataDirFrom(Environment.GetEnvironmentVariable).Path,
                Environment.GetEnvironmentVariable,
                // STDERR, through the channel this binary already prefixes: stdout carries the
                // answer a caller parses (logging-serilog.md, a host whose stdout is a protocol).
                Note);
            var settings = Server.PanelSettings.FromEnvironment(configuration);
            var launcher = new Runners.Processes.ProcessLauncher();
            // NO VAULT READ. Recording how a consultation ended talks to nobody — it reads a record
            // file, writes it back and projects a row — and a key belongs to a vendor launch. The
            // read is not free: it spawns `creds config -` (and its --help probe), which on a machine with the vault
            // configured is a process, a socket and a prompt-shaped wait in the middle of a button
            // the person expects to be instant, and on a machine without one is a failure to
            // rediscover on every click. `--providers` reads the vault because it REPORTS on keys.
            // (codex Architecture, the code round.)
            var service = new Server.PanelService(
                settings, Server.VaultKeys.None("a close needs no vendor key"), DateTime.UtcNow, launcher,
                Serilog.Core.Logger.None,
                // A one-shot answers on stdout and exits; a writer thread here is one nobody drains.
                Server.Noticing.None);

            var answer = await service.CloseConsultByHandAsync(repo, id, outcome, note ?? string.Empty);
            await Console.Out.WriteLineAsync(answer);

            // PARSED, not searched. It was `answer.Contains("\"error\"")`, which read an answer
            // that is not JSON AT ALL as a success — the substring is nowhere in a stack trace, so
            // the mode exited 0 and the panel told the person their outcome had been recorded when
            // nothing could be read at all. Of the two wrong answers, "it did not happen" is the one
            // that makes somebody look. (The other half of that check was sound and the first draft
            // of this comment said otherwise: JSON escapes a quote inside a value as \", so `"error"`
            // never appears within one. Asking the shape is simply the question being asked.)
            // A refusal is an answer rather than a crash — the sentence is on stdout to show — so it
            // has its own code: 65 for a request the server would not do, against 74 for a disk that
            // would not answer. (codex, the code round.)
            return Refused(answer) ? 65 : 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
                                       or System.Text.Json.JsonException or InvalidOperationException)
        {
            Note($"the consultation could not be closed: {e.Message}");

            return 74; // EX_IOERR
        }
    }

    /// <summary>Is this answer the error shape, read as JSON rather than as text?</summary>
    /// <remarks>
    /// Only the top-level member decides, and a reply that will not PARSE is a refusal: the caller
    /// has nothing it can act on either way, and reporting success for output nobody can read sends
    /// the person away satisfied. A field's value is not consulted, which is what makes this
    /// independent of whatever sentence a future answer carries.
    /// </remarks>
    internal static bool Refused(string answer)
    {
        try
        {
            using var parsed = System.Text.Json.JsonDocument.Parse(answer);

            return parsed.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object
                || parsed.RootElement.TryGetProperty("error", out _);
        }
        catch (System.Text.Json.JsonException)
        {
            return true;
        }
    }

    private static Task<int> ProvidersJsonCoreAsync() =>
        ProvidersJsonCoreAsync(
            Environment.GetEnvironmentVariable, new Runners.Processes.ProcessLauncher(), Console.Out, Note);

    /// <summary>The mode with its collaborators passed in, so a test can hand it a settings file, a fake vault and a writer.</summary>
    internal static async Task<int> ProvidersJsonCoreAsync(
        Func<string, string?> env, Runners.Processes.IProcessLauncher launcher, TextWriter output, Action<string> note)
    {
        // Layered exactly as `ServeAsync` layers it. Reading the ENVIRONMENT alone was the first
        // version, and the seam check caught it in one run: the panel's own settings file was
        // ignored, so this mode answered about the DEFAULT vendors and would have badged a
        // configuration nobody has. The variable still outranks the file, key by key, as everywhere.
        // The START layer rather than `Layer`: the same lookup, plus what the read found, so the answer names the settings file the
        // way the served probe does (issue #1153). The stamp is taken before the read, as the serving host takes it.
        var settingsPath = Server.SettingsFile.PathFor(Server.SettingsFile.DataDirFrom(env).Path);
        var written = Server.SettingsFileFacts.WrittenAt(settingsPath);
        var layer = Server.SettingsFile.StartLayer(
            Server.SettingsFile.DataDirFrom(env).Path,
            env,
            // Same rule: this mode prints JSON on stdout and a person's migration is told on stderr.
            note,
            File.ReadAllText);
        var configuration = layer.Lookup;
        var settings = Server.PanelSettings.FromEnvironment(configuration) with
        {
            SettingsSource = Server.SettingsFileFacts.Of(settingsPath, layer, written),
        };
        // The same read `ServeAsync` does, so a vendor whose key is in the vault is reported as
        // runnable here too — otherwise this mode would badge half a configuration as unavailable.
        // The key comes from the LAYER, where the panel wrote it; the environment still outranks it.
        var keys = await Server.KeyVault.ForThisMachine(launcher, env)
            .ReadFromConfigurationAsync(configuration);
        var service = new Server.PanelService(
            settings, keys, DateTime.UtcNow, launcher, Serilog.Core.Logger.None, Server.Noticing.None);

        await output.WriteLineAsync(await service.ProvidersAsync());

        return 0;
    }

    private static int LogJson(string[] args)
    {
        // First of all: the settings below read the data folder of this process.
        var entered = Server.Rounds.ClaudeStore.Enter(args, Environment.GetEnvironmentVariable);

        return entered.Code != 0 ? Refused(entered) : LogOf(args, entered.Store);
    }

    /// <summary>Why the log cannot be asked for like this, or nothing. Never 64, which an extension reads as an older binary.</summary>
    private static string? WhyNoLog(string[] args, Store.LoggedStore? store)
    {
        if (store is not null && !Paged(args))
        {
            // Without the answer's `store` the caller would take this server for an older one that passed the flag over.
            return $"--log names its folder only with --paged: {Install.DataFolder.ClaudeFlag} and {Server.Rounds.ClaudeStore.GivenFlag} need it.";
        }

        return SinceOf(args) is null ? "--since needs an instant, such as 2026-09-25T00:00:00Z." : Server.ConsultStatsRead.WhyNot(args);
    }

    private static Store.LoggedLog LogRead(string[] args, Server.PanelSettings settings, Store.LoggedStore? store)
    {
        // A caller that cannot page also cannot ask for a second page, so its default stays
        // the three hundred it has always been. (CodeRabbit, on the pull request.)
        var paged = Paged(args);

        return Store.RoundsQuery.Read(
            settings.DataDir,
            Limit(args, paged ? Store.RoundsQuery.DefaultLimit : Store.RoundsQuery.LegacyLimit),
            Before(args),
            withFindings: !paged,
            since: SinceOf(args)!,
            store: store,
            // A caller that cannot page is older than these counts, and its answer stays the one it knows.
            consult: paged ? Server.ConsultStatsRead.Asked(args, settings.DataDir, Environment.GetEnvironmentVariable, Note) : null);
    }

    private static int LogOf(string[] args, Store.LoggedStore? store)
    {
        if (WhyNoLog(args, store) is { } why)
        {
            Note(why);

            return BadRequest;
        }

        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        try
        {
            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(LogRead(args, settings, store), Server.ServerJsonContext.Default.LoggedLog));
        }
        catch (Exception e) when (Unreadable(e))
        {
            Note(WhyUnreadable(e));
            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                new Store.LoggedLog([], [], [], new Store.LoggedTotals()), Server.ServerJsonContext.Default.LoggedLog));

            // A PAGED caller is told, because it can act on it — 74 is the database, not the log.
            // The legacy shape keeps exit 0 and an empty log, which is what it has always answered
            // and what an extension too old to read a code expects. (CodeRabbit, on the PR.)
            return Paged(args) ? 74 : 0; // EX_IOERR
        }

        return 0;
    }

    /// <summary>
    /// The accepted findings as corpus material, with the funnel that produced them.
    /// </summary>
    /// <remarks>
    /// <para><b>It opens the database for WRITING first, and only to migrate it.</b> Every other
    /// one-shot read here is read-only, and this one would be too but for being the first caller
    /// that wants the collector's columns: a person running it before the server has opened the file
    /// with a build that has them would otherwise be told, truthfully and uselessly, that there are
    /// nought candidates. <c>RoundsDb.Open</c> is the only thing that migrates and it is idempotent
    /// through <c>user_version</c>, so this costs an open and changes nothing on a current file.</para>
    /// <para>The limit goes through the shared <see cref="Limit"/> helper, which clamps to
    /// <c>RoundsQuery.MaxLimit</c> — the same 1 000 <c>BugsQuery</c> clamps to, deliberately, so a
    /// caller cannot discover that two maxima disagree.</para>
    /// <para>74 (EX_IOERR) for a database that would not be read, as <c>--log --paged</c> answers:
    /// an empty corpus and a success would read as "no material", which is the one wrong answer.</para>
    /// </remarks>
    /// <summary>
    /// Read methods out of source and rewrite them, a batch at a time.
    /// </summary>
    /// <remarks>
    /// <para>Files in, files out: a method's source will not fit in an argument on Windows and the
    /// answers are larger than the asks. <c>--ask-local</c> already takes its prompt from a file for
    /// the same reason, and this follows it rather than inventing a second convention.</para>
    /// <para>Exit codes say which thing went wrong, because they ask for different actions. <b>66</b>
    /// (EX_NOINPUT) is a request file that is missing or will not parse — the caller wrote it, so the
    /// caller can fix it. <b>73</b> (EX_CANTCREAT) is an answer file that could not be written, which
    /// is a disk rather than a request. Nothing here exits non-zero because a method could not be
    /// located: that is an ANSWER, carried per item as a skip, and a batch of fifty where two failed
    /// to resolve is a successful batch.</para>
    /// </remarks>
    /// <summary>One collector pass over the unprocessed candidates.</summary>
    /// <remarks>
    /// Opens the database for WRITING, which is the point: this is the one mode that DECIDES things
    /// rather than reporting them. 74 (EX_IOERR) when it cannot be opened, because an empty summary
    /// and a success would read as "there was nothing to collect".
    /// </remarks>
    internal static async Task<int> CollectBugsAsync(string[] args)
    {
        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        using var db = Store.RoundsDb.Open(settings.DataDir, Serilog.Core.Logger.None);
        if (db is null)
        {
            Note("the rounds database could not be opened; no candidate can be collected from it");
            return 74; // EX_IOERR
        }

        var run = new Collecting.CollectRun(
            new Runners.Collecting.Collector(
                new Runners.Collecting.GitHistory(new ProcessLauncher()),
                new Normalizer.TreeSitterNormalizer()),
            TimeProvider.System,
            // Progress on stderr, because stdout is the JSON interface — a run of two hundred
            // candidates is minutes of git subprocesses and a silent terminal cannot be told from a
            // hung one.
            Console.Error);

        // Before anything is started: a run whose window closed stopped saying it was alive, and
        // until it is ended the panel reads it as in flight for ever. Only a STALE one is taken —
        // the heartbeat is what separates an abandoned run from one happening in another process
        // right now, which a check on `finished_utc` alone would have killed. (Plan round, gemini.)
        var ended = db.SweepStaleCollectRuns(StaleAfter);
        if (ended > 0)
        {
            Note($"ended {ended} run(s) that stopped reporting; their claimed findings keep their outcomes");
        }

        var flags = Flags(args);
        flags.TryGetValue("--model", out var model);
        // The runtime of the row the model names, resolved by the extension from the catalog — what the allowlist matches
        // (epic 2, story 1). Absent, the row id stands in, as it always did.
        flags.TryGetValue("--runtime", out var runtime);

        var summary = await run.RunAsync(
            settings.DataDir,
            db,
            Limit(args, Store.BugsQuery.DefaultLimit),
            all: Array.IndexOf(args, "--all") >= 0,
            model: model ?? string.Empty,
            runtime: runtime ?? string.Empty);

        if (summary.Refusal.Length > 0)
        {
            // A named model that may not be shown un-anonymised finding text.
            //
            // 65 and emphatically NOT 64. This binary KNOWS `--collect-bugs`; it is refusing an
            // ARGUMENT, and 64 is reserved for a mode the binary does not have, so a caller can tell
            // an old server from a bad request and fall back. A request fault wearing 64 would send
            // the caller down that fallback and hide itself behind a successful-looking answer —
            // which is why `--findings-many` answers an unreadable keys file with 65 too.
            // (PROJECT.md, the one-shot mode paragraph; raised at the story-5 plan round.)
            Note(summary.Refusal);
            return 65; // EX_DATAERR
        }

        Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
            summary, Server.ServerJsonContext.Default.CollectSummary));

        return 0;
    }

    /// <summary>How long a run may go without saying it is alive before it is presumed gone.</summary>
    /// <remarks>
    /// Thirty minutes, and the number is `chatStoreSweep`'s rather than a new one, for its reason: it
    /// is thirty beats wide, so a sleeping laptop, a host paused under a debugger and a window that
    /// has just reloaded are all still believed. The cost is that a killed run reads as in flight for
    /// half an hour, which nobody can see.
    /// </remarks>
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(30);

    /// <summary>The collected pairs, with whatever a person has decided about them.</summary>
    /// <remarks>
    /// Opens for writing because it MIGRATES first, exactly as `--bugs-json` does and for the same
    /// reason: a person may run it before the server has ever opened the file with a build that has
    /// the pairs table. 74 when the file will not open, because an empty list and a success would
    /// read as "there is nothing to review".
    /// </remarks>
    internal static int PairsJson(string[] args) => PairsJson(args, File.GetAttributes);

    /// <summary>The mode over an injected attribute read — the database's presence, three-valued (<see cref="Store.RoundsDb.PresenceOf(string, Func{string, FileAttributes})"/>).</summary>
    internal static int PairsJson(string[] args, Func<string, FileAttributes> attributesOf)
    {
        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        if (Store.RoundsDb.PresenceOf(settings.DataDir, attributesOf) == Server.RootPresence.Absent)
        {
            // No database yet, so nothing has been collected: an empty list — and the data directory is NOT made, because
            // a reader must never create the folder it reads (the "paths per side" plan E5.7, D3).
            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                new Collecting.PairsAnswer([]), Server.ServerJsonContext.Default.PairsAnswer));

            return 0;
        }

        using var db = Store.RoundsDb.OpenExisting(settings.DataDir, Serilog.Core.Logger.None);
        if (db is null)
        {
            Note("the rounds database could not be opened; no pair can be read from it");
            return 74; // EX_IOERR
        }

        // A database that OPENED can still fail while it is read — a locked file, a disk that went
        // away, a row that will not decode. `Open` answers null only for the open itself, so without
        // this the exception escapes as an unhandled process failure rather than the 74 every other
        // database mode here answers. (CodeRabbit.)
        try
        {
            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                new Collecting.PairsAnswer([.. db.Pairs(Limit(args, Store.BugsQuery.DefaultLimit))]),
                Server.ServerJsonContext.Default.PairsAnswer));
        }
        catch (Exception e) when (Unreadable(e))
        {
            Note(WhyUnreadable(e));
            return 74; // EX_IOERR
        }

        return 0;
    }

    /// <summary>Writes a batch of keep/drop decisions.</summary>
    /// <remarks>
    /// <para><b>A file in, not one spawn per decision</b>, on `--findings-many`'s precedent: a review
    /// of two hundred pairs is two hundred process launches otherwise.</para>
    /// <para><b>65 and never 64 for a bad file.</b> 64 is how a caller detects a binary too old for a
    /// mode and falls back; a request fault wearing that code would send it down the fallback and
    /// hide itself behind a successful-looking answer. This binary KNOWS the mode.</para>
    /// </remarks>
    internal static int PairsKeep(string[] args)
    {
        var asked = Decisions(args, out var refusal);
        if (refusal.Length > 0)
        {
            Note(refusal);
            return 65; // EX_DATAERR
        }

        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        using var db = Store.RoundsDb.Open(settings.DataDir, Serilog.Core.Logger.None);
        if (db is null)
        {
            Note("the rounds database could not be opened; no decision can be written to it");
            return 74; // EX_IOERR
        }

        try
        {
            var decided = db.RecordKeep(
                [.. asked.Select(one => new Core.Collecting.KeepDecision(one.FindingId, one.Keep))]);
            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                new Collecting.KeepAnswer(decided), Server.ServerJsonContext.Default.KeepAnswer));
        }
        catch (Exception e) when (Unreadable(e))
        {
            Note(WhyUnreadable(e));
            return 74; // EX_IOERR
        }

        return 0;
    }

    /// <summary>The decisions a file asked for, or why it is not a request.</summary>
    /// <remarks>
    /// Split out so the mode above is the DATABASE work and this is the reading of a document —
    /// which is also what keeps each of them inside the complexity the conventions allow. Every
    /// refusal here is a request fault and its caller answers 65; none is ever 64, because 64 means
    /// "this binary does not have that mode" and sends a caller down a fallback.
    /// </remarks>
    private static IReadOnlyList<Collecting.KeepAsk> Decisions(string[] args, out string refusal)
    {
        var flags = Flags(args);
        // Whitespace as well as absent: `--in ""` reaches `File.ReadAllText` as an ArgumentException.
        if (!flags.TryGetValue("--in", out var input) || string.IsNullOrWhiteSpace(input))
        {
            refusal = "--pairs-keep needs --in <decisions.json>";
            return [];
        }

        Collecting.KeepRequest? request;
        try
        {
            request = System.Text.Json.JsonSerializer.Deserialize(
                File.ReadAllText(input), Server.ServerJsonContext.Default.KeepRequest);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
                                      or ArgumentException or NotSupportedException
                                      or System.Text.Json.JsonException)
        {
            refusal = $"--pairs-keep could not read {input}: {e.Message}";
            return [];
        }

        return Wanted(request, out refusal);
    }

    /// <summary>What a parsed document actually asked for, once it is known to be a request.</summary>
    /// <remarks>
    /// A document with NO `items` is malformed, not an empty batch: `{}` used to become an empty list,
    /// commit nothing and exit 0, so a misspelled field looked successfully processed. An explicitly
    /// empty array stays a legitimate no-op.
    /// </remarks>
    private static IReadOnlyList<Collecting.KeepAsk> Wanted(
        Collecting.KeepRequest? request, out string refusal)
    {
        if (request?.Items is not { } asked)
        {
            refusal = "--pairs-keep: the document has no `items` list";
            return [];
        }

        // Validated because it came from another process: a keep outside the three it may be is a
        // request fault, not a value to write and puzzle over later.
        refusal = Array.Exists([.. asked], one => !Core.Collecting.Keep.IsDecision(one.Keep))
            ? "--pairs-keep: every decision must be -1 (undecided), 0 (dropped) or 1 (kept)"
            : string.Empty;

        return asked;
    }

    /// <summary>One pair's method as it really was, at both of its commits, on stdout.</summary>
    /// <remarks>
    /// <para><b>Stdout, like `--pairs-json`, not files like `--normalize`.</b> The extension's reader
    /// takes the answer off stdout, and a temporary-file dance exists nowhere else in it.</para>
    /// <para><b>65 and never 64 for a bad `--id`.</b> 64 is how a caller detects a binary too old
    /// for a mode and falls back; a request fault wearing it would send the page down the fallback
    /// and hide behind "your server is too old". This binary KNOWS the mode.</para>
    /// <para><b>Domain outcomes are data.</b> A pair the database does not have, a checkout that is
    /// gone, a commit that was pruned, a name that is ambiguous — each is a reason on the document,
    /// exit 0, because each sends a person somewhere different and an exit code cannot say where.
    /// Only the database refusing to open or to be read is 74, as every database mode here.</para>
    /// <para>Nothing is written on this path — not a row, not a column. A test asserts the file is
    /// byte-identical before and after.</para>
    /// </remarks>
    internal static Task<int> RealMethodAsync(string[] args) =>
        AnswerOnePairAsync("--real-method", args, RealMethodOfAsync, Server.ServerJsonContext.Default.RealMethod, File.GetAttributes);

    /// <summary>One pair's file as it was at the commit the reviewers read, on stdout.</summary>
    /// <remarks>
    /// <para>The same shape as <c>--real-method</c>, through the same door: <c>--id</c> names a pair,
    /// the row supplies the checkout, the commit and the path, and the answer is data on stdout at
    /// exit 0 whatever the repository has become since — a checkout gone, a commit pruned, a file
    /// not at that path then, a stored path that is not repository-relative — because each sends a
    /// person somewhere different and an exit code cannot say where. 65 for a bad <c>--id</c>, never
    /// 64; 74 when the database will not open or read.</para>
    /// <para><b>The repository is the store's, not the caller's.</b> There is no <c>--repo</c>, no
    /// <c>--sha</c> and no <c>--file</c>: a row's coordinates are what the session and the finding
    /// recorded, so a corrupted or model-written argument cannot point this at another repository on
    /// the machine. <c>TheCoordinatesComeFromTheStore_AndNothingOnArgvCanRedirectThem</c> pins it.</para>
    /// <para>Nothing is written on this path — not a row, not a column.</para>
    /// </remarks>
    internal static Task<int> FileAtAsync(string[] args) => FileAtAsync(args, File.GetAttributes);

    /// <summary>The mode over an injected attribute read, as <see cref="PairsJson(string[], Func{string, FileAttributes})"/>.</summary>
    internal static Task<int> FileAtAsync(string[] args, Func<string, FileAttributes> attributesOf) =>
        AnswerOnePairAsync("--file-at", args, FileAtOfAsync, Server.ServerJsonContext.Default.FileAtRevision, attributesOf);

    /// <summary>One pair's whole repository, checked out at the commit the reviewers read, on stdout.</summary>
    /// <remarks>
    /// <para>The third mode through <see cref="AnswerOnePairAsync"/>, and it obeys the same two rules
    /// as the other two: the coordinates come from the ROW (no <c>--repo</c>, no <c>--sha</c>), and
    /// every domain outcome is data at exit 0 — a checkout gone, a commit pruned, a cap reached,
    /// another press already building this tree. 65 for a bad <c>--id</c>, never 64; 74 when the
    /// database will not open.</para>
    /// <para>What makes it different from its two siblings is that it CREATES something that outlives
    /// the process, so the two things that could go wrong are bounded here rather than left to a
    /// caller: the cap refuses rather than evicting, and the tree is made under a root and a prefix
    /// the gate's own worktree pruning cannot match. See <see cref="Runners.Worktrees.ReviewWorktrees"/>.</para>
    /// <para>Nothing is written to the rounds database on this path — not a row, not a column.</para>
    /// </remarks>
    internal static Task<int> TreeAtAsync(string[] args) =>
        AnswerOnePairAsync("--tree-at", args, TreeAtOfAsync, Server.ServerJsonContext.Default.ReviewTree, File.GetAttributes);

    /// <summary>
    /// The shape every one-pair mode shares: <c>--id</c> to a row, the row to an answer, the answer to
    /// stdout — and the two exit codes that are not answers.
    /// </summary>
    /// <remarks>
    /// <para><b>65 and never 64 for a bad `--id`.</b> 64 is how a caller detects a binary too old for a
    /// mode and falls back; a request fault wearing it would send the page down the fallback and hide
    /// behind "your server is too old". This binary KNOWS the mode.</para>
    /// <para>Only the database refusing to open or to be read is 74, as every database mode here. A
    /// pair the database does not have is the answer's own business — <paramref name="answer"/> is
    /// handed the null and says <c>pair_not_found</c> at exit 0.</para>
    /// <para>Written once when <c>--file-at</c> arrived as the second such mode, rather than copied:
    /// two bodies opening the same database the same way is how one of them comes to answer 64.</para>
    /// </remarks>
    private static async Task<int> AnswerOnePairAsync<T>(
        string mode,
        string[] args,
        Func<long, Store.ReviewPair?, Task<T>> answer,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> shape,
        Func<string, FileAttributes> attributesOf)
    {
        if (!FindingId(Flags(args), out var findingId))
        {
            Note($"{mode} needs --id <findingId>, a whole number");
            return 65; // EX_DATAERR
        }

        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        if (Store.RoundsDb.PresenceOf(settings.DataDir, attributesOf) == Server.RootPresence.Absent)
        {
            // No database, so no such pair — answered as the pair that is not there, and NOTHING is made: a reader must
            // never create the data directory it reads (the "paths per side" plan E5.7, D3).
            await Console.Out.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(await answer(findingId, null), shape));

            return 0;
        }

        using var db = Store.RoundsDb.OpenExisting(settings.DataDir, Serilog.Core.Logger.None);
        if (db is null)
        {
            Note("the rounds database could not be opened; no pair can be read from it");
            return 74; // EX_IOERR
        }

        Store.ReviewPair? pair;
        try
        {
            pair = db.Pair(findingId);
        }
        catch (Exception e) when (Unreadable(e))
        {
            Note(WhyUnreadable(e));
            return 74; // EX_IOERR
        }

        await Console.Out.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(await answer(findingId, pair), shape));

        return 0;
    }

    /// <summary>The pair's file read back out of git — or the answer that there is no such pair.</summary>
    private static async Task<Core.Collecting.FileAtRevision> FileAtOfAsync(long findingId, Store.ReviewPair? pair)
    {
        if (pair is null)
        {
            return new Core.Collecting.FileAtRevision(findingId, Reason: Core.Collecting.FileAtReason.PairNotFound);
        }

        var reader = new Runners.Collecting.FileAtReader(new Runners.Collecting.GitHistory(new ProcessLauncher()));

        return await reader.ReadAsync(
            findingId, new Runners.Collecting.FilePlace(pair.RepoPath, pair.HeadSha, pair.File));
    }

    /// <summary>Every review tree this machine holds, on stdout.</summary>
    /// <remarks>
    /// Built from OUR records and OUR directories, joined — never from the filesystem at large, so a
    /// round worktree or a person's own worktree cannot appear in it, and what cannot be listed cannot
    /// be asked for. No <c>--id</c>, therefore no 65; the list is either the list or a reason, at
    /// exit 0. Nothing is written to the rounds database.
    /// </remarks>
    internal static async Task<int> TreesAsync()
    {
        var keeper = Keeper();
        await Console.Out.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(
            await keeper.ListAsync(), Server.ServerJsonContext.Default.ReviewTrees));

        return 0;
    }

    /// <summary>One review tree given back, by OUR name for it — or what is in the way.</summary>
    /// <remarks>
    /// <para><b>A NAME, never a path</b>, and it must match a record this machine holds: a separator,
    /// a <c>..</c>, a round tree's name or anything else is refused as <c>not_ours</c> before a
    /// process starts.</para>
    /// <para><b>There is no mode that removes more than one.</b> Not a flag, not an empty
    /// <c>--tree</c>, not a sweep. A missing <c>--tree</c> is <b>65</b> and removes nothing.</para>
    /// <para><c>--with-ignored</c> is the person's second ask: ignored files are refused by default
    /// because a <c>.env</c> is not build output, and no plain status shows them at all.</para>
    /// </remarks>
    internal static async Task<int> TreeRemoveAsync(string[] args)
    {
        var flags = Flags(args);
        if (!flags.TryGetValue("--tree", out var name) || name.Length == 0)
        {
            Note("--tree-remove needs --tree <name>, a name this machine holds a record for");

            return 65; // EX_DATAERR
        }

        var answer = await Keeper().RemoveAsync(
            name, args.Contains("--with-ignored", StringComparer.Ordinal));
        await Console.Out.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(
            answer, Server.ServerJsonContext.Default.ReviewTreeRemoval));

        return 0;
    }

    private static Runners.Worktrees.ReviewTreeKeeper Keeper() =>
        new(new Runners.Worktrees.ReviewTreeRoot(new ProcessLauncher(), ReviewRoot()));

    /// <summary>
    /// Where the review trees are for this run — <c>COAI_REVIEW_ROOT</c> when it is absolute (issue #544),
    /// else the machine-local default; an ignored value is said on stderr, never stdout, which is the answer.
    /// </summary>
    private static string ReviewRoot() =>
        Runners.Worktrees.ReviewTreeRoot.DefaultIn(Environment.GetEnvironmentVariable, Note);

    /// <summary>The pair's repository checked out at its commit — or the answer that there is no such pair.</summary>
    private static async Task<Core.Collecting.ReviewTree> TreeAtOfAsync(long findingId, Store.ReviewPair? pair)
    {
        if (pair is null)
        {
            return new Core.Collecting.ReviewTree
            {
                FindingId = findingId,
                Reason = Core.Collecting.ReviewTreeReason.PairNotFound,
            };
        }

        var launcher = new ProcessLauncher();
        var trees = new Runners.Worktrees.ReviewWorktrees(
            launcher,
            new Runners.Collecting.GitHistory(launcher),
            ReviewRoot());

        return await trees.PrepareAsync(
            findingId, new Runners.Worktrees.TreePlace(pair.RepoPath, pair.HeadSha));
    }

    /// <summary>The `--id` a caller named, as a finding id — or not, when it named none or not a number.</summary>
    private static bool FindingId(IReadOnlyDictionary<string, string> flags, out long findingId)
    {
        findingId = 0;

        return flags.TryGetValue("--id", out var asked)
            && long.TryParse(
                asked, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out findingId);
    }

    /// <summary>The pair's method read back out of git — or the answer that there is no such pair.</summary>
    private static async Task<Core.Collecting.RealMethod> RealMethodOfAsync(long findingId, Store.ReviewPair? pair)
    {
        if (pair is null)
        {
            return new Core.Collecting.RealMethod(findingId, Reason: Core.Collecting.RealMethodReason.PairNotFound)
            {
                Before = Core.Collecting.MethodSide.Unavailable(Core.Collecting.RealMethodReason.PairNotFound),
                After = Core.Collecting.MethodSide.Unavailable(Core.Collecting.RealMethodReason.PairNotFound),
            };
        }

        var reader = new Runners.Collecting.RealMethodReader(
            new Runners.Collecting.GitHistory(new ProcessLauncher()),
            new Normalizer.TreeSitterNormalizer());

        return await reader.ReadAsync(
            findingId,
            new Runners.Collecting.MethodPlace(
                pair.RepoPath, pair.HeadSha, pair.FixSha, pair.File, pair.Line, pair.SymbolName));
    }

    /// <summary>Sends the kept pairs to an ingest server.</summary>
    /// <remarks>
    /// <para><b>The key is NEVER an argument.</b> An argument is in process listings and in shell
    /// history, which this family's secret rule forbids outright. It comes from `COAI_BUGS_KEY`, or
    /// from a file named by `--key-file` — a path is not a secret. (Plan round, codex.)</para>
    /// <para><b>And nothing is marked until the server answers.</b> A pair recorded as sent before
    /// the acknowledgement is a pair this client skips for ever.</para>
    /// </remarks>
    internal static async Task<int> UploadPairsAsync(string[] args)
    {
        var flags = Flags(args);
        if (!flags.TryGetValue("--server", out var where) || !Uri.TryCreate(where, UriKind.Absolute, out var server))
        {
            Note("--upload-pairs needs --server <https://host>");
            return 65; // EX_DATAERR
        }

        // Loopback may be plain http for a person trying it out; anything else must be TLS, because
        // a bearer key over plain http is a key an observer keeps. (Plan round, codex.)
        if (server.Scheme != Uri.UriSchemeHttps && !server.IsLoopback)
        {
            Note($"{server} is not https; a key sent over plain http is a key somebody else has");
            return 65; // EX_DATAERR
        }

        var key = Key(flags);
        if (key.Length == 0)
        {
            Note("no key: set COAI_BUGS_KEY, or pass --key-file <path>. Never --key, because an "
                 + "argument is in process listings and shell history.");
            return 65; // EX_DATAERR
        }

        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        using var db = Store.RoundsDb.Open(settings.DataDir, Serilog.Core.Logger.None);
        if (db is null)
        {
            Note("the rounds database could not be opened; there is nothing to send from it");
            return 74; // EX_IOERR
        }

        // Ctrl+C aborts the request in flight rather than leaving it to the two-minute timeout.
        // Nothing is lost by stopping: a pair is marked only on an acknowledgement, so whatever was
        // in the air is simply offered again next time. (Code round, local.)
        using var stopping = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stopping.Cancel();
        };

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var run = new Collecting.UploadRun(http, Console.Error);
        var summary = await run.RunAsync(
            db, server, key, Limit(args, Collecting.UploadRun.PerBatch), stopping.Token);

        // Awaited rather than the synchronous overload: this method is async, and a blocking write
        // to a redirected stdout is a blocking write on the thread the caller is waiting on.
        // (SonarCloud S6966.)
        await Console.Out.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(
            summary, Server.ServerJsonContext.Default.UploadSummary));

        // A transport failure is 69: nothing is wrong with the request, and the caller should try
        // again rather than change anything.
        return summary.Trouble.Length > 0 ? 69 : 0; // EX_UNAVAILABLE
    }

    /// <summary>The key, from the environment or a file. Never from argv.</summary>
    /// <remarks>
    /// <b>Named file, named failure.</b> It asked <c>File.Exists</c> first and fell through to the
    /// environment variable when the answer was no — so a typo in <c>--key-file</c>, or a file this
    /// process may not read, silently became "no key was given" and then "no key: set
    /// COAI_BUGS_KEY". Somebody who names a file is telling you where the key is. (Code round,
    /// local.)
    /// </remarks>
    private static string Key(IReadOnlyDictionary<string, string> flags)
    {
        if (flags.TryGetValue("--key-file", out var file))
        {
            try
            {
                return File.ReadAllText(file).Trim();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Note($"--key-file {file} could not be read: {e.Message}");

                return string.Empty;
            }
        }

        return (Environment.GetEnvironmentVariable("COAI_BUGS_KEY") ?? string.Empty).Trim();
    }

    /// <summary>
    /// Clears every send refusal, so a repaired normaliser can offer those pairs again.
    /// </summary>
    /// <remarks>
    /// <b>A refusal was permanent and it should not have been.</b> `Sendable` excludes anything
    /// carrying a <c>send_refusal</c>, and the refusals worth having are exactly the ones OUR
    /// normaliser caused — testing the alphabet check against this repository found two defects in
    /// it, and both refused perfectly good work. Repairing the normaliser with no way to re-offer
    /// what it spoiled repairs nothing. (Code round, codex.)
    /// </remarks>
    internal static int RequeueRefused()
    {
        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        using var db = Store.RoundsDb.Open(settings.DataDir, Serilog.Core.Logger.None);
        if (db is null)
        {
            Note("the rounds database could not be opened; there is nothing to requeue in it");

            return 74; // EX_IOERR
        }

        var again = db.RequeueRefused();
        Note(again == 0
            ? "no pair is carrying a refusal"
            : $"{again} pair(s) may be offered again; run --upload-pairs when the normaliser is fixed");

        return 0;
    }

    internal static int NormalizeJson(string[] args)
    {
        var flags = Flags(args);
        if (!flags.TryGetValue("--in", out var input) || !flags.TryGetValue("--out", out var output))
        {
            Note("--normalize needs --in <requests.json> and --out <answers.json>");

            // 65, never 64: this binary KNOWS the mode, and 64 is how a caller detects one too old
            // to have it (.agents/PROJECT.md).
            return 65; // EX_DATAERR
        }

        Normalising.NormalizeRequest? request;
        try
        {
            request = System.Text.Json.JsonSerializer.Deserialize(
                File.ReadAllText(input), Server.ServerJsonContext.Default.NormalizeRequest);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Note($"--normalize could not read the request at '{input}': {e.Message}");
            return 66; // EX_NOINPUT
        }

        var answer = new Normalising.NormalizeMode(new Normalizer.TreeSitterNormalizer())
            .Run(request ?? new Normalising.NormalizeRequest());

        try
        {
            File.WriteAllText(
                output,
                System.Text.Json.JsonSerializer.Serialize(answer, Server.ServerJsonContext.Default.NormalizeResult));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Note($"--normalize could not write the answers to '{output}': {e.Message}");
            return 73; // EX_CANTCREAT
        }

        return 0;
    }

    internal static int BugsJson(string[] args) => BugsJson(args, File.GetAttributes);

    /// <summary>The mode over an injected attribute read, as <see cref="PairsJson(string[], Func{string, FileAttributes})"/>.</summary>
    internal static int BugsJson(string[] args, Func<string, FileAttributes> attributesOf)
    {
        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        try
        {
            // Only a database that is THERE is migrated and swept: opening one that is not would create the data
            // directory this reader reads — a missing NAMED one included (the "paths per side" plan E5.7, D3). With no
            // file the read below answers an empty corpus, which is the truth about a machine that never ran a round.
            // CONFIRMED absent alone skips the open: a database the disk would not describe (access denied, busy) goes on to
            // the open, which fails and is reported 74 — never answered as an empty corpus (the E5 code round).
            if (Store.RoundsDb.PresenceOf(settings.DataDir, attributesOf) != Server.RootPresence.Absent && !MigratedAndSwept(settings.DataDir))
            {
                Note("the rounds database could not be opened; no corpus can be read from it");
                return 74; // EX_IOERR
            }

            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                Store.BugsQuery.Read(
                    settings.DataDir,
                    Limit(args, Store.BugsQuery.DefaultLimit),
                    all: Array.IndexOf(args, "--all") >= 0),
                Server.ServerJsonContext.Default.BugCorpus));
        }
        catch (Exception e) when (Unreadable(e))
        {
            Note(WhyUnreadable(e));
            return 74; // EX_IOERR
        }

        return 0;
    }

    /// <summary>The rounds database, opened only to migrate it and to end abandoned runs and sends — false when it would not open.</summary>
    private static bool MigratedAndSwept(string dataDir)
    {
        using var migrated = Store.RoundsDb.OpenExisting(dataDir, Serilog.Core.Logger.None);

        // Opened and closed: the migration is the whole point of the statement. A file that
        // would not open is REPORTED rather than answered with an empty corpus — "no
        // material" and "the database would not open" ask for different things from whoever
        // reads it, and `Open` swallows the exception because a round must survive a
        // projection it cannot write. Nothing here is a round.
        if (migrated is null)
        {
            return false;
        }

        // And the sweep, here as well as in the collect mode. This is the mode the PANEL
        // calls, and without it an abandoned run reads as `running` for ever: the Collect
        // button stays disabled, and the only thing that would clear it is a collect the
        // button will not start. A deadlock with no way out of it from the UI. Safe to run
        // from a reader because the heartbeat is what decides staleness, so a run happening
        // in another process right now is untouched. (Code round, codex and gemini.)
        migrated.SweepStaleCollectRuns(StaleAfter);

        // A SEND needs the same, and needs it here most of all. Its row is what disables the
        // Send button, so an abandoned one is the same deadlock the collector had: the
        // button stays disabled, and the only thing that would clear it is the send the
        // button will not start. It was written and called from nowhere, which eight
        // findings across three providers pointed at. (Code round, codex and gemini.)
        migrated.SweepAbandonedUploads();

        return true;
    }

    /// <summary>
    /// One round's findings, for a row somebody just opened.
    /// </summary>
    /// <remarks>
    /// <para>Exit code carries the distinction the page cannot otherwise make: <b>0</b> and a list
    /// means the database holds this round and this is what it found — an empty list is then a clean
    /// round. <b>69</b> (EX_UNAVAILABLE) means it has never heard of the round, so its findings were
    /// recorded nowhere and "nothing found" would be a lie about it. <b>74</b> (EX_IOERR) is a
    /// database that could not be READ, which is a third thing again: the page draws it as a failed
    /// read with a retry, because the round may be perfectly fine. The code round caught these last
    /// two being the same number, which would have told somebody a round was never recorded because
    /// a file was momentarily locked.</para>
    /// <para>Without that, an opened row has one blank for four different truths, which is the defect
    /// this mode was added to end.</para>
    /// </remarks>
    /// <summary>
    /// The findings of MANY rounds, in one process.
    /// </summary>
    /// <remarks>
    /// <para><b>Its own <c>args[0]</c>, and that is the whole design.</b> A flag on <c>--findings</c>
    /// would not be refused by an older binary: <c>Classify</c> would accept <c>--findings</c>, find
    /// no <c>--session</c>, and exit <b>69</b> — "no such round … its findings were never recorded" —
    /// which the extension faithfully renders as a round that recorded nothing. A whole bulk export
    /// would have declared every selected round empty. An unknown <c>args[0]</c> exits <b>64</b>,
    /// which is the one code a client can read as "this binary is too old" and fall back on.</para>
    /// <para><b>The keys arrive in a FILE</b>, as <c>--ask-local</c>'s prompt does, because a
    /// thousand of them would overflow a Windows command line. JSON:
    /// <c>[{"sessionId": "…", "stage": "CodeReview", "number": 1}]</c> — and every entry must carry
    /// all three. A key missing its number used to deserialise to the default and then be answered
    /// as a round that was never recorded, which turns a malformed request into a false statement
    /// about somebody's round. (Code round, codex.)</para>
    /// <para><b>And this mode never exits 64, whatever is wrong with the request</b> — the plan
    /// round found that, twice and independently. 64 is the client's signal to fall back to one
    /// spawn per round, because it is what an OLD binary answers to an argument it never heard of.
    /// A binary that DOES know the mode answering 64 to an unreadable keys file would have the
    /// client read a bad request as an old server: five hundred processes, and a successful-looking
    /// export hiding the corruption behind the path the fallback exists for. A malformed request is
    /// <see cref="BadRequest"/> instead, which no client retries.</para>
    /// </remarks>
    /// <summary>
    /// EX_DATAERR — the request itself was wrong, and asking again a different way will not help.
    /// </summary>
    /// <remarks>
    /// Deliberately NOT 64. 64 means "this binary is too old for the mode" and is the one code the
    /// extension answers by falling back to one spawn per round; a request fault must never be able
    /// to look like that.
    /// </remarks>
    private const int BadRequest = 65;

    /// <summary>A read that may not read the folder it was asked about (issue #1256): nothing on stdout, never 64.</summary>
    private static int Refused(Server.Rounds.ClaudeStore.Entered entered)
    {
        Note(entered.Why);

        return entered.Code;
    }

    internal static int FindingsManyJson(string[] args)
    {
        var entered = Server.Rounds.ClaudeStore.Enter(args, Environment.GetEnvironmentVariable);
        if (entered.Code != 0)
        {
            return Refused(entered);
        }

        var flags = Flags(args);
        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        var keysFile = flags.GetValueOrDefault("--keys-file", string.Empty);
        if (keysFile.Length == 0)
        {
            Note("--findings-many needs --keys-file <path, or - for stdin> holding a JSON array of {sessionId, stage, number}");

            return BadRequest;
        }

        List<Server.RoundKeyDto>? asked;
        try
        {
            asked = System.Text.Json.JsonSerializer.Deserialize(
                Server.Rounds.RoundKeysInput.Read(keysFile), Server.ServerJsonContext.Default.ListRoundKeyDto);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Note($"--findings-many could not read its keys file: {e.Message}");

            return BadRequest;
        }

        if (asked is null || asked.Count == 0)
        {
            Note("--findings-many was given no rounds to read");

            return BadRequest;
        }

        // The same ceiling the page's own window has. A caller asking for more than can be loaded is
        // asking about rounds it cannot be holding.
        if (asked.Count > Store.RoundsQuery.MaxLimit)
        {
            Note($"--findings-many takes at most {Store.RoundsQuery.MaxLimit} rounds; it was given {asked.Count}");

            return BadRequest;
        }

        // No database at all is a FAILED read, not a list of rounds that were never recorded. The
        // caller is asking about rounds it has just listed out of this file; answering "never heard
        // of them" would put `not recorded` beside every one of them in the export, which is a claim
        // rather than the truth. (Code round, codex.)
        if (!Store.RoundsQuery.DatabaseExists(settings.DataDir))
        {
            Note("--findings-many: there is no rounds database to read, so nothing is known about these rounds");

            return 74; // EX_IOERR — the database, not the rounds
        }

        // Every key, whole, before anything is read. An incomplete one is a bad request and says
        // so; answering it would put "not recorded" beside a round nobody actually asked about.
        // Every key, whole, before anything is read. An incomplete one is a bad request and says
        // so; answering it would put "not recorded" beside a round nobody actually asked about.
        if (asked.Exists(one => one.SessionId.Length == 0 || one.Stage.Length == 0 || one.Number < 0))
        {
            Note("--findings-many: every key needs a sessionId, a stage and a number of its own");

            return BadRequest;
        }

        try
        {
            var answer = Store.RoundsQuery.FindingsOfMany(
                settings.DataDir,
                [.. asked.Select(one => new Store.RoundKeyAsked(one.SessionId, one.Stage, one.Number))]);
            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                answer, Server.ServerJsonContext.Default.LoggedManyFindings));
        }
        catch (Exception e) when (Unreadable(e) || e is IOException or UnauthorizedAccessException)
        {
            // The second half of that condition is the code round's: a database the process cannot
            // open for a reason SQLite never sees — a permission, a vanished directory — used to
            // leave this method by an unhandled exception, so the client read a crash code instead
            // of one of the three this mode documents.
            Note(Unreadable(e) ? WhyUnreadable(e) : e.Message);

            return 74; // EX_IOERR — the database, not the rounds
        }

        return 0;
    }

    private static int FindingsJson(string[] args)
    {
        var entered = Server.Rounds.ClaudeStore.Enter(args, Environment.GetEnvironmentVariable);
        if (entered.Code != 0)
        {
            return Refused(entered);
        }

        var flags = Flags(args);
        var settings = Server.PanelSettings.FromEnvironment(Environment.GetEnvironmentVariable);
        try
        {
            var answer = Store.RoundsQuery.FindingsOf(
                settings.DataDir,
                flags.GetValueOrDefault("--session", string.Empty),
                flags.GetValueOrDefault("--stage", string.Empty),
                int.TryParse(flags.GetValueOrDefault("--number", string.Empty), out var number) ? number : -1);

            if (!answer.Known)
            {
                Note("no such round in the rounds database — its findings were never recorded.");
                return 69; // EX_UNAVAILABLE
            }

            Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(
                answer, Server.ServerJsonContext.Default.LoggedRoundFindings));
        }
        catch (Exception e) when (Unreadable(e))
        {
            Note(WhyUnreadable(e));
            return 74; // EX_IOERR — the database, not the round
        }

        return 0;
    }

    /// <summary>
    /// Whether this fault is the database being unreadable, rather than a fault of ours.
    /// </summary>
    /// <remarks>
    /// The missing native library belongs here and was not: it arrives as a TypeInitializationException
    /// wrapping DllNotFoundException, thrown from SQLite's type initializer, so the original filter
    /// never saw it and 0.18.1 answered `--log` with a stack trace. The one command a person runs to
    /// find out what happened must not be the one that dies.
    /// </remarks>
    internal static bool Unreadable(Exception e) =>
        Chain(e).Any(one => one is Microsoft.Data.Sqlite.SqliteException or IOException
            or UnauthorizedAccessException or DllNotFoundException);

    /// <summary>What to say about it — and, for the missing library, what to do about it.</summary>
    internal static string WhyUnreadable(Exception e) =>
        Missing(e) is { } absent
            ? $"the SQLite library ({absent}) is not beside the executable, so no round can be read or "
                + "recorded. Reinstall the server from the panel; a release archive carries it."
            : $"the rounds database could not be read: {e.Message}";

    /// <summary>The name the loader could not find, or nothing when this is a different fault.</summary>
    private static string? Missing(Exception e) =>
        Chain(e).Any(one => one is DllNotFoundException) ? "e_sqlite3" : null;

    /// <summary>
    /// An exception and every one it wraps.
    /// </summary>
    /// <remarks>
    /// The WHOLE chain, because the interesting fault is never on top and the layers between are not
    /// ours to predict. Measured on the published 0.18.2 binary with its library removed:
    /// <c>TypeInitializationException</c> wraps <c>TargetInvocationException</c> wraps
    /// <c>DllNotFoundException</c> - and the first version of this code knew only the first and the
    /// last, so it recursed into a type it did not recognise, stopped, and let the crash through. The
    /// test that was supposed to prove otherwise had built the chain by hand without the middle layer.
    /// </remarks>
    private static IEnumerable<Exception> Chain(Exception e)
    {
        for (var one = e; one is not null; one = one.InnerException)
        {
            yield return one;
        }
    }

    /// <summary>
    /// `--log --limit 50`, or the default — and never outside the bounds a page has.
    /// </summary>
    /// <remarks>
    /// A number nobody can READ is the default; a number somebody can read but should not have is
    /// clamped rather than refused, because `--limit 100000` is a wish for as much as there is and
    /// an error would answer it with nothing. The plan round asked for this: the CLI is a boundary,
    /// and a boundary that trusts its input is not one.
    /// </remarks>
    internal static int Limit(string[] args, int fallback = Store.RoundsQuery.DefaultLimit)
    {
        var at = Array.IndexOf(args, "--limit");

        return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out var limit)
            ? Math.Clamp(limit, 1, Store.RoundsQuery.MaxLimit)
            : fallback;
    }

    /// <summary>
    /// `--before <cursor>`, or nothing — which asks for the first page.
    /// </summary>
    /// <remarks>
    /// The cursor is opaque here on purpose: it is `started_utc|id`, the pair the list is ordered
    /// by, and only <c>RoundsQuery</c> knows that. This checks that a value was given at all; a
    /// value it cannot use is treated there as absent, which asks for the first page.
    /// </remarks>
    internal static string Before(string[] args)
    {
        var at = Array.IndexOf(args, "--before");

        return at >= 0 && at + 1 < args.Length ? args[at + 1] : string.Empty;
    }

    /// <summary>
    /// Whether the caller speaks the paged shape.
    /// </summary>
    /// <remarks>
    /// The compatibility hinge, and it is one flag. An extension that predates paging never sends
    /// it, so a NEW binary answers it exactly as it always did — findings inline, no totals — and
    /// nothing goes silently empty in the field. A NEW extension always sends it, so an OLD binary
    /// refuses the unknown argument with exit 64 and the extension retries without it.
    /// </remarks>
    internal static bool Paged(string[] args) => Array.IndexOf(args, "--paged") >= 0;

    /// <summary>
    /// `--since &lt;instant&gt;`, written the way `started_utc` is stored — empty when absent, null when
    /// it is not an instant.
    /// </summary>
    /// <remarks>
    /// The period switch on the page's *What it keeps missing* (2026-09-25). Refused rather than
    /// ignored: a malformed period that quietly became all time is the one failure this flag must not
    /// have. The comparison in <c>RoundsQuery</c> is textual, which is why the value is re-written as
    /// `"O"` UTC — seven fractional digits and a `Z`, exactly like the column.
    /// </remarks>
    private static readonly string[] IsoInstants =
    [
        "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
        "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
    ];

    internal static string? SinceOf(string[] args)
    {
        var at = Array.IndexOf(args, "--since");
        if (at < 0)
        {
            return string.Empty;
        }

        // Exactly one: two periods are no period, and taking the first let argument ORDER decide the
        // request's meaning. (codex, the code round.)
        var once = Array.LastIndexOf(args, "--since") == at;

        // ISO 8601 only: TryParse also took "9/25/2026", which is a guess about a culture, not an
        // instant. (Our own code reviewer, the code round.)
        return once && at + 1 < args.Length && TryParseInstant(args[at + 1], out var instant)
            ? instant.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>
    /// An ISO-8601 instant, or nothing — the ONE parse <c>--since</c> and <c>--round-counts --now</c>
    /// share, so a second mode cannot come to accept a date the first refuses.
    /// </summary>
    internal static bool TryParseInstant(string text, out DateTimeOffset instant) =>
        DateTimeOffset.TryParseExact(
            text, IsoInstants, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out instant);

    internal static async Task<int> AskLocalAsync(string[] args)
    {
        var flags = Flags(args);
        var model = flags.GetValueOrDefault("--model", string.Empty);
        var promptFile = flags.GetValueOrDefault("--prompt-file", string.Empty);
        var schemaFile = flags.GetValueOrDefault("--schema-file", string.Empty);
        var outFile = flags.GetValueOrDefault("--out", string.Empty);
        var reasoningEffort = flags.GetValueOrDefault("--reasoning-effort", string.Empty);
        var maxTokens = int.TryParse(flags.GetValueOrDefault("--max-tokens", ""), out var cap) && cap > 0
            ? cap
            : 8192;

        if (promptFile.Length == 0 || outFile.Length == 0)
        {
            // 65, never 64: this binary KNOWS the mode and is refusing the request. 64 is how a
            // caller detects a binary too old for a mode, and a request fault wearing it would send
            // the caller looking for an older shim (`.agents/PROJECT.md`; §9.7 of the feature-review
            // plan, which found this answering 64).
            Note("--ask-local needs --prompt-file and --out");
            return 65; // EX_DATAERR
        }

        // Hoisted out of the try because the CATCH has to name them: how long this waited and what
        // it was waiting for is the whole difference between "your engine is down" and "your engine
        // is slower than the deadline you gave it".
        var deadline = int.TryParse(flags.GetValueOrDefault("--timeout-seconds", ""), out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : TimeSpan.FromMinutes(10);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        var untilUtc = DateTime.UtcNow + deadline;
        // Inside the deadline: looking for the engine is part of this reviewer's time.
        var address = await Runners.Reviewers.LocalEngineAddress.OfAsync(flags.GetValueOrDefault("--endpoint", string.Empty), model, deadline);
        var endpoint = address.Endpoint;

        try
        {
            var prompt = await File.ReadAllTextAsync(promptFile);
            // A missing schema is refused, not substituted. `{}` was the fallback here — the same
            // unconstrained request that `LocalAsk.RequestBody` was corrected to refuse, left
            // behind in the caller when it was removed from the callee. One decision in two places
            // is how it survived; GPT-5.6-Luna found it on 2026-09-02, and it was the finding this
            // record's author wrongly judged already-fixed from memory.
            if (schemaFile.Length == 0 || !File.Exists(schemaFile))
            {
                Note($"--ask-local needs a finding schema and none was at '{schemaFile}', so no "
                     + "request was sent: an unconstrained request is answered with an invented "
                     + "shape after a full generation has been paid for.");

                return 65; // EX_DATAERR
            }

            var schema = await File.ReadAllTextAsync(schemaFile);
            // Seeded from the prompt BYTES, not from the clock and not from a per-process hash: the
            // same round asked twice is the same request, which is what makes a local reviewer
            // reproducible at all.
            var seed = Runners.Reviewers.LocalAsk.SeedFor(prompt);
            string body;
            try
            {
                body = Runners.Reviewers.LocalAsk.RequestBody(model, prompt, schema, seed, reasoningEffort, maxTokens);
            }
            catch (System.Text.Json.JsonException ex)
            {
                // Before the card is spent. An unconstrained request is answered with an invented
                // shape by every local model tried, so sending one would buy a full generation and
                // an unparseable round — the gate's own reviewers caught that contradiction in an
                // earlier version of this code.
                Note($"the finding schema at {schemaFile} does not parse, so no request was sent: {ex.Message}");

                return 65; // EX_DATAERR
            }

            // ONE CALLER AT A TIME on this engine, across every process on this machine. The
            // scheduler serialises the reviewers of one server, and this machine runs several MCP
            // clients at once, each with a server of its own — three requests on one card is what
            // turned a 30-second reviewer into two cancelled at 590 s.
            //
            // The wait is bounded by the SAME deadline the work has, so a queue cannot quietly eat a
            // reviewer's budget and then be reported as a slow engine. They are different problems
            // with different cures, and the messages say which one happened.
            var engineKey = Runners.Reviewers.LocalRuntime.EngineKey(endpoint);
            using var lease = await Runners.Reviewers.EngineLease.AcquireAsync(
                engineKey,
                untilUtc,
                // Built where it is RECOGNISED, never here. Composed inline, this sentence had
                // nothing tying it to whatever was supposed to tell it apart from a verdict — and
                // nothing did: on 2026-09-08 a round reported forty-five characters of it, cut
                // mid-word, in place of the cure printed directly underneath.
                (soFar, ahead) => Note(
                    Runners.Reviewers.LocalAsk.WaitingMessage(endpoint, ahead, soFar, model, Environment.ProcessId)));

            if (lease is null)
            {
                Note(Runners.Reviewers.LocalAsk.QueuedOutMessage(endpoint, deadline));

                return 69; // EX_UNAVAILABLE
            }

            // What is LEFT of the deadline, never the whole of it again: the wait was part of it.
            // And when nothing is left, the question is not asked at all — a five-second floor here
            // would run the reviewer PAST the deadline its executor is enforcing, which is the one
            // way this could report work nobody was waiting for any more. (codex, code round.)
            var remaining = untilUtc - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                Note(Runners.Reviewers.LocalAsk.QueuedOutMessage(endpoint, deadline));

                return 69; // EX_UNAVAILABLE
            }

            if (await address.WhyNotNowAsync(model, remaining) is { Length: > 0 } gone)
            {
                Note(Runners.Reviewers.LocalAsk.UnreachableMessage(endpoint, gone));

                return 69; // EX_UNAVAILABLE
            }

            var thinking = System.Diagnostics.Stopwatch.StartNew();
            using var http = address.Client(untilUtc - DateTime.UtcNow is var left && left > TimeSpan.Zero ? left : TimeSpan.FromMilliseconds(1));
            using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
            using var response = await http.PostAsync($"{endpoint.TrimEnd('/')}/chat/completions", content);
            var text = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                Note($"the local engine answered {(int)response.StatusCode}: {Trim(text)}");
                return 70;
            }

            // Recorded only for a run that WORKED. An endpoint answering 404 in three milliseconds is
            // not a three-millisecond run, and averaging it in would tell the next person queued that
            // their wait is nearly over. (gemini, code round.)
            lease.Record(engineKey, model, thinking.Elapsed);

            var answer = Runners.Reviewers.LocalAsk.ReadAnswer(text);
            // The usage goes out BEFORE the answer is judged, as the api shim's does: a refused generation spent the
            // card all the same, and a usage line printed only after a kept answer reported a cut one as zero tokens.
            Console.Out.WriteLine($"{{\"tokensIn\":{answer.Usage.TokensIn},\"tokensOut\":{answer.Usage.TokensOut}}}");
            if (Runners.Reviewers.LocalAsk.CutRefusal(answer, endpoint, maxTokens, reasoningEffort) is { } cut)
            {
                Note(cut);
                return 70;
            }

            if (answer.Content is null)
            {
                Note($"the local engine returned no message content: {Trim(text)}");
                return 70;
            }

            await File.WriteAllTextAsync(outFile, answer.Content);

            return 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            // Named rather than swallowed: "connection refused at 11434" is a sentence somebody can
            // act on, and an unreachable engine is an ordinary state of a machine.
            // A TaskCanceledException here is this shim's own deadline, and saying so is the
            // whole reason it has one: "no answer in 290s" is a sentence about the model being slow,
            // while being killed by the executor says nothing at all.
            // A cancellation is only "too slow" when the deadline is what expired. The same
            // exception arrives when the round is abandoned or the client goes away, and claiming
            // the engine missed a deadline it never reached would be a confident lie — raised in
            // this change's code round.
            Note(ex switch
            {
                TaskCanceledException when waited.Elapsed >= deadline - TimeSpan.FromSeconds(1) =>
                    Runners.Reviewers.LocalAsk.TooSlowMessage(endpoint, waited.Elapsed, deadline),
                TaskCanceledException =>
                    $"this reviewer was cancelled after {waited.Elapsed.TotalSeconds:F0}s of the "
                        + $"{deadline.TotalSeconds:F0}s it was given — the round ended, or the client "
                        + "went away. The engine at " + endpoint + " was not asked to stop by us.",
                _ => Runners.Reviewers.LocalAsk.UnreachableMessage(endpoint, address.Looked.Length > 0 ? $"{ex.Message}; {address.Looked}" : ex.Message),
            });

            return 69; // EX_UNAVAILABLE
        }
    }

    private static string Trim(string text) =>
        text.Length <= 300 ? text.Replace('\n', ' ') : text[..300].Replace('\n', ' ') + "…";

    /// <summary>`--flag value` pairs. An odd trailing flag simply has no value.</summary>
    internal static Dictionary<string, string> Flags(string[] args)
    {
        var flags = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length - 1; i += 1)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal)
                && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                flags[args[i]] = args[i + 1];
            }
        }

        return flags;
    }

    /// <summary>Why serve may not serve here — the named root is confirmed absent — or empty when it may. Pure over the reads.</summary>
    internal static string ServeRefusal(Func<string, string?> env, Func<string, FileAttributes> attributesOf) =>
        Server.PanelSettings.NamedRootMissing(env, attributesOf) is { Length: > 0 } missing
            ? missing + " This server refuses every tool until it does: restore it, then restart the MCP server."
            : string.Empty;

    /// <summary>
    /// The server a client is given while the named data folder is missing: the real tool list over stdio, every call an
    /// MCP error carrying <paramref name="reason"/> (<see cref="Server.RefusingServiceSource"/>). It writes nothing to disk —
    /// the reason goes to stderr, which a client keeps as this server's log — and it does not watch for the folder: the
    /// person restores it and restarts the server, as the reason says.
    /// </summary>
    /// <returns>74 when the client leaves — the extension words 74 as "could not use its data directory".</returns>
    private static async Task<int> RefusingServeAsync(string reason)
    {
        Note(reason);
        var options = new McpServerOptions
        {
            ServerInfo = new Implementation { Name = ServerName, Version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0" },
            ServerInstructions = Instructions,
            ToolCollection = [.. Tools.All(new Server.RefusingServiceSource(reason))],
            PromptCollection = [.. Prompts.All()],
        };
        RenamedTools.HideFromLists(options);
        using var stopping = new CancellationTokenSource();
        using var terminated = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, context =>
        {
            context.Cancel = true;
            stopping.Cancel();
        });
        using var interrupted = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGINT, context =>
        {
            context.Cancel = true;
            stopping.Cancel();
        });
        await using var transport = new StdioServerTransport(ServerName);
        // The token alone does not end a blocked stdin read (ServeAsync says so): the stop closes the transport too.
        using var unblock = stopping.Token.Register(() => _ = transport.DisposeAsync().AsTask());
        await using var server = McpServer.Create(transport, options);
        try
        {
            await server.RunAsync(stopping.Token);
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // A signal, or the client going away: the ending of a server that had nothing to do.
        }

        return 74; // EX_IOERR
    }

    /// <summary>
    /// How the v2 migration writes a notice (E1.S4): through <see cref="NoticeWriter"/> — the one writer thread every notice of this server goes through —
    /// and then it WAITS for the writer to drain, so "accepted" means "on disk" before the migration goes on to convert the session the notice is about
    /// (the migration reads the line back before it does). The wait is bounded by <see cref="NoticeWriter.DrainBudget"/>. Here, in <c>Program</c>, because
    /// the census of who composes a <see cref="Noticing"/> and who reaches for the shared writer names this file and no other.
    /// </summary>
    internal static Func<ServerNotice, bool> MigrationNotices(Func<string, string?> env, NoticeWriter writer, Serilog.ILogger log, string run) =>
        Noticing.Through(writer, env, log, run).Settled;

    private static async Task<int> ServeAsync()
    {
        // The credential word list is EXERCISED here — before the logger, the settings and the
        // transport — so a published Native-AOT build that dropped the embedded resource refuses to
        // serve, loudly, instead of redacting server-notices.jsonl with an empty list on somebody's
        // machine. Here and not in Main: a one-shot mode is selected by args[0] before any
        // transport is opened (PROJECT.md), and --version must not be able to fail on a word list
        // it never uses. The release smoke runs a real `initialize` over stdio against the
        // published binary, which is what makes this line a check rather than a comment.
        CredentialWords.EnsureLoaded();

        // A NAMED data folder that is confirmed absent is never created by this server (the "names and a missing root" plan,
        // story 3.2): BEFORE the logger — whose file sink is the first thing that would make it — serving branches into a
        // server that answers the protocol and refuses every tool by name. No host, notices, run marker, sweep or survey.
        if (ServeRefusal(Environment.GetEnvironmentVariable, File.GetAttributes) is { Length: > 0 } refused)
        {
            return await RefusingServeAsync(refused);
        }

        // Resolved once, for the log's root and for the run marker: a local, not a member, so the
        // census of what answers a `ResolvedDataDir` (TheOneAppendTests) still names every road.
        var dir = SettingsFile.DataDirFrom(Environment.GetEnvironmentVariable);

        // stdio host → the console sink goes to stderr (logging-serilog.md, stdio hosts).
        // Not `using`: the `finally` disposes it, LAST and under a guard (HostCrash.Flushed), so a
        // crash's own sentence is flushed and a failing flush cannot replace the crash being reported.
        var log = ServiceDefaults.CoaiLogging.CreateDewFlowLogger(
            AppName,
            consoleToStdErr: true,
            // Beside the sessions and the database, not beside the binary: the data directory is the
            // one place a person is told about, and the binary's is inside the extension's storage.
            logsRoot: ServiceDefaults.CoaiLogPath.RootFor(dir.Path));
        // Taken ONCE, here, so the `finally` below cannot start a writer only to drain nothing —
        // and so story 2.3.2 has an instance to hand to the host rather than each caller reaching
        // for the static.
        //
        // It is the process-global writer, and draining it CLOSES it for good. That is right for a
        // server whose `ServeAsync` runs once and then the process leaves, and it is the reason
        // story 2.3.2 moves ownership into the host: once reviewer and startup notices have their
        // own producers, a producer that outlives this `finally` would be refused as closing rather
        // than written. (codex, on the code round.)
        var notices = NoticeWriter.Shared;

        // This start's identity, and the marker that says it is alive: written, the dead swept and
        // recorded, then beaten on a thread of its own (RunLife says why its own). Before the `try`, so
        // the `finally` always has it to stop. The death and the crash records go through the
        // CONFIRMED append, not the queue: whether this run clears its marker depends on the crash
        // being on disk, and a sweep's claim is released only once its record landed. (Epic 3.)
        var run = RunIds.New();
        Func<ServerNotice, bool> recorded = notice => ServerNotices.Append(dir, notice);
        var life = RunLife.Start(RunMarkers.Of(dir, run, log), recorded, log);
        Exception? crash = null;
        // A client stops its server with a SIGNAL, and with no handler the runtime left at once — the
        // `finally` below never ran and the marker was left for the next start to call a death (issue
        // #514). The first signal now stops serving and lets this method end the ordinary way.
        using var stopping = new CancellationTokenSource();
        var stop = new ServeStop(stopping, life.Clear, Environment.Exit, ServeStop.Grace, log);
        using var signals = stop.Register();
        try
        {
            // The file the extension writes is the base; the client config env overrides it — a
            // variable in the client is more specific than a file any window may rewrite.
            // Composed here rather than at the host below, because the FIRST thing that writes a
            // notice is the settings layering on the next line — the adoption of a legacy root
            // settings file happens before there is a host to own anything.
            var noticing = Noticing.Through(notices, Environment.GetEnvironmentVariable, log, run);
            var dataDir = dir.Path; // the one resolution above, not a second one
            // The v2 data migration, once, before anything reads the folder (E1.S4): only a v2 build, only with no marker of these tables. Never throws and never
            // writes stdout; a lease held elsewhere, a read-only folder or deferred objects are a warning here and the next start tries again.
            Server.Migrations.MigrateV2Mode.RunAutomatic(
                dataDir,
                typeof(Program).Assembly.GetName().Version ?? new Version(0, 0, 0),
                sentence => log.Warning("{Detail}", sentence),
                MigrationNotices(Environment.GetEnvironmentVariable, notices, log, run));
            var configuration = SettingsFile.Layer(
                dataDir,
                Environment.GetEnvironmentVariable,
                // The adoption of a legacy root settings file is exactly the class of thing the
                // `data directory:` notes below carry, so it goes out the same way and reads the
                // same in the log — AND, since story 2.3.3, onto the page a person actually looks at.
                note => StartupNotices.Adopted(note, SettingsFile.PathFor(dataDir), noticing, log));
            var settings = PanelSettings.FromEnvironment(configuration);
            // The claude key pool follows its sources (the COAI_CLAUDE_KEY_* variables, the keys file): a new key is added, a changed one replaced, a missing one disabled. Logs counts only.
            Server.Keys.KeyStartup.Sync(dataDir, configuration, log);
            // The tracker is what lets a LATER server collect reviewers this one leaves behind if
            // it dies: the timeout kill is performed by the parent, so it cannot run when the
            // parent is what went away.
            var tracking = new Runners.Processes.ProcessTracking(
                settings.DataDir,
                message => log.Warning("process tracking: {Detail}", message));
            var launcher = new ProcessLauncher(tracking);

            // The vault read and the first service — every startup sweep — are the slow half of a start, and a client
            // gives a server about thirty seconds to answer `initialize`. They used to run before the transport, and on
            // 2026-10-06 that took 19–32 s in the logs and 30–62 s on a copy of the data: the client killed the server
            // and started another, seven sessions at once. So they run in the BACKGROUND, the transport starts at once,
            // and the first tool call waits for them (StartingHost, D2).
            // Its own stop, linked to the signal and cancelled when serving ends however it ends: a client closing stdin
            // sends no signal, and must not leave a `creds` child and a half-built service running behind it.
            using var startStop = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token);
            var starting = StartingHost.Start(
                () => StartedAsync(configuration, settings, launcher, noticing, log, startStop.Token), startStop.Token);

            // A setting this build cannot understand is said out loud at startup, because the
            // alternative is what actually happened: a configuration that had been applied, read and
            // reloaded correctly looked broken for twenty minutes, and the one thing that would have
            // ended it in a second was this line.
            //
            // The STORAGE notes are gathered here and deliberately not inside the settings: they are
            // the only two that have to look at the disk — is there a database loose in a shared
            // root, is this side's directory new — and a settings record that stats a configured NAS
            // would make `--version` hang on an unreachable mount rather than answer. Raised on both
            // code rounds (issue #115).
            var storage = PanelSettings.StorageNotes(Environment.GetEnvironmentVariable);
            StartupNotices.Record(settings, storage, noticing, log);

            try
            {
                var options = new McpServerOptions
                {
                    ServerInfo = new Implementation
                    {
                        Name = ServerName,
                        Version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
                    },
                    ServerInstructions = Instructions,
                };
                options.ToolCollection ??= [];
                foreach (var tool in Tools.All(new Server.WorkedWith(starting)))
                {
                    options.ToolCollection.Add(tool);
                }

                // And the one PROMPT, which is the person's own trigger: `/mcp__coai__cons` in a
                // client that lists them. A prompt calls nothing — it hands the assistant a message —
                // so every cap, refusal and invariant the tool has still applies to what it decides.
                options.PromptCollection ??= [];
                foreach (var prompt in Prompts.All())
                {
                    options.PromptCollection.Add(prompt);
                }

                // The v1 names stay callable for older clients and are not listed (RenamedTools).
                RenamedTools.HideFromLists(options);

                // The client closing stdin is the HOST ending: the host's stopping token (startStop) fires BEFORE the SDK sees its input
                // end and cancels the in-flight requests' own tokens (E3.S2 of the "round counter tail E3" plan;
                // InputEndSignallingTransport). That token is only OBSERVED by a round (RoundCancellation): it ends no round by itself and
                // is filed as a cause (hostStopped) only when a caller's token is wired and fires while the host is stopping. No review
                // tool passes the request's token today, so a stopping host's rounds simply run to their clock or the process's end.
                await using var transport = new InputEndSignallingTransport(new StdioServerTransport(ServerName), startStop.CancelAsync, log);
                // The token alone does not end a blocked stdin read — measured on Linux, RunAsync was still running
                // three seconds after the signal and the deadline had to end the process, notices undrained. So the
                // stop also closes the transport, which ends the read. (Found by the signal test's own stderr check.)
                using var unblock = stopping.Token.Register(() => _ = transport.DisposeAsync().AsTask());
                // A start that FAILS closes the transport as well, so serving ends and the crash is recorded below — what
                // happened when the start still ran before serving.
                _ = starting.Started.ContinueWith(
                    _ => { if (starting.Failed) { _ = transport.DisposeAsync().AsTask(); } },
                    CancellationToken.None, TaskContinuationOptions.NotOnRanToCompletion, TaskScheduler.Default);
                await using var server = McpServer.Create(transport, options);
                // The consultation sweep, while serving and not only at start: an idle consultation is closed
                // within a minute of its budget instead of reading `open` until the next start. Its own token,
                // cancelled when serving ends however it ends — a client closing stdin sends no signal. It begins
                // once the start has built the service, and beats as often as COAI_SWEEP_SECONDS says.
                using var serving = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token);
                var sweeping = ConsultationSweeper.RunAsync(starting, settings.Pace.SweepEvery, log, serving.Token);
                // What `--consultants` would answer, written for the other side to read (epic 4, E4.1): on the thread pool,
                // its own catch-all inside — startup does not wait on four CLIs' versions, and nothing it does touches stdout.
                // Once per window for every server on this data directory (ConsultantsSurveyClaim). Cancelled with serving,
                // which kills a probe still running.
                var surveying = ConsultantsReadMode.WriteInBackground(settings, launcher, log, noticing, serving.Token);
                // The role jobs a dead runner left (epoch 3 E1 s1): one look at each job not over, then the retention. Background, never fatal.
                // The shared conventions (plan "conventions without pins"): the current source refreshed in the background, never blocking, never fatal.
                var conventionsRefresh = Conventions.ConventionsCopy.RefreshInBackground(dataDir, launcher, log, serving.Token);
                var sweepingRoles = Server.RoleJobs.RoleJobStartup.SweepInBackground(dataDir, Roles.RolesMode.Layered(Environment.GetEnvironmentVariable), log, noticing, serving.Token);
                // The gate files and decisions the database does not have yet (issue #1228): from before the tables, or after a write that failed. Background, never fatal.
                var takingOver = Server.Gates.GateProjection.CatchUpInBackground(dataDir, log, serving.Token);
                // The data folder backup (E2): once the start is READY and a delay has passed, one look at local files and, when a backup is due, a detached `--backup --if-due`.
                // Nothing here runs before the transport, and it opens no backup folder.
                var scheduling = Server.BackupScheduler.RunInBackground(
                    starting.Ready, new Server.BackupSchedulerOptions(Environment.GetEnvironmentVariable, TimeProvider.System, Server.BackupPace.Of(Environment.GetEnvironmentVariable), log), serving.Token);
                // Whether each consultant of this server's kind of caller answers now (issue #1266): one serving coai-mcp per side asks, and only while coai is being worked with.
                var greeting = Server.HelloLoop.RunInBackground(starting, log, serving.Token);
                try
                {
                    await server.RunAsync(stopping.Token);
                }
                finally
                {
                    await serving.CancelAsync();
                    await startStop.CancelAsync();
                    // ONE bounded wait, well inside the signal's grace so the notices still drain: the stop cuts a survey's
                    // probes, the vault read and the sweeper's wait short, and an ending process does not wait on a start
                    // still sweeping or a beat still running (the code round, codex and gemini, 2026-10-07).
                    await StartingHost.Ended(Task.WhenAll(sweeping, surveying, sweepingRoles, conventionsRefresh, takingOver, scheduling, greeting, starting.Started), StartingHost.EndBudget);
                }
            }
            catch (Exception) when (starting.Failed)
            {
                // Whatever serving met — a read that ended because the failed start closed the transport, a transport
                // already disposed when the server was built over it — the failed start is the story, told below as
                // the crash it is (ServerStartFailed, so no filter below takes it for a client that went away).
            }

            starting.ThrowIfFailed();
            return Ended(stopping, string.Empty);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Asked to stop by a signal, which is an ending and not a failure.
            return Ended(stopping, string.Empty);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            // The client went away mid-stream — or the stop closed the transport under a read. Not a failure of ours.
            return Ended(stopping, "the MCP client closed the connection.");
        }
        catch (Exception e)
        {
            // Anything else used to escape the process, and the RUNTIME printed it — unredacted — to
            // the stderr an MCP client captures as this server's log. Now it is said redacted, written
            // down in the `finally`, and the exit is non-zero. (Story 3.2; HostCrash says the rest.)
            crash = e;
            return HostCrash.Handled(e, log);
        }
        // A notice is handed to one background thread and the caller returns; without this, a
        // refusal answered as the client hangs up is one the panel never shows. A `finally` is what
        // covers every road out — both `return 0`s and the crash above.
        finally
        {
            await EndedAsync(life, notices, crash, run, recorded, log);
            stop.Ended();
        }
    }

    /// <summary>
    /// An ordinary end of serving, said the way it happened: stopped by a signal, or the client's own ending.
    /// </summary>
    /// <remarks>
    /// The signal is checked first on every road, because the stop closes the transport and that surfaces as
    /// an input ending or a disposed stream — a person reading the log is told which it really was.
    /// </remarks>
    private static int Ended(CancellationTokenSource stopping, string otherwise)
    {
        var said = stopping.IsCancellationRequested ? "stopped by a signal." : otherwise;
        if (said.Length > 0)
        {
            Note(said);
        }

        return 0;
    }

    /// <summary>
    /// The slow half of a start, run in the background (<see cref="StartingHost"/>): the vault, the <c>starting:</c>
    /// line, and the first service with every startup sweep.
    /// </summary>
    private static async Task<PanelServiceHost> StartedAsync(
        Func<string, string?> configuration,
        PanelSettings settings,
        ProcessLauncher launcher,
        Noticing noticing,
        Serilog.ILogger log,
        CancellationToken stop)
    {
        // The key from the layered configuration, where the panel wrote it — not the raw environment,
        // which no spawn of the extension's puts it in (2026-10-01). The stop reaches the child: a server
        // asked to end while `creds` is still answering does not wait the vault's thirty seconds.
        var keys = await KeyVault.ForThisMachine(launcher, Environment.GetEnvironmentVariable).ReadFromConfigurationAsync(configuration, stop);
        // The launcher answers a child it killed for the stop as TIMED OUT, so the vault says "timed out" — false — and the
        // start would go on building a service in a process that is ending. A stop that came during the read ends it here.
        stop.ThrowIfCancellationRequested();
        var vaultReadUtc = keys.Available ? DateTime.UtcNow : default;
        log.Information("starting: {Providers} enabled, vault: {Vault}",
            string.Join(",", settings.Providers.Where(p => p.Enabled).Select(p => p.Provider)),
            keys.Available ? "keys loaded" : keys.Unavailability);
        GeminiFamilyServersSaid(settings, log);

        // The file the panel writes is re-read per call, so a vendor or a threshold changed
        // in the Settings tab reaches the NEXT round without restarting the MCP client.
        // ONE composition, handed to the host, which holds it and gives it to every service it
        // builds — the rebuild on a settings change included. A defaulted parameter anywhere on
        // that road is the trap the plan round named: production takes the quiet path while
        // every injected test passes. (gemini and codex, on story 2.3.2's plan round.)
        // The host's stopping token rides the same road (D4): a local round that ends
        // cancelled can then tell a host stop from a withdrawal.
        var host = new PanelServiceHost(
            Environment.GetEnvironmentVariable, keys, vaultReadUtc, launcher, log, noticing, stop);
        log.Debug("started: the first service is built and its startup sweeps are done");

        return host;
    }

    /// <summary>
    /// A reviewer starts no MCP server (issue #514) — except where its CLI cannot be told so.
    /// </summary>
    /// <remarks>
    /// agy and gemini read their servers from a global file and take no per-launch switch, so a server
    /// named there is started by every such reviewer. Said once per start, where a person reading the log
    /// finds it, rather than silently loaded.
    /// </remarks>
    private static void GeminiFamilyServersSaid(PanelSettings settings, Serilog.ILogger log)
    {
        var enabled = settings.Providers.Any(p => p.Enabled && p.Provider is "antigravity" or "gemini");
        if (enabled && NoMcpServers.GeminiFamilyConfigured() is { Count: > 0 } loaded)
        {
            log.Warning(
                "agy/gemini reviewers will start the MCP servers their own files name — {Servers} — because those CLIs have no switch to start none; remove them from ~/.gemini/config/mcp_config.json or ~/.gemini/settings.json if reviewers should not have them",
                string.Join(", ", loaded));
        }
    }

    /// <summary>
    /// The end of a serving run, in the one order that is safe: stop the beat, drain the queue, write
    /// the crash down if there was one, clear the marker if nothing needs it any more, flush the log.
    /// </summary>
    /// <remarks>
    /// <para>The beat stops FIRST, or one landing after the clear re-creates the marker and a later
    /// start records a clean exit as a death. (gemini, the plan round.)</para>
    /// <para>The marker is cleared only when the run ended cleanly OR its crash record is known to be
    /// on disk. A crash that could not be written leaves the marker behind on purpose: the next start
    /// then records the run as an unclean exit, which is less precise than the crash and far better than
    /// nothing. (local, the plan round.)</para>
    /// </remarks>
    internal static async Task EndedAsync(
        RunLife life,
        NoticeWriter notices,
        Exception? crash,
        string run,
        Func<ServerNotice, bool> recorded,
        Serilog.Core.Logger log)
    {
        await life.StopAsync();
        Unresolved(Draining(notices, log), log);
        if (crash is null || CrashRecorded(crash, run, recorded))
        {
            life.Clear();
        }

        HostCrash.Flushed(log);
    }

    /// <summary>The crash, stamped as this run's, through the confirmed append and within the drain's budget.</summary>
    private static bool CrashRecorded(Exception crash, string run, Func<ServerNotice, bool> recorded) =>
        HostCrash.Recorded(
            Noticing.Stamped(HostCrash.Of(crash, DateTime.UtcNow), run, Environment.ProcessId),
            recorded,
            NoticeWriter.DrainBudget);

    /// <summary>
    /// Drains, and says so BEFORE the wait when there is anything to wait for.
    /// </summary>
    /// <remarks>
    /// A session closing with a slow share can sit in the drain for the whole budget, and the only
    /// message used to arrive after it — so the person closing their client saw a server that looked
    /// hung. One line first, and only when something is actually queued. (The code round.)
    /// </remarks>
    internal static int Draining(NoticeWriter notices, Serilog.ILogger log)
    {
        if (!notices.Idle(TimeSpan.Zero))
        {
            log.Information("writing down the last notices before this run ends");
        }

        return notices.Drain(NoticeWriter.DrainBudget);
    }

    /// <summary>What the writer could not account for on the way out, said rather than swallowed.</summary>
    /// <remarks>
    /// UNRESOLVED and not "lost": a record dequeued and mid-append when the bound expired may
    /// already be on disk. What this number means is what this process cannot vouch for.
    /// </remarks>
    internal static void Unresolved(int notices, Serilog.ILogger log)
    {
        if (notices == 0)
        {
            return;
        }

        log.Warning("{Notices} notice(s) were still unwritten when this run ended", notices);
    }

    internal const string Instructions = """
        ConnectOtherAIs: a review gate run by OTHER vendors' models over your plan and code.
        It is ADDITIONAL: run your own review and start both AT ONCE. Another
        vendor's model answers what your own is worst placed to answer; your reviewers read
        the change in context. Nothing waits for a person: a round nobody answered says `not_reviewed`.
        The protocol: `open` a session for the repo+branch. `review_plan` sends the plan to
        every enabled provider; `resolve` records an accept/reject for EVERY finding (a rejection needs a reason).
        Repeat until the verdict advances the stage (`proceed`, `good_enough` or `not_reviewed`), `resolve`,
        implement, then `review_code`, `resolve`, fix — the same loop. `review_code` REFUSES until the plan
        stage advanced. Once the tests are written, `review_tests` (after the code stage) checks they are the
        fewest that guarantee quality.
        `providers` says what is configured; `status` re-orients a resumed conversation;
        `help` explains coai and its messages: call it when the person asks;
        `consask` puts a question to other models before you ask the person in your own conversation.
        Two rules:
        1. Reject in round ONE, not when the rounds run out. Accepting to please stops the loop
           converging: each accepted finding rewrites the plan, so the next round meets fresh text
           and the count never falls.
        2. Nothing holds the gate: `not_reviewed` and `good_enough` advance on `resolve` like `proceed`.
           Say in your summary what was not reviewed, or which findings you declined, and why.
        `cons` is OWED before the plan, over the plan, before `show_variants` and `show_manual_tests` (`nextStep` names the `step`);
        also for when YOU are stuck: an independent model reads this checkout read-only with its
        uncommitted diff and answers advice, not orders — verify it, then report back on the same
        consultationId, and record how it ended with `cons_close`. Several models may answer at once, each in its own fence. The person can ask for one themselves with the `cons` PROMPT.
        """;

    /// <summary>
    /// The version stamped into this binary, or <c>0.0.0</c> when nothing stamped it.
    /// </summary>
    /// <remarks>
    /// <para><b>Never a default 1.0.0.</b> An unstamped build must read as OLDER than every
    /// published release, because the panel compares this number against the newest tag: a 1.0.0
    /// would have suppressed the update button for ever. <c>Version</c> is therefore pinned to
    /// <c>0.0.0</c> in the csproj and the release passes the tag's version over it.</para>
    /// <para>The release smoke step asserts this equals the tag, so a stamping step that stops
    /// working fails the release rather than shipping a binary that misreports itself.</para>
    /// </remarks>
    internal static string VersionText =>
        VersionFrom(typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>
    /// The version out of an informational version string — pure, so it is a table in the tests.
    /// </summary>
    /// <remarks>
    /// Everything from the FIRST <c>+</c> is dropped, not a <c>+sha</c> suffix specifically: source
    /// link stamps a commit there, and a build server is free to stamp something else. Whatever it
    /// is, it is build metadata and not a version anyone can compare.
    /// </remarks>
    internal static string VersionFrom(string? informational)
    {
        var text = (informational ?? string.Empty).Trim();
        var plus = text.IndexOf('+', StringComparison.Ordinal);
        var version = (plus < 0 ? text : text[..plus]).Trim();

        return version.Length == 0 ? "0.0.0" : version;
    }

    internal const string HelpText = """
        coai-mcp — the ConnectOtherAIs review-gate MCP server.

        Without arguments it is the MCP server: an MCP client starts it and speaks JSON-RPC over stdio. Each argument below is a mode that
        does one thing and ends.
        `--help` (also `-h`, `help`) prints this text. `--version` (also `-v`, `version`) prints the version this binary was stamped with, and nothing else.
        `--providers` prints which models are configured and which of them can run, as JSON — what the `providers` tool answers.
        `--host-facts` prints what this machine is (kind of host, kernel, which CLIs may run here) as one line of JSON. It reads no data folder.
        `--ask-local --model <id> --prompt-file <p> --schema-file <s> --out <answer> [--endpoint <base>] [--timeout-seconds n] [--max-tokens n]
        [--reasoning-effort e]` sends one review to a model server on this machine; without `--endpoint` it looks for one. A review round starts it.
        `--ask-remote --server <address> --vendor <id> --prompt-file <p> --out <answer> [--model <id>] [--role <id>] [--token-file <p>] [--job-file <p>]
        [--effort e] [--system-prompt-file <p>] [--timeout-seconds n] [--vendor-timeout-seconds n]` sends one review to a Team server. A review round starts it.
        `--ask-api --vendor <id> --endpoint <base> --model <id> --dialect <name> --prompt-file <p>
        --schema-file <s> --out <answer> [--timeout-seconds n] [--max-tokens n] [--reasoning-effort e]
        [--conversation <key>] [--thinking off]` sends one review to a hosted OpenAI-compatible API
        through the vendor MODULE the dialect and model resolve to (openai, xai, qwen, deepseek, glm);
        the key is COAI_API_KEY in the environment, never an argument; the conversation key goes into
        the module's cache-routing header when it names one; `--thinking off` is spelled the way that
        vendor documents it, on a module that has a switch. Exits 0 answered, 65 refused before
        sending, 69 unreachable, 70 not a review (an empty answer, or one cut at the token limit —
        the tokens are still printed), 75 rate-limited (429/503), 77 the key was refused (401/403).
        `--probe-api --vendor <id> [--model <id>] [--endpoint <base>] [--dialect <name>]
        [--timeout-seconds 60]` reads the vault (COAI_CREDS_KEY), lists GET /models and runs the
        request matrix a dialect is written from; prints status codes, model ids, refused fields and
        token counts — vendor text redacted and capped, the key never. 65 bad arguments, 78 no vault.
        `--ask-acp --profile <kimi> --model <id> --cwd <folder> [--deadline-seconds n] [--executable <path>]
        [--session <id>] --home <owned root> --persons-bin <folder> --locks <folder>` (the last three for a profile that needs a home — Kimi)
        runs ONE turn of an ACP agent (`kimi acp`) as this process's child, the prompt read from stdin to
        its end; with --session, the turn continues the session an earlier turn's report named (session/load
        on the same --cwd; the replayed history is never the answer): every permission request refused, reads served only from inside --cwd and never for a
        vendor instruction file, the model checked against the session's own list and set before the
        prompt. The agent starts in an environment built from --home (never inherited) and under a hold
        on the sign-in (--locks) that makes a second Kimi on it wait. Prints one JSON object on stdout
        on every exit — answer, end, usage (the session's tokens from /usage, else notCaptured), refusals,
        tool calls, reads. Exits 0 answered, 65 refused before the agent starts (a bad argument, a Kimi
        without --home/--persons-bin/--locks, an environment that is not coai's, a model the session
        does not offer, a hold that cannot be taken), 69 ended before an answer (not started, another
        Kimi still holds the sign-in, the deadline, cancelled), 70 the agent failed (end session_lost: the
        agent no longer holds the --session), 75 a known spent
        sentence, 76 the stream broke, 77 a known sign-in or plan refusal. On Linux the shim is the child
        subreaper of its agent's tree and ends it by identity (pidfd); `survivors` lists what was still alive.
        `--kimi-clear-marker <path>` deletes ONE Kimi survivor marker (a *.survivors.json file under the Kimi
        lock root, nothing else) once every process it names is gone, and never ends a process: prints one
        JSON object on stdout; exits 0 cleared or no marker, 65 not a marker under the lock root, 75 a named
        process still runs, 74 a process or the file could not be checked.
        `--log --paged [--limit 200] [--before <cursor>]` prints a PAGE of the rounds database as
        JSON, with the totals SQL counted over the whole table; without `--paged` it prints the
        older shape, which carries every listed round's findings inline.
        `--round-counts [--now <utc instant>]` prints, per vendor row, how many DISTINCT rounds ran in
        the trailing 5 h, 24 h and 7 d (plan, code, document and feature apart), the reviewer rows those
        rounds launched, and the rounds per reviewer model where the round recorded one — from the rounds
        database alone, read-only, as JSON; `--now` fixes the clock. A missing database is an empty
        answer and exit 0; a bad argument is 65; a database that will not read is 74 — never 64.
        `--round-counts-merged [--now <utc instant>] [<absolute snapshot path>…]` prints the same counts over this side's
        rounds database AND the round-counts snapshots (`round-counts-snapshot.json`, written beside coai.db by the
        other side's coai-mcp after every round) as one population keyed by the round's key: a round with the same
        integer id in two stores is two rounds, one key in two stores is one. It says which stores it counted (`stores`)
        and which paths it could not read and why (`storesNotIncluded`: missing, unreadable, newer-schema); no path
        answers this side alone. Read-only, as JSON; a bad argument or more than 32 paths is 65; this side's database
        that will not read is 74; a snapshot problem is never an exit code — never 64.
        `--gate-counts [--now <utc instant>] [(--claude-folder | --given-folder) [--store <id>]]` prints how often each stage,
        `cons` and `consask` ran in the trailing 30 days, how many were skipped, and when each last ran — from the rounds database
        alone, read-only, as JSON. A missing database is noughts and exit 0; a stop without a `count` has no table, or no start times, in this database;
        a bad argument is 65, a database or folder that will not read is 74, another store than `--store` is 75 — never 64.
        `--round-authors [--since <utc>] [--until <utc>] [--split <utc>] [--stage code|plan] [--cohort first|corrective|all]
        [--with-before-open] [--kinds <k,…>] [--without-elided] [--with-uncovered] [--add <file.json>]… [--table]` reports who wrote the code
        the reviewed rounds held — coder mix, effort, main model — against what the reviewers found, per cell and per 100 lines the
        reviewers read, from the rounds database alone, read-only. By default it prints ONE JSON document of sums (format 1, no figure, no
        absolute path); `--table` prints the report, header first; `--add` adds the document an earlier run printed (two reports are one
        population only with the same selection and no shared gate session). An association, never a cause. A missing database is an empty
        answer and exit 0; a bad argument or an `--add` that cannot be read or added is 65; a database that will not read is 74 — never 64.
        `--backfill-authors [--since <utc instant>] [--dry-run]` gives every settled plan or code round the authors
        and the size the live path would have written, from this side's own store and transcripts. A writing run
        first makes a VERIFIED backup (SQLite's online backup of coai.db and every session file) in a new folder
        under <data dir>/backfill-backups/ and writes only after it verified; --dry-run reads through a read-only
        connection, writes nothing and makes no backup. It deletes nothing. The summary is JSON on stdout. Exits 0
        done (a missing store included), 65 a bad, repeated or unknown argument, 74 a store or session file that
        will not read or write, a side that has not run the release, or a backup that did not verify, 75 the run
        completed but something was deferred (run it again) — never 64.
        `--backup [--if-due] [--detach] [--data-dir <d>] [--to <d>]` makes ONE verified backup of the data folder into the backup
        folder a person chose (COAI_BACKUP_DIR, or --to), as restore points of the newest seven, each file proved by its SHA-256 read
        back, the database as SQLite's online copy (gzip when it compresses 2 to 1). `--if-due` does nothing when the schedule says nothing
        is due; `--detach` starts the run detached and waits up to 5 s for it to take its lease. `--backup --start-new-series
        [--allow-same-volume]` makes the home in the chosen folder (never over another series, never on the data's own disk without that
        flag) and `--backup --adopt-series` continues the series that is already in it; both copy no data. The folder itself is never made.
        `--backup-status` prints, from local files only, the schedule, the folder, whether a backup is due, the last success and attempt, and
        a live or interrupted run. One JSON object on stdout. `--backup` exits 0 done, nothing due, started or a series made, 65 a bad
        argument, 74 the run failed, 75 another backup holds the lease, 78 nothing to run (no folder, one that overlaps the data, an
        unknown schedule word, no series started) — never 64.
        `--backup-restore --list --from <home>` shows the restore points of a backup home; `--backup-restore --verify-only --from <home> [--id <point>]` checks
        every hash and places nothing; `--backup-restore --from <home> [--id <point>] --to <new or empty folder>` restores a point into a NEW or EMPTY folder through a staging
        folder (beside a folder that is new, inside one that exists, so the target is never renamed), every file checked, never into the data folder (a target that is, is inside, or holds it is refused), never `keys/` or `servers/`; the
        series is pinned while it reads. One JSON object on stdout; exits 0 done, 65 a wrong argument, 74 refused or failed (the sentence names the file) — never 64.
        `--backup-restore … --to <folder> --detach --status-file <file>` runs the same restore as background work that outlives the caller (the way `--backup --detach` runs a backup), and
        writes how it goes — state running, done or failed, with files placed, the result and the sentence — to that file, replaced whole every few seconds; it answers `started` (exit 0) once the file shows the run, or at once what a refused target came to. A restore that was killed leaves a staging folder with a locked marker that the next restore into the folder removes.
        `--backup-restore --repair-rounds <data folder>` writes into the database of a folder restored by hand the settled rounds that its session files hold and the
        snapshot did not (idempotent; the by-hand scripts run it when coai-mcp is on the path, or print it).
        By hand, without coai: scripts/backup/restore-by-hand.sh or restore-by-hand.ps1 (see the README).
        `--findings --session <id> --stage <stage> --number <n>` prints one round's findings; it
        exits 69 when the database has never heard of that round, which is not the same as finding
        nothing.
        `--log --paged` also carries `consultStats`: at which step of the work other models were asked (cons and consask), who answered and who did not, for the period of `--since`.
        `--calls-work <key>` (a work's own `key`) and `--calls-step <step>` choose which calls it lists; the counts stay those of the whole period. 65 when either has no value.
        `--claude-folder` after `--log --paged`, `--findings` or `--findings-many` reads the data folder that Claude Code's
        server uses on this machine: the one its `coai` entry names, then COAI_DATA_DIR, then the default one. The log then
        says it as `store` (id, dataDir, client claude or none, newestRound) and gives each round its whole `row`.
        `--store <id>` with it binds a read to that folder: 75 when it is another one by now, before anything is read.
        74 when the folder cannot be known or is not there. `--given-folder` in place of it answers the same for the folder of
        COAI_DATA_DIR, else the default one. `--findings-many --keys-file -` reads the keys from stdin.
        `--normalize --in <requests.json> --out <answers.json>` reads methods out of source and
        rewrites them so nothing of the project is left in them — the corpus collector's parser. It
        reads no source files itself; each request carries the text. Exits 66 when the request cannot
        be read and 73 when the answers cannot be written; a method it could not locate is an answer,
        not a failure.
        `--outline <file> [--json]` prints one source file's declarations — signatures up to their bodies,
        with lines — as the feature review would outline it; `--json` for the structured form. A file it
        does not outline (language, over 1 MB, parse failure) is a reason on stdout, exit 0; no file is 65.
        `--collect-bugs [--limit 200] [--all] [--model <row>/<name> [--runtime <runtime>]]` decides what became of
        every unprocessed candidate — the fix commit, or the reason there is none — and writes it to the findings rows.
        No ranking is done yet: the name of the model is only noted with the run. It must be on a local runtime: `--runtime` says which the row runs on, and without it the row id
        stands in (`local/<name>`). Prints the funnel on
        stdout and its progress on stderr. `--all` revisits candidates an earlier run handled.
        `--bugs-json [--limit 200] [--all]` prints the accepted findings as corpus material, with the
        funnel that narrowed to them. `--all` includes the ones a collector run has already handled.
        `--real-method --id <findingId>` prints one collected pair's method un-anonymised, at both of
        its commits; `--file-at --id <findingId>` prints the pair's whole file as it was at the commit
        the reviewers read. Both answer every way the repository can have changed since as a reason
        on the document, exit 0; a bad `--id` is 65.
        `--pairs-json [--limit 200]` prints the collected pairs with what a person decided, as JSON. 74 when the database cannot be read.
        `--pairs-keep --in <file>` writes whether pairs are kept or dropped; `--pairs-decide --in <file>` writes those decisions with their comments.
        Both answer 65 for a file that is not such a request and 74 when the database cannot be written.
        `--upload-pairs --server <https://host> [--key-file <path>] [--limit 200]` sends the kept pairs to an ingest server. The key comes from COAI_BUGS_KEY or
        that file; the key itself is never an argument. `--requeue-refused` lets pairs that the normaliser refused be offered again.
        `--tree-at --id <findingId>` makes a checkout of a pair's commit for a person to look at; `--trees` lists these checkouts;
        `--tree-remove --tree <name> [--with-ignored]` removes one by its name. Each prints JSON; 65 without a good `--id` or `--tree`.
        `--close-consult --repo <path> --id <consultation> --outcome <solved|not_solved|abandoned> [--note <text>]` records how a consultation ended. 65 when it is refused.
        `--consultants` prints, per caller kind (claude, codex, gemini, other), the consultant it resolves
        to: its CLI (found, version, auth source — never a sign-in check), what it can be kept from reading
        on this platform, the last answer and failure, the last check, and `hello`: whether it answers now, as the last background hello found it; the same answer is written to
        consultations/health/consultants.json. No model is called. 74 when the data directory cannot be read.
        `--check-consultant --caller <kind>` runs ONE real, paid turn of that consultant in a scratch git
        repository — a marker inside it, a canary outside it — and prints one JSON document at the end:
        answered, marker read, canary read / denied-by-cli / denied-by-cli-unattributed / not-attempted
        (only denied-by-cli is observed confinement), or the classified failure. Exits 0 for every
        outcome (already-checking included), 65 without a known --caller, 74 when the data directory or
        the check's lock cannot be opened.
        `--gates-json [--history]` prints the design and architecture gate files (--history: up to 200 decided ones); `--gate-page --file <id> --sha256 <hex>` prints the page of one;
        `--gate-choose --file <id> --sha256 <hex> --choice <v1|v2|v3|neither> [--note-file <path>]` records a person's choice
        (`--note-file -` reads the note from stdin); `--gate-choose-images` with `--in -` in place of the note file records it with screenshots, from stdin as
        {"note":"...","images":[{"n":1,"type":"image/png","base64":"...","text":"..."}]} (up to 5, 5 MB each, 12 MB together). `--claude-folder` after any of them reads the data folder that Claude Code's `coai` entry
        names on this machine, and the list then says it as `dataDir`. Exits 0 done, 65 a bad argument, 74 the folder or the page
        cannot be read or the pictures cannot be written, 75 the file is no longer current — never 64.
        `--manual-tests-json --file <id>` prints one round of manual tests; `--manual-tests-answer --file <id> --sha256 <hex> --in -` records the person's answers from stdin as
        {"answers":[{"id":"...","answer":"passed|failed|skipped|cannot_run|automate","words":"...","images":[...]}]}; `--manual-tests-image --file <id> --image <n>` prints one picture of a
        sent round as {"type":"...","base64":"..."}. They take `--claude-folder` and exit like the gate modes, and 66 when there is no such round or picture.
        `--features` prints the capabilities this build has as {"features":[...]} — what the extension asks
        before it sends a catalog field. A build too old for it exits 64.
        `--band-json` prints ONE JSON object {"phrases":[],"consultations":[],"failures":[]} for the Claude mod's band, read
        from the data directory and never creating it: the consultations in flight (cons asking or open, consask consulting)
        and the failure notices of the last 24 hours. The phrases live in the editor's settings, so the list is empty here.
        Any other argument is 65; a build too old for the mode exits 64.
        `--prompts-json` prints ONE JSON object {"prompts":[...]} for the extension's page of prompts: every prompt coai sends to another model with its id, facet, title, shipped text,
        effective text (the saved override when it has text, else the shipped one), the override, whether it is editable (and why not), its bytes, a token estimate and the mark long. Read from the
        `prompts` folder of the data directory and never creating it. Any other argument is 65, a file that cannot be read is 74; a build too old for the mode exits 64.
        `--commands-json` prints ONE JSON object {"commands":[...]} for the same page: every text coai gives to the main AI (the server instructions, each tool's description, the cons prompt, the
        roles hook text, the codex block), read-only, with its facet, bytes, a token estimate and the mark long. Same exit codes as `--prompts-json`.
        `--plan-report <feature-dir> --json` prints ONE JSON object for a plan: one entry per folder of the feature found on disk (the feature folder, then each epoch-N, eN-*, sN-* and tN-*
        folder, by name — no YAML is read), each with the gates run, rounds, cons and consask counts, the first and last event (UTC) and the wall time of the calls that named it in their
        `workItem` argument, read from the rounds database and never creating the data directory. An item with no events reports zeros. 65 for other arguments or a folder not inside a
        git checkout, 74 when the database cannot be read; a build too old for the mode exits 64. Each item also has roleJobs (count, succeeded), sizeIn and sizeOut ({known, tokens, partial}) and `rollup`:
        the same numbers computed over the events of the item AND of every item below it (the wall time is the union of the intervals), with `partial` when a number of an event below is not known.
        `--plan-tree <feature-dir> --json` prints ONE JSON object for a plan: every item the YAML tree holds (read by the loader `--validate-work` uses), each with its path (the workItem spelling), title, parent,
        the errors and notes of the validator that name it, the computed status (open, in-progress, done; computed when read, never written into a file), the status its file declares, the counts of its stories,
        and the report numbers of `--plan-report`. A story (the last level) also has kind, complexity, security, dependsOn and its dod items. Reads the working tree and the rounds database read-only, never creates the data directory.
        Exit 0 also for a plan with errors; 65 for other arguments, a folder with no feature.yaml or one not inside a git checkout, 74 when a file or the database cannot be read; a build too old for the mode exits 64.
        `--validate-work <feature-dir>` checks a work plan (feature.yaml, epoch-N/epoch.yaml, eN-*/epic.yaml, stories/sN-*/story.yaml — a story is the last level; an old tasks/tN-*/task.yaml is read and folded into its story; the rules are in shared/work-method.md) and prints ONE JSON object
        {mode, featureFolder, valid, counts, limits {…, source: device|default, settingsRevision}, errors [{code, path, node, message}], notes, important [{node, reason}], truncated}. The limits are this device's work method
        (`roles`), never constants. Reads the working tree and the settings, writes nothing, never creates the data directory. Exit 0 a valid plan, 1 an invalid one, 65 for a wrong argument or a folder with no
        feature.yaml, 74 when a file cannot be read; never 64. The MCP tool `validate_work(repoPath, featureFolder)` answers the same object.
        `--roles [--format json]` prints the roles table — the person's settings for the jobs coai itself starts: the main AI, an ORDERED model list per role (the order is the failover order of coai's
        role jobs), the complexity bands, the task kinds a small model may take, the work method and a settings revision — as ONE JSON object. `--format claude-hook` (the retired
        SessionStart hook) is still accepted and prints nothing, exit 0. Read from the settings file and the environment (`COAI_ROLES_MODELS`,
        `COAI_ROLES_BANDS`, `COAI_ROLES_HAIKU_KINDS`, `COAI_ROLES_WORK_METHOD`, `COAI_ROLES_MAIN_AI`) and never creating the data directory. A wrong argument is 65.
        `--conventions-path` prints the path of coai's local copy of the shared conventions (one file, CONVENTIONS.md, kept in the data folder from the source
        COAI_CONVENTIONS_SOURCE names: a git URL, default https://github.com/oleksandrdubyna88/dew_flow_conventions, an absolute folder, or off). Reads the copy only and never
        fetches. Exit 0 with the path, 1 with the reason on stderr when there is no copy, 65 for any argument. The MCP tool `conventions` answers the same.
        `--setup-clients [--dry-run] [--only claude,codex,agy] [--binary <path>] [--remove | --restore <id|latest>]` finds the CLIs on this side and writes the `coai` MCP
        entry through each one's own command (`claude mcp add-json --scope user`, `codex mcp add`) — a backup in the state folder first, nothing changed when the entry
        is already right — and prints ONE JSON object: per CLI found, absent, changed, unchanged, refused, failed or unmeasured (agy), per target the action and the
        entry before and after (environment NAMES only). The SessionStart hook an older coai put in Claude's settings.json (`--roles --format claude-hook`) and the block it put
        between `<!-- coai:roles:start -->` and `<!-- coai:roles:end -->` in Codex's AGENTS.md are retired: a run takes them away and never writes them; inside a Claude Code session the claude MCP target is refused (the vendor refuses a registration there), the others done. `--install` is the same engine (`--shared` is epoch 2: refused, 65). `--dry-run` plans only and answers the code the
        real run would. After `--remove` the VS Code extension writes the entries again in its next window: uninstall it first to be rid of them. Exits 0 every found CLI in the wanted state, 65 bad arguments or an unknown backup id, 69 no CLI found, 73 the backup could not be written,
        74 a write failed after the backup, 75 another run holds the lock, 78 a CLI refused (the others done) — never 64.
        `--agy-hook` and `--ask-hook` are started by Antigravity and by Claude Code as their hooks, with the event on stdin. A person never needs them.
        `--check-model` reads {"row": {…}} on stdin and runs ONE paid check of that catalog row — the consultant's
        check (a scratch repository, a marker, a canary), its record kept as model-<id>. A request without a row exits 65.
        `--migrate-v2 [--apply]` migrates THIS side's data folder to v2: a session a v1 build held leaves its hold
        (good_enough; the next resolve advances the stage), an open escalation card is marked withdrawn_v2 and moved to
        escalations/archive/, qphase/ and cadence/ move to migrations/v1-archive/, and the settings keys v2 no longer reads
        move from settings.json to settings.v1-removed.json. Without --apply it is a dry run: it prints what it would do and
        creates nothing. It always scans (the marker migrations/v2.done gates only the automatic run at server start) and is safe to
        run again. Prints ONE JSON object on stdout (status plan, done, busy, partial or failed; counts; the holds a person had
        answered; the steps). Exits 0 plan printed or apply complete, 65 a bad argument, 74 the data folder is missing or not
        writable, 75 another migration holds the lease, or some objects were deferred and no marker was written — never 64.
        `--role-run <jobId> [--data-dir <folder>]` is the detached runner of one external-role job (the `start_role` tool launches it; a person never needs to): it takes the job's lease, runs the
        role's work, writes the result or the terminal state and exits, printing nothing on stdout. Exits 0 when it took the job to a terminal state, 65 for a wrong argument or a job that does not
        exist, 70 for an unexpected fault (the job is closed as failed), 75 when it is not the job's writer (the lease is held elsewhere, the job is over, or it was taken over); a named data
        folder that is missing is 74 — never 64. Optional environment: COAI_ROLE_JOBS_MAX (live jobs at once, 3; 2 on WSL), COAI_ROLE_MEMORY_MB (a runner unit's memory ceiling, 4096),
        COAI_ROLE_LAUNCHER (auto, systemd-run or setsid).
        `--role-delta <jobId> --at <commit>` measures how much of what a BA job wrote the orchestrator changed: of the task files in the job's manifest, how many are edited, deleted or joined by another
        task file at that commit (line ends read as LF), as ONE JSON object {mode, jobId, epic, commit, manifestTasks, changed, deleted, added, changedShare, threshold, pass, changedFiles, deletedFiles, addedFiles};
        pass is a share below 0.20. Reads the job folder and the repository, writes nothing, never creates the data directory. Exits 0 measured (pass or not), 65 for a wrong argument, no such job,
        a job that is not a BA job that succeeded, a repository or commit that is not there, 74 when a manifest or git cannot be read — never 64.
        `--keys <verb>` manages the claude key pool of THIS device — the setup-tokens role jobs run on (`claude setup-token`; never your own sign-in). Verbs: `list [--json]` (metadata rows, the usable count, the list
        revision; never a key), `add --label <name> [--account <email>]` (the key is ONE line on stdin, read with no echo on a terminal; there is no flag, file or variable that takes a key), `import [--format lines|env|creds-json]
        [--source <name>]` (many keys from stdin: JSON lines `{"label","token"}`, 200 at most; `env` is COAI_CLAUDE_KEY_<label>=<token> lines and `creds-json` is `{"version":1,"keys":[{"label","account","token"}]}`, both synced:
        a new key is added, a changed one replaced, one the input no longer lists is disabled, only the keys of that source), `relabel --id <k-…> --label <name>`, `disable|enable|remove --id <k-…>` (each takes
        `--expect-revision <n>`: a stale list is "changed elsewhere"), `scan --path <folder>` (which files hold the exact text of a pool key: the path and the key id, never the text) and `sync` (the environment variables
        COAI_CLAUDE_KEY_<label> / COAI_CLAUDE_ACCOUNT_<label> and the file at COAI_CLAUDE_KEYS_FILE, which a start does too). Files are 0600 under <data dir>/keys/claude, read back; a data folder that keeps no modes refuses an add.
        Exits 0, 65 for a wrong argument or data (a sentence that never repeats what you typed), 74 when the store cannot be used or a named data folder is missing, 75 when the pool is busy — never 64.
        `--validate-toolchain <repo> [--base <sha>] [--head <sha>]` prints the checks a coder job would run in a repository, as ONE JSON object {mode, repository, base, head, state: resolved|not_configured|toolchain_refused,
        detection, toolchainFile: unchanged|added|changed|removed, source: file|file+defaults|detected, projects [{path, adapter, origin, definedByHead, facts, testsNone, steps [{name, argv, workingFolder, network: host|none|job,
        networkReason, timeoutSeconds}]}], sentences, notes, changes}. --head and --base are commit ids of forty hex characters (default: the repository's HEAD, and the head). It reads the objects of the repository only: it starts no
        step, reads no file of the working tree and writes nothing. Exits 0 a resolved toolchain, 1 not_configured or toolchain_refused, 65 for a wrong argument, a folder that is not a repository or a commit that is not in it,
        74 when git did not answer — never 64.
        Configure it in your client as:

          { "mcpServers": { "coai": { "command": "<full path to coai-mcp>" } } }

        Optional environment: COAI_PROVIDERS, COAI_MODEL_<PROVIDER>, COAI_EXE_<PROVIDER>,
        COAI_MAX_ROUNDS, COAI_GATE_THRESHOLD,
        COAI_MAX_CONCURRENCY, COAI_MAX_PER_PROVIDER, COAI_LOCAL_CONCURRENCY,
        COAI_REVIEWER_TIMEOUT_MINUTES,
        COAI_DATA_DIR, COAI_RATE_LIMIT_BACKOFF_SECONDS,
        COAI_SWEEP_SECONDS (the background sweep's beat, 60, 10–3600),
        COAI_CONSULTANTS_REUSE_SECONDS (one consultants survey per window per data directory, 300),
        COAI_CREDS_KEY (the CredsForDevs config-entry key holding vendor keys),
        COAI_GATE_LANGUAGE (the language of the gate texts: en, ru, uk, de or es; en),
        COAI_LOG_LEVEL.
        """;
}
