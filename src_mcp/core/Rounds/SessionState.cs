using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoaiMcp.Core.Gate;

namespace CoaiMcp.Core.Rounds;

/// <summary>One role's budget: how many attempts it gets, and how much may still be open.</summary>
/// <param name="Enabled">
/// <para>Whether this role takes part at all. Asked for on 2026-09-08 as a checkbox on each of the
/// four code-review boxes: unticking one means the role does not take part in the round — not a
/// reviewer that runs and is then ignored.</para>
/// <para><b>Defaulted to true, positionally, on purpose.</b> Every construction site that predates
/// the switch keeps compiling and keeps meaning what it meant, and "absent means on" becomes true by
/// construction rather than by a rule somebody has to remember. That matters at three boundaries at
/// once: an older panel driving a newer server, a stored settings record written before the key
/// existed, and a role nobody has ever touched.</para>
/// </param>
public sealed record RoleGate(int MaxRounds, int Threshold, bool Enabled = true)
{
    /// <summary>
    /// Members of this role gate in the file that THIS build does not know, kept so that a save by an older build does not
    /// strip what a newer build wrote. Null when the file had none.
    /// </summary>
    /// <remarks>
    /// Set by the deserialiser, by the save scrub (<c>SessionScrub</c>) and by the answer strip — nothing changes the dictionary
    /// itself, because <c>with</c> copies share it. <c>internal set</c> with <c>[JsonInclude]</c>, never <c>init</c> (the
    /// generator binds it to a constructor parameter and the first load throws) and never <c>private set</c> (SYSLIB1038).
    /// </remarks>
    [JsonExtensionData, JsonInclude]
    public Dictionary<string, JsonElement>? Unknown { get; internal set; }
}

/// <summary>Kept as the name a stage-wide budget goes by; a stage's gate is its widest role.</summary>
public sealed record StageGate(int MaxRounds, int Threshold);

/// <summary>
/// The gate, per ROLE — because the reviewers do different jobs.
/// </summary>
/// <remarks>
/// <para>It was per stage, and before that one number for both. Each step was the same discovery:
/// a budget shared by things that are not alike forces the cheapest of them to pay for the most
/// expensive. A plan is a document and a diff is not; architecture may be worth two passes with
/// different lenses while performance is worth one.</para>
/// <para><see cref="For(string)"/> is how a role's numbers are read, and the only way — so no call
/// site picks a budget by hand. A stage's round budget is the WIDEST of its roles: the stage counts
/// rounds once, and a role simply stops taking part when its own budget is spent.</para>
/// </remarks>
public sealed record PanelConfig
{
    /// <summary>The deserialiser's constructor, and the one code calls: the per-role gates, or the shipped ones.</summary>
    /// <remarks>
    /// The parameter name stays capitalised because call sites name it (<c>Roles:</c>). Members an older build wrote
    /// (<c>onExhausted</c>, <c>autonomous</c>) are not known here and land in <see cref="Unknown"/>: v2 has one outcome policy,
    /// so a session file that carries them still loads.
    /// </remarks>
    [JsonConstructor]
    public PanelConfig(IReadOnlyDictionary<string, RoleGate>? Roles = null)
    {
        this.Roles = Roles ?? Defaults();
    }

    /// <summary>One attempt, at most six findings open.</summary>
    /// <remarks>
    /// <para>One round because the second and third re-raise what the first found rather than
    /// finding more; six because the old bound sat where a real change could not pass, and a gate
    /// that blocks everything is a gate people route around.</para>
    /// <para><b>These numbers are also the panel's, and that is a requirement rather than a
    /// coincidence.</b> The panel writes a `COAI_ROUNDS_*` key only when the value DIFFERS from its
    /// own default, so a pristine configuration sends nothing and this fallback is what runs. While
    /// the two disagreed — they did, for a day — the panel displayed one round and the server ran
    /// three. `panelServerDefaultsAgreement.test.ts` reads these two lines and fails when they
    /// drift.</para>
    /// </remarks>
    public static readonly RoleGate PlanDefault = new(1, 6);

