namespace CoaiMcp.Core.Feature;

/// <summary>From what size a feature is reviewed as a whole: the person's two numbers, either of them enough (issue #1295).</summary>
/// <param name="Prs">The least pull requests; 0 takes them out of the question.</param>
/// <param name="Stories">The least stories; 0 takes them out of the question.</param>
/// <remarks>
/// With both at 0 nothing is counted, so nothing starts a review: that is the switch-off. Every feature is reviewed with 1 pull request, which each
/// feature has. Read the other way, two fields that say "off" would together mean "always", and two fields cleared by accident would spend money.
/// </remarks>
public sealed record FeatureSize(int Prs, int Stories)
{
    /// <summary>
    /// Three of each. Of the 120 latest issues of this product that had merged pull requests, 6 had three or more and none had five; the stories
    /// catch a large feature that came in one or two.
    /// </summary>
    public static readonly FeatureSize Default = new(3, 3);

    /// <summary>Nothing is counted: the person switched the review off.</summary>
    public bool IsOff => Prs <= 0 && Stories <= 0;

    /// <summary>One pull request is enough, and every feature has one.</summary>
    public bool IsEvery => Prs == 1;

    /// <summary>Whether a feature of this many pull requests and stories is reviewed.</summary>
    public bool IsReached(int prs, int stories) =>
        Reaches(prs, Prs) || Reaches(stories, Stories);

    private static bool Reaches(int count, int least) => least > 0 && count >= least;
}
