namespace CoaiMcp.Hooks;

/// <summary>
/// What the real-session spike of story 1 found, as the shipped record <c>claude.askHook</c> of <c>shared/install-clients.json</c> says it (epoch 4 E1 SPEC A and F).
/// </summary>
/// <remarks>
/// <para>This is the ONE place that names the permission modes the hook may answer in and the join text of a multiSelect answer. The values come from the record inside
/// the binary (<see cref="AskHookCapability"/>), never from code: a new measure changes the JSON, not this file.</para>
/// <para>The Claude Code version gates nothing here (ledger entry 1.8): the hook checks the SHAPE of its input at run time. A record that is not <c>measured</c> turns the hook
/// off: <see cref="AnswerModes"/> is empty, so every call prints nothing and the person gets the widget.</para>
/// </remarks>
internal static class AskHookSpikeFacts
{
    private static readonly AskHookCapability Record = AskHookCapability.FromBinary();

    /// <summary>The whole record, for the installer: it plans the hook target only when <see cref="AskHookCapability.IsMeasured"/> (s4 t1).</summary>
    internal static AskHookCapability Capability => Record;

    /// <summary><c>measured</c>, <c>failed</c> or <c>missing</c>. The installer plans the hook target only for <c>measured</c> (s4 t1).</summary>
    public static string Status => Record.Status;

    /// <summary>
    /// The permission modes in which the hook may answer: the modes that fail open AND answer in the measure (SPEC A). Empty when the record is not <c>measured</c>.
    /// </summary>
    public static IReadOnlyList<string> AnswerModes => Record.AnswerModes;

    /// <summary>
    /// The text that joins the labels of a <c>multiSelect</c> answer (M1: a comma and one space), or <c>null</c> = NOT MEASURED. While it is <c>null</c> the hook REFUSES every call that
    /// holds a <c>multiSelect</c> question (prints nothing, the person gets the widget): a join text that Claude Code does not read as several labels is a wrong answers map, and a wrong map
    /// hides the widget (security verify E1S-3). A label that holds the text is refused for a multiSelect question, so the string can always be split back into the labels.
    /// </summary>
    public static string? MultiSelectSeparator => Record.MultiSelectSeparator;
}
