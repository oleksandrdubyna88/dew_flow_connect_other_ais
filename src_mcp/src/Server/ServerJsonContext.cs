using System.Text.Json.Serialization;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server;

/// <summary>What `providers` reports for one vendor — configuration meets reality.</summary>
public sealed record ProviderStatus(
    string Provider,
    bool Enabled,
    bool CliFound,
    string Version,
    string Auth,
    string Note)
{
    /// <summary>
    /// For an <c>api</c> row: its module and what the panel renders from it — capabilities, calibrated
    /// defaults, the settings this row will actually run with, and the refusal if its own settings cannot
    /// be sent. Names and values only, never a key. Absent for every other runtime, so a row the panel
    /// wrote before the modules existed reads exactly as it did.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ApiRowReport? Api { get; init; }

    /// <summary>
    /// The fast mode this row's launches REQUEST — <c>off</c>, <c>on</c> or <c>cli</c> — for a
    /// row that has a tier; absent for every other, so its JSON reads as it did. What the seam reads back.
    /// </summary>
    /// <remarks>
    /// The requested state, never the one the vendor grants (the fast-mode code round): <c>on</c> is held off by a claude
    /// account whose usage credits are off, and a codex model that does not advertise the tier drops it with a warning.
    /// Only a run says what a launch actually got.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Fast { get; init; }

    /// <summary>
    /// What the person should know about the INSTALLED CLI this row WILL run — today a Vibe version with no measured home
    /// manifest (the owner's decision of 2026-10-13: warn, not refuse; <see cref="Runners.Reviewers.VendorHealth.Warning"/>).
    /// Absent for every other row, so its JSON reads as it did; the card reads it beside the note.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Warning { get; init; }

    /// <summary>
    /// For a Kimi row whose sign-in has a survivor marker standing: where it is and which pids it names — what the card's <i>Clear the stuck Kimi marker</i> button
    /// runs <c>coai-mcp --kimi-clear-marker &lt;path&gt;</c> with. ABSENT when no marker stands, or when the standing one belongs to a turn that is still running; <c>pids</c> is empty for a marker that names nothing
    /// (a <c>spawning</c> one) or cannot be read. Never a marker of another sign-in. Additive: an older extension ignores the field.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SurvivorMarkerReport? SurvivorMarker { get; init; }

    /// <summary>
    /// The row's prompt cap in whole KiB, when it has one (the "a reviewer is not sent more than it can read" plan D7) — how a caller
    /// learns it BEFORE it sends a round. Absent when unset, so every row without a cap reads exactly as it did.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxPromptKib { get; init; }
}

/// <summary>A standing Kimi survivor marker, as the providers answer reports it for the card's button: its full path and the pids it names (empty when it names none).</summary>
public sealed record SurvivorMarkerReport(string Path, IReadOnlyList<int> Pids);

/// <summary>An api row through its module's eyes (the operator's per-model settings, 2026-09-27).</summary>
/// <param name="Module">The module the row resolved to — <c>xai</c>, <c>qwen</c>, <c>deepseek</c>, <c>glm</c>, or a row's name for the generic module over it.</param>
/// <param name="MeasuredModel">The one model the module was measured on; empty for the generic module.</param>
/// <param name="PriceRoute">The price list the row's model is looked up under.</param>
/// <param name="Capabilities">What the vendor can be told — the dropdown's contents.</param>
/// <param name="Defaults">What calibration settled — what "reset to calibrated default" restores.</param>
/// <param name="Effective">What this row runs with: its own settings over the environment over the defaults.</param>
/// <param name="Refusal">Why the row's own settings cannot be sent, or empty.</param>
/// <param name="Note">Why the row's named module was set aside for its model, or empty — a downgrade said out loud.</param>
public sealed record ApiRowReport(
    string Module,
    string MeasuredModel,
    string PriceRoute,
    Core.Api.ApiCapabilities Capabilities,
    Core.Api.ApiDefaults Defaults,
    Core.Api.ApiEffective Effective,
    string Refusal,
    string Note);

