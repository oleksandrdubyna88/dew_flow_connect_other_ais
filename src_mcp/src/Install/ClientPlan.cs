using CoaiMcp.Hooks;

namespace CoaiMcp.Install;

/// <summary>What the run is for: bring the entries to the binary, or take ours away.</summary>
internal enum Wanted
{
    Install,
    Remove,
}

/// <summary>What the planner needs besides the file texts — all of it injected, so a scenario is a unit test.</summary>
/// <param name="Wanted">Install or remove.</param>
/// <param name="Binary">The path to register.</param>
/// <param name="BinaryExplicit">Whether the person named it (<c>--binary</c>) — then it is registered over another live one; otherwise another live <c>coai-mcp</c> is left standing.</param>
/// <param name="IsWindows">Whether this side is Windows: a path with a character <c>cmd.exe</c> reads as an operator is refused there.</param>
/// <param name="Exists">Whether a file is on this side's disk — how a registered binary is told missing.</param>
/// <param name="InClaudeSession">Whether the installer runs inside a Claude Code session, where the claude CLI refuses to read a server definition from stdin — so its MCP target cannot add or update, and says so before any lock or backup.</param>
/// <param name="AskHook">The capability record of the AskUserQuestion hook (<c>claude.askHook</c>); none reads as missing. Only an INSTALL looks at it, and only for <see cref="ClaudeAskHook"/>: a target that is not <c>measured</c> is skipped with the reason.</param>
internal sealed record PlanInputs(Wanted Wanted, string Binary, bool BinaryExplicit, bool IsWindows, Func<string, bool> Exists, bool InClaudeSession = false, AskHookCapability? AskHook = null);

/// <summary>
/// The decisions of the installer — PURE: file texts and found CLIs and flags in, one <see cref="PlannedTarget"/> per target out (v2 E3.S6 t2; most of the scenarios are unit tests of this class).
/// </summary>
internal static class ClientPlan
{
    /// <summary>The characters <c>cmd.exe</c> reads as operators — a <c>.cmd</c> shim re-parses its arguments, so a path holding one is refused, not quoted.</summary>
    private static readonly char[] CmdOperators = ['&', '%', '^', '|', '<', '>', '\r', '\n'];

    /// <summary>The target of <paramref name="target"/> for an install or a removal, from what its file holds.</summary>
    internal static PlannedTarget Plan(IInstallTarget target, InstallHost host, ConfigRead read, PlanInputs inputs, McpEntry? interrupted)
    {
        if (inputs.Wanted == Wanted.Install && target is ClaudeAskHook && ClaudeAskHook.SkipReason(inputs.AskHook, read is ConfigRead.Found { Entry: not null }) is { Length: > 0 } skipped)
        {
            return PlannedTarget.Nothing(target.Cli, target.Kind, target.FileOf(host), skipped);
        }

        if (target is ClaudeMod && host.IsWindows)
        {
            return PlannedTarget.Nothing(target.Cli, target.Kind, target.FileOf(host), ClaudeMod.WindowsSkip);
        }

        var file = target.FileOf(host);
        if (read is not ConfigRead.Found found)
        {
            return PlannedTarget.Refused(target.Cli, target.Kind, file, $"{file} cannot be changed: {((ConfigRead.Unreadable)read).Reason}");
        }

        // A retired target is only ever taken away: an install (an update) removes what an older coai wrote there, exactly as --remove does.
        var wanted = target.Retired ? Wanted.Remove : inputs.Wanted;
        if (!target.FollowsBinary)
        {
            return Unbound(target, file, found, wanted);
        }

        return wanted == Wanted.Remove
            ? Removal(target, file, found)
            : Install(target, file, found, inputs, interrupted);
    }

