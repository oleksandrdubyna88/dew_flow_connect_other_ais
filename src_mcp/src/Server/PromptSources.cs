using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Hooks;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server;

/// <summary>
/// One text coai sends to a model, as the page of prompts lists it: its id, a title, where its shipped text comes from, and — when a person may NOT edit it — the reason.
/// </summary>
/// <param name="Id">The id the override file is named by (<see cref="RolePrompts.FileToWrite"/>); the same id the invocation asks <see cref="RolePrompts.Layered"/> with.</param>
/// <param name="Title">What the page calls it.</param>
/// <param name="Shipped">The text of this build, read when asked (a missing resource is a build fault and throws, as everywhere).</param>
/// <param name="Reason">Empty when a saved override reaches the real invocation of this id; else the sentence that says why it does not.</param>
internal sealed record PromptSource(string Id, string Title, Func<string> Shipped, string Reason)
{
    /// <summary>True when the invocation of this prompt reads a saved override through <see cref="RolePrompts.Layered"/>.</summary>
    public bool Editable => Reason.Length == 0;
}

/// <summary>
/// Every prompt this build ships, and the ONE list of the ids a person may edit (epoch 4 E4 s2, the owner's rule): a prompt is editable only when its real invocation reads the override through
/// <see cref="RolePrompts.Layered"/>, by this id — and <c>ASavedOverrideReachesTheRealInvocationTests</c> proves that, id by id, with a FakeCli row. Everything else is listed and read-only, with its reason.
/// </summary>
/// <remarks>
/// <para><b>Why a lens is read-only.</b> A round gives each role its UNIVERSAL prompt (<see cref="PromptChoice.Universal"/>); a narrow lens is shipped, embedded and listed, and no invocation selects it, so an override of
/// it would be saved and never read. The BA job reads its embedded template and looks up no override at all.</para>
/// <para><b>An id is added here only with its test.</b> The test fails for an editable id that it has no row for, and names the id: a prompt that is not proven stays read-only.</para>
/// </remarks>
internal static class PromptSources
{
    internal const string NoInvocationSelectsIt = "no invocation selects this lens: a round gives each role its universal prompt only, so a saved text would never be read";

    internal const string NoTestProvesItYet = "the ask hook reads its prompt, but no test yet proves that a saved override reaches the real hook, and a prompt that is not proven stays read-only";

    internal const string TheTemplateIsReadAlone = "the BA job reads its shipped template and looks up no override";

    /// <summary>Every prompt, in the order the page lists them: the reviewers (by role, universal first), cons, consask, the read-only roles, the coder of each vendor.</summary>
    public static IReadOnlyList<PromptSource> All() =>
    [
        .. Reviewers(),
        new PromptSource("consult", "The consultant (cons)", () => RolePrompts.ShippedDefaultFor("consult"), string.Empty),
        .. QuestionPromptSet.Shipped.Prompts.Select(prompt => new PromptSource(prompt.Id, $"consask: {prompt.Title}", () => prompt.Text, string.Empty)),
        new PromptSource(AskHookQuestion.PromptId, "The ask hook (a question put to the other models)", () => RolePrompts.ShippedDefaultFor(AskHookQuestion.PromptId), NoTestProvesItYet),
        new PromptSource(ScoutPrompt.PromptId, "The scout", () => PromptTemplate.Embedded(ScoutPrompt.PromptResource), string.Empty),
        new PromptSource(JudgePrompt.PromptId, "The judge", () => PromptTemplate.Embedded(JudgePrompt.PromptResource), string.Empty),
        new PromptSource("ba", "The BA", () => PromptTemplate.Embedded(BaPrompt.PromptResource), TheTemplateIsReadAlone),
        .. CoderVendors.Shipped.Implemented.Where(vendor => vendor.PromptId.Length > 0).Select(vendor =>
            new PromptSource(vendor.PromptId, $"The coder ({vendor.Id})", () => PromptTemplate.Embedded(vendor.PromptResource), string.Empty)),
    ];

    /// <summary>The ids a person may edit — the ids of <see cref="All"/> with no reason. The list the resolver owns (<see cref="RolePrompts.EditableIds"/>).</summary>
    public static IReadOnlyList<string> EditableIds { get; } = [.. All().Where(source => source.Editable).Select(source => source.Id)];

    private static IEnumerable<PromptSource> Reviewers() =>
        RoleCatalog.Builtin.Roles.SelectMany(role => role.Prompts.Select(choice => new PromptSource(
            choice.Id,
            $"{role.Id}: {choice.Label}",
            () => RolePrompts.ShippedDefaultFor(choice.Id),
            choice.Universal ? string.Empty : NoInvocationSelectsIt)));
}