/// <summary>The providers answer, with when the vault was read (rotation lands on restart).</summary>
public sealed record ProvidersAnswer(
    IReadOnlyList<ProviderStatus> Providers,
    string VaultReadUtc,
    string VaultNote,
    /// <summary>
    /// Settings whose value this build does not understand, each as a sentence for a person.
    /// </summary>
    /// <remarks>
    /// It rides on the health probe because that is where somebody looks when the gate does not
    /// behave as configured — and the case it exists for is exactly that: a panel newer than this
    /// server writes a policy this server has never heard of, falls back correctly, and looks like a
    /// setting that was never applied.
    /// </remarks>
    IReadOnlyList<string> Unrecognised)
{
    /// <summary>
    /// The NAMES of the keys the vault's config entry holds — never a value (the "feature review" plan S3.6).
    /// </summary>
    /// <remarks>
    /// What the panel's "Add a reviewer" offers as <c>!name</c> entries: a key somebody put in the vault is
    /// a vendor they can review with. Empty when the vault could not be read, and <see cref="VaultNote"/>
    /// then says why. Names are the entry's own property names, which a person chose and which say
    /// nothing a value would; the values stay in this process and nowhere else. Sorted, so two probes
    /// of one vault answer byte for byte alike.
    /// </remarks>
    public IReadOnlyList<string> VaultKeyNames { get; init; } = [];

    /// <summary>
    /// Whether the vault was read at all — so an empty <see cref="VaultKeyNames"/> can be told apart:
    /// a readable vault holding no keys, or one that could not be read (and <see cref="VaultNote"/> says why).
    /// </summary>
    public bool VaultRead { get; init; }

    /// <summary>
    /// The settings this build refused whose problem has a KIND the extension can mark on its page — today the
    /// question consultant's roots that are missing or could not be checked (the "paths per side" plan E5.2).
    /// </summary>
    /// <remarks>
    /// Additive, like <see cref="VaultKeyNames"/>: an older extension reads <see cref="Unrecognised"/> as before
    /// and shows its generic toast; a newer one drops from that toast every sentence this list covers, so one
    /// missing folder is one notice. Each entry carries its sentence for exactly that match. Listed as the
    /// capability <c>settingProblems</c> in <c>--features</c>, so the page prefers this answer to its own probe
    /// only from a server that has it.
    /// </remarks>
    public IReadOnlyList<SettingProblem> SettingProblems { get; init; } = [];

    /// <summary>
    /// The settings file the answering service was built from, who wrote it and when — null when no settings read set it (issue #1153).
    /// </summary>
    /// <remarks>
    /// Additive: an older extension ignores it. It is what shows that a window writes one data folder while this server reads another.
    /// </remarks>
    public SettingsFileFacts? SettingsFile { get; init; }
}

/// <summary>One refused setting the extension can act on by kind: which key, what kind, which stored value, and the sentence.</summary>
/// <param name="Key">The settings-file key — <c>COAI_CONSASK_ROOTS</c>.</param>
/// <param name="Kind">One of <see cref="SettingProblemKinds"/>.</param>
/// <param name="Value">The stored value as the file spells it — what the page holds and matches on.</param>
/// <param name="Sentence">The same sentence <see cref="ProvidersAnswer.Unrecognised"/> carries, so the extension can drop it there.</param>
public sealed record SettingProblem(string Key, string Kind, string Value, string Sentence);

/// <summary>
/// A consultation this repository has open, as `status` reports it.
/// </summary>
/// <remarks>
/// The point of it is RESUMPTION. A conversation that was compacted, or an agent picking the work up
/// again, has lost the <c>consultationId</c> the first reply carried — and without it a follow-up
/// opens a second consultation, pays for the working tree again and asks a model that has already
/// answered. The id is the field that matters; the rest is what a caller needs to decide whether to
/// continue this one or leave it.
/// </remarks>
public sealed record OpenConsultation(
    string Id,
    // What it is FOR: always stuck in v2. Never empty — a record written before the kinds reads stuck.
    string Kind,
    string Vendor,
    string Model,
    string Status,
    string Branch,
    int TurnsUsed,
    int MaxTurns,
    string StartedUtc,
    string Alert)
{
    /// <summary>
    /// Which consultant of a call that asked several this conversation is, and the call's id — what a follow-up or a close on the whole consultation
    /// names (E1.S4). Absent on a conversation asked alone, so its row is the one it always was.
    /// </summary>
    public string? Consultant { get; init; }

    public string? Group { get; init; }
}

