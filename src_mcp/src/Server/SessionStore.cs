using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server.Migrations;

namespace CoaiMcp.Server;

/// <summary>Where one reviewer has got to. The panel shows these while the round is still open.</summary>
/// <param name="Seconds">
/// How long this reviewer actually ran, once it has finished — zero while it is queued or running.
/// </param>
/// <remarks>
/// The round already recorded its own elapsed time, and a round is as slow as its slowest reviewer:
/// "11m 2s" for nine of them says nothing about which one cost the eleven minutes. The scheduler
/// measures each reviewer anyway (<c>ReviewerProgress.Elapsed</c>) and was throwing the number away
/// at this boundary.
/// </remarks>
/// <param name="Model">
/// The model this reviewer was LAUNCHED with — what the panel is configured to ask for.
/// </param>
/// <remarks>
/// <para>Trailing and defaulted, so every session file already on disk stays valid: an older round
/// simply names no model, which is the truth about it.</para>
/// <para><b>It is what was ASKED for, not necessarily what answered.</b> A Team server picks the
/// model for the account it claims and reports none back, and an escalation can run a stronger one —
/// so this is the client's side of the question until the server answers it too — the plan named
/// the "log names the model" plan records what step 2 needs. Naming that limit here rather than
/// letting the log imply more than it knows.</para>
/// </remarks>
/// <param name="Effort">
/// The reasoning effort this launch APPLIED, or empty where it applied none.
/// </param>
/// <remarks>
/// <para>Trailing and defaulted, like <c>Model</c>, so sessions already on disk stay valid.</para>
/// <para>Empty is the normal case and is not a gap: no hosted adapter in this product puts a
/// reasoning flag on its CLI's command line, so recording an effort for one would claim something
/// that did not happen. <c>LocalRuntime</c> passes <c>--reasoning-effort</c> and records what it
/// passed. Antigravity's effort lives inside its model id (<c>gemini-3.8-flash-high</c>) and is not
/// a separate switch — which is why no line reads <c>gemini-3.8-flash-high (effort: high)</c>.</para>
/// </remarks>
public sealed record ReviewerState(
    string Provider,
    string Role,
    string Status,
    int Findings = 0,
    string Note = "",
    double Seconds = 0,
    string Model = "",
    string Effort = "")
{
    public const string Queued = "queued";
    public const string Running = "running";
    public const string Done = "done";
    public const string Failed = "failed";

    /// <summary>A local reviewer not launched because the cloud was quiet (issue #485) — the scheduler's word.</summary>
    public const string StoodDown = Runners.Reviewers.BoundedScheduler.StoodDownStatus;

    /// <summary>
    /// What the launch control warned about this reviewer's launch (<see cref="Runners.Reviewers.ReviewerOutcome.Warning"/>) —
    /// a CLI version nobody measured — whatever the reviewer's status; absent (null, not written) for nearly every reviewer,
    /// so a session file without one reads as it did. <c>reviewerStates[].warning</c> on the wire.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Warning { get; init; }

    /// <summary>
    /// Members of this reviewer row in the file that THIS build does not know, kept so that a save by an older build does not
    /// strip what a newer build wrote. Null when the file had none.
    /// </summary>
    /// <remarks>
    /// Set by the deserialiser, by the save scrub (<c>SessionScrub</c>) and by the answer strip — nothing changes the dictionary
    /// itself, because <c>with</c> copies share it. <c>internal set</c> with <c>[JsonInclude]</c>, never <c>init</c> (the
    /// generator binds it to a constructor parameter and the first load throws) and never <c>private set</c> (SYSLIB1038).
    /// </remarks>
    [System.Text.Json.Serialization.JsonExtensionData, System.Text.Json.Serialization.JsonInclude]
    public Dictionary<string, JsonElement>? Unknown { get; internal set; }
}