    /// <summary>One attempt, at most five. Mirrored by the panel — see <see cref="PlanDefault"/>.</summary>
    public static readonly RoleGate CodeDefault = new(1, 5);

    /// <summary>
    /// Two rounds, at most five, for the feature stage — as its OWN instance, so the three sites that
    /// pick a default can be told apart by which one they hand back. Mirrored by the panel — see
    /// <see cref="PlanDefault"/>.
    /// </summary>
    /// <remarks>
    /// Two is a CAP, not a promise: the second round runs only when round 1 needed it — a reviewer
    /// failure, a <c>blocking</c> finding, or the person asking — and <see cref="RoundMachine"/>
    /// admits it on no other ground (D23 of the feature-review plan). A budget of one here means no
    /// second round at all; a budget above two is still two.
    /// </remarks>
    public static readonly RoleGate FeatureDefault = new(2, 5);

    /// <summary>
    /// The SHIPPED role names, in the order a round runs them — read from the seed, not retyped.
    /// </summary>
    /// <remarks>
    /// These two were the hard-coded list of roles this product had. They are now a projection of
    /// <see cref="RoleCatalog.Builtin"/>, which is what every caller of them still means: a default
    /// that predates custom roles, or a sentence naming the boxes a person sees out of the box. The
    /// roles a ROUND runs come from <see cref="Catalog"/>, which may carry a person's own.
    /// </remarks>
    public static readonly string[] AllRoles = [.. RoleCatalog.Builtin.Roles.Select(r => r.Id)];

    public static readonly string[] CodeRoleNames = [.. RoleCatalog.Builtin.InBucket(RoleBuckets.ResultCode)];

    /// <summary>
    /// Which roles exist for this session — the shipped five, plus whatever a person configured.
    /// </summary>
    /// <remarks>
    /// <para>Separate from <see cref="Roles"/> on purpose: that one is how much each role may SPEND,
    /// this one is what a role IS. A config built before custom roles existed, or by a test that
    /// cares about budgets only, gets the shipped catalog and behaves exactly as it always did.</para>
    /// <para><b>Never persisted.</b> `PanelConfig` is written into every session file as part of
    /// `SessionState`, and without this attribute the catalog rode along — twenty-five prompts and
    /// their prose in every session, and a resumed session read back with the catalog it was OPENED
    /// with rather than the one configured now, so editing a role would not reach a session already
    /// open. The gates belong to the session; the catalog belongs to the server that is running.
    /// Found by this story's own code round, and pinned by
    /// `TheAllRolesOffRefusalTests.ASessionFileCarriesTheGates_AndNotTheCatalog`.</para>
    /// </remarks>
    [System.Text.Json.Serialization.JsonIgnore]
    public RoleCatalog Catalog { get; init; } = RoleCatalog.Builtin;

    /// <summary>
    /// Members of this panel config in the file that THIS build does not know, kept so that a save by an older build does not
    /// strip what a newer build wrote. Null when the file had none.
    /// </summary>
    /// <remarks>
    /// Set by the deserialiser, by the save scrub (<c>SessionScrub</c>) and by the answer strip — nothing changes the dictionary
    /// itself, because <c>with</c> copies share it. <c>internal set</c> with <c>[JsonInclude]</c>, never <c>init</c> (the
    /// generator binds it to a constructor parameter and the first load throws) and never <c>private set</c> (SYSLIB1038).
    /// </remarks>
    [JsonExtensionData, JsonInclude]
    public Dictionary<string, JsonElement>? Unknown { get; internal set; }

    public IReadOnlyDictionary<string, RoleGate> Roles { get; init; }

    private static Dictionary<string, RoleGate> Defaults() =>
        AllRoles.ToDictionary(r => r, r => ShippedDefault(RoleCatalog.Builtin.ById(r)?.Stage ?? RoleStages.Result));

