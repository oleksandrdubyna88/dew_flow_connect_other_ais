using System.Security.Cryptography;
using System.Text;

namespace CoaiMcp.Runners.Context;

/// <summary>
/// One rule file of a mount, with the name relative to the mount's root.
/// </summary>
/// <param name="Path">Repository-relative, as the bundle reports it.</param>
/// <param name="WithinMount">
/// Relative to the mount root — <c>common/security.md</c>, not <c>.claude/rules/shared/common/security.md</c>.
/// </param>
/// <remarks>
/// The order hashes the mount-relative name, so the same rule keeps its place whichever folder the mount sits in.
/// </remarks>
public sealed record RuleCandidate(string Path, string WithinMount);

/// <summary>
/// The order a repository's MOUNTED rules (a submodule inside one of its rule folders) are considered in, once the budget
/// starts refusing them.
/// </summary>
/// <remarks>
/// <para>A separate type because the order is the whole question. Selection is whole-file, so whatever comes first is
/// what a reviewer is judged against and whatever comes last is never shown. Leaving that to the alphabet starved the
/// rules that sorted late; a per-round SHUFFLE fixed the starvation by making the gate unstable instead, which is what
/// <see cref="ForBranch"/> replaced on 2026-09-15.</para>
/// <para>The instruction files and the repository's OWN rules are not ordered here. They come first and are never
/// dropped — see <c>RuleFiles.Candidates</c> — though they are collected under the same budget. The shared conventions
/// are not a mount any more (coai keeps its own copy, <c>ConventionsCopy</c>), so the tier of named conventions files
/// that used to lead this order is gone with them.</para>
/// </remarks>
public sealed record RuleOrder
{
    private readonly Func<IReadOnlyList<RuleCandidate>, IEnumerable<string>> _mount;

    private RuleOrder(Func<IReadOnlyList<RuleCandidate>, IEnumerable<string>> mount) => _mount = mount;

    /// <summary>The deterministic order with no branch to rotate by: plain ordinal.</summary>
    public static RuleOrder Walk { get; } = ForBranch(string.Empty);

    /// <summary>
    /// The order for one branch: the mounted rules rotated by the branch.
    /// </summary>
    /// <remarks>
    /// <para><b>Why the branch, and not simply a fixed order.</b> With a fixed order a budget shows the same rules for
    /// ever and the rest to nobody. A BRANCH is what a round is about, and it does not change while a developer fixes
    /// what the last round found — so rotating by it removes the instability without giving up the coverage of a
    /// draw.</para>
    /// <para><b>Why SHA-256 and not <see cref="object.GetHashCode"/>.</b> .NET randomises string hashing per PROCESS, so
    /// a GetHashCode order would differ between two rounds of one fix on one machine. This is a pure function of
    /// (branch, rule name): same inputs, same order, on every machine, in every process.</para>
    /// </remarks>
    public static RuleOrder ForBranch(string branch)
    {
        // Trimmed, because the branch arrives as a tool argument and " fix/x " must not be a different rule order from
        // "fix/x". NOT lower-cased: git refs are case-sensitive.
        var key = branch.Trim();

        return new(candidates => candidates
            .OrderBy(candidate => TailKey(key, candidate.WithinMount), StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Path, StringComparer.Ordinal)
            .Select(candidate => candidate.Path));
    }

    /// <summary>Orders the mount's rule files. Total, and never drops one.</summary>
    public IEnumerable<string> Mount(IReadOnlyList<RuleCandidate> candidates) => _mount(candidates);

    /// <summary>
    /// A rule's place for one branch: stable, reproducible, and the same everywhere.
    /// </summary>
    /// <remarks>
    /// Hex of the SHA-256 over <c>branch \0 rule</c>, ordered as text. The NUL is what stops <c>("fix/a", "b/c.md")</c>
    /// and <c>("fix/a\0b", "c.md")</c> hashing alike — git forbids NUL in a ref name. EMPTY for an empty branch, so
    /// <see cref="Walk"/> is the plain ordinal walk its name promises.
    /// </remarks>
    private static string TailKey(string branch, string withinMount) =>
        branch.Length == 0
            ? string.Empty
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{branch}\0{withinMount}")));
}
