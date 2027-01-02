using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// What one round's roster is built from — fixed before the first reviewer is added. It was the set of locals
/// <c>RosterBuilder.BuildWork</c>'s local functions closed over; a record of its own since the method was taken down to
/// the doctrine's cyclomatic complexity of 4 (a pure refactor).
/// </summary>
/// <param name="LaunchDir">Where a review launch starts — the round's copy of the code, or an empty folder. Never the worktree.</param>
/// <param name="HasCheckout">Whether <paramref name="LaunchDir"/> is that copy.</param>
internal sealed record RosterFrame(
    Stage Stage,
    StageDescriptor Row,
    string Context,
    string SchemaFile,
    string OutputDir,
    string RepairDir,
    string LaunchDir,
    bool HasCheckout,
    Runners.Feature.SourceTurns Turns,
    CodexTiers Tiers,
    RoundScratch Scratch)
{
    /// <summary>
    /// The shared conventions this round hands out, frozen into the round's own read-only folder (plan "conventions without
    /// pins" §2.5) — <see cref="SharedConventions.Off"/> for a round that has none.
    /// </summary>
    public SharedConventions Shared { get; init; } = SharedConventions.Off;

    /// <summary>The commit the round's copy of the code was made from, for the prompt — empty when the round has none.</summary>
    public string CodeCommit => Scratch.Tree is RoundTree.Made made ? made.Commit : string.Empty;

    /// <summary>How many follow-up turns a reviewer of this round may take — the feature stage's source turns, else none.</summary>
    public int FollowUps => Turns is Runners.Feature.SourceTurns.On on ? on.FollowUps : 0;

    /// <summary>
    /// Where the REVIEW launch starts, and whether the code is there. A stage that reads no code starts in the folder it was
    /// given, an empty one. A stage that does starts in the round's sanitised copy (issue #1201), and in an empty folder when
    /// there is none or the workspace is <c>none</c>: the diff came from the repository and the rules from the worktree, so that
    /// removes only the exploring, which is what makes a hosted CLI cost 200k input tokens where a local reviewer costs 25k.
    /// </summary>
    /// <remarks>
    /// Never the worktree itself: each CLI loads the settings of the project folder it is given — hooks, MCP servers,
    /// instructions — and there they are the reviewed branch's own.
    /// </remarks>
    public static (string LaunchDir, bool HasCheckout) Directories(string codeWorkspace, string worktreePath, bool readsCheckout, RoundTree tree) =>
        !readsCheckout ? (worktreePath, false)
        : codeWorkspace != "none" && tree is RoundTree.Made made ? (made.Snapshot.Root, true)
        : (Directory.CreateTempSubdirectory("coai-noworkspace-").FullName, false);

    /// <summary>
    /// The <c>coai-noworkspace-</c> folder <see cref="Directories"/> made, registered with the round's scratch to be removed when the round ends (D4). Nothing when the launch
    /// folder is the one the stage was given, or the copy, which is the scratch's own.
    /// </summary>
    public static void OwnTheWorkspace(RoundScratch scratch, string launchDir, string worktreePath, bool hasCheckout)
    {
        if (!hasCheckout && launchDir != worktreePath)
        {
            scratch.Owns(launchDir);
        }
    }

    /// <summary>The feature stage's source conversation for a reviewer, or a single turn for every other stage (S3.2).</summary>
    public IReviewerContinuation ContinueFor(Func<string, ReviewerWork> turn) =>
        Turns is Runners.Feature.SourceTurns.On conversation && Stage == Stage.FeatureReview
            ? new Runners.Feature.SourceConversation(conversation, turn)
            : ReviewerContinuation.None;

    /// <summary>
    /// The whole-review limit (the operator's twenty minutes, 2026-09-27): an api reviewer's conversation on the feature
    /// stage, every turn of it — the row's own minutes, else the environment's, else the module's calibrated default. A
    /// CLI reviewer and every other stage keep the derived cap — null — because the limit was measured on hosted models.
    /// </summary>
    public TimeSpan? CapFor(IReviewerRuntime runtime, ApiRowView api) => CapOn(Stage, runtime, api);

    /// <inheritdoc cref="CapFor"/>
    public static TimeSpan? CapOn(Stage stage, IReviewerRuntime runtime, ApiRowView api) =>
        stage == Stage.FeatureReview && runtime is ApiRuntime ? TimeSpan.FromMinutes(api.Effective.ReviewMinutes) : null;
}

/// <summary>
/// What one round's roster collects as it is dealt: the reviewers, the roles nobody was asked, the (vendor, role) pairs
/// that could not be given — each said ONCE.
/// </summary>
internal sealed class RosterCollector
{
    private readonly List<ReviewerWork> _work = [];
    private readonly List<SkippedRole> _notAsked = [];
    private readonly List<ExcludedRole> _excluded = [];

    // Sets beside the lists rather than a scan of them: one round can carry a role per vendor per lens, and the scan was
    // the round's own quadratic. (codex, story B2's code round.)
    private readonly HashSet<string> _skipped = new(StringComparer.Ordinal);
    private readonly HashSet<(string Provider, string Role)> _refused = [];
    private readonly List<string> _sharedNotes = [];

    public void Add(ReviewerWork work) => _work.Add(work);

    /// <summary>
    /// One sentence per ROLE however many vendors would have carried it: a person reading a round needs to know the role
    /// did not run, not that four vendors each did not run it.
    /// </summary>
    public void Skip(string role, string reason)
    {
        if (_skipped.Add(role))
        {
            _notAsked.Add(new SkippedRole(role, reason));
        }
    }

    /// <summary>
    /// And one per (vendor, role), for the same reason one step down: a role dealt four lenses was refused four times in
    /// identical words. (gemini, story B2's code round.)
    /// </summary>
    public void Exclude(string provider, string role, string reason)
    {
        if (_refused.Add((provider, role)))
        {
            _excluded.Add(new ExcludedRole(provider, role, reason));
        }
    }

    /// <summary>A row that was handed fewer shared files than the round has, said once per row in the round's reply.</summary>
    public void SharedFilesDropped(string provider, IReadOnlyList<string> dropped)
    {
        var note = $"{provider} reviewed without shared files: {string.Join(", ", dropped)}";
        if (dropped.Count > 0 && !_sharedNotes.Contains(note))
        {
            _sharedNotes.Add(note);
        }
    }

    /// <summary>The round's work: every local row first (<see cref="RosterBuilder.LocalRowsFirst"/>), the scratch with it.</summary>
    public RoundWork Work(RoundScratch scratch) =>
        new(RosterBuilder.LocalRowsFirst(_work), _notAsked, _excluded)
        {
            Scratch = scratch,
            ConventionsNote = string.Concat(_sharedNotes.Select(note => "; " + note)),
        };
}