/// <summary>What `open` and `status` return.</summary>
public sealed record SessionAnswer(
    string SessionId,
    string Stage,
    int RoundsRunThisStage,
    bool AwaitingResolve,
    bool PlanProceeded,
    int Threshold,
    int MaxRounds,
    IReadOnlyList<RoundRecord> Rounds)
{
    /// <summary>
    /// Consultations still open in this repository — none, almost always.
    /// </summary>
    /// <remarks>
    /// Defaulted, so every existing construction of this record is unchanged and a caller that does
    /// not know the field reads a session answer exactly as it always did. It is keyed by the
    /// REPOSITORY rather than by the session: a consultation belongs to whoever is stuck in a
    /// checkout, and half the moments that start one happen before a review session exists at all.
    /// </remarks>
    public IReadOnlyList<OpenConsultation> Consultations { get; init; } = [];

    /// <summary>
    /// The findings a round is waiting on a <c>resolve</c> for, in the order <c>resolve</c> indexes
    /// them — empty whenever nothing awaits a decision.
    /// </summary>
    /// <remarks>
    /// A lost reply used to be a dead end: the round had saved them as pending, the next round was
    /// refused until they were resolved, and <c>resolve</c> addresses them by POSITION — while this
    /// answer carried counts only, so a resumed caller decided blind. The read-back idea of the
    /// unmerged <c>coai-ar1</c> branch, without its locators (S3b of
    /// the "a failed round can be retried" plan).
    /// </remarks>
    public IReadOnlyList<Finding> Pending { get; init; } = [];

    /// <summary>
    /// The plan a coder branch's session inherited from the feature it was started under, and from which session (epoch 3 E2 s5). Absent for every other session, so its JSON reads as it did.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public InheritedPlan? Inherited { get; init; }

    /// <summary>
    /// The consultation this session owes now and how to have it (issue #1266). Absent when it owes none, so the JSON of every other session reads as it did.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NextStep { get; init; }

    /// <summary>
    /// The design and architecture gates of this session (issue #1174): what the plan declared, each gate's file and choice, and
    /// the next step while one is open. Absent for a session whose plan declared nothing, so its JSON reads as it did.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GateStatus? Gates { get; init; }

    /// <summary>The checks for a person of this work (issue #1264); absent when it needs none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ManualTests.ManualStatus? ManualTests { get; init; }

    /// <summary>Manual tests of other work in this repository that wait for a release, a fix or a comment; absent when there are none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ManualTests.ManualStatus>? ManualTestsElsewhere { get; init; }
}

/// <summary>The gate block of <c>status</c>.</summary>
public sealed record GateStatus(PlanDeclarations Declared, GateTrack? Architecture, GateTrack? Design, string Next);

/// <summary>What a review tool returns: the verdict, the honest reviewer count, the findings.</summary>
/// <param name="Cost">What the round consumed, as the vendors themselves reported it.</param>
public sealed record ReviewAnswer(
    string Verdict,
    int GatingCount,
    int Threshold,
    string Reviewers,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<Finding> Discounted,
    IReadOnlyList<string> RejectedEntries,
    string Instruction,
    RoundCost? Cost = null,
    /// <summary>
    /// Each reviewer's prose about the whole artefact, when its prompt asked for one — the SUMMARY.
    /// </summary>
    /// <remarks>
    /// Null on every code round, and on any document round whose reviewers wrote none. Never merged
    /// and never deduplicated: findings are merged because two vendors agreeing is stronger evidence
    /// of one defect, and three vendors' accounts of one document are three accounts — merging them
    /// destroys the only property that makes reading them worth the tokens.
    /// </remarks>
    IReadOnlyList<ReviewerNote>? Notes = null,
    /// <summary>
    /// A feature review's round-1 findings and what was decided about them, on its second round's verdict
    /// (D23): decided already, carried as they were resolved, not to be decided again. Null on every other
    /// round, for the reason <see cref="Notes"/> gives.
    /// </summary>
    IReadOnlyList<CarriedDecision>? Carried = null,
    /// <summary>
    /// One line for the feature's issue: which pull requests a feature review read and how it ended (issue #1295). Null on every other round, and on
    /// one that has not ended the review.
    /// </summary>
    string? IssueComment = null);