    /// <summary>A target whose text does not name the binary (the instruction line): added when missing, replaced when its wording is old, removed on request — never judged by the registered path.</summary>
    private static PlannedTarget Unbound(IInstallTarget target, string file, ConfigRead.Found found, Wanted wanted)
    {
        if (wanted == Wanted.Remove)
        {
            return found.Entry is null
                ? PlannedTarget.Nothing(target.Cli, target.Kind, file, "no coai block")
                : new PlannedTarget(target.Cli, target.Kind, file, PlanAction.Remove, target.Via(PlanAction.Remove), found.Entry, null, [], "our block is removed");
        }

        var wantedEntry = target.NewEntry(string.Empty);

        return found.Entry is null
            ? new PlannedTarget(target.Cli, target.Kind, file, PlanAction.Add, target.Via(PlanAction.Add), null, wantedEntry, [], "no coai block yet")
            : wantedEntry.Same(found.Entry)
                ? PlannedTarget.Nothing(target.Cli, target.Kind, file, "already says this")
                : new PlannedTarget(target.Cli, target.Kind, file, PlanAction.Update, target.Via(PlanAction.Update), found.Entry, wantedEntry, [], "the block's wording is old; it is replaced");
    }

    private static PlannedTarget Removal(IInstallTarget target, string file, ConfigRead.Found found) => found.Entry switch
    {
        null => PlannedTarget.Nothing(target.Cli, target.Kind, file, "no coai entry", found.ShadowedBy),
        { IsOurs: false } => PlannedTarget.Nothing(target.Cli, target.Kind, file, $"an entry named coai that starts '{found.Entry.FileName}' is not ours and is left alone", found.ShadowedBy),
        var ours => new PlannedTarget(target.Cli, target.Kind, file, PlanAction.Remove, target.Via(PlanAction.Remove), ours, null, found.ShadowedBy, "our entry is removed"),
    };

    private static PlannedTarget Install(IInstallTarget target, string file, ConfigRead.Found found, PlanInputs inputs, McpEntry? interrupted)
    {
        if (found.Entry is { IsOurs: false } foreign)
        {
            return PlannedTarget.Refused(target.Cli, target.Kind, file, $"an entry named coai already starts '{(foreign.FileName.Length > 0 ? foreign.FileName : "something that is not coai-mcp")}', not coai-mcp — it is not ours to replace", found.ShadowedBy);
        }

        if (found.Entry is { } ours && SamePath(ours.Command, inputs.Binary, inputs.IsWindows) && target.IsCurrent(ours))
        {
            return PlannedTarget.Nothing(target.Cli, target.Kind, file, "already registered at this path", found.ShadowedBy);
        }

        if (inputs.IsWindows && inputs.Binary.IndexOfAny(CmdOperators) >= 0)
        {
            return PlannedTarget.Refused(target.Cli, target.Kind, file, $"the binary path holds a character cmd.exe reads as an operator (one of & % ^ | < >): {inputs.Binary}", found.ShadowedBy);
        }

        if (inputs.InClaudeSession && target is ClaudeMcp)
        {
            return PlannedTarget.Refused(target.Cli, target.Kind, file, ClaudeMcp.SessionRefusal, found.ShadowedBy);
        }

        return NoSecretOnACommandLine(found.Entry is null ? Added(target, file, found, inputs, interrupted) : Moved(target, file, found, found.Entry, inputs), target);
    }

    /// <summary>
    /// Codex takes an environment value only as an argument of <c>codex mcp add</c>, so a plan that would pass an entry's env on is REFUSED when that env holds a key that is not known to be non-secret
    /// (<see cref="CodexMcp.NonSecretEnv"/>) — at plan time, before any lock or backup, and with the key's name only.
    /// </summary>
    private static PlannedTarget NoSecretOnACommandLine(PlannedTarget plan, IInstallTarget target) =>
        target is CodexMcp && plan.Action.Changes() && CodexMcp.EnvRefusal(plan.After) is { Length: > 0 } refusal
            ? PlannedTarget.Refused(plan.Client, plan.Kind, plan.File, refusal, plan.ShadowedBy)
            : plan;

