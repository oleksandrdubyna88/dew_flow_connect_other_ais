using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// The record a consultation opens with: the caller, the checkout's head, and what is FROZEN for the conversation — the vendor, the model, the
/// runtime, the turn cap, the memory mode, the carry budget and the row's instruction.
/// </summary>
/// <remarks>
/// Moved out of <see cref="ConsultationService"/> by E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, because a call that asks
/// several consultants builds one record per consultant from ONE read of the head (D4) and the service must not grow. It is pure: the head
/// and the clock are arguments.
/// </remarks>
internal static class NewConsultation
{
    /// <summary>What the opening record of one conversation is written from.</summary>
    /// <param name="Repo">The checkout's top level.</param>
    /// <param name="Sha">HEAD's commit.</param>
    /// <param name="Branch">HEAD's branch.</param>
    /// <param name="Now">The moment it opens.</param>
    /// <param name="WorkItem">The plan item the caller named; empty for none.</param>
    /// <param name="MaxTurns">The turn cap this conversation freezes (<c>COAI_CONS_TURNS</c>).</param>
    public sealed record Opening(string Repo, string Sha, string Branch, DateTime Now, string WorkItem, int MaxTurns);

    public static ConsultationRecord Record(TurnConsultant consultant, Opening opening) =>
        new(
            ConsultationStore.NewId(),
            consultant.Caller.Id,
            consultant.Caller.Kind,
            "no-session",
            opening.Repo,
            opening.Branch,
            opening.Sha,
            consultant.Row.Provider,
            consultant.Model,
            RuntimeResolution.NameOf(consultant.Row.Identity()),
            consultant.Runtime.Memory is ConsultantMemory.VendorRemembers
                ? ConsultationMemories.VendorRemembers
                : ConsultationMemories.WeRemember,
            opening.MaxTurns,
            ConsultationStore.Stamp(opening.Now))
        {
            // Frozen with the rest: the budget the adapter declared when this conversation opened is
            // what every turn of it carries, whatever a later build declares.
            CarryBudget = consultant.Runtime.Memory is ConsultantMemory.WeRemember carried ? carried.CarryBudget : 0,
            // Frozen with the model: the row's own instruction as it stands now, for every turn of this conversation (C2).
            RowInstruction = consultant.Row.SystemPrompt,
            // Frozen with the first turn: a follow-up that names another item does not move the conversation to it (schema step 25, E3.S8).
            WorkItem = opening.WorkItem,
        };
}
