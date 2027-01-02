using System.Text.Json;
using System.Text.Json.Serialization;
using CoaiMcp.Runners.Processes;

namespace CoaiServer;

public sealed record HealthDto(bool Ok, string Version);

/// <param name="MicrosoftScope">
/// What a client must ask Entra for. Published anonymously because the caller has no token yet, and
/// safe because a client id is public by construction — it is in every authorization URL.
/// </param>
/// <param name="Providers">The sign-ins this server actually has, so a client offers no other.</param>
public sealed record ClientConfigDto(string MicrosoftScope, IReadOnlyList<string> Providers);

public sealed record SessionDto(string Token, DateTimeOffset ExpiresUtc, string Email);

public sealed record WhoAmIDto(string Email, string Name, bool IsAdmin);

/// <summary>One person who is signed in, as an admin's roster shows them — and nothing more.</summary>
/// <remarks>
/// Three fields, and the number is the privacy boundary rather than a convenience: a session record
/// also holds its creation, its deadline and is named by its token's hash, and none of that is any
/// caller's business. The shape follows the vault's member roster (D5 of
/// the "team usage by person" plan); a test pins that nothing beyond these three is on the wire.
/// </remarks>
/// <param name="Email">The identity every request is authorised as, in the casing of the latest session.</param>
/// <param name="DisplayName">
/// The latest non-empty name the identity provider handed over, or empty when no session carried one.
/// Identity-provider TEXT: the server answers it as it is, and escaping it is the page's job.
/// </param>
/// <param name="LastUsedUtc">
/// The latest use over the person's unexpired sessions. One-hour resolution — see
/// <see cref="SessionStore.LastUsedResolution"/> — so a page says "within the hour", never a minute.
/// </param>
public sealed record PersonDto(string Email, string DisplayName, DateTimeOffset LastUsedUtc);

public sealed record ErrorDto(string Error);

/// <summary>What the catalog says about one vendor's CLI. Presence and version only.</summary>
/// <remarks>
/// Deliberately NOT an authentication verdict. The probe runs <c>--version</c> with the server's own
/// environment, which is not any slot's <c>HOME</c>, so it can only answer "is the CLI installed and
/// does it run". Whether an ACCOUNT is usable is a per-slot fact and is reported by the counts in
/// <see cref="SlotSummaryDto"/>. Conflating the two was the plan round's most-repeated finding: a
/// vendor showing healthy while every account was signed out is the one answer this endpoint must
/// never give.
/// </remarks>
public sealed record VendorHealthDto(bool CliFound, string Version, string Note);

/// <summary>How many accounts of this vendor are in each state, right now.</summary>
/// <param name="Ready">Signed in, not cooling down — one of these can take a review.</param>
/// <param name="CoolingDown">Rate-limited until a time the vendor named; they come back by themselves.</param>
/// <param name="NeedsSignIn">Signed out. These never come back on their own — a human runs `login`.</param>
/// <param name="ResetsUtc">
/// When the FIRST parked account of this vendor comes back — the earliest <c>CooldownUntilUtc</c> among the accounts
/// cooling down, in UTC (<c>O</c> format) — or empty when none is. Story 5.3b of the "every round is counted" plan: the
/// slot is parked until the instant its vendor stated (5.3a), and this is that instant said where a client can read it.
/// An instant and nothing else: never an account's name, never an email. Trailing and defaulted, so a client older than
/// the field reads the answer unchanged.
/// </param>
/// <param name="Gauge">
/// The LATEST reading of the vendor's own gauge among this vendor's accounts — by observation time, whichever account
/// read it — or omitted when none was ever captured. Numbers, the
/// vendor's own words and instants only: never an account's name, never an email. Nullable AND omitted when null, as
/// <c>UsageDto.Daily</c> is: a client older than the field never sees the key, and a server older than it never sends
/// one — the same absence either way, which story 6.2 renders as <i>unavailable</i>, never 0 %.
/// </param>
public sealed record SlotSummaryDto(
    int Total,
    int Ready,
    int CoolingDown,
    int NeedsSignIn,
    string ResetsUtc = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GaugeReadingDto? Gauge = null);

