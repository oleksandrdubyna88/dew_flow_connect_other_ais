namespace CoaiMcp.Core.Work;

/// <summary>A green record as the rule sees it: the check id it is for and the tree of the commit that was checked.</summary>
/// <param name="CheckId">The id the record is for.</param>
/// <param name="CommitTree">The tree id of the commit that was checked.</param>
public sealed record GreenClaim(string CheckId, string CommitTree);

/// <summary>What the lane has to do for a candidate: run the checks, run a code round again, or neither.</summary>
/// <param name="RunChecks">True when no green record stands for the candidate's check id.</param>
/// <param name="CodeRoundAgain">True when the tree of the candidate is not the tree that the task's last resolved code round read.</param>
public sealed record IntegrationSteps(bool RunChecks, bool CodeRoundAgain);

/// <summary>
/// The rule of the lane (epoch 3 E5 s3 t4, d1; SPEC section E steps 2 and 3; plan gate F0). Pure: from the check id of the candidate, a green record for that id or none, the tree of the candidate and the tree that the task's last resolved code round read, it answers the steps.
/// </summary>
/// <remarks>
/// <para><b>The checks.</b> A record stands only when it is for THIS check id and says the tree that the candidate has: a record for the same tree under another check id was a record of other checks and does not stand, and a candidate with no check id (nothing would be planned) has no record that could. When none stands the checks run.</para>
/// <para><b>The code round.</b> The compare is of two tree ids, the whole tree and not the task's files: what the gate read is a tree, and a tree that it did not read gets a round of its own. The compare is exact — equal text or different — and an unknown tree (empty) is a difference.</para>
/// </remarks>
public static class IntegrationRule
{
    /// <summary>The steps for a candidate; the four combinations of the two answers are the four cases of the rule.</summary>
    /// <param name="candidateCheckId">The check id of the candidate, or null when it has none.</param>
    /// <param name="record">The green record found for that id, or null.</param>
    /// <param name="candidateTree">The tree id of the candidate commit.</param>
    /// <param name="codeRoundTree">The tree id of the commit that the task's last resolved code round read; empty when none.</param>
    public static IntegrationSteps Decide(string? candidateCheckId, GreenClaim? record, string candidateTree, string codeRoundTree)
    {
        var stands = !string.IsNullOrEmpty(candidateCheckId)
            && record is not null
            && string.Equals(record.CheckId, candidateCheckId, StringComparison.Ordinal)
            && string.Equals(record.CommitTree, candidateTree, StringComparison.Ordinal);

        return new IntegrationSteps(RunChecks: !stands, CodeRoundAgain: string.IsNullOrEmpty(codeRoundTree) || !string.Equals(candidateTree, codeRoundTree, StringComparison.Ordinal));
    }
}