    /// <summary>The budget a role takes when nobody has written it one: its stage's shipped default.</summary>
    private RoleGate ShippedFor(string role) =>
        ShippedDefault(Catalog.ById(role)?.Stage ?? RoleStages.Result);

    /// <summary>
    /// The shipped gate of a STAGE — the one road every site that picks a default goes through.
    /// </summary>
    /// <remarks>
    /// Three sites picked one by asking "is it the plan role" and taking the code default otherwise,
    /// which was right for two stages and would have handed the feature stage the code gate in
    /// silence (§4.2 of the feature-review plan). A role the catalog does not know is asked for its
    /// stage as <see cref="RoleStages.Result"/>, which is what a role a person just created is.
    /// </remarks>
    public static RoleGate ShippedDefault(string stage) => stage switch
    {
        RoleStages.Plan => PlanDefault,
        RoleStages.Feature => FeatureDefault,
        _ => CodeDefault,
    };

    /// <summary>
    /// The roles of this stage that are switched ON, in the order a round runs them.
    /// </summary>
    /// <remarks>
    /// <para><b>Empty is a legitimate answer</b>, and it is the whole reason this is a named member
    /// rather than a `Where` inside two callers: it means the operator has unticked every reviewer
    /// this stage has, and a caller must refuse the round rather than start one nobody is in. A
    /// round with no reviewers is not an empty round — the session state counts it as unresolved,
    /// and it would sit there for ever.</para>
    /// <para>The plan stage is never affected: its one role carries no switch, by the operator's
    /// ruling that this is code review only.</para>
    /// </remarks>
    public IReadOnlyList<string> EnabledRolesOf(Stage stage) =>
        [.. RolesOf(stage).Where(r => For(r).Enabled)];

    /// <summary>This role's numbers, falling back to its stage's default for an unknown name.</summary>
    /// <remarks>
    /// The fallback is what makes a role a person just created work with no settings at all: nobody
    /// has written it a budget yet, so it takes its stage's shipped one.
    /// </remarks>
    public RoleGate For(string role)
    {
        return Roles.TryGetValue(role, out var gate) ? gate : ShippedFor(role);
    }

    /// <summary>The stage's budget: its widest ENABLED role, because the stage counts rounds once.</summary>
    /// <remarks>
    /// A role that is switched off lends the stage neither its rounds nor its threshold. Leaving
    /// either in would keep the stage running rounds nobody reviews, or hold the gate open against a
    /// number no reviewer can bring down. With every role off the answer is <c>(0, 0)</c> — a stage
    /// that may run no round — rather than an exception from <c>Max</c> over an empty sequence.
    /// </remarks>
    public StageGate For(Stage stage)
    {
        var roles = EnabledRolesOf(stage);
        if (roles.Count == 0) return NoEnabledRoles;
        return new StageGate(roles.Max(r => For(r).MaxRounds), roles.Max(r => For(r).Threshold));
    }

    /// <summary>What a stage whose every role is switched off is worth: no round, nothing open.</summary>
    public static readonly StageGate NoEnabledRoles = new(0, 0);

    /// <summary>
    /// Which roles take part in a given round of a stage — those switched on whose budget reaches it.
    /// </summary>
    /// <remarks>
    /// Two different reasons a role is absent, and they are not interchangeable: its budget is spent
    /// (it reviewed and has no round left) or the operator switched it off (it never reviews). The
    /// first is a fact about this round; the second is a fact about the stage.
    /// </remarks>
    public IReadOnlyList<string> RolesForRound(Stage stage, int round) =>
        [.. EnabledRolesOf(stage).Where(r => For(r).MaxRounds >= Math.Max(round, 1))];

