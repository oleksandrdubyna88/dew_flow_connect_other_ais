namespace CoaiMcp.Hooks;

/// <summary>
/// What the hook knows from the spike of 2026-11-23 and not from a record yet (epoch 4 E1 SPEC A and F).
/// </summary>
/// <remarks>
/// <para>Story 1 (the spike on a real session) is not done. Until it is, these values are the SPEC's defaults. Story 1 will
/// replace them with the shipped record <c>claude.askHook</c> in <c>shared/install-clients.json</c>; then this is the ONE
/// place to change. No other file names a permission mode or the multiSelect format.</para>
/// <para>The Claude Code version gates nothing here (ledger entry 1.8): the hook checks the SHAPE of its input at run time.</para>
/// </remarks>
internal static class AskHookSpikeFacts
{
    /// <summary>
    /// The permission modes in which the hook may answer. The spike measured <c>auto</c> only; <c>default</c>, <c>plan</c> and
    /// <c>acceptEdits</c> are open until story 1 (SPEC A: a mode is listed only when it answers AND fails open).
    /// </summary>
    public static readonly IReadOnlyList<string> AnswerModes = ["auto"];

    /// <summary>
    /// The text that joins the labels of a <c>multiSelect</c> answer, or <c>null</c> = NOT MEASURED. OPEN until story 1 (measurement M1).
    /// While it is <c>null</c> the hook REFUSES every call that holds a <c>multiSelect</c> question (prints nothing, the person gets the widget):
    /// a join text that Claude Code does not read as several labels is a wrong answers map, and a wrong map hides the widget (security verify E1S-3).
    /// When story 1 records the format, this is the ONE place that gets its value. A label that holds the text is refused for a multiSelect
    /// question, so the string can always be split back into the labels.
    /// </summary>
    public static readonly string? MultiSelectSeparator = null;
}
