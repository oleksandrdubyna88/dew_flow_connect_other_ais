using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server;

/// <summary>The plan a feature review is OF: its identity (the session's fourth key segment) and its text.</summary>
/// <param name="Identity">The plan's repository-relative path, as <see cref="DocumentReader.IdentityOf"/> spells it (D13).</param>
internal sealed record FeaturePlanText(string Identity, string Text)
{
    /// <summary>The issue the plan stands in, as it is spelled for people (<c>#1275</c>); empty for a plan that is a file.</summary>
    public string Issue { get; init; } = string.Empty;
}

/// <summary>
/// Reads <c>planPath</c> for <c>review_feature</c>: inside the repository, a file, UTF-8 text — and keyed
/// by its repository-relative PATH, never its file name (D13).
/// </summary>
/// <remarks>
/// <para><b>The identity is the one every other tool resolves.</b> <c>resolve</c>, <c>status</c> and
/// <c>ask_human</c> take the plan back as <c>feature</c> and turn it into a key through the same
/// <see cref="DocumentReader.IdentityOf"/>; a second resolution here would be the relative-path defect
/// the document stage already paid for once (five findings across two vendors, recorded on
/// <c>PanelService.DocumentKeyFor</c>).</para>
/// <para><b>Containment and existence are asked first, in the feature stage's own words.</b> The document
/// reader's refusals for those two tell the caller about <c>documentPath</c> and <c>documentText</c> —
/// arguments this tool does not have. Its other refusals (a directory, not text, too large, not UTF-8)
/// are about the file and read true here, so the content is still read through it.</para>
/// <para><b>A credential-shaped NAME is refused before anything is asked of the disk</b> (D15, as the
/// source resolver and the pack refuse it): the plan is pasted whole into every feature reviewer's
/// context, and <c>planPath: ".env.production"</c> would have handed a third-party model the one file
/// this product promises never to read. The same fixed shapes, <see cref="CredentialFiles"/>, and never
/// the credential words — a plan may be called <c>PLAN_token_rotation.md</c>.</para>
/// </remarks>
internal static class FeaturePlan
{
    public static FeatureInput<FeaturePlanText> Read(string repoPath, string planPath)
    {
        var said = planPath.Trim();

        return said.Length == 0 ? Refused("planPath was not given — pass the plan file, repository-relative (todo/PLAN_x.md)")
            : CredentialFiles.WhichPattern(said) is { Length: > 0 } shape ? Refused(CredentialNamed(said, shape))
            : Located(repoPath, said, Inside(repoPath, said));
    }

    /// <summary>The plan as it stands in an issue (issue #1295): the caller reads it there, because coai has no sign-in to GitHub.</summary>
    public static FeatureInput<FeaturePlanText> OfIssue(string issue, string planText)
    {
        var named = FeatureIssue.Canonical(issue);

        return named.Length == 0 ? Refused($"'{issue.Trim()}' is not an issue — pass {FeatureIssue.Shape}")
            : planText.Trim().Length == 0 ? Refused("planText was not given — with `issue`, pass the plan as it stands in the issue, whole")
            : DocumentRules.SizeRefusal(System.Text.Encoding.UTF8.GetByteCount(planText)) is { } tooBig ? Refused($"planText: {tooBig}")
            : new FeatureInput<FeaturePlanText>.Accepted(new FeaturePlanText(FeatureIssue.IdentityOf(issue), planText) { Issue = named });
    }

    private static string CredentialNamed(string said, string shape) => CredentialFiles.NamedSentence(said, shape);

    /// <summary>The plan where the caller said it is: inside the repository, and a file that exists.</summary>
    private static FeatureInput<FeaturePlanText> Located(string repoPath, string said, Placed plan) =>
        plan.Identity.Length == 0 ? Refused($"'{said}' is not inside '{repoPath}' — a feature review is of a plan in the repository it reviews, and its path is the review's identity")
        : !File.Exists(plan.Resolved) ? Refused($"there is no plan file at '{said}' in '{repoPath}' — planPath is the plan's path inside the repository")
        : Contents(repoPath, said, plan.Identity);

    /// <summary>Where the plan really is, and its repository-relative identity there — both empty when it cannot be resolved or is outside the repository.</summary>
    private sealed record Placed(string Identity, string Resolved);

    /// <summary>
    /// The plan's identity and its resolved path. Existence is asked of the RESOLVED path: <c>Path.GetFullPath</c> folds <c>..</c> as text, so
    /// <c>alias/../plan.md</c> with <c>alias</c> a link was asked about a file the disk never reads.
    /// </summary>
    private static Placed Inside(string repoPath, string said)
    {
        var root = DocumentReader.CanonicalRoot(repoPath);
        var plan = DocumentReader.CanonicalUnder(root, said);

        // A path that cannot be resolved (a loop, an over-long one) is not inside: refused, never guessed.
        return plan.Ok ? new Placed(DocumentId.Of(root.Path, plan.Path), plan.Path) : new Placed(string.Empty, string.Empty);
    }

    private static FeatureInput<FeaturePlanText> Contents(string repoPath, string said, string identity) =>
        DocumentReader.Read(repoPath, new DocumentRequest(Path: said)) switch
        {
            DocumentOutcome.Ready { Text: var text } when text.Trim().Length > 0 => new FeatureInput<FeaturePlanText>.Accepted(new FeaturePlanText(identity, text)),
            DocumentOutcome.Ready => Refused($"'{said}' is empty — a feature review is of a plan, and its reviewers read it first"),
            DocumentOutcome.Refused refused => Refused($"planPath: {refused.Sentence}"),
            _ => throw new InvalidOperationException("the union is closed"),
        };

    private static FeatureInput<FeaturePlanText>.Refused Refused(string sentence) => new(sentence);
}
