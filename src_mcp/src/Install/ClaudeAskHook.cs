using CoaiMcp.Hooks;

namespace CoaiMcp.Install;

/// <summary>
/// The hook that lets the consultants answer a question of Claude Code (epoch 4 E1 s4 t1): ONE group in <c>hooks.PreToolUse</c> of <c>settings.json</c> — matcher <c>AskUserQuestion</c>,
/// <c>{type:"command", command:&lt;coai-mcp&gt;, args:["--ask-hook", …the data folder], timeout:120}</c> — spliced by the code of <see cref="ClaudeSettingsHook"/>, like the SessionStart handler.
/// </summary>
/// <remarks>
/// <para><b>It is planned only when the capability record says <c>measured</c></b> (<see cref="AskHookCapability"/>, <c>claude.askHook</c> of <c>shared/install-clients.json</c>): the spike of story 1 showed that the answer
/// skips the widget AND that an empty output, a timeout and a failure still show it in every supported permission mode. With a record that says <c>failed</c>, or none, the target is reported as <c>skipped</c> with that
/// reason and nothing is written. The Claude Code version is history: nothing here reads it (ledger entry 1.8). A removal does not look at the record: it takes our group out whatever the record says now.</para>
/// <para><b>Our group only.</b> A group of <c>PreToolUse</c> that is not ours — another matcher, another command, a guard of the person — is byte for byte as it was: it is never read for its content, never reordered, never
/// removed. Ours is the handler whose command is <c>coai-mcp</c> and whose first argument is <c>--ask-hook</c>. server.md section 17.5 (as epoch 4 E1 decided it, SPEC F).</para>
/// <para><b>It names the data folder</b> (issue #1206): Claude Code starts a hook without the environment of the MCP entry, so a chosen folder is written after <c>--ask-hook</c> (<see cref="DataFolder"/>). A handler of ours with
/// other arguments is not current, and the next run replaces them: that is how an older handler, and a folder that moved, are brought up to date.</para>
/// </remarks>
internal sealed class ClaudeAskHook(DataFolder? folder = null) : ClaudeSettingsHook
{
    /// <summary>The hook timeout of Claude Code, in seconds (SPEC B: the internal deadline of the mode is 105 s, this minus 15).</summary>
    internal const int TimeoutSeconds = 120;

    internal const string MatcherText = "AskUserQuestion";

    internal static readonly IReadOnlyList<string> HookArgs = ["--ask-hook"];

    public override string Kind => "ask-hook";

    protected override string EventName => "PreToolUse";

    protected override string? Matcher => MatcherText;

    protected override IReadOnlyList<string> Args { get; } = [.. HookArgs, .. folder?.Args ?? []];

    protected override int Timeout => TimeoutSeconds;

    /// <summary>The sentence of a target that is not planned because the capability is not measured, or empty when it may be planned.</summary>
    internal static string SkipReason(AskHookCapability? capability, bool groupInFile = false) =>
        capability is { IsMeasured: true }
            ? string.Empty
            : $"skipped: the capability record claude.askHook is {capability?.Status ?? AskHookCapability.Missing} (shared/install-clients.json); the hook is written only when the spike measured that the answer skips the widget and that an empty output, a timeout and a failure still show it in every permission mode (server.md section 17.5){(groupInFile ? "; OUR GROUP IS STILL IN settings.json from an earlier install: this run leaves it as it is, and --remove takes it out" : string.Empty)}";
}