public sealed record CatalogVendorDto(
    string Id,
    string Runtime,
    IReadOnlyList<string> Models,
    VendorHealthDto Health,
    SlotSummaryDto Slots);

/// <param name="Error">
/// Empty when the vendors below are what <c>vendors.json</c> says. Otherwise the reason the file was
/// refused, and the vendors are the last good ones — see <see cref="VendorCatalog"/> for why the
/// disagreement is surfaced here rather than left in a log.
/// </param>
/// <param name="Roles">
/// The review roles this server will run — the ones it ships with plus whatever <c>Coai:ExtraRoles</c>
/// names. A client reads this to stop offering a role that is certain to be refused.
/// <para><b>Absent means the five this product ships</b>, never "none" and never "any". A server
/// older than this field sends no such property, and a client reading that as an empty set would
/// silently drop every reviewer from every round; reading it as "anything goes" would send custom
/// roles to a server certain to 400 them. An EMPTY list means the same as absent, because a server
/// that HAS the field always accepts at least five — so <c>[]</c> is a bug rather than an
/// instruction. This is the rule <c>remoteVendor</c> was lost twice for want of.</para>
/// </param>
/// <param name="AllowAnyRole">
/// Whether this server accepts any well-formed role id at all, however it was named.
/// <para>A separate boolean rather than a sentinel inside <see cref="Roles"/>. A marker such as
/// <c>["*"]</c> was considered and refused: <c>roles.includes(role)</c> is the obvious client code
/// and it answers <c>false</c> for every real role, so an entire server's configuration would be
/// silently inverted by the one line anybody would write. A boolean cannot be read wrongly by
/// accident. (gemini and codex, plan 3's plan round, both Blocking.)</para>
/// </param>
/// <param name="ModelsRevision">
/// Names the model lists above, for a save that must not undo somebody else's: see <see cref="ModelListRequestDto"/>. Empty when no list was read.
/// </param>
/// <param name="Platform">The machine the CLIs run on, such as <c>linux-x64</c>: which newest version of a CLI applies depends on it, not on the caller's PC.</param>
/// <param name="Manage">What THIS caller may change here. Absent is an older server, and means nothing.</param>
public sealed record CatalogDto(
    string ServerVersion,
    bool IsAdmin,
    IReadOnlyList<CatalogVendorDto> Vendors,
    string Error,
    IReadOnlyList<string> Roles,
    bool AllowAnyRole,
    string ModelsRevision = "",
    string Platform = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ManageDto? Manage = null);

/// <summary>What a caller may change on this server, and why not, for an admin who could do something about it.</summary>
/// <param name="Previous">The version that going back leads to, by runtime. Without an entry there is none.</param>
/// <param name="Operation">The CLI change that runs, or the last one. For admins only: it names a person.</param>
public sealed record ManageDto(
    bool Models,
    string ModelsNote,
    bool Clis,
    string ClisNote,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string>? Previous = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CliOperationDto? Operation = null);

/// <summary>One change of a CLI's version, from the request to its end. Kept on disk in this shape too.</summary>
/// <param name="Kind"><c>update</c> or <c>back</c>.</param>
/// <param name="Step"><c>waiting</c>, <c>downloading</c>, <c>checking</c>, <c>trying</c> (one review), <c>switching</c>, then <c>done</c> or <c>failed</c>.</param>
/// <param name="Reason">Why it failed, as a sentence. The version that was in use still is.</param>
/// <param name="Release">The folder of the version it brings into use. Two of them can hold the same version number, so this decides what happened.</param>
public sealed record CliOperationDto(
    string Id,
    string Runtime,
    string Kind,
    string By,
    DateTimeOffset StartedUtc,
    string Step,
    string From = "",
    string To = "",
    string Reason = "",
    DateTimeOffset? EndedUtc = null,
    string Release = "");