    /// <summary>
    /// The roles of a stage, from this session's catalog — switched on, and of this stage's kind.
    /// </summary>
    /// <remarks>
    /// A hard-coded pair of arrays until the catalog became data, which is why a role a person
    /// created could not take part in a round however carefully it was configured.
    /// </remarks>
    private IReadOnlyList<string> RolesOf(Stage stage) => Catalog.InBucket(BucketFor(stage));

    /// <summary>
    /// The ONE bridge between the orchestration stage and the bucket a role is persisted in.
    /// </summary>
    /// <remarks>
    /// <para>A document role's own <see cref="RoleDefinition.Stage"/> stays the string
    /// <c>result</c> with <c>ProgrammingTask: false</c> — in the seed, in <c>COAI_ROLES</c>, in every
    /// session file — and <see cref="Stage.DocumentReview"/> never appears in any of them. Keeping
    /// the two vocabularies apart and joining them in exactly one expression is what the plan round
    /// asked for in those words, because a second place that mapped them would be a second place to
    /// disagree.</para>
    /// <para><b>Exhaustive, and <see cref="Stage.Done"/> is listed rather than caught by a discard.</b>
    /// It had one, and codex named what that costs: a stage added to the enum and forgotten here
    /// would select the plan roster and the plan vendor switch with no compile error and no
    /// exception — a round quietly asking the wrong reviewers. A finished session runs no round, so
    /// the value it maps to is never used; it is the fall-through that had to go, not the case.</para>
    /// <para>The row itself lives in <see cref="Stages"/> since the feature-review plan (2026-09-25),
    /// beside the stage's phrase, its next stage and its sentences — one table, so a stage cannot be
    /// mapped here and forgotten there.</para>
    /// </remarks>
    public static RoleBucket BucketFor(Stage stage) => Stages.Of(stage).Bucket;

    /// <summary>
    /// The same gate for every role — what the legacy single-value settings mean, and what a test
    /// that does not care about the split is asking for.
    /// </summary>
    public static PanelConfig Uniform(int maxRounds, int threshold) =>
        new(AllRoles.ToDictionary(r => r, _ => new RoleGate(maxRounds, threshold)));
}

/// <summary>
/// Which gate a session is at. Not the same thing as <see cref="RoleDefinition.Stage"/>, which is a
/// STRING a role is persisted with — see <see cref="PanelConfig.BucketFor"/>, the one place the two
/// meet.
/// </summary>
/// <remarks>
/// <see cref="DocumentReview"/> is appended rather than inserted: the value is written into every
/// session file and every round record by NAME, so its position carries nothing — but a reader of
/// this list should not have to know that to be sure, and appending keeps it true either way.
/// </remarks>
public enum Stage
{
    PlanReview,
    CodeReview,
    Done,

    /// <summary>A document rather than a diff. Its own stage, so it has its own budget.</summary>
    /// <remarks>
    /// Not a second meaning for <see cref="CodeReview"/>. A stage is what rounds, thresholds and the
    /// verdict trail are counted against, and two different jobs sharing one stage share one budget
    /// — the exact mistake <see cref="RoleGate"/> was introduced to undo.
    /// </remarks>
    DocumentReview,

    /// <summary>
    /// A whole FEATURE — a plan built across several epics — once every epic has landed and before
    /// the release. Its own stage, appended last (S2.1 of the feature-review plan).
    /// </summary>
    /// <remarks>
    /// The one stage whose round may be SKIPPED rather than refused when nobody serves it (D1): the
    /// gate is optional per vendor, so "nobody ticked" is the ordinary state of a machine that never
    /// asked for it, and the skip is recorded on the trail with its reason instead of blocking a
    /// release on a review nobody configured.
    /// </remarks>
    FeatureReview,

    /// <summary>
    /// The TESTS of a branch whose code stage advanced (issue #1136): whether its Critical tests are
    /// really critical and enough, whether its definition of done and acceptance checks guarantee the
    /// requirement — in the branch's own session, after the code stage, appended last.
    /// </summary>
    TestsReview,

