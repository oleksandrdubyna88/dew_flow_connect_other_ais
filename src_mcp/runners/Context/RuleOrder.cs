using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace CoaiMcp.Runners.Context;

/// <summary>
/// One rule file of a mount, with the name a tier can actually address it by.
/// </summary>
/// <param name="Path">Repository-relative, as the bundle reports it.</param>
/// <param name="WithinMount">
/// Relative to the mount root — <c>common/security.md</c>, not
/// <c>.agents/conventions/common/security.md</c>.
/// </param>
/// <remarks>
/// The second field exists because a tier entry must name ONE file. Matching by path suffix cannot:
/// <c>.agents/conventions/common/legacy/common/security.md</c> also ends with
/// <c>/common/security.md</c>, so a tier entry would pull in a file nobody meant and spend the budget
/// of the rule it was impersonating. Measured as a red test while writing this story.
/// </remarks>
public sealed record RuleCandidate(string Path, string WithinMount);

/// <summary>
/// The order the MOUNTED family rules are considered in, once the budget starts refusing them.
/// </summary>
/// <remarks>
/// <para>A separate type because the order is the whole question. The corpus is larger than the
/// budget and selection is whole-file, so whatever comes first is what a reviewer is judged against
/// and whatever comes last is never shown. Leaving that to the alphabet is what starved
/// <c>testing.md</c>, <c>security.md</c>, <c>reuse-first.md</c> and all three doctrines until
/// 2026-09-06; leaving it to a per-round SHUFFLE fixed the starvation by making the gate unstable
/// instead, which was its own defect and is what <see cref="ForBranch"/> replaced on 2026-09-15.</para>
/// <para>The instruction files and the repository's OWN rules are not ordered here. They come first
/// and are never dropped — see <c>RuleFiles.Candidates</c> — though they are not free: they are
/// collected under the same budget, so a large one leaves less for the mount.</para>
/// </remarks>
public sealed record RuleOrder
{
    private readonly Func<IReadOnlyList<RuleCandidate>, IEnumerable<string>> _mount;

    private RuleOrder(Func<IReadOnlyList<RuleCandidate>, IEnumerable<string>> mount) => _mount = mount;

    /// <summary>The deterministic order with no branch to rotate the tail by.</summary>
    public static RuleOrder Walk { get; } = ForBranch(string.Empty);

    /// <summary>
    /// The order for one branch: the tier first, then the rest rotated by the branch.
    /// </summary>
    /// <remarks>
    /// <para><b>What this replaced.</b> Until 2026-09-15 the mount was SHUFFLED, with
    /// <c>Random.Shared</c>, once per round. That was installed on 2026-09-06 against a measured
    /// starvation — in plain enumeration order the two longest files took a quarter of the budget and
    /// <c>testing.md</c>, <c>security.md</c>, <c>reuse-first.md</c> and every language doctrine reached
    /// no reviewer at all — and it worked, at the price of a gate whose answer changed between two
    /// rounds of ONE fix. That price is what the whole plan was opened to stop paying.</para>
    /// <para><b>Why the branch, and not simply a fixed order.</b> With a fixed order a budget that the tier nearly fills shows the
    /// same rules for ever and the rest to nobody. A BRANCH is what a round is about, and it does not change while a developer fixes
    /// what the last round found — so rotating the tail by it removes the instability without giving up the coverage of a draw.
    /// The budget is spent on line-ending-normalised text, so the number is the same on every platform. The tail is still a lottery
    /// by design: what would make a rule reach EVERY reviewer is a place in the tier (<see cref="TierRules"/>).</para>
    /// <para><b>Why SHA-256 and not <see cref="object.GetHashCode"/>.</b> .NET randomises string
    /// hashing per PROCESS, so a GetHashCode-ordered tail would differ between two rounds of one fix
    /// on one machine — the exact defect this removes, reintroduced by its own fix. This is a pure
    /// function of (branch, rule name): same inputs, same order, on every machine, in every process,
    /// for ever. Nothing here reads a clock, a counter or a random source, and anyone holding the
    /// branch name can reproduce the order exactly.</para>
    /// </remarks>
    public static RuleOrder ForBranch(string branch)
    {
        // Trimmed, because the branch arrives as a tool argument and " fix/x " must not be a
        // different rule order from "fix/x" — that would be this epic's own defect, returned through
        // the front door. NOT lower-cased: git refs are case-sensitive, so `fix/A` and `fix/a` are two
        // branches and folding them would be a lie about which change is being reviewed.
        var key = branch.Trim();

        return new(candidates => candidates
            .OrderBy(candidate => Tier(candidate.WithinMount))
            .ThenBy(candidate => TailKey(key, candidate.WithinMount), StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Path, StringComparer.Ordinal)
            .Select(candidate => candidate.Path));
    }