/// <summary>A CLI change that was not begun. <paramref name="Running"/> is the one in its way, if that is the reason.</summary>
public sealed record CliConflictDto(
    string Error, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CliOperationDto? Running = null);

/// <summary>The models one vendor shall offer, in order: the first is the default.</summary>
/// <param name="Revision">The <see cref="CatalogDto.ModelsRevision"/> the person was looking at. Another one by now refuses the save.</param>
public sealed record ModelListRequestDto(IReadOnlyList<string>? Models, string? Revision);

/// <summary>A vendor's list as it stands, with the revision the next save of this server must carry.</summary>
public sealed record ModelListDto(IReadOnlyList<string> Models, string ModelsRevision);

/// <summary>A save that was not made, because the file is not the one the person saw.</summary>
/// <param name="Reason"><c>stale_revision</c>: look at the list and save again. <c>file_invalid</c>: the file needs repairing on the machine first.</param>
public sealed record ModelListConflictDto(string Error, string Reason, IReadOnlyList<string> Models, string ModelsRevision);

/// <summary>What a client asks this server to run.</summary>
/// <param name="TimeoutSeconds">
/// How long the VENDOR may take, clamped to 30..1800. It is not how long the job may wait for a free
/// account — that is the server's queue clock, and conflating the two was the plan round's blocking
/// finding: a single deadline stamped at submit burns down while the job queues.
/// </param>
/// <param name="Kind">
/// <c>review</c>, <c>chat</c>, or absent — and absent is NOT the same as <c>review</c>. It is a
/// client older than the field, and it is judged exactly as it was before the field existed. See
/// <see cref="JobKinds"/> for the table.
/// </param>
/// <param name="IdempotencyKey">
/// The caller's own name for this attempt. Repeating it returns the job the first one made instead of
/// making a second — see <see cref="Idempotency"/>. Optional: a client that sends none is accepting
/// that a retry may cost two slots, which is what every client did before this existed.
/// </param>
public sealed record ReviewRequestDto(
    string Vendor,
    string Model,
    string Prompt,
    string? Role = null,
    int TimeoutSeconds = 600,
    string? Kind = null,
    string? IdempotencyKey = null,
    /// <summary>Contract 2 (the "one model catalog" plan E2.5): the row's reasoning effort, applied where the runtime lists levels.</summary>
    string? Effort = null,
    /// <summary>Contract 2: the person's instruction for the row — taken only when the operator allows it, never logged.</summary>
    string? SystemPrompt = null,
    /// <summary>
    /// Story 4.2 of the "every round is counted" plan: the client's id for the ROUND this review belongs to — 32 hex
    /// characters, minted at random per round. Bound as raw JSON and read by <see cref="RoundFields"/>, never by the
    /// binder: a typed field refuses <c>"oops"</c> or <c>{}</c> with an error before anything runs, and a counting field
    /// must never fail a review — a malformed value is DROPPED with a note instead (risk amendment 3).
    /// </summary>
    JsonElement? Round = null,
    /// <summary>Story 4.2: what this request is inside the client's turn — <c>first</c>, <c>retry</c>, <c>repair</c>, <c>followUp</c>. Raw, like <see cref="Round"/>.</summary>
    JsonElement? Attempt = null,
    /// <summary>
    /// Story 4.2: the seconds left on the client's own deadline when it submitted — RELATIVE, never an instant. Raw, like
    /// <see cref="Round"/>; kept on the job for story 4.3, which is the one that acts on it.
    /// </summary>
    JsonElement? RemainingSeconds = null);

/// <summary>A field the server did not take as sent: dropped, or clamped to the operator's cap — with why.</summary>
public sealed record FieldNoteDto(string Field, string Reason);

/// <param name="Position">Where it sits in its vendor's queue, 1-based; 0 once it is running.</param>
/// <param name="Dropped">Contract 2: what this server did not take, and why — shown by the client, never silence.</param>
/// <param name="Clamped">Contract 2: what it took at the operator's cap rather than as sent.</param>
public sealed record ReviewAcceptedDto(string Id, int Position, IReadOnlyList<FieldNoteDto>? Dropped = null, IReadOnlyList<FieldNoteDto>? Clamped = null);

