using System.Collections.Frozen;
using System.Collections.Immutable;
using CoaiMcp.Core.Findings;

namespace CoaiMcp.Core.Rounds;

/// <summary>
/// Everything one <see cref="Stage"/> answers by name — its roster, its phrase, its next stage, its
/// sentences — in one row.
/// </summary>
/// <param name="Bucket">Which roles review it: the ONE bridge to the string a role is persisted with.</param>
/// <param name="Phrase">The stage as a person would say it ("plan review"), for a notice or a log line.</param>
/// <param name="Kind">The adjective in "every code-review role": one word inside a refusal.</param>
/// <param name="AdvancesTo">Where <c>resolve</c> moves the session once a round of this stage passed.</param>
/// <param name="CompletedSentence">What <c>resolve</c> says at that moment — the caller's next move.</param>
/// <param name="ReviseInstruction">
/// What a <c>revise</c> verdict tells the caller to do with the accepted findings before the next
/// round. The same words for every stage that exists today; a stage whose fixes land elsewhere
/// (as new pull requests, say) writes its own.
/// </param>
/// <param name="Answers">Which schema a reviewer of this stage answers in — the feature review's may ask for source.</param>
/// <param name="Reads">
/// What a reviewer of this stage holds when it has no checkout: the change itself, or — the feature
/// review — an outline with the changed hunks (<see cref="ReaderMaterial"/>). A mounted worktree still
/// overrides it with <see cref="ReaderMaterial.Checkout"/>; that is a fact about the launch, not the stage.
/// </param>
/// <param name="RecordsSha">
/// Whether a round of this stage keeps the commit it reviewed, which is what a later <c>again</c>
/// compares the branch to. A round over no commit — a plan, a document — records none, and an
/// empty one never refuses.
/// </param>
/// <remarks>
/// <para>Four switches used to hold these facts apart — a bucket here, a phrase there, a command
/// stage in the panel service, a sentence in <c>Finish</c> — and two of them were exhaustive while
/// four swallowed an unknown stage with a discard: a document review's notice read "The done gate
/// needs your decision", its <c>resolve</c> said "The code stage is complete", and a fourth stage
/// would have inherited every one of those silently. One table, and a test that walks the enum,
/// is what makes adding a stage a compile-time question rather than a reading of six files.</para>
/// <para>Only the fields the stages that exist NEED are here. A field nothing reads is a claim
/// nothing checks; a stage that needs another adds it, with the reader that needs it.</para>
/// </remarks>
public sealed record StageDescriptor(
    Stage Stage,
    RoleBucket Bucket,
    string Phrase,
    string Kind,
    Stage AdvancesTo,
    string CompletedSentence,
    string ReviseInstruction,
    bool RecordsSha,
    SchemaShape Answers,
    ReaderMaterial Reads);

/// <summary>The one exhaustive table of stages; adding a stage is adding a row.</summary>
public static class Stages
{
    /// <summary>What every review stage tells the caller to do with a <c>revise</c> verdict.</summary>
    private const string RunThisReviewAgain = "fix the accepted ones, then run this review again";