    /// <summary>Orders the mount's rule files. Total, and never drops one.</summary>
    public IEnumerable<string> Mount(IReadOnlyList<RuleCandidate> candidates) => _mount(candidates);

    /// <summary>
    /// The rules that go first when the budget cannot hold them all, in order.
    /// </summary>
    /// <remarks>
    /// <para>A table rather than the alphabet, because the alphabet is what caused the starvation:
    /// <c>development-workflow.md</c> (14 KB) and <c>http-contracts.md</c> (11 KB) sort before
    /// <c>security.md</c> and <c>testing.md</c> and take a quarter of the budget between them.</para>
    /// <para>Why these five, in this order. A language doctrine is the only entry that is about the
    /// code in front of the reviewer rather than about the project — a C# diff breaks C# rules first,
    /// and the doctrines are small. Then <c>security.md</c>, because a missed security finding is the
    /// most expensive thing this gate can fail to say; then <c>testing.md</c>, which more findings are
    /// written against than any other rule here; then <c>reuse-first.md</c>, <c>coding-style.md</c> and
    /// <c>knowledge-base.md</c>, the three a reviewer cites when a change is built wrong rather than
    /// written wrong.</para>
    /// <para>Entries are mount-relative and matched EXACTLY, so one entry names one rule; a name the
    /// table has never heard of ranks last and is ordered alphabetically rather than dropped.</para>
    /// <para><b>Public because a second copy of this list is the defect it would cause.</b> A code
    /// round found a test classifying rules against a hand-typed tier
    /// — a DIFFERENT list from this one — so a genuinely reachable tail rule was read as tier and never counted. Anything that must tell tier from tail asks
    /// <see cref="IsTier"/> rather than keeping its own list.</para>
    /// </remarks>
    public static ImmutableArray<string> TierRules { get; } =
    [
        "csharp/doctrine.md",
        "rust/doctrine.md",
        "typescript/doctrine.md",
        "common/security.md",
        "common/testing.md",
        "common/reuse-first.md",
        "common/coding-style.md",
        "common/knowledge-base.md",
    ];

    /// <summary>Whether a mount-relative rule name is a tier rule, by the comparison the order uses.</summary>
    public static bool IsTier(string withinMount) => Tier(withinMount) < TierRules.Length;

    /// <remarks>
    /// <para>One comparison rule for the whole pipeline: <c>RuleFiles.FolderFiles</c> de-duplicates
    /// and sorts its candidates with <see cref="StringComparer.OrdinalIgnoreCase"/>, so a
    /// case-SENSITIVE tier match here would be a second rule inside one collection — and the rule it
    /// would starve is whichever one somebody committed with a capital letter.</para>
    /// <para>The ordinal pass at the end is what keeps the order TOTAL: two paths differing only in
    /// case tie under the first comparer, and a tie is where an order stops being deterministic.</para>
    /// </remarks>
    private static int Tier(string withinMount)
    {
        var rank = TierRules.IndexOf(withinMount, 0, TierRules.Length, StringComparer.OrdinalIgnoreCase);

        return rank < 0 ? TierRules.Length : rank;
    }

    /// <summary>
    /// A rule's place in the tail for one branch: stable, reproducible, and the same everywhere.
    /// </summary>
    /// <remarks>
    /// <para>Hex of the SHA-256 over <c>branch \0 rule</c>, ordered as text. The NUL is what stops
    /// <c>("fix/a", "b/c.md")</c> and <c>("fix/a\0b", "c.md")</c> hashing alike — and git itself
    /// forbids NUL and control characters in a ref name, so neither half can carry one.</para>
    /// <para>EMPTY for a tier rule and for an empty branch, so neither is hashed at all: the tier is
    /// fixed and must not depend on a branch even in principle, and a caller with no branch —
    /// <see cref="Walk"/> — gets the plain tier-then-ordinal walk its name promises. Both were code
    /// round findings: hashing a tier member coupled the fixed half to the rotating one, and a
    /// hash-ordered <c>Walk</c> was a walk in name only.</para>
    /// </remarks>
    private static string TailKey(string branch, string withinMount) =>
        branch.Length == 0 || IsTier(withinMount)
            ? string.Empty
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{branch}\0{withinMount}")));
}