/// <param name="Answer">
/// The vendor's RAW text. Parsing, repair and de-duplication stay in the client, so the same parser
/// does not exist in two places and drift.
/// </param>
/// <param name="Failure">The wire name of the failure, or empty. <param name="Reason">its own words.</param></param>
/// <param name="EndCause">
/// WHY a <c>cancelled</c> job was cancelled — one of <c>EndCauses</c> (<c>withdrawn</c>, <c>abandoned</c>,
/// <c>backstop</c>, <c>queueExpired</c>, <c>hostStopped</c>) — and empty for every other ending. Trailing and
/// defaulted, so a client older than the field deserialises the answer unchanged: it reads <c>status</c> and renders
/// <c>failure</c> in a sentence, and never reads this.
/// </param>
/// <param name="Waiting">
/// Why a QUEUED job cannot start now, when no account of its vendor can take it — <c>SlotSelector.Explain</c>'s sentence:
/// <i>every account is rate-limited; the first comes back at …</i>, or that every account is signed out and the cure.
/// Empty for a job that is not queued, and for a queued job an account could take (it waits only for its turn, which
/// <c>position</c> already says). Story 5.3b of the "every round is counted" plan. Its own field rather than
/// <c>reason</c>, which is the FAILURE's own words: a shipped client renders <c>reason</c> inside a failure sentence, and a
/// queued job has failed at nothing. Trailing and defaulted, so an older client reads the answer unchanged.
/// </param>
public sealed record ReviewStatusDto(
    string Id,
    string Status,
    int Position,
    string Answer,
    double Seconds,
    long TokensIn,
    long TokensOut,
    string Failure,
    string Reason,
    string EndCause = "",
    string Waiting = "");

/// <summary>A ledger line as it sits on disk. Mirrors <c>UsageEntry</c> in Runners.</summary>
/// <remarks>
/// Read here rather than shared, because the ledger's own type lives with the WRITER and its shape is
/// that binary's business. Every field is nullable or defaulted so a line written by an older version
/// — one with no email — parses as valid rather than being reported as damage.
/// </remarks>
public sealed record UsageEntryDto(
    string? Utc = null,
    string? Provider = null,
    string? Model = null,
    string? Role = null,
    string? Stage = null,
    double Seconds = 0,
    long TokensIn = 0,
    long TokensOut = 0,
    double? CostUsd = null,
    string? Outcome = null,
    string? Email = null,
    string? Kind = null,
    long TokensCached = 0,
    long TokensReasoning = 0,
    string? UsageNote = null,
    string? Turn = null,
    string? Attempt = null,
    // What the launch ran with — absent on every older line.
    string? Cli = null,
    string? CliVersion = null,
    string? Effort = null,
    string? EffortFrom = null,
    string? Tier = null,
    string? TierFrom = null,
    string? Job = null,
    string? Slot = null,
    // Whether the asked-for effort / tier reached the CLI — apart from what ran (the consultation of 2026-10-11).
    string? EffortNotSent = null,
    string? TierNotSent = null,
    // Why the store killed a cancelled job (story 3.2) — absent on every older line and on every other ending.
    string? EndCause = null,
    // The client's round id and its own word for the request (story 4.2) — absent on every older line.
    string? Round = null,
    string? ClientAttempt = null,
    // The vendor's own gauge read on the account right after the launch (story 6.1a; every limit's windows since epic
    // 6's code round) — absent on every older line, on a local line, and after a capture that produced nothing; a
    // number is null, never 0, when it was not reported.
    string? GaugeObservedUtc = null,
    string? GaugePlan = null,
    IReadOnlyList<GaugeWindowEntryDto>? GaugeWindows = null);

/// <summary>One window of a ledger line's gauge, as a stranger's line may spell it — every field optional.</summary>
public sealed record GaugeWindowEntryDto(string? LimitId, string? Kind, long? Mins, double? UsedPercent, string? ResetsUtc);

