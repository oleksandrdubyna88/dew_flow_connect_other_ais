namespace CoaiMcp.Core.Coder;

/// <summary>
/// The no-progress rule of the fix loop (epoch 3 E4 s6 t2, SPEC G): what the loop has seen of the failures so far, as a value. Pure — no clock, no disk.
/// </summary>
/// <remarks>
/// <para>A red round whose fingerprint set equals the set of the red round before it is ONE repeat; a different set puts the count back to 0. A fix turn after which coai had nothing to commit is one repeat too (<see cref="NothingChanged"/>). <see cref="Limit"/> repeats in a row stop the loop:
/// R0 red F, fix 1, R1 red F, fix 2, R2 red F is stopped after 2 fix turns, with a cap of 3. A selected round and a full round are never equal; a model switch puts the count back to 0; a round with no fingerprint is never a repeat (nothing proves it is the same failure).
/// A digest cut at 40 items arrives here as the items it kept.</para>
/// <para>Limit, stated: a failure that goes A, B, A is not seen as a repeat. The cap of fix turns ends it.</para>
/// </remarks>
/// <param name="Repeats">How many repeats in a row.</param>
/// <param name="Last">The sorted, distinct fingerprints of the last red round; empty before one, and after a model switch.</param>
/// <param name="LastScope">The scope of that round: <c>selected</c> or <c>full</c>.</param>
public sealed record FixProgress(int Repeats, IReadOnlyList<string> Last, string LastScope)
{
    /// <summary>Repeats in a row that end the job with <c>no-progress</c>.</summary>
    public const int Limit = 2;

    /// <summary>Nothing seen yet.</summary>
    public static FixProgress Start { get; } = new(0, [], string.Empty);

    /// <summary>True when <see cref="Limit"/> repeats were seen in a row.</summary>
    public bool Stopped => Repeats >= Limit;

    /// <summary>A red round with these failure fingerprints, run in this scope (<c>selected</c> or <c>full</c>).</summary>
    public FixProgress Seen(IEnumerable<string> fingerprints, string scope)
    {
        var set = fingerprints.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var same = set.Length > 0 && Last.Count > 0 && string.Equals(scope, LastScope, StringComparison.Ordinal) && set.SequenceEqual(Last, StringComparer.Ordinal);

        return new FixProgress(same ? Repeats + 1 : 0, set, scope);
    }

    /// <summary>A fix turn after which there was nothing to commit: one repeat, and the last round stays the one to compare with.</summary>
    public FixProgress NothingChanged() => this with { Repeats = Repeats + 1 };

    /// <summary>The next model starts from turn 0: the count is 0 and its first round is compared with nothing.</summary>
    public FixProgress ModelSwitched() => Start;
}