/// <summary>One reviewer's prose, with its name on it.</summary>
public sealed record ReviewerNote(string Provider, string Role, string Notes);

/// <summary>
/// One round's consumption. Tokens come from every vendor that reports them; <paramref name="Usd"/>
/// only from vendors that price their own runs (claude does), because a price table we maintained
/// ourselves would be wrong within a month and a wrong number is worse than an absent one.
/// </summary>
public sealed record RoundCost(long TokensIn, long TokensOut, double? Usd);

public sealed record ResolveAnswer(string Stage, bool AwaitingResolve, int RecordedDecisions, string Instruction);

/// <summary>A refusal or error, as data — the sentence is the interface.</summary>
public sealed record ErrorAnswer(string Error);

/// <summary>What a consultation looks like once it has been closed, and what it was closed as.</summary>
/// <remarks>
/// <c>Recorded</c> is false for a repeat that changed nothing, so a caller retrying after a lost
/// reply can tell "it went through this time" from "it had already gone through" — both successes,
/// and the difference matters to whoever is reading the log afterwards. (issue #309.)
/// </remarks>
public sealed record CloseAnswer(string Id, string Outcome, bool Recorded, string Said)
{
    /// <summary>
    /// For a close on the id of a call that asked several consultants (E1.S4, D9): what happened to each. Absent for a close on one conversation's
    /// own id, whose answer is the one it always was.
    /// </summary>
    public IReadOnlyList<ClosedMember>? Consultants { get; init; }
}

/// <summary>One consultant of a closed call: its name, its own id (absent for one whose record is missing), whether this close wrote its verdict, and why or why not.</summary>
public sealed record ClosedMember(string Consultant, string? Id, bool Recorded, string Said);

/// <summary>One round a batch findings read is asked about, as it arrives in the keys file.</summary>
/// <remarks>
/// <c>SessionId</c> rather than <c>Session</c>: the answer side (<c>LoggedRoundOfMany</c>), the query
/// side (<c>RoundKeyAsked</c>) and the extension's own <c>RoundKey</c> all call it that, and one seam
/// spelling its identifier two ways is a translation every future reader has to keep in their head.
/// Nothing in the field speaks this format yet — the mode is new on this branch — so the rename costs
/// no compatibility. (Code round, gemini.)
/// </remarks>
public sealed record RoundKeyDto(string SessionId = "", string Stage = "", int Number = -1);

/// <summary>
/// What <c>ask_human</c> answers in v2: the tool stays registered for old callers and only points them back to their own conversation.
/// </summary>
/// <param name="Status">Always <see cref="AskInConversation"/>.</param>
/// <param name="Note">Always <see cref="RemovedNote"/>.</param>
public sealed record AskHumanRemovedAnswer(string Status, string Note)
{
    public const string AskInConversation = "ask_in_conversation";

    public const string RemovedNote = "removed in v2: coai never waits for a person; ask in your own conversation";

    /// <summary>The one reply, whatever the arguments.</summary>
    public static string Reply =>
        System.Text.Json.JsonSerializer.Serialize(new AskHumanRemovedAnswer(AskInConversation, RemovedNote), ServerJsonContext.Default.AskHumanRemovedAnswer);
}

/// <summary>The wire shape of one decision passed to `resolve`.</summary>
public sealed record DecisionDto(int Finding, string Action, string Reason = "");