/// <param name="Scope">"me" or "company", so a client cannot mistake one answer for the other.</param>
/// <param name="People">Empty unless the scope is company.</param>
/// <param name="UnreadableLines">
/// Null unless the scope is company. A torn line is an operator's problem, and showing it on a
/// person's own page tells them their record is damaged about something they cannot fix.
/// </param>
public sealed record UsageDto(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    string Scope,
    IReadOnlyList<VendorTotal> Vendors,
    IReadOnlyList<PersonTotal> People,
    int? UnreadableLines,
    /// <summary>The gate against asking, over the same lines and the same window.</summary>
    /// <remarks>
    /// Trailing and defaulted so a client older than the field deserialises the answer unchanged: the
    /// panel that shipped before this simply does not read the property, which is what it did when
    /// the property did not exist. Defaulted to <c>[]</c> and NOT nullable — doctrine §4 and §7, and
    /// the reason bites here: a consumer could not otherwise tell "this server sent no kinds" from
    /// "this window had none", and those are different facts. (codex and gemini, code round.)
    /// </remarks>
    IReadOnlyList<KindTotal> Kinds = null!,
    /// <summary>The thirty-day launches-per-day chart. Company scope only — see <see cref="UsageDaily"/>.</summary>
    /// <remarks>
    /// Nullable AND omitted when null, which is the one place this file does that on purpose: the
    /// personal answer carries no chart, and a client reads the ABSENCE of <c>daily</c> as "not the
    /// company answer, or a server older than the chart" (D8 — every missing piece says
    /// <i>needs Team server ≥ …</i>, never a zero). A <c>"daily": null</c> on every personal answer
    /// would have been a third meaning for the same key.
    /// </remarks>
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DailyDto? Daily = null,
    /// <summary>The windows a <c>?windows=</c> list asked for, each over its own range, from the same scan (story 5.1).</summary>
    /// <remarks>
    /// Nullable AND omitted when null, for the reason <see cref="Daily"/> is: an answer to <c>?window=</c> alone — every
    /// client older than story 5.2 — is today's shape with no new key at the top, and a client that ASKED for windows
    /// tells an older server (which ignores the parameter and answers 200 with today's range) by the ABSENCE of this key.
    /// </remarks>
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<UsageWindowDto>? Windows = null,
    /// <summary>
    /// Rounds per 1 % of each gauge window the ledger's readings name —
    /// the shared library's <see cref="CoaiMcp.Runners.Reviewers.RoundsPerPercent"/> over the server's own lines.
    /// </summary>
    /// <remarks>
    /// Nullable AND omitted when null, exactly when <see cref="Windows"/> is: only a request that asked round windows — the
    /// Team server tab's — carries it, so every older client's answer is today's shape. A figure that is unavailable or
    /// hidden is <c>null</c> with its reason beside it, never 0; a window no reading names is not in the list.
    /// </remarks>
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<CoaiMcp.Runners.Reviewers.GaugeRatio>? Gauges = null)
{
    /// <summary>Never null, whatever a deserialiser did with the property.</summary>
    /// <remarks>
    /// A record's positional default cannot be <c>[]</c> and survive JSON deserialisation, which
    /// writes the property directly and will write <c>null</c> for an absent one. Normalising at the
    /// boundary is what the rule asks for, so nothing downstream has to ask.
    /// </remarks>
    public IReadOnlyList<KindTotal> Kinds { get; init; } = Kinds ?? [];
}

/// <summary>One window of a several-window answer: its name, the range it counted, its vendors — and each person's, for an admin.</summary>
/// <param name="Window">The name as the server spells it (<c>5h</c>, <c>24h</c>, <c>week</c> …), whatever casing was asked.</param>
/// <param name="People">Empty unless the scope is company — the personal view is not a directory of colleagues.</param>
public sealed record UsageWindowDto(
    string Window,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    IReadOnlyList<VendorTotal> Vendors,
    IReadOnlyList<PersonTotal> People);

