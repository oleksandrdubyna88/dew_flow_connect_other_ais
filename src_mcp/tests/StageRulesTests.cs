using CoaiMcp.Runners.Context;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the rule budget reaches: the collector over fixture mounts and rule folders.
/// </summary>
/// <remarks>
/// <para>coai names no rule of any shared rule set: every stage reads the reviewed repository's own instruction files and
/// rule folders (a mounted <c>.agents/conventions</c> among them) in <see cref="RuleOrder.ForBranch"/>'s order.</para>
/// </remarks>
public sealed class StageRulesTests : IDisposable
{
    private readonly string _repo = TempDir.For("coai-stage-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_repo, recursive: true);
        }
        catch (IOException) { }
    }

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_repo, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string Filler(string marker, int bytes) => marker + new string('x', bytes);

    private void WriteMount() =>
        Write(".gitmodules", "[submodule \"conventions\"]\n path = .agents/conventions\n url = https://example.invalid/rules\n");

    /// <summary>
    /// The same corpus reaches the same reviewers, whichever line endings the checkout has.
    /// </summary>
    /// <remarks>
    /// <para><b>It did not, and the cost was a rule nobody received.</b> The budget was spent on
    /// <c>text.Length</c> over what the file holds on disk, and a CRLF checkout carries one extra
    /// character per line — about 1 KB across the tier alone, against a margin of a few hundred
    /// bytes. So a Windows machine's reviewers were handed SEVEN tier rules where a Linux
    /// machine's were handed eight, for the same commit.</para>
    /// <para><b>Why it went unseen.</b> Every job in <c>ci.yml</c> is <c>ubuntu-latest</c>; the only
    /// Windows legs are the release matrix, so the one check that could see this ran on a tag and
    /// nowhere else. The commit that last moved this cliff said as much — <i>"this worktree is CRLF
    /// … so a local run cannot answer the question"</i> — and measured the LF delta alone. It was a
    /// fair reading of what CI showed and the question was being asked in the one place nothing
    /// reported.</para>
    /// <para>Asserted as an EQUALITY between two corpora rather than a count, because a count would
    /// pass the day both sides lose the same rule.</para>
    /// </remarks>
    [Fact]
    public void ACrlfCheckout_ReachesTheSameRulesAsAnLfOne()
    {
        // Sized to STRADDLE the cliff, because that is the only place the difference shows:
        // 400 lines of 19 characters is 8 000 bytes under LF and 8 400 under CRLF, so a budget
        // of 16 400 fits two rules one way and one the other. A fixture whose sizes do not
        // straddle it passes against the defect - the first version of this one did.
        var tier = RuleOrder.TierRules;
        WriteMount();
        foreach (var entry in tier)
        {
            Write($".agents/conventions/{entry}", Lines(400, "\n"));
        }
        var underLf = MountRulesOf(RuleFiles.Collect(_repo, 16_400, RuleOrder.Walk));

        foreach (var entry in tier)
        {
            Write($".agents/conventions/{entry}", Lines(400, "\r\n"));
        }
        var underCrlf = MountRulesOf(RuleFiles.Collect(_repo, 16_400, RuleOrder.Walk));

        underLf.Should().HaveCount(2,
            "the fixture is only meaningful while it straddles the cliff, and this is the half "
            + "that says so: if the LF side stops fitting two rules the sizes above need re-deriving");

        underCrlf.Should().BeEquivalentTo(underLf,
            "the same rules must reach a reviewer whichever line endings the checkout has — a budget "
            + "spent on carriage returns hands a Windows machine fewer rules than a Linux one for the "
            + "same commit, and the only check that can see it runs on a release");
    }

    /// <summary>Lines of a fixed width, with the endings a caller asks for.</summary>
    private static string Lines(int count, string ending) =>
        string.Concat(Enumerable.Repeat(new string('x', 19) + ending, count));

    /// <summary>
    /// Given room, the collector DOES reach past the tier — so the canary above measures a budget,
    /// not a broken mechanism.
    /// </summary>
    /// <remarks>
    /// The other half of the pair a code round asked for. Without this, a green
    /// <c>AtTheDefaultBudget_TheRotatedTail_IsExactlyTheMeasuredRules</c> is equally consistent with "the tail is out of
    /// budget" and "the tail is never collected at all", and only the first is true.
    /// </remarks>
    [Fact]
    public void GivenRoom_TheCollectorDoesReachPastTheTier()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/git-workflow.md", Filler("git-workflow", 1_000));
        Write(".agents/conventions/common/pull-requests.md", Filler("pull-requests", 1_000));

        var paths = RuleFiles.Collect(_repo, 200_000, RuleOrder.ForBranch("feat/room")).Files
            .Select(file => file.WithinMount).ToList();

        paths.Should().Contain("common/security.md", "the tier rule leads");
        paths.Should().Contain(["common/git-workflow.md", "common/pull-requests.md"],
            "and the rules outside the tier follow it when the budget allows");
    }

    /// <summary>The rules a bundle took from a MOUNT, whatever their depth.</summary>
    /// <remarks>
    /// <c>RuleFiles.Candidate</c> strips the mount prefix and leaves a non-mounted file's
    /// <c>WithinMount</c> equal to its <c>Path</c>, so the difference between the two IS the
    /// production answer to "did this come from the mount". A code round caught the earlier
    /// version matching exactly two path segments against four hard-coded directory names: the
    /// walk sets <c>RecurseSubdirectories</c>, so splitting a rule into <c>common/testing/*.md</c>
    /// — the whole point of the modularization follow-up — produced selected files this dropped
    /// before counting, which would have kept the canary green on the very day it must fire.
    /// </remarks>
    private static IEnumerable<string> MountRulesOf(RuleBundle bundle) =>
        bundle.Files
            .Where(file => !file.Path.Equals(file.WithinMount, StringComparison.Ordinal))
            .Select(file => file.WithinMount);

    /// <summary>Those of them the ORDER does not rank as tier — the rotated tail, as selected.</summary>
    private static IReadOnlyList<string> TailOf(RuleBundle bundle) =>
        [.. MountRulesOf(bundle).Where(within => !RuleOrder.IsTier(within))];

    /// <summary>
    /// A mounted rule in a SUBDIRECTORY is still a tail rule the canary must count.
    /// </summary>
    /// <remarks>
    /// The case rule modularization creates, and the one the canary exists to notice:
    /// <c>RuleFiles</c> walks the mount with <c>RecurseSubdirectories = true</c>, so splitting
    /// <c>common/testing.md</c> into <c>common/testing/*.md</c> yields selected files three
    /// segments deep. A classifier that matches exactly two segments drops them before counting,
    /// so the day capacity finally appears the canary stays green and the record stays stale.
    /// </remarks>
    [Fact]
    public void TheTailCount_IncludesAMountedRuleAtAnyDepth()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/reliability/retries.md", Filler("retries", 1_000));

        var bundle = RuleFiles.Collect(_repo, 200_000, RuleOrder.ForBranch("feat/deep"));

        bundle.Files.Select(file => file.WithinMount).Should().Contain("common/reliability/retries.md",
            "the collector recurses, so the nested rule IS selected");
        TailOf(bundle).Should().Contain("common/reliability/retries.md",
            "and a rule outside the tier is tail however deep it sits");
    }

    /// <summary>
    /// The tail is everything the ORDER does not rank as tier — not what any other list names.
    /// </summary>
    /// <remarks>
    /// The canary collects with <see cref="RuleOrder.ForBranch"/>, whose tier is <c>RuleOrder</c>'s own table, and
    /// counting with another list (the plan stage had its own until v2 E3.S5 removed it) would make the canary lenient in
    /// the one direction that matters: a genuinely reachable tail rule is read as tier and never counted.
    /// </remarks>
    [Fact]
    public void TheTailCount_UsesTheOrdersOwnTier()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/development-workflow.md", Filler("workflow", 1_000));

        var bundle = RuleFiles.Collect(_repo, 200_000, RuleOrder.ForBranch("feat/tier"));

        TailOf(bundle).Should().Contain("common/development-workflow.md",
            "the branch order does not rank it as tier, so it is tail");
        TailOf(bundle).Should().NotContain("common/security.md", "which the order DOES rank as tier");
    }

    /// <summary>
    /// An oversized rule is SKIPPED and the walk goes on — so a smaller rule behind it is still shown.
    /// </summary>
    /// <remarks>
    /// <para>The property the canary's conclusion rests on and nothing was proving. It says
    /// <c>Collect</c> tries all 24 tail rules and omits them; if <c>Collect</c> ever stopped at the
    /// first file that does not fit instead of skipping it, the canary would still pass with zero tail
    /// rules and <see cref="GivenRoom_TheCollectorDoesReachPastTheTier"/> would still pass too, because
    /// its budget is large enough that nothing in it is ever oversized. A code round found that gap.</para>
    /// <para>It matters beyond the canary: after rule modularization an eligible small rule will sit
    /// behind a large one in the order, and stop-at-first would make it permanently unreachable while
    /// every test stayed green. <see cref="RuleOrder.Walk"/> is used so the order is the alphabet and
    /// the fixture reads as it runs.</para>
    /// </remarks>
    [Fact]
    public void AnOversizedRule_DoesNotStopTheWalk()
    {
        WriteMount();
        Write(".agents/conventions/common/security.md", Filler("security", 1_000));
        Write(".agents/conventions/common/aaa-oversized.md", Filler("aaa", 40_000));
        Write(".agents/conventions/common/zzz-small.md", Filler("zzz", 1_000));

        // Room for the tier rule and the small one, nowhere near room for the big one between them.
        var bundle = RuleFiles.Collect(_repo, 5_000, RuleOrder.Walk);

        bundle.Omitted.Should().Contain(".agents/conventions/common/aaa-oversized.md",
            "it does not fit, so it is omitted rather than truncated");
        TailOf(bundle).Should().Contain("common/zzz-small.md",
            "and the walk continues past it to a rule that does fit");
    }
}
