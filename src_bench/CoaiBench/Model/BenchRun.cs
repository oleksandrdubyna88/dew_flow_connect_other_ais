namespace CoaiBench.Model;

/// <summary>One plan and the commit that implemented it — the unit a run is measured over.</summary>
/// <param name="Name">How the tables refer to it.</param>
/// <param name="PlanFile">The plan or scope text, as a path in the repository.</param>
/// <param name="Commit">The commit to review, or empty for a plan-only case.</param>
/// <param name="BaseRef">What that commit is read against — normally its parent.</param>
/// <param name="Gate"><c>design</c> or <c>architecture</c> makes this a VARIANTS case: one <c>review_variants</c> round over
/// <paramref name="VariantsFile"/>, at <paramref name="Commit"/> (the product before the change); the workspace setting decides whether
/// the reviewer gets that code. Empty is a plan or diff case.</param>
/// <param name="VariantsFile">The variants file of a variants case, as a path in the repository or an absolute one.</param>
public sealed record Case(string Name, string PlanFile, string Commit = "", string BaseRef = "", string Gate = "", string VariantsFile = "");

/// <summary>What a stage is asked to do. `Both` is the ordinary shape of a real change.</summary>
public enum Stages
{
    Plans,
    Diffs,
    Both,
}

/// <summary>
/// One reviewer's line in a round, kept whole.
/// </summary>
/// <remarks>
/// Recorded rather than summarised because the summary anybody wants is decided AFTER the run. A
/// bench that keeps only its own counters can answer one question, and it is always the question
/// somebody thought of first.
/// </remarks>
public sealed record Finding(
    string Severity = "",
    string Category = "",
    string File = "",
    int Line = 0,
    string Title = "",
    string Why = "",
    string Fix = "",
    string Role = "",
    bool IsGating = false,
    IReadOnlyList<string>? Providers = null)
{
    /// <summary>
    /// Whether this finding was worth having — filled by the JUDGE pass, never by the run.
    /// </summary>
    /// <remarks>
    /// Deliberately absent until somebody judges. Counting findings ranks noise above insight: read
    /// one at a time against the code they name, the ranking by count inverted.
    /// So the bench records, and a
    /// second pass decides.
    /// </remarks>
    public string Useful { get; init; } = "unjudged";

    /// <summary>Why the judge said so, in its own words. Empty while unjudged.</summary>
    public string Verdict { get; init; } = string.Empty;
}

/// <summary>What one stage of one round cost and produced.</summary>
public sealed record StageResult(
    string Stage,
    double Seconds,
    string Verdict = "",
    string Error = "",
    int GatingCount = 0,
    string Reviewers = "",
    long TokensIn = 0,
    long TokensOut = 0,
    double? CostUsd = null)
{
    public IReadOnlyList<Finding> Findings { get; init; } = [];

    /// <summary>
    /// The ORDERS the round handed back — how the three operator switches become observable.
    /// </summary>
    /// <remarks>
    /// Recorded because a setting that is accepted and does nothing looks exactly like one that
    /// works, and this is the only place the difference shows from outside.
    /// </remarks>
    public IReadOnlyList<string> Commands { get; init; } = [];

    /// <summary>
    /// What the server said when the bench resolved this stage's findings — empty when it accepted.
    /// </summary>
    /// <remarks>
    /// The one place "can these findings be acted on" is actually answered. The reply was thrown away
    /// until 2026-09-05, so a refusal — every index pointing into a round record that was never
    /// written — was invisible at the exact call where the server names it.
    /// </remarks>
    public string ResolveRefused { get; init; } = string.Empty;
}

/// <summary>
/// One run: one case, one arm of the matrix, one server process, from start to finish.
/// </summary>
/// <param name="Case">Which plan and commit.</param>
/// <param name="Arm">What made this run different from its neighbours — the label the table groups by.</param>
/// <param name="Repeat">Which repetition of that cell this is, from 1.</param>
/// <param name="Lane">Which parallel lane ran it, from 1. Always 1 when nothing is parallel.</param>
public sealed record RunRecord(Case Case, string Arm, int Repeat, int Lane)
{
    /// <summary>
    /// What makes this run THIS run — the key a resumed campaign skips by.
    /// </summary>
    /// <remarks>
    /// The lane is deliberately not part of it: which lane picked a cell up is an accident of
    /// scheduling, and a campaign resumed with a different lane count must still recognise its own
    /// finished work. A variants case adds its gate and its file, and prompt overrides add their digest: under the same name,
    /// another file or another prompt text is another measurement.
    /// </remarks>
    public string Key => KeyOf(Case, Arm, Repeat, Prompts);

    /// <summary>The key of a run that has not run yet, for the same comparison.</summary>
    public static string KeyOf(Case work, string arm, int repeat, string prompts) =>
        $"{arm}|{work.Name}|{repeat}"
        + (work.Gate.Length > 0 ? $"|{work.Gate}|{work.VariantsFile}" : string.Empty)
        + (prompts.Length > 0 ? $"|{prompts}" : string.Empty);

    /// <summary>The digest of the prompt overrides this run was given, or empty when it had the shipped prompts.</summary>
    public string Prompts { get; init; } = string.Empty;

    public DateTime StartedUtc { get; init; } = DateTime.UtcNow;

    public DateTime FinishedUtc { get; init; }

    public IReadOnlyList<StageResult> Stages { get; init; } = [];

    /// <summary>A failure of the HARNESS, which is a different thing from a round that failed.</summary>
    public string HarnessError { get; init; } = string.Empty;

    /// <summary>The last of the server's own stderr, for when nothing else explains it.</summary>
    public string ServerSaid { get; init; } = string.Empty;

    /// <summary>
    /// What the session file said afterwards — checked, never assumed.
    /// </summary>
    /// <remarks>
    /// An answer and the state behind it are different things, and believing the first was the whole
    /// of an afternoon's defect: findings came back numbered while the round on disk still said
    /// `running` with nothing pending, so every index pointed into a list nobody had written.
    /// </remarks>
    public Running.SessionOnDisk? OnDisk { get; init; }

    /// <summary>Whether the settings this run ASKED for are the ones it actually got.</summary>
    public Running.SettingsApplied? Settings { get; init; }

    /// <summary>
    /// Which judge model has an opinion on this run. Empty until one does.
    /// </summary>
    /// <remarks>
    /// It is what makes a judgement resumable: a pass restarted over the same file skips the runs
    /// this judge already answered, and a DIFFERENT judge re-judges all of them rather than leaving
    /// the file half in one model's opinion and half in another.
    /// </remarks>
    public string JudgedBy { get; init; } = string.Empty;
}