    /// <summary>
    /// The ARCHITECTURE gate (issue #1174): after a plan that declared <c>Architecture change: yes</c>, the agent draws Today and 2-3
    /// variants as diagrams, one review round reads them, and a choice — the person's or the models' — moves the session on.
    /// </summary>
    ArchitectureGate,

    /// <summary>
    /// The DESIGN gate (issue #1174): after a plan that declared <c>UI change: yes</c> (and after the architecture gate when both
    /// are yes) — mockups of Today and 2-3 variants, one review round, then a choice.
    /// </summary>
    DesignGate,
}

/// <summary>A role the round decided not to ask for, and why.</summary>
/// <remarks>
/// <para>Structured rather than a finished sentence, which the plan round asked for: a caller parsing
/// a summary gets a role it can name, the punctuation of the clause is decided in one place beside
/// the clauses it sits next to, and a second reason one day is a second VALUE rather than a second
/// way of writing a sentence.</para>
/// <para>NOT a failure, and the wording must never let it read as one. A reviewer that could not run
/// is a problem — something was enabled and the round could not deliver it. A role that was not asked
/// is a DECISION this gate made, with a reason; reporting the two in the same words would teach a
/// caller to treat a correct round as a degraded one.</para>
/// </remarks>
public sealed record SkippedRole(string Role, string Reason);

/// <summary>
/// How many reviewers were asked, how many answered — and who was never asked at all.
/// </summary>
/// <param name="Excluded">
/// Reviewers the operator ENABLED for this stage that the round could not run, each as
/// <c>name: reason</c>. Empty on almost every round, and the reason it exists is the one where it is
/// not: a reviewer that is asked and fails has always been reported honestly, and one that never
/// entered the roster was reported by nothing at all. On 2026-09-07 that made a Team-server reviewer
/// invisible for a day — the log said "4 enabled" and "3 reviewer(s)" eleven seconds apart, and the
/// verdict said "all 3 reviewers answered", which was true about what it asked.
/// </param>
public sealed record ReviewerSummary(
    int Asked,
    int Answered,
    ImmutableArray<string> Failures,
    ImmutableArray<string> Excluded = default,
    ImmutableArray<SkippedRole> NotAsked = default)
{
    public static ReviewerSummary AllAnswered(int asked) => new(asked, asked, []);

    /// <summary>
    /// Set to the round's deadline ONLY when reaching it is what ended the round.
    /// </summary>
    /// <remarks>
    /// <para>Null for every round that finished in time, which is nearly all of them — and the
    /// sentence says nothing about a deadline that was not reached, because a change to every
    /// round's wording in service of the rare one is a change nobody asked for.</para>
    /// <para><b>Passed in, never inferred.</b> Cancelling the outstanding reviewers makes each of
    /// them abandoned, and counting abandoned reviewers would call it a deadline the moment a PERSON
    /// cancels a round. Raised on the plan's own code round, before any of it was built.</para>
    /// </remarks>
    public TimeSpan? EndedByDeadline { get; init; }

    /// <remarks>
    /// The excluded clause is APPENDED rather than folded in, so a round with nothing to add reads
    /// exactly as it always did. A change to every round's sentence in service of the rare one is a
    /// change nobody asked for.
    /// </remarks>
    public string Sentence
    {
        get
        {
            var all = Asked == 1 ? "1 of 1 reviewers answered" : $"all {Asked} reviewers answered";
            var answered = Answered == Asked
                ? all
                : $"{Answered} of {Asked} reviewers answered; failed: {string.Join(", ", Failures)}";
            // The deadline clause comes FIRST of the two additions, because it explains the
            // failures the sentence has just listed: they were cut off, not incompetent.
            var withDeadline = EndedByDeadline is { } limit
                ? $"{answered}; the round reached its {limit.TotalMinutes:0} minute limit "
                  + "and the reviewers still running were cancelled"
                : answered;
            // No early return here any more: a round can skip a role while excluding nobody, and the
            // clause below has to be reachable in that case — which is the ordinary one.
            var left = Excluded.IsDefaultOrEmpty ? [] : Excluded;
            var plural = left.Length == 1 ? string.Empty : "s";
            var withExcluded = left.Length == 0
                ? withDeadline
                : $"{withDeadline}; {left.Length} enabled reviewer{plural} "
                  + $"could not run: {string.Join("; ", left)}";

            // LAST of the three additions, and the order carries meaning: a deadline explains the
            // failures, the failures explain the count, and what was never asked for is last because
            // it is the only one of the three that is not a problem. Its own verb, too — "not asked"
            // and never "could not run", so a correct round cannot read as a degraded one.
            var skipped = NotAsked.IsDefaultOrEmpty ? [] : NotAsked;

            return skipped.Length == 0
                ? withExcluded
                : $"{withExcluded}; "
                  + string.Join("; ", skipped.Select(s => $"{s.Role} was not asked: {s.Reason}"));
        }
    }
}