    private static PlannedTarget Added(IInstallTarget target, string file, ConfigRead.Found found, PlanInputs inputs, McpEntry? interrupted)
    {
        var after = interrupted is null ? target.NewEntry(inputs.Binary) : target.WithCommand(interrupted, inputs.Binary);
        if (inputs.IsWindows && target is CodexMcp && after.Env.Values.Any(value => value.IndexOfAny(CmdOperators) >= 0))
        {
            return PlannedTarget.Refused(target.Cli, target.Kind, file, "the data folder holds a character cmd.exe reads as an operator (one of & % ^ | < >), and `codex mcp add` takes it on its command line; add the entry by hand", found.ShadowedBy);
        }

        return new PlannedTarget(
            target.Cli, target.Kind, file, PlanAction.Add, target.Via(PlanAction.Add), null, after, found.ShadowedBy,
            interrupted is null ? "no coai entry yet" : "an update was interrupted after the old entry was removed; it is finished with the old environment");
    }

    private static PlannedTarget Moved(IInstallTarget target, string file, ConfigRead.Found found, McpEntry registered, PlanInputs inputs)
    {
        if (LeavesAnotherStanding(target, registered, inputs))
        {
            return registered.Args.Contains("stopped-run") ? FinishedForTheOther(target, file, found, registered) : PlannedTarget.Nothing(
                target.Cli, target.Kind, file,
                $"another coai-mcp is registered and present ({registered.Command}); it is left standing — name this one with --binary to move it",
                [.. found.ShadowedBy, $"registered:{registered.Command}"]);
        }

        var reason = SamePath(registered.Command, inputs.Binary, inputs.IsWindows)
            ? "this binary is registered, but what it registered is not current (old files, a partial registration or a stopped run); it is brought up to date"
            : "the registered binary is not this one; the command is replaced and its environment and arguments are kept";

        return new PlannedTarget(
            target.Cli, target.Kind, file, PlanAction.Update, target.Via(PlanAction.Update), registered, target.WithCommand(registered, inputs.Binary), found.ShadowedBy, reason);
    }

    /// <summary>
    /// A stopped run of the mod beside ANOTHER live coai-mcp that is registered: the run is put right (its record is read and the folders are put back or finished), and that other binary stays registered — what it registered is
    /// written again with this binary's files. Without this the plan would be "nothing", the apply would never run, and the mod folder could stay moved aside.
    /// </summary>
    private static PlannedTarget FinishedForTheOther(IInstallTarget target, string file, ConfigRead.Found found, McpEntry registered) => new(
        target.Cli, target.Kind, file, PlanAction.Update, target.Via(PlanAction.Update), registered, target.WithCommand(registered, registered.Command), found.ShadowedBy,
        $"a stopped run of the mod is put right; the other coai-mcp that is registered ({registered.Command}) stays registered — name this one with --binary to move it");

    /// <summary>
    /// Whether ANOTHER live coai-mcp is registered and is left standing: an entry that names a binary (a mod entry with no path names none: <see cref="ClaudeMod.NamesNoBinary"/>), and that binary is another live one. The SAME
    /// path that is not current (a mod whose files are old, a run that was stopped) is this binary's own to bring up to date (E3S-4).
    /// </summary>
    private static bool LeavesAnotherStanding(IInstallTarget target, McpEntry registered, PlanInputs inputs) =>
        !ClaudeMod.NamesNoBinary(target, registered) && IsAnotherLiveBinary(registered.Command, inputs);

    /// <summary>Not this path, not named with <c>--binary</c>, present on the disk, and not an older place of this one.</summary>
    private static bool IsAnotherLiveBinary(string registered, PlanInputs inputs) =>
        !SamePath(registered, inputs.Binary, inputs.IsWindows) && !inputs.BinaryExplicit && inputs.Exists(registered) && !InSameVersionsFolder(registered, inputs.Binary);