/// <summary>
/// One round — written when it STARTS, updated as reviewers move, finished with its verdict.
/// </summary>
/// <remarks>
/// <para>It used to be written only at the end, which meant a ten-minute round showed nothing at
/// all while it ran and the panel could not distinguish "nobody has ever reviewed this" from "six
/// reviewers are working right now". The durable-status rule applied to ourselves: the state is
/// persisted before the work starts, advanced while it runs, and swept if the process dies.</para>
/// <para><paramref name="RunnerPid"/> is what makes the sweep safe: a second server sharing this
/// data directory must not declare another server's live round dead.</para>
/// </remarks>
public sealed record RoundRecord(
    string Stage,
    int Number,
    string Verdict,
    int GatingCount,
    string Reviewers,
    DateTime CompletedUtc)
{
    public const string Running = "running";
    public const string Done = "done";
    public const string Interrupted = "interrupted";

    public string Status { get; init; } = Done;

    public DateTime StartedUtc { get; init; }

    public int RunnerPid { get; init; }

    /// <summary>
    /// The commit a round reviewed — what <c>review_code</c> with <c>again: true</c> compares the branch
    /// against, so a finished code stage is reopened only for NEW commits (issue #490).
    /// </summary>
    /// <remarks>
    /// Empty on a round recorded before the field existed, and on a plan round, which reviews no
    /// commit. An empty one proves nothing about the branch, so it never refuses a round.
    /// </remarks>
    public string Sha { get; init; } = string.Empty;

    /// <summary>The verdict of a round that did not run because nobody could review it (D1).</summary>
    public const string Skipped = "skipped";

    /// <summary>The verdict of a round that ran and that no reviewer answered.</summary>
    public const string NotReviewed = "not_reviewed";

    /// <summary>
    /// The shared conventions revision the round handed its reviewers (plan "conventions without pins" §2.5) — what a later
    /// round compares to say "changed since round N". Empty for a round that handed none, and for one recorded before the
    /// field existed.
    /// </summary>
    public string ConventionsRevision { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>Why a SKIPPED round did not run, or what policy auto decided for a round that ran — empty otherwise.</summary>
    public string Note { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>
    /// The round's identity across the wire — 32 hex characters minted when it started
    /// (<see cref="RoundKeys"/>), which every launch of the round
    /// carries to a Team server. Empty for a round recorded before the field existed, and for a skipped round, which
    /// launched nothing.
    /// </summary>
    /// <remarks>
    /// Not the <c>(session, stage, number)</c> triple the log and the extension call a round KEY (<c>RoundKeyDto</c>):
    /// that names a round's place in a journal, and restarts with the journal; this names the round itself, anywhere.
    /// Trailing and defaulted, so every session file on disk stays valid.
    /// </remarks>
    public string Key { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>
    /// The plan item this round was FOR — the repository-relative feature-folder path the caller named in <c>workItem</c> (coai v2 E3.S8, <see cref="WorkItems"/>),
    /// one spelling. Empty when it named none, and on every round recorded before the field: "not attributed", never a guess.
    /// </summary>
    /// <remarks>
    /// On the ROUND and not the session: a session is one branch and spans many items, so the item a gate ran for is a fact of the round. Trailing and
    /// defaulted like <see cref="Key"/>, so every session file on disk stays valid and a save by an older build keeps it in the unknown-member bag.
    /// </remarks>
    public string WorkItem { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>
    /// The D23 ground this round was admitted on — a <see cref="Core.Rounds.SecondRoundGround"/> by name for
    /// a feature review's second round; empty for every first round and for every other stage.
    /// </summary>
    /// <remarks>
    /// Written on the round rather than only on the state, because the state forgets the ground the
    /// moment the round completes (it is then spent) and a reader of the trail — the person asking "why
    /// did this run twice?" — needs it on the row that ran.
    /// </remarks>
    public string AdmittedBy { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>
    /// How many consecutive identical skips this row stands for; one for every round that ran, and
    /// for a record written before the field existed.
    /// </summary>
    /// <remarks>
    /// The one shape on the trail that could grow without an owner is a caller retrying with no
    /// reviewer ticked, over and over — so consecutive skips for one reason update one row rather than
    /// appending (§4.12 of the feature-review plan). Below one reads as one: a source-generated
    /// deserializer hands an absent member over as zero.
    /// </remarks>
    public int Repeats { get => field < 1 ? 1 : field; init; } = 1;

    /// <summary>The note as the log shows it: the reason, and <c>×N</c> when this row stands for N skips.</summary>
    public string LoggedNote => Repeats > 1 ? $"{Note} ×{Repeats}" : Note;

    /// <summary>Per-reviewer progress — the live part of a running round.</summary>
    /// <remarks>Normalised on the way in, for the reason spelled out on PersistedSession.UsedPrompts.</remarks>
    public List<ReviewerState> ReviewerStates
    {
        get => field ??= [];
        init => field = value ?? [];
    }

    /// <summary>
    /// Which AI ASKED for this round, and which model it declared — a copy taken when it started.
    /// </summary>
    /// <remarks>
    /// <para>A copy rather than a reference to <see cref="PersistedSession.Caller"/>, and six
    /// findings across two vendors on the #174 code round are why. The declaration arrives on
    /// <c>open</c> and so belongs to the session — but a session is repo+branch and <c>open</c> is
    /// idempotent on that pair, so codex opening a branch claude reviewed yesterday REPLACES it.
    /// Rendering a row from the session's latest caller would relabel history: round 1 shown as
    /// asked by the client that merely reopened it.</para>
    /// <para>So the two fields say two different true things. The session's is who opened this
    /// session most recently; this one is who asked for this round. The log renders this one.</para>
    /// <para><b>Nullable, and NOT normalised on the way in.</b> Every other list here is coalesced
    /// to an empty one because absent and empty mean the same thing for them. Here they do not: a
    /// round written before this field said nothing about its caller, and a round whose caller could
    /// not be identified says <c>unknown</c>. A getter that materialised a default would turn the
    /// first into the second the next time the session was saved — and it is saved on every progress
    /// tick — so every historical round in the file would silently acquire "asked by unknown".
    /// Raised by codex on the second code round.</para>
    /// </remarks>
    public CallerDeclaration? Caller { get; init; }

    /// <summary>What a code round changed, by scope, coverage and kind — null when no size was recorded.</summary>
    /// <remarks>
    /// <b>Nullable, and NOT normalised on the way in</b>, exactly as <see cref="Caller"/> is: a round written before the
    /// field, a plan round and a skipped round say nothing about a size, and a getter that materialised an empty one
    /// would turn "not recorded" into a zero-line change the next time the session was saved. The delta predecessor
    /// rule reads the predecessor's <c>Size.Whole.From</c>.
    /// </remarks>
    public Core.Context.RoundSize? Size { get; init; }

    /// <summary>How many submodule pointers (gitlinks) the round's diff changed — null when the round recorded none.</summary>
    /// <remarks>
    /// <b>Nullable, and NOT normalised on the way in</b>, exactly as <see cref="Caller"/> and <see cref="Size"/> are: a round
    /// written before the field, and one whose size was not measured, say nothing about gitlinks, and a getter that
    /// materialised a 0 would turn "not recorded" into "no submodule moved". It is measured with the size or not at
    /// all; the projection writes it to <c>rounds.size_gitlinks</c> (<c>-1</c> = not recorded).
    /// </remarks>
    public int? Gitlinks { get; init; }

    /// <summary>
    /// What a completed PLAN round reviewed: where the text came from, the commit, the blob and the id of the text sent.
    /// </summary>
    /// <remarks>
    /// <b>Nullable, and NOT normalised on the way in</b>, for <see cref="Caller"/>'s reason: a round written before this
    /// field said nothing, and a getter that materialised an empty one would turn "not recorded" into "recorded as
    /// nothing" the next time the session is saved — which is on every progress tick. Null for a code, document or
    /// feature round, for a SKIPPED round (it reviewed nothing), and for every plan round older than the field.
    /// <see cref="PlanSource.Commit"/> is the engine's own resolved commit, so a pasted plan has one too.
    /// </remarks>
    public PlanSource? PlanSource { get; init; }

    /// <summary>Who wrote the code a settled plan or code round reviewed — observed, partial or unobserved, never guessed. Null when not recorded.</summary>
    /// <remarks>
    /// <para><b>Nullable, and NOT normalised on the way in</b>, for <see cref="Caller"/>'s reason: a round written before this field,
    /// a skipped, interrupted or running round and every feature or document round say nothing about authors, and a getter that
    /// materialised an empty snapshot would turn "not recorded" into "recorded as nothing" the next time the session is saved — on
    /// every progress tick.</para>
    /// <para>Text-free by construction (ids, closed words, counts, tokens). Kept in the file and in <c>coai.db</c>; the <c>open</c> and
    /// <c>status</c> answers strip it — the rows would cost the calling AI up to several KB of context per round.</para>
    /// </remarks>
    public Core.Authors.AuthorsSnapshot? Authors { get; init; }

    /// <summary>
    /// What this round was ABOUT — the plan's file name or its title.
    /// </summary>
    /// <remarks>
    /// A round identified only by branch and number tells a reader which gate ran and nothing
    /// about what went through it, so a week of rounds reads as a column of numbers.
    /// </remarks>
    public string Subject { get; init; } = string.Empty;

    public long TokensIn { get; init; }

    public long TokensOut { get; init; }

    /// <summary>Only when a vendor priced its own run; null is "nobody told us", never "free".</summary>
    /// <remarks>
    /// Since S3.7 also the sum an <c>api</c> reviewer's rates worked out, turn by turn — that vendor bills
    /// per token and its response carries none, so the row's price is the only way to know.
    /// </remarks>
    public double? CostUsd { get; init; }

    /// <summary>
    /// <c>no price set</c> when a metered reviewer of this round had no rate, else empty (S3.7).
    /// </summary>
    /// <remarks>
    /// What <c>status</c> and the audit line say instead of a figure — or beside one, when other reviewers
    /// were priced and the total is therefore a floor. Never a zero: an unpriced run is not a free one.
    /// </remarks>
    public string CostNote { get; init; } = string.Empty;

    /// <summary>
    /// <c>usage not captured</c> when a reviewer of this round ended before its vendor reported what it
    /// consumed — killed on its deadline, cancelled, or an <c>api</c> call whose connection dropped — else empty.
    /// </summary>
    /// <remarks>
    /// What <c>status</c>, the audit line and the rounds log say beside <see cref="TokensIn"/> and
    /// <see cref="CostUsd"/>, which are then a FLOOR: the unknown share is not in them, and it is not zero.
    /// </remarks>
    public string UsageNote { get; init; } = string.Empty;

    /// <summary>
    /// Members of this round in the file that THIS build does not know, kept so that a save by an older build does not
    /// strip what a newer build wrote. Null when the file had none.
    /// </summary>
    /// <remarks>
    /// Set by the deserialiser, by the save scrub (<c>SessionScrub</c>) and by the answer strip — nothing changes the dictionary
    /// itself, because <c>with</c> copies share it. <c>internal set</c> with <c>[JsonInclude]</c>, never <c>init</c> (the
    /// generator binds it to a constructor parameter and the first load throws) and never <c>private set</c> (SYSLIB1038).
    /// </remarks>
    [System.Text.Json.Serialization.JsonExtensionData, System.Text.Json.Serialization.JsonInclude]
    public Dictionary<string, JsonElement>? Unknown { get; internal set; }
}

/// <summary>What the store persists: the state machine's state plus the human-readable trail.</summary>
public sealed record PersistedSession(SessionState State, List<RoundRecord> Rounds)
{
    /// <summary>
    /// When `open` first created this session.
    /// </summary>
    /// <remarks>
    /// Recorded rather than read from the file's creation time, which was the first version and is
    /// wrong twice: a save here writes a scratch file and MOVES it over the real one, so the
    /// creation time becomes the last save on Windows, and on Linux most filesystems do not keep a
    /// birth time at all and answer with the inode's change time. Either way the first round's
    /// window over the caller's transcript would collapse to nothing. Found by the code gate.
    /// </remarks>
    public DateTime OpenedUtc { get; init; }

    /// <summary>
    /// The consultations this session owed and had (issue #1266). ABSENT is a session an older version opened: it owes none, and the
    /// statistics say of it that coai does not know — so this is never normalised to an empty list.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Core.Consultation.ConsultDuty>? Duties { get; init; }

    /// <summary>The last round's merged findings — what `resolve`'s indices point into.</summary>
    /// <remarks>Normalised on the way in, for the reason spelled out on <see cref="UsedPrompts"/>.</remarks>
    public List<Finding> Pending
    {
        get => field ??= [];
        init => field = value ?? [];
    }

    /// <summary>
    /// The scope: what this change was supposed to achieve, as the plan stage stated it.
    /// </summary>
    /// <remarks>
    /// Kept because it is the SAME scope the code stage needs, and it was already agreed by both
    /// halves. Throwing it away between the stages and then asking the caller to send it again is
    /// how a caller ends up sending nothing — and a reviewer handed a bare diff can only judge
    /// whether the code is defensible, never whether it is what was asked for.
    /// </remarks>
    public string PlanText { get; init; } = string.Empty;

    /// <summary>
    /// The resolved BASE of a feature session's first round — what a later call on the same plan is
    /// compared with, so the same plan reviewed on a release branch or a backport is refused rather
    /// than silently inheriting this review's rejections and budget (§4.3). Empty until recorded.
    /// </summary>
    public string FeatureBase { get => field ?? string.Empty; init; } = string.Empty;

    /// <summary>
    /// The decisions a feature review's first round was resolved with, kept for its second: the answered
    /// reviewers' findings ride on round 2's verdict as they were decided, never re-bought (D23, S3.4).
    /// </summary>
    /// <remarks>
    /// Written by <c>resolve</c> when round 1 leaves the review open for a second round, read and cleared
    /// by the engine with the round that runs. Normalised where it is declared, for the reason spelled out
    /// on <see cref="UsedPrompts"/>.
    /// </remarks>
    public List<CarriedDecision> Carried
    {
        get => field ??= [];
        init => field = value ?? [];
    }

    /// <summary>
    /// Which AI opened this session, and which model it declared. Never null.
    /// </summary>
    /// <remarks>
    /// <para>Stamped by <c>open</c> and re-stamped by every later <c>open</c> of the same repo and
    /// branch, which is what makes a mid-session <c>/model</c> switch land: the declaration is sent
    /// per call rather than read once when the client started. See
    /// <see cref="CallerDeclaration"/> for why it is declared at all.</para>
    /// <para>Nullable for the reason <see cref="RoundRecord.Caller"/> spells out: a session written
    /// before this field said nothing, and saving it again must not put words in its mouth. Every
    /// <c>open</c> sets it, so a live session always has one.</para>
    /// </remarks>
    public CallerDeclaration? Caller { get; init; }

    /// <summary>
    /// Prompt ids this session has already asked, so the plan stage spends every lens once.
    /// </summary>
    /// <remarks>
    /// The plan role has three prompts and a round deals one to each vendor, so two vendors cover
    /// the pool in two rounds rather than asking the universal question twice. Without this the deal
    /// would be random with replacement, which asks the same lens again while another goes unasked.
    /// </remarks>
    /// <remarks>
    /// Normalised where it is DECLARED, not at the call site. A session file written before this
    /// field existed has no such member, and the source-generated deserializer does not run the
    /// property initializer for an absent one — so `= []` was a promise nobody could rely on, and on
    /// 2026-09-06 every `review_code` in every repository threw
    /// <c>Value cannot be null. (Parameter 'first')</c> from the `Union` that spends a lens. An
    /// explicit `null` is covered too, because one build had already written one.
    /// </remarks>
    public List<string> UsedPrompts
    {
        get => field ??= [];
        init => field = value ?? [];
    }

    /// <summary>The checks for a person of the last tests round (issue #1264). Null before the first one, and in a session of a server before them.</summary>
    public Core.ManualTests.TestsRoundChecks? Manual { get; init; }

    /// <summary>
    /// Members of this session file in the file that THIS build does not know, kept so that a save by an older build does not
    /// strip what a newer build wrote. Null when the file had none.
    /// </summary>
    /// <remarks>
    /// Set by the deserialiser, by the save scrub (<c>SessionScrub</c>) and by the answer strip — nothing changes the dictionary
    /// itself, because <c>with</c> copies share it. <c>internal set</c> with <c>[JsonInclude]</c>, never <c>init</c> (the
    /// generator binds it to a constructor parameter and the first load throws) and never <c>private set</c> (SYSLIB1038).
    /// </remarks>
    [System.Text.Json.Serialization.JsonExtensionData, System.Text.Json.Serialization.JsonInclude]
    public Dictionary<string, JsonElement>? Unknown { get; internal set; }
}

/// <summary>
/// Sessions survive the server: an MCP client restarting <c>coai-mcp</c> re-orients from disk
/// instead of forgetting the rounds — the durable-status rule, applied to ourselves.
/// </summary>
/// <remarks>
/// One JSON file per session key under the data dir. Writes are whole-file and atomic-ish
/// (temp + move): a torn session file would refuse every later call on that repo+branch.
/// </remarks>
/// <summary>
/// A session could not be written, and the caller decides what that means.
/// </summary>
/// <remarks>
/// Named on purpose. The failure used to arrive as <see cref="UnauthorizedAccessException"/> from
/// <c>File.Move</c> — which is NOT an <see cref="IOException"/>, so the one <c>catch (IOException)</c>
/// written for exactly this case walked past it and took the round down with it. Six code rounds
/// died that way, one of them on the FINAL save with every reviewer already answered: the findings
/// were in memory and were thrown away for the sake of a file name nobody was told.
/// </remarks>
public sealed class SessionStoreException(string message, Exception inner) : Exception(message, inner);

/// <summary>
/// Readers and writers of one session file take turns, across every process on this machine.
/// </summary>
/// <remarks>
/// <para>Sharing alone was not enough, and the measurement is what said so: with the reader opening
/// the file <c>ReadWrite | Delete</c> and the rename retried ten times over half a second, four
/// readers in a hot loop still starved the writer in two runs of three. Retrying harder is not a
/// mechanism — it is a hope with a bigger budget. A turn is a mechanism.</para>
/// <para>The same shape as <c>EngineLease</c>, which serialises one GPU across every process here:
/// an OS lock file, released by the kernel even when a process is killed. It is NOT named
/// <c>session-*.json</c>, so the orphan sweep's own enumeration cannot pick it up.</para>
/// <para>A turn that cannot be taken is not fatal on its own: the reader answers "no session" as it
/// always did for an unreadable file, and the writer goes on to fail loudly at the move. Blocking a
/// round on a lock file would be a worse failure than the one being fixed.</para>
/// </remarks>
internal sealed class SessionTurn : IDisposable
{
    private readonly FileStream? _held;

    private SessionTurn(FileStream? held) => _held = held;

    /// <summary>Whether the turn is actually ours — a writer decides how to write on this.</summary>
    public bool Held => _held is not null;

    /// <summary>The lock file a turn on this file takes — one derivation, for the turn and for anything that must hold it.</summary>
    public static string LockFileFor(string file) => Path.ChangeExtension(file, null) + ".turn";

    public static SessionTurn Take(string sessionFile)
    {
        var lockFile = LockFileFor(sessionFile);
        for (var attempt = 0; attempt < 40; attempt++)
        {
            // The exclusive open itself is the shared primitive (HeldFile); the forty tries are this turn's own.
            if (Runners.Files.HeldFile.TryHold(lockFile) is { } held)
            {
                return new SessionTurn(held);
            }

            Thread.Sleep(Random.Shared.Next(2, 8));
        }

        return new SessionTurn(null);
    }

    public void Dispose() => _held?.Dispose();
}

public sealed class SessionStore(string dataDir, RoleCatalog? catalog = null)
{
    /// <summary>The names a release retired from the types whose file members are kept; the save drops them. A test registers its own.</summary>
    internal RetiredMembers Retired { get; init; } = RetiredMembers.Shipped;

    /// <summary>The write road of one session file: (file, whole text). <see cref="AtomicFile.Write"/> with its shared window by default; a seam so a test can hold, fail or pause the write.</summary>
    internal Action<string, string> FileWriter { get; init; } = static (file, json) => Runners.Files.AtomicFile.Write(file, json, Runners.Files.AtomicFile.SharingRetry);

    /// <summary>
    /// Where a notice about an answered hold is written AND settled (<see cref="Noticing.Settled"/>): the convert-on-load door announces an answered hold through it before it converts the
    /// session. Absent means the store cannot announce — a held session with an answered card then stays held when it is loaded, and a held session with none converts as always.
    /// </summary>
    internal Func<CoaiMcp.Core.Notices.ServerNotice, bool>? Notice { get; init; }

    /// <summary>The clock of the convert-on-load door: its journal line and its notices are stamped from it.</summary>
    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Where the convert-on-load door says what it could not do. The host passes its own log; the default is Serilog's global one, which a bare store in a tool or a test may leave silent.</summary>
    internal Serilog.ILogger Log { get; init; } = Serilog.Log.Logger;

    private string SessionsDir => Path.Combine(dataDir, "sessions");

    /// <summary>
    /// Whether a session exists, without parsing it.
    /// </summary>
    /// <remarks>
    /// <c>DocumentSessions.Which</c> walks the ordinals of one document looking for the next free
    /// one, and it used <see cref="Load"/> — so finding review three meant deserialising three whole
    /// session files, findings and rounds and all, to learn three file names. A stat answers the
    /// question that was actually being asked. (gemini and the local reviewer, the code round.)
    /// </remarks>
    public bool Exists(string repoPath, string branch, string document = "", string feature = "") =>
        File.Exists(FileFor(repoPath, branch, document, feature));

    /// <param name="document">
    /// Which DOCUMENT's session, or empty for the branch's own. Absent is the default, so every
    /// caller that predates plan 4 keeps loading exactly the session it always loaded.
    /// </param>
    /// <param name="feature">
    /// Which PLAN's feature session, or empty for anything that is not a feature review — the same
    /// rule one step on.
    /// </param>
    public PersistedSession? Load(string repoPath, string branch, string document = "", string feature = "")
    {
        var file = FileFor(repoPath, branch, document, feature);
        if (!File.Exists(file))
        {
            return null;
        }

        try
        {
            var session = Normalised(
                JsonSerializer.Deserialize(ReadShared(file), ServerJsonContext.Default.PersistedSession));

            // A gate choice written to disk before its session was saved (issue #1174) is applied here, on every load.
            if (session is not null && RoundMachine.GateOf(session.State.Stage) is not null)
            {
                session = session with { State = Gates.GateFiles.Replayed(dataDir, session.State) };
            }

            return session is not null && LegacyHold.Stands(session.State) ? ConvertedOnLoad(file, session) : session;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null; // a torn or momentarily busy file is a fresh session, not a locked repo
        }
    }

    /// <summary>
    /// A session a v1 build HELD, found by a load: left out of its hold with the same conversion the v2 migration makes, saved under the claim and journaled (SPEC §5.1).
    /// </summary>
    /// <remarks>
    /// <para>The migration cannot be the only door. A session it deferred, a file that was unreadable and is readable now, and a held session a v1 process that is still alive
    /// writes after <c>v2.done</c> would all stay held for ever — and a v2 round machine does not read a hold. So the first load converts it.</para>
    /// <para><b>Under the claim, or not at all.</b> The claim is taken here and the file read again under it. When another call holds the claim — a round, a resolve, the
    /// migration — that call owns the file: this load hands back the session as v2 reads it, in memory, and writes nothing; the holder's own save persists it. A read-only
    /// folder, or a write that fails, ends the same way: the caller gets the converted session and the file is converted by the next load that can.</para>
    /// <para>The journal line says <c>on-load</c>; the conversion is the migration's own function (<see cref="HoldConversion.Converted"/>) behind the migration's own boundary
    /// (<see cref="HoldBoundary"/>), so both doors write the same bytes <b>and the same notice</b>: an answered hold is announced, and the notice read back from disk, BEFORE the
    /// session leaves its hold. When the notice cannot be confirmed — no sink, a writer that refuses, a line the disk never took — the session is returned as it was loaded, STILL
    /// HELD (a v2 code path reads a held session as a normal one), nothing is written, and the next load or migration tries again; converting it anyway would end the only
    /// chance of the notice, because no later run lists a session that is no longer held. An answer file that exists and cannot be read (permissions, an I/O error) is the same
    /// case: whether a person answered is unknown, so the session stays held with a warning until the file can be read. The same rule covers the two ways out that do not write
    /// (<see cref="HoldBoundary.InMemory"/>): a conversion handed to a caller is a conversion that caller may save.</para>
    /// <para>Every step that falls back is SAID through <see cref="Log"/>: a save or a re-read that failed, and a session left held.</para>
    /// </remarks>
    private PersistedSession ConvertedOnLoad(string file, PersistedSession held)
    {
        var state = held.State;
        var boundary = new HoldBoundary(dataDir, Notice, Clock);
        try
        {
            using var claim = SessionClaim.TryTake(dataDir, state.RepoPath, state.Branch, state.Document, state.Feature);
            if (claim is null)
            {
                return InMemory(boundary, file, held);
            }

            // Read again UNDER the claim: the first read was before it, and the holder that had it may have converted the file.
            var fresh = Normalised(JsonSerializer.Deserialize(ReadShared(file), ServerJsonContext.Default.PersistedSession));
            if (fresh is null || !LegacyHold.Stands(fresh.State))
            {
                return fresh ?? InMemory(boundary, file, held);
            }

            var release = boundary.Released(fresh, file);
            if (!release.IsConverted)
            {
                Log.Warning("v2 convert on load: {File} stays held and is converted by a later load or migration — {Why}", Path.GetFileName(file), release.Why);

                return fresh;
            }

            var converted = release.Session;

            WriteTo(file, converted);
            HoldConversion.Journaled(dataDir, file, "on-load", SaidInTheLog, Clock);
            if (converted.Rounds.Count > 0)
            {
                HoldConversion.WriteNote(dataDir, converted.State.SessionId, converted.Rounds[^1], SaidInTheLog);
            }

            return converted;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warning(e, "v2 convert on load: the claimed session {File} could not be read again or saved, so the caller gets it in memory and the file is converted by a later load", Path.GetFileName(file));

            return InMemory(boundary, file, held);
        }
    }

    /// <summary>The session as v2 reads it, unwritten (<see cref="HoldBoundary.InMemory"/>); a notice history that cannot be read leaves it held, and says so.</summary>
    private PersistedSession InMemory(HoldBoundary boundary, string file, PersistedSession held)
    {
        try
        {
            return boundary.InMemory(held, file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Warning(e, "v2 convert on load: the notice history could not be read for {File}, so the session is returned held", Path.GetFileName(file));

            return held;
        }
    }

    /// <summary>The diagnostic of a best-effort step of the convert-on-load door: the store's <see cref="Log"/>, which is the server's own — stderr and the run's file, never stdout.</summary>
    private void SaidInTheLog(string sentence) => Log.Warning("{Sentence}", sentence);

    /// <summary>
    /// One session file by its PATH, made whole like <see cref="Load"/> — but read WITHOUT the turn, and a file that cannot be read THROWS
    /// (<see cref="JsonException"/>, <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/>): the v2 migration must tell a corrupt file
    /// from a busy one and a fresh session from neither (E1.S4), and a DRY RUN must not create the <c>.turn</c> file a turn would make. A reader needs
    /// no turn to see a whole file — every write is a temp file moved over it, and the shared read tolerates the move (<see cref="SharedRead"/>).
    /// <see cref="Load"/> answers all three failures as null.
    /// </summary>
    internal PersistedSession? LoadFile(string file) =>
        Normalised(JsonSerializer.Deserialize(SharedRead.Text(file), ServerJsonContext.Default.PersistedSession));

    /// <summary>
    /// Reads a session file WITHOUT forbidding anyone else to write it.
    /// </summary>
    /// <remarks>
    /// <para>The cause nobody looks for, and the one that actually killed six rounds:
    /// <c>File.ReadAllText</c> opens with <see cref="FileShare.Read"/>, so a READER forbids writing.
    /// Five <c>coai-mcp</c> processes were alive on this machine — one per VS Code window — each
    /// polling this directory, so a writer's <c>File.Move</c> landed on a file somebody was merely
    /// looking at and failed with <c>Access to the path is denied</c>.</para>
    /// <para><see cref="FileShare.Delete"/> is in the set as well as <c>ReadWrite</c>: on Windows a
    /// rename over an open file is a delete of that file, and a reader that permits writing but not
    /// deleting still blocks the move.</para>
    /// </remarks>
    private static string ReadShared(string file)
    {
        using var turn = SessionTurn.Take(file);

        return SharedRead.Text(file);
    }


    public void Save(PersistedSession session)
    {
        try
        {
            Write(session);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // As ITSELF, so a caller can decide. A repaint may lose one; the answer to a finished
            // round may not be thrown away over it.
            throw new SessionStoreException(
                $"the session for '{session.State.Branch}' could not be written: {e.Message}", e);
        }
    }

    private void Write(PersistedSession session)
    {
        Directory.CreateDirectory(SessionsDir);
        // The document — and the plan a feature session is of — come off the STATE rather than from
        // a parameter: a session knows what it is about, and a save that had to be told would be a
        // save that could be told wrong. It is also what lets the orphan sweep re-save a feature
        // session under its own key without knowing what a feature session is.
        WriteTo(FileFor(session.State.RepoPath, session.State.Branch, session.State.Document, session.State.Feature), session);
    }

    /// <summary>
    /// Writes a session to a file the CALLER names — scrub, turn and atomic move exactly as <see cref="Save"/>, with its failures as raw
    /// <see cref="IOException"/> / <see cref="UnauthorizedAccessException"/> for the caller to classify. The v2 migration rewrites a session
    /// where it LIES, which is not always the file its key would name (E1.S4, scenario 15): a second file would be a second session.
    /// </summary>
    internal void SaveTo(string file, PersistedSession session) => WriteTo(file, session);

    private void WriteTo(string file, PersistedSession session)
    {
        // The bags are cleaned on a copy, once, here — the only place a session is serialised (SessionScrub says what it drops).
        var json = JsonSerializer.Serialize(SessionScrub.Scrubbed(session, Retired), ServerJsonContext.Default.PersistedSession);
        // ONE road, whether or not the turn could be taken: a temp file beside the session, then the move over it — `AtomicFile`, whose
        // scratch name is per WRITE (pid and GUID) and whose move is retried for the short, bounded window every record here shares.
        // The turn is held from before the temp file to after the move, so a reader or a second writer of this process family waits for
        // the whole file; serialising happened BEFORE it, so a writer never holds it over work readers do not need.
        //
        // This used to write IN PLACE when the turn was held (`File.WriteAllText`, no retry). That opens with `FileMode.Create`, which
        // truncates the session the moment the open succeeds: a writer refused at the open lost nothing, but one that failed AFTER it left
        // an empty or half-written session, and a retry would only have repeated the risk. Measured 2026-10-20 (Windows 11 26300): one
        // in-place writer and one mover on one file for 4 s — the in-place writer was refused 273 times (sharing violation,
        // 0x80070020), the mover 337 times (`UnauthorizedAccessException`, 0x80070005). The move is now the only road, and its retry
        // lives in `AtomicFile.MoveOver` alone (C25 / S5).
        using var turn = SessionTurn.Take(file);
        FileWriter(file, json);
    }

    /// <summary>
    /// Marks rounds abandoned by a dead process, once at startup. Without this a crashed round
    /// reads as "running" forever, which is the one thing the durable-status rule forbids.
    /// </summary>
    /// <returns>How many rounds were swept — logged, so a crash leaves a trace.</returns>
    public int SweepOrphanedRounds(Func<int, bool> processIsAlive)
    {
        if (!Directory.Exists(SessionsDir))
        {
            return 0;
        }

        var swept = 0;
        foreach (var file in Directory.EnumerateFiles(SessionsDir, "session-*.json"))
        {
            var session = TryRead(file);
            if (session is null || !session.Rounds.Any(r => IsOrphaned(r, processIsAlive)))
            {
                continue;
            }

            var rounds = session.Rounds
                .Select(r => IsOrphaned(r, processIsAlive)
                    ? r with { Status = RoundRecord.Interrupted, Verdict = "interrupted", CompletedUtc = DateTime.UtcNow }
                    : r)
                .ToList();
            swept += rounds.Count(r => r.Status == RoundRecord.Interrupted);
            Save(session with { Rounds = rounds });
        }

        return swept;
    }

    /// <summary>The sessions written since then, the newest first and at most <paramref name="most"/>. A read: nothing is converted or repaired on disk.</summary>
    internal IReadOnlyList<(PersistedSession Session, DateTime TouchedUtc)> TouchedSince(DateTime sinceUtc, int most) =>
        Directory.Exists(SessionsDir)
            ? [.. new DirectoryInfo(SessionsDir).EnumerateFiles("session-*.json")
                .Where(file => file.LastWriteTimeUtc >= sinceUtc)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(most)
                .Select(file => (TryRead(file.FullName), file.LastWriteTimeUtc))
                .Where(one => one.Item1 is not null)
                .Select(one => (one.Item1!, one.LastWriteTimeUtc))]
            : [];

    /// <summary>One session file, or nothing — torn, busy or not a session is nothing, and a sweep walks on.</summary>
    private PersistedSession? TryRead(string file)
    {
        try
        {
            return Normalised(JsonSerializer.Deserialize(ReadShared(file), ServerJsonContext.Default.PersistedSession));
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// A session as read from disk, with the one collection a property initializer cannot reach.
    /// </summary>
    /// <remarks>
    /// <para>`Rounds` is a CONSTRUCTOR parameter, so an absent member passes null straight in — the
    /// `field`-normalised properties on the record cover every other collection, and this one can
    /// only be covered where the JSON is read.</para>
    /// <para>Used by BOTH readers, which is the review gate's point: it was in `Load` alone, and
    /// `SweepOrphanedRounds` deserialises separately and then calls `session.Rounds.Any(...)` — so an
    /// old file would have taken down the startup sweep with a NullReferenceException instead of one
    /// round. One normaliser, every reader.</para>
    /// </remarks>
    /// <summary>
    /// A session as it comes off disk, made whole: its rounds list, and the CATALOG it must run
    /// against.
    /// </summary>
    /// <remarks>
    /// The catalog is deliberately not persisted — see <c>PanelConfig.Catalog</c> — so a session
    /// read back carries the shipped default until it is given the one this server is running. It
    /// matters for one thing and it matters quietly: `PanelConfig.For(Stage)` asks the catalog which
    /// roles a stage HAS, so a session resumed after a restart would take its stage budget from the
    /// shipped roles alone and miss the rounds a person's own role was given. Reattaching here
    /// rather than persisting is the right way round: the gates are the session's, and the catalog
    /// is whatever the server is configured with NOW — a role edited today should reach a session
    /// opened yesterday. Raised by codex on story B1's second code round.
    /// </remarks>
    private PersistedSession? Normalised(PersistedSession? session)
    {
        if (session is null)
        {
            return null;
        }

        var whole = session.Rounds is null ? session with { Rounds = [] } : session;
        var live = catalog ?? RoleCatalog.Builtin;

        // A file written before `config` existed deserialises with a NULL one — the same shape of
        // absence `UsedPrompts` documents next door, and `ASessionFromAnOlderBuildStillRuns` is what
        // found it here. It gets the shipped defaults, which is what a session that never recorded a
        // budget was always running on. Without this it
        // got a NullReferenceException the moment the
        // catalog was reattached.
        var config = whole.State.Config is { } configured
            ? configured with { Catalog = live }
            : new PanelConfig() { Catalog = live };

        return whole with { State = whole.State with { Config = config } };
    }

    private static bool IsOrphaned(RoundRecord round, Func<int, bool> processIsAlive) =>
        round.Status == RoundRecord.Running && (round.RunnerPid == 0 || !processIsAlive(round.RunnerPid));

    /// <summary>
    /// Where one session lives. Internal so a test can plant a file written by an OLDER build — the
    /// compatibility this store owns cannot be checked without writing the old shape to disk.
    /// </summary>
    internal string FileFor(string repoPath, string branch, string document = "", string feature = "")
    {
        // The session key is not a valid file name; hash it and keep a readable prefix.
        var key = SessionKey.For(repoPath, branch, document, feature);
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(key)))[..16];
        return Path.Combine(SessionsDir, $"session-{hash}.json");
    }
}