/// <summary>
/// One repo+branch under review. Immutable; every transition returns a new state or a refusal —
/// the ordering contract lives here, not in anyone's good behaviour.
/// </summary>
public sealed record SessionState(
    string SessionId,
    string RepoPath,
    string Branch,
    PanelConfig Config)
{
    public Stage Stage { get; init; } = Stage.PlanReview;

    public int RoundsRunThisStage { get; init; }

    /// <summary>A round's verdict is out and decisions have not been recorded yet.</summary>
    public bool AwaitingResolve { get; init; }

    /// <summary>Set by resolve when the last plan verdict allowed proceeding.</summary>
    public bool PlanProceeded { get; init; }

    /// <summary>Pending stage advance, decided at round completion, applied by resolve.</summary>
    public bool AdvanceOnResolve { get; init; }

    /// <summary>
    /// The plan this session did not review itself but INHERITED (epoch 3 E2 s5): a coder job's session (<c>coder/&lt;jobId&gt;</c>) carries the proceed of the plan its job was started under. Null for every other
    /// session, and for one saved before the field existed. It is set only by <see cref="RoundMachine.InheritPlan"/>, from a binding the server proved against the job's own record and the feature's session.
    /// </summary>
    /// <remarks>Nullable and NOT normalised on the way in: "inherited nothing" and "not recorded" are one fact here, and a getter that made an empty one would put a plan in a session that has none.</remarks>
    public InheritedPlan? Inherited { get; init; }

    public ImmutableArray<PriorRejection> Rejections { get; init; } = [];

    /// <summary>
    /// The ground a feature review's second round may run on (D23) — <see cref="SecondRoundGround.None"/>
    /// for every other stage, and for a feature review whose first round gave none.
    /// </summary>
    public SecondRoundGround SecondRound { get; init; }

    /// <summary>
    /// Which DOCUMENT this session reviews — empty for a code session, which is all of them until
    /// somebody calls <c>review_document</c>.
    /// </summary>
    /// <remarks>
    /// <para>One field rather than a <c>Kind</c> beside it: two fields that must agree are two
    /// fields that can disagree, and there is nothing a separate enum could say that this does not.
    /// A code session has no document; a document session has one; there is no third answer.</para>
    /// <para><b>Normalised where it is DECLARED.</b> A session file written before this field
    /// existed has no such member, and the source-generated deserializer does not run a property
    /// initializer for an absent one — the lesson `UsedPrompts` records above, learned the day every
    /// <c>review_code</c> in every repository threw on a null it had been promised could not
    /// happen.</para>
    /// </remarks>
    public string Document
    {
        get => field ?? string.Empty;
        init => field = (value ?? string.Empty).Trim();
    }

    /// <summary>Whether this session reviews a document rather than a branch.</summary>
    public bool IsDocumentSession => Document.Length > 0;

    /// <summary>
    /// Which PLAN this session reviews as a feature — its repository-relative path (D13) — empty for
    /// every session that is not a feature review, which is all of them until <c>review_feature</c>.
    /// </summary>
    /// <remarks>
    /// The same shape as <see cref="Document"/>, for the same reasons: one field rather than a kind
    /// beside it, and normalised where it is DECLARED so a file written before the field existed
    /// reads back as not-a-feature-session rather than as a null.
    /// </remarks>
    public string Feature
    {
        get => field ?? string.Empty;
        init => field = (value ?? string.Empty).Trim();
    }

    /// <summary>Whether this session reviews a whole feature rather than a branch or a document.</summary>
    public bool IsFeatureSession => Feature.Length > 0;

    /// <summary>
    /// The plan's two declaration lines as the LAST plan round read them (issue #1174): which gates follow the plan stage. Null for a
    /// session whose plan round ran before the gates existed — it goes to the code stage as it always did.
    /// </summary>
    public GateVariants.PlanDeclarations? Declarations { get; init; }

    /// <summary>The architecture gate's progress in this session; null until the session first reaches it.</summary>
    public GateTrack? ArchitectureTrack { get; init; }

    /// <summary>The design gate's progress in this session; null until the session first reaches it.</summary>
    public GateTrack? DesignTrack { get; init; }

    /// <summary>The track of <paramref name="gate"/>, or a fresh one (file 1, nothing run).</summary>
    public GateTrack TrackOf(GateVariants.GateKind gate) =>
        (gate == GateVariants.GateKind.Design ? DesignTrack : ArchitectureTrack) ?? new GateTrack();

    /// <summary>This state with <paramref name="track"/> as the track of <paramref name="gate"/>.</summary>
    public SessionState WithTrack(GateVariants.GateKind gate, GateTrack track) =>
        gate == GateVariants.GateKind.Design ? this with { DesignTrack = track } : this with { ArchitectureTrack = track };

    /// <summary>
    /// Members of this session state in the file that THIS build does not know, kept so that a save by an older build does not
    /// strip what a newer build wrote. Null when the file had none.
    /// </summary>
    /// <remarks>
    /// Set by the deserialiser, by the save scrub (<c>SessionScrub</c>) and by the answer strip — nothing changes the dictionary
    /// itself, because <c>with</c> copies share it. <c>internal set</c> with <c>[JsonInclude]</c>, never <c>init</c> (the
    /// generator binds it to a constructor parameter and the first load throws) and never <c>private set</c> (SYSLIB1038).
    /// </remarks>
    [JsonExtensionData, JsonInclude]
    public Dictionary<string, JsonElement>? Unknown { get; internal set; }
}