    /// <summary>
    /// Every stage, in enum order. <see cref="Stage.Done"/> is a row rather than an exception
    /// because <c>status</c> reads a finished session's budget through its bucket, and a round of
    /// it never runs — so its other columns are the values the discards used to answer, kept so
    /// nothing changes by a byte.
    /// </summary>
    public static readonly ImmutableArray<StageDescriptor> All =
    [
        new(Stage.PlanReview, RoleBuckets.PlanCode, "plan review", "plan",
            AdvancesTo: Stage.CodeReview,
            CompletedSentence: "The plan stage is complete. Implement the plan on the branch, then call review_code.",
            ReviseInstruction: RunThisReviewAgain,
            RecordsSha: false,
            Answers: SchemaShape.Finding,
            Reads: ReaderMaterial.Change),
        new(Stage.CodeReview, RoleBuckets.ResultCode, "code review", "code",
            AdvancesTo: Stage.Done,
            CompletedSentence: "The code stage is complete. Once the tests are written, call review_tests; otherwise this session is done.",
            ReviseInstruction: RunThisReviewAgain,
            RecordsSha: true,
            Answers: SchemaShape.Finding,
            Reads: ReaderMaterial.Change),
        new(Stage.Done, RoleBuckets.PlanCode, "done", "code",
            AdvancesTo: Stage.Done,
            CompletedSentence: string.Empty,
            ReviseInstruction: RunThisReviewAgain,
            RecordsSha: false,
            Answers: SchemaShape.Finding,
            Reads: ReaderMaterial.Change),
        new(Stage.DocumentReview, RoleBuckets.ResultDocument, "document review", "document",
            AdvancesTo: Stage.Done,
            CompletedSentence: "The document stage is complete. This review is done.",
            ReviseInstruction: RunThisReviewAgain,
            RecordsSha: false,
            Answers: SchemaShape.Finding,
            Reads: ReaderMaterial.Change),
        // The fourth stage (S2.1 of the feature-review plan). Its fixes land ELSEWHERE — the epics
        // have merged, so a fix is a new pull request — and the review runs again over the head those
        // pull requests moved, which is why it records the head it read: `again` compares against it.
        new(Stage.FeatureReview, RoleBuckets.FeatureCode, "feature review", "feature",
            AdvancesTo: Stage.Done,
            CompletedSentence: "The feature stage is complete. This review is done.",
            ReviseInstruction: "fix the accepted ones as new pull requests, then run this review again with the new head",
            RecordsSha: true,
            // The one stage whose reviewer may ask for source, and whose code is an outline with hunks (§4.6, §4.9).
            Answers: SchemaShape.Feature,
            Reads: ReaderMaterial.Outline),
        // The fifth (issue #1136): the tests of a branch whose code stage advanced, in the branch's own
        // session. It records the commit it read, as the code stage does — the next tests round says which
        // commits came after the last code round.
        new(Stage.TestsReview, RoleBuckets.TestsCode, "tests review", "tests",
            AdvancesTo: Stage.Done,
            CompletedSentence: "The tests stage is complete. This session is done.",
            ReviseInstruction: RunThisReviewAgain,
            RecordsSha: true,
            Answers: SchemaShape.Finding,
            Reads: ReaderMaterial.Change),
        // The gates (issue #1174). `resolve` never advances them — a recorded choice does (RoundMachine.Gates) — so their
        // AdvancesTo is where a choice goes when the declarations name no later gate, and the completed sentence is the one a
        // choice reply uses. One review round per variants file: a `revise` never comes from them.
        new(Stage.ArchitectureGate, RoleBuckets.ArchitectureGateCode, "architecture gate", "architecture-gate",
            AdvancesTo: Stage.CodeReview,
            CompletedSentence: GateSentences.Chosen,
            ReviseInstruction: GateSentences.FixThenShow,
            RecordsSha: true,
            Answers: SchemaShape.Finding,
            Reads: ReaderMaterial.WithoutCode),
        new(Stage.DesignGate, RoleBuckets.DesignGateCode, "design gate", "design-gate",
            AdvancesTo: Stage.CodeReview,
            CompletedSentence: GateSentences.Chosen,
            ReviseInstruction: GateSentences.FixThenShow,
            RecordsSha: true,
            Answers: SchemaShape.Finding,
            Reads: ReaderMaterial.WithoutCode),
    ];

    private static readonly FrozenDictionary<Stage, StageDescriptor> ByStage =
        All.ToFrozenDictionary(descriptor => descriptor.Stage);

    /// <summary>This stage's row. A stage with no row is a defect, never a default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The stage has no row in <see cref="All"/>.</exception>
    public static StageDescriptor Of(Stage stage) =>
        ByStage.TryGetValue(stage, out var descriptor)
            ? descriptor
            : throw new ArgumentOutOfRangeException(
                nameof(stage), stage, "a stage with no descriptor cannot choose a roster or a sentence — map it here");

    /// <summary>
    /// The phrase for a stage as it was WRITTEN DOWN — a round record's, a session file's — and
    /// the text itself when this build has no phrase for it.
    /// </summary>
    /// <remarks>
    /// Never "done": a round written by a newer build under a stage this one has not heard of is
    /// not a finished one, and a person reading "FeatureReview" can at least look it up.
    /// </remarks>
    public static string PhraseOf(string persisted) =>
        Enum.TryParse<Stage>(persisted, ignoreCase: false, out var stage) && ByStage.TryGetValue(stage, out var descriptor)
            ? descriptor.Phrase
            : persisted;
}