/// <summary>One account's persisted state, in its own directory.</summary>
/// <param name="CooldownUntilUtc">Null when it is not rate-limited.</param>
/// <param name="NeedsSignIn">Set when a CLI said so; cleared only by a successful `login`.</param>
/// <param name="Reader">
/// The fail-closed "a gauge reader may exist" marker — present from
/// before the reader is spawned until its tree is confirmed gone, and after a crash until the next holder reconciles it.
/// Null on every older file and whenever no reader is in flight.
/// </param>
/// <param name="Blocked">A <see cref="BlockedReasons"/> code while the account is unavailable until recovery proves it safe; null or empty otherwise.</param>
/// <param name="Gauge">The latest gauge reading — one overwritten snapshot — or null when none was captured.</param>
/// <param name="GaugeSuspended">A <see cref="GaugeCodes"/> code while capture is suspended on this account; null or empty otherwise.</param>
/// <param name="GaugeSuspendedUtc">When the suspension began, or null.</param>
/// <remarks>
/// The five trailing fields are absent on every state file written before them and bind to null (doctrine §4a); the
/// registry reads each null as "none", so an older file is a valid one.
/// </remarks>
public sealed record SlotStateDto(
    DateTimeOffset? CooldownUntilUtc,
    bool NeedsSignIn,
    string Note,
    DateTimeOffset LastUsedUtc,
    int ConsecutiveCooldowns,
    ReaderMarkerDto? Reader = null,
    string? Blocked = null,
    GaugeReadingDto? Gauge = null,
    string? GaugeSuspended = null,
    DateTimeOffset? GaugeSuspendedUtc = null);

/// <summary>
/// Every shape this server serialises, source-generated because reflection is switched off.
/// </summary>
/// <remarks>
/// <see cref="SessionRecord"/> is here for the same reason the wire shapes are: it is written to
/// and read from disk with the same serializer, and under Native AOT a type that is missing from
/// this list throws at the first attempt rather than at build time. Raised on this story's plan
/// round, before a session had been written.
/// </remarks>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = false)]
[JsonSerializable(typeof(HealthDto))]
[JsonSerializable(typeof(ClientConfigDto))]
[JsonSerializable(typeof(SessionDto))]
[JsonSerializable(typeof(WhoAmIDto))]
[JsonSerializable(typeof(IReadOnlyList<PersonDto>))]
[JsonSerializable(typeof(ErrorDto))]
[JsonSerializable(typeof(SessionRecord))]
[JsonSerializable(typeof(VendorConfig[]))]
[JsonSerializable(typeof(VendorHealthDto))]
[JsonSerializable(typeof(SlotSummaryDto))]
[JsonSerializable(typeof(CatalogVendorDto))]
[JsonSerializable(typeof(CatalogDto))]
[JsonSerializable(typeof(ManageDto))]
[JsonSerializable(typeof(CliOperationDto))]
[JsonSerializable(typeof(CliConflictDto))]
[JsonSerializable(typeof(ModelListRequestDto))]
[JsonSerializable(typeof(ModelListDto))]
[JsonSerializable(typeof(ModelListConflictDto))]
[JsonSerializable(typeof(SlotStateDto))]
[JsonSerializable(typeof(ReaderMarkerDto))]
[JsonSerializable(typeof(CoaiMcp.Runners.Processes.ProcessIdentity))]
[JsonSerializable(typeof(GaugeReadingDto))]
[JsonSerializable(typeof(GaugeWindowDto))]
[JsonSerializable(typeof(ReviewRequestDto))]
[JsonSerializable(typeof(ReviewAcceptedDto))]
[JsonSerializable(typeof(FieldNoteDto))]
[JsonSerializable(typeof(ReviewStatusDto))]
[JsonSerializable(typeof(UsageEntryDto))]
[JsonSerializable(typeof(UsageDto))]
[JsonSerializable(typeof(CoaiMcp.Runners.Reviewers.GaugeRatio))]
public sealed partial class ServerJsonContext : JsonSerializerContext;