/// <summary>
/// The plan a coder job's session inherited: where it came from and which revision of it. The session id and the plan hash say WHICH proceed was inherited — the feature's session may move on, and a binding that no longer
/// matches is refused at the next round, never silently followed.
/// </summary>
/// <param name="SourceSession">The session id of the branch the job was started from (the feature's own session).</param>
/// <param name="StartBranch">That branch.</param>
/// <param name="PlanHash">The id of the plan revision that proceeded: the git blob of the plan file as the plan round read it.</param>
/// <param name="PlanCommit">The commit that plan round ran on.</param>
/// <param name="PlanPath">The plan file, repository-relative.</param>
/// <param name="JobId">The coder job whose record carried the binding.</param>
public sealed record InheritedPlan(string SourceSession, string StartBranch, string PlanHash, string PlanCommit, string PlanPath, string JobId);

/// <summary>The canonical identity of a session: same checkout + branch → same session, always.</summary>
/// <remarks>
/// <para>Since plan 4 a third segment may name a DOCUMENT, because a document review is not a
/// branch: a person with ten documents does not have ten branches. It is absent — not empty — for
/// every code session, which is what keeps every key already on disk byte-identical and is why this
/// change needs no migration, no version field and no sweep.</para>
/// <para>What goes in it is the document's IDENTITY and never its CONTENT. The first draft of
/// plan 4 used a content hash, and the plan round killed it in one pass: an edit between rounds
/// would change the key, leaving the previous round orphaned and unresolved for ever.</para>
/// </remarks>
public static class SessionKey
{
    /// <summary>
    /// The branch segment of every feature session: a string git refuses as a ref name.
    /// </summary>
    /// <remarks>
    /// A feature review is keyed by the PLAN and not by the branch it happens to be run on — the head
    /// moves as fix pull requests land — so the branch segment is a constant. A colon is forbidden
    /// anywhere in a git ref (<c>git check-ref-format</c>: it is the refspec separator), which is what
    /// makes this collide with no branch anybody can have.
    /// </remarks>
    public const string FeatureBranch = ":feature";