/// <summary>
/// What `consult` returns: the fenced advice and where the consultation stands. Ascetic on purpose —
/// tokens live in the ledger and the log, and a refusal is an <see cref="ErrorAnswer"/>.
/// </summary>
/// <param name="CostUsd">Only when the vendor priced its own run; null for codex and agy.</param>
public sealed record ConsultAnswer(string ConsultationId, int TurnIndex, int MaxTurns, string Advice, double? CostUsd);

/// <summary>
/// What `consult` returns when the caller has SEVERAL consultants (D6): today's names
/// with today's meanings, plus <c>status</c> and a row per consultant. One consultant configured answers a <see cref="ConsultAnswer"/>, byte for byte.
/// </summary>
/// <param name="ConsultationId">The CALL's id; each consultant's own is its row's <c>id</c>.</param>
/// <param name="Status"><c>complete</c>, <c>partial</c> or <c>failed</c> (<see cref="GroupStatuses"/>).</param>
/// <param name="TurnIndex">The highest turn answered in this call.</param>
/// <param name="Advice">Each kept answer in its own fence, in configured order; absent when nobody's advice is kept.</param>
/// <param name="Consultants">One row per consultant, in configured order.</param>
/// <param name="CostUsd">The sum of the shares that are known; absent when no consultant priced its turn — absent is not zero.</param>
/// <param name="Alert">The tree-changed sentence, once, when a comparison of the call saw a change.</param>
/// <param name="Note">A sentence about the caller's cap, when it is being held in memory.</param>
public sealed record ConsultGroupAnswer(
    string ConsultationId,
    string Status,
    int TurnIndex,
    int MaxTurns,
    string? Advice,
    IReadOnlyList<ConsultantRow> Consultants,
    double? CostUsd,
    string? Alert,
    string? Note);

/// <summary>One consultant of a group, as the reply tells it.</summary>
/// <param name="Id">Its own consultation id — what a follow-up on that consultant alone names; absent for one that was never launched.</param>
/// <param name="Status">One of <see cref="ConsultantStatuses"/>.</param>
/// <param name="Reason">Why it did not answer; absent for one that did.</param>
/// <param name="Cure">What to do about the reason, when there is something to do.</param>
public sealed record ConsultantRow(string Consultant, string? Id, string Vendor, string Model, string Status, int Turn, double Seconds, string? Reason, string? Cure);

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PersistedSession))]
// The gates (issue #1174): their files in the data folder and their answers.
[JsonSerializable(typeof(Gates.GateMeta))]
[JsonSerializable(typeof(Gates.GateChoiceRecord))]
[JsonSerializable(typeof(ShowVariantsAnswer))]
[JsonSerializable(typeof(VariantChoiceAnswer))]
[JsonSerializable(typeof(Gates.GatesListing))]
[JsonSerializable(typeof(Gates.GateChooseAnswer))]
[JsonSerializable(typeof(Gates.GateNoteWithImages))]
// The manual tests (issue #1264): the same.
[JsonSerializable(typeof(Core.ManualTests.ManualRecord))]
[JsonSerializable(typeof(Core.ManualTests.ManualMeta))]
[JsonSerializable(typeof(Core.ManualTests.ManualTestsFile))]
[JsonSerializable(typeof(Core.ManualTests.ManualResult))]
[JsonSerializable(typeof(Core.ManualTests.ManualRelease))]
[JsonSerializable(typeof(ManualTests.ManualAsk))]
[JsonSerializable(typeof(ManualTests.ShowManualTestsAnswer))]
[JsonSerializable(typeof(ManualTests.ManualTestResultAnswer))]
[JsonSerializable(typeof(ManualTests.ManualNoted))]
[JsonSerializable(typeof(ManualTests.ManualPage))]
[JsonSerializable(typeof(ManualTests.ManualSent))]
[JsonSerializable(typeof(ManualTests.ManualPictureOut))]
// What a plan round reviewed (E1.S6) — registered by name so the log's column (E2) writes it with the same context.
[JsonSerializable(typeof(Core.Rounds.PlanSource))]