    /// <summary>The restore of <paramref name="target"/>: the file's entry goes back to <paramref name="before"/>, but only when it is still what the install wrote (<paramref name="after"/>).</summary>
    internal static PlannedTarget Restore(IInstallTarget target, InstallHost host, ConfigRead read, McpEntry? before, McpEntry? after, bool inClaudeSession = false, AskHookCapability? askHook = null)
    {
        var file = target.FileOf(host);
        if (target.Retired && before is not null)
        {
            return PlannedTarget.Nothing(target.Cli, target.Kind, file, "this target is retired: coai no longer writes it, so a restore does not put it back");
        }

        if (target is ClaudeAskHook && before is not null && ClaudeAskHook.SkipReason(askHook) is { Length: > 0 } notMeasured)
        {
            return PlannedTarget.Nothing(target.Cli, target.Kind, file, notMeasured + "; a restore would write our group, so it is not put back");
        }

        if (target is ClaudeMod && host.IsWindows)
        {
            return PlannedTarget.Nothing(target.Cli, target.Kind, file, ClaudeMod.WindowsSkip);
        }

        if (read is not ConfigRead.Found found)
        {
            return PlannedTarget.Refused(target.Cli, target.Kind, file, $"{file} cannot be changed: {((ConfigRead.Unreadable)read).Reason}");
        }

        // The mod's saved entry carries marks of the disk as it was: a restore writes back that path with the current files, takes ours out when the mod was not listed, or does nothing when it was listed with no path.
        if (target is ClaudeMod && before is not null)
        {
            var kind = ClaudeMod.RestoreOf(before);
            if (kind == ClaudeMod.RestoreKind.NoPath)
            {
                return PlannedTarget.Nothing(target.Cli, target.Kind, file, ClaudeMod.NoPathToRestore, found.ShadowedBy);
            }

            before = kind == ClaudeMod.RestoreKind.Removal ? null : new McpEntry(before.Command, [], before.Env);
        }

        var live = target is ClaudeMod ? ClaudeMod.WithoutRunMarks(found.Entry) : found.Entry;
        if (before is null ? live is null : before.Same(live))
        {
            return PlannedTarget.Nothing(target.Cli, target.Kind, file, "already as it was before the install", found.ShadowedBy);
        }

        if (inClaudeSession && target is ClaudeMcp && before is not null)
        {
            return PlannedTarget.Refused(target.Cli, target.Kind, file, ClaudeMcp.SessionRefusal, found.ShadowedBy);
        }

        return (after is null ? live is null : after.Same(live))
            ? NoSecretOnACommandLine(new PlannedTarget(target.Cli, target.Kind, file, PlanAction.Restore, target.Via(PlanAction.Restore), found.Entry, before, found.ShadowedBy, "the entry goes back to what it was before the install"), target)
            : PlannedTarget.Refused(target.Cli, target.Kind, file, $"{file} no longer holds what the install wrote, so it is not put back over a later change", found.ShadowedBy);
    }

    /// <summary>agy's one target: answered <c>unmeasured</c>, with the file it would be.</summary>
    internal static PlannedTarget Unmeasured(IInstallTarget target, InstallHost host) =>
        PlannedTarget.Nothing(target.Cli, target.Kind, target.FileOf(host), AgyMcp.Unmeasured);

    private static bool SamePath(string registered, string binary, bool isWindows) =>
        registered.Equals(binary, isWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>
    /// Both paths are <c>…/versions/&lt;v&gt;/coai-mcp</c> under the same folder — one binary's older and newer places, so the newer replaces the older
    /// (<c>versions/&lt;v&gt;</c> disappears after two updates, which is why the stable path is what is registered).
    /// </summary>
    internal static bool InSameVersionsFolder(string a, string b)
    {
        static string? Root(string path)
        {
            var parts = path.Replace('\\', '/').Split('/');

            return parts.Length >= 3 && parts[^3] == "versions" ? string.Join('/', parts[..^3]) : null;
        }

        return Root(a) is { } rootA && Root(b) is { } rootB && rootA.Equals(rootB, StringComparison.OrdinalIgnoreCase);
    }
}