    /// <param name="feature">
    /// The PLAN a feature review is of — its repository-relative path — or empty for every session
    /// that is not one. Appended as a fourth segment, <c>#feature:&lt;key&gt;</c>, only when set, so
    /// every key already on disk stays byte-identical; keyed the way a document is, because it is a
    /// path in the same repository and folds on the same filesystem.
    /// </param>
    public static string For(string repoPath, string branch, string document = "", string feature = "")
    {
        var repoAndBranch = $"{repoPath.Replace('\\', '/').TrimEnd('/').ToLowerInvariant()}#{branch.Trim()}";
        var doc = DocumentId.KeyOf(document.Trim());
        var withDocument = doc.Length == 0 ? repoAndBranch : $"{repoAndBranch}#{doc}";
        var plan = DocumentId.KeyOf(feature.Trim());

        return plan.Length == 0 ? withDocument : $"{withDocument}#feature:{plan}";
    }
}

/// <summary>
/// Where one gate of a branch session stands (issue #1174): which variants file is current, whether its one review round ran and
/// was resolved, and the choice once one is recorded.
/// </summary>
/// <remarks>
/// <para>The variants files, the built pages and <c>choice.json</c> live in the data folder (<c>gates/&lt;session&gt;/&lt;gate&gt;-&lt;n&gt;/</c>);
/// this is only what the round machine needs to refuse and to advance. <c>choice.json</c> is the authority: a session saved before
/// it was written is repaired from it on the next load.</para>
/// <para>Every string is normalised where it is declared, so a session file written without one reads back empty, never null.</para>
/// </remarks>
public sealed record GateTrack
{
    /// <summary>The current file number, from 1; a redraw (<c>neither</c>) adds one.</summary>
    public int FileNumber { get; init; } = 1;

    /// <summary>The one review round of the current file has run.</summary>
    public bool ReviewRan { get; init; }

    /// <summary>That round was resolved: <c>show_variants</c> may build the final page.</summary>
    public bool ReviewResolved { get; init; }

    /// <summary>The person's note of the last <c>neither</c> — what the next drawing must answer. Empty before any redraw.</summary>
    public string RedrawNote
    {
        get => field ?? string.Empty;
        init => field = value ?? string.Empty;
    }

    /// <summary>The chosen variant id (<c>v1</c>…<c>v3</c>), empty while the gate is open.</summary>
    public string Choice
    {
        get => field ?? string.Empty;
        init => field = value ?? string.Empty;
    }

    /// <summary>The chosen variant's name and summary, for the code reviewers' scope.</summary>
    public string ChoiceText
    {
        get => field ?? string.Empty;
        init => field = value ?? string.Empty;
    }

    /// <summary>The note that came with the choice — empty when there was none.</summary>
    public string ChoiceNote
    {
        get => field ?? string.Empty;
        init => field = value ?? string.Empty;
    }

    /// <summary><c>person</c> or <c>models</c>.</summary>
    public string ChoiceBy
    {
        get => field ?? string.Empty;
        init => field = value ?? string.Empty;
    }

    /// <summary>Whether a variant was chosen.</summary>
    [JsonIgnore]
    public bool Chosen => Choice.Length > 0;
}