[JsonSerializable(typeof(ProvidersAnswer))]
[JsonSerializable(typeof(SessionAnswer))]
[JsonSerializable(typeof(ReviewAnswer))]
[JsonSerializable(typeof(ResolveAnswer))]
[JsonSerializable(typeof(ErrorAnswer))]
[JsonSerializable(typeof(CloseAnswer))]
[JsonSerializable(typeof(AskHumanRemovedAnswer))]
[JsonSerializable(typeof(ConsultAnswer))]
[JsonSerializable(typeof(ConsultGroupAnswer))]
// The question consultant (S2): the `ask_consultants` reply.
[JsonSerializable(typeof(AskConsultantsAnswer))]
[JsonSerializable(typeof(List<DecisionDto>))]
[JsonSerializable(typeof(List<string>), TypeInfoPropertyName = "ListString")]
[JsonSerializable(typeof(Store.LoggedLog))]
[JsonSerializable(typeof(Store.RoundCountsAnswer))]
[JsonSerializable(typeof(Store.RoundCountsMergedAnswer))]
[JsonSerializable(typeof(Store.GateCountsAnswer))]
[JsonSerializable(typeof(BackfillSummary))]
[JsonSerializable(typeof(BackupVerdict))]
[JsonSerializable(typeof(Store.LoggedManyFindings))]
[JsonSerializable(typeof(List<RoundKeyDto>))]
[JsonSerializable(typeof(Store.LoggedRoundFindings))]
[JsonSerializable(typeof(Store.BugCorpus))]
[JsonSerializable(typeof(Normalising.NormalizeRequest))]
[JsonSerializable(typeof(Normalising.NormalizeResult))]
[JsonSerializable(typeof(Core.Outlining.SourceOutline))]
[JsonSerializable(typeof(Collecting.CollectSummary))]
[JsonSerializable(typeof(Collecting.PairsAnswer))]
[JsonSerializable(typeof(Core.Collecting.RealMethod))]
[JsonSerializable(typeof(Core.Collecting.FileAtRevision))]
[JsonSerializable(typeof(Core.Collecting.ReviewTree))]
[JsonSerializable(typeof(Core.Collecting.ReviewTrees))]
[JsonSerializable(typeof(Core.Collecting.ReviewTreeRemoval))]
[JsonSerializable(typeof(Collecting.KeepRequest))]
[JsonSerializable(typeof(Collecting.DecideRequest))]
[JsonSerializable(typeof(Collecting.KeepAnswer))]
// The wire pair lives in the shared core, so BOTH halves serialize the same declaration.
[JsonSerializable(typeof(Core.Collecting.UploadRequest))]
[JsonSerializable(typeof(Core.Collecting.UploadAnswer))]
[JsonSerializable(typeof(Collecting.UploadSummary))]
// The v2 data migration (E1.S4): the report `--migrate-v2` prints and the marker it leaves; the journal line has its own compact context.
[JsonSerializable(typeof(Migrations.MigrateV2Report))]
[JsonSerializable(typeof(Migrations.MigrateV2Notice))]
[JsonSerializable(typeof(Migrations.MigrateV2Marker))]
// The data folder backup (E1.S4): its local files and the files of a restore point.
[JsonSerializable(typeof(BackupState))]
[JsonSerializable(typeof(BackupIdentity))]
[JsonSerializable(typeof(BackupProgress))]
[JsonSerializable(typeof(BackupRunning))]
[JsonSerializable(typeof(BackupManifest))]
[JsonSerializable(typeof(BackupComplete))]
[JsonSerializable(typeof(BackupHomeMarker))]
[JsonSerializable(typeof(BackupHoldsRecord))]
[JsonSerializable(typeof(BackupModeAnswer))]
[JsonSerializable(typeof(BackupRestoreAnswer))]
[JsonSerializable(typeof(BackupStatusAnswer))]
internal sealed partial class ServerJsonContext : JsonSerializerContext;
