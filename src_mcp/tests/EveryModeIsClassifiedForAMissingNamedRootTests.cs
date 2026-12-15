using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Every mode of <c>coai-mcp</c> says what it does with a NAMED data folder that is missing
/// (research/PLAN_names_and_a_missing_root.md): it is a writer the dispatch refuses (<c>Program.WriterModes</c>), a mode the
/// reader test runs against a missing root, serve (<c>Program.ServeRefusal</c>), a mode whose code never reaches the data
/// directory, named below with why, or a mode with a rule of its own for it (<c>--ask-hook</c>).
/// </summary>
/// <remarks>
/// The code gate's third round: <c>WriterModes</c> is a hand-kept list, so a NEW mode that writes under the data directory
/// would run unrefused and make the folder. This makes a new <c>Startup</c> value red until somebody decides which of the
/// four it is — the server-side twin of the extension's <c>everyServerModeTheExtensionLaunches.test.ts</c>, which only sees
/// the modes the extension launches.
/// </remarks>
public sealed class EveryModeIsClassifiedForAMissingNamedRootTests
{
    /// <summary>Modes whose code never opens, reads or writes the data directory, measured by reading it — and why.</summary>
    private static readonly IReadOnlyDictionary<Program.Startup, string> NeverReachesTheDataDirectory = new Dictionary<Program.Startup, string>
    {
        [Program.Startup.AskLocal] = "a reviewer shim the server launches: reads --prompt-file, writes --out (Program.AskLocalAsync)",
        [Program.Startup.AskRemote] = "a reviewer shim the server launches: talks to a Team server, writes --out (AskRemote.cs)",
        [Program.Startup.AskApi] = "a reviewer shim the server launches: calls an endpoint, writes --out (AskApiMode.cs)",
        // When the Kimi session ownership record of PLAN_vibe_and_kimi_runtimes.md §7 lands, this shim WRITES under the data
        // directory (kimi-sessions.jsonl) and moves to Program.WriterModes.
        [Program.Startup.AskAcp] = "the Kimi ACP shim: prompt on stdin, its child runs in --cwd, the report on stdout (AskAcpMode.cs)",
        [Program.Startup.KimiClearMarker] = "deletes ONE survivor marker under the Kimi lock root and nothing else; it never opens the data directory (KimiClearMarkerMode.cs)",
        [Program.Startup.HostFacts] = "prints ONE JSON line of the host's facts from the environment, /proc and one socket's status; no home, no lock, no network, no data directory (HostFactsMode.cs)",
        [Program.Startup.SetupClients] = "finds the CLIs and writes THEIR MCP entry through their own commands; its backups, manifest and lock are under the per-user state folder (~/.local/state/coai), never the data directory (Install/SetupClientsMode.cs)",
        [Program.Startup.Install] = "the same engine as --setup-clients under the install line's name (Install/SetupClientsMode.cs)",
        [Program.Startup.AgyHook] = "the Antigravity tool-use hook: stdin to a decision on stdout (AntigravityReadOnly)",
        [Program.Startup.Normalize] = "reads --in, writes --out (NormalizeMode.cs)",
        [Program.Startup.Outline] = "reads one source file, prints its outline (OutlineMode.cs)",
        [Program.Startup.BackupRestore] = "reads a backup home and writes one NEW folder it is told to (--to, through a staging folder beside it); the data folder is only named, to refuse a target that overlaps it, and a machine with none yet is the use (BackupRestoreMode.cs)",
        [Program.Startup.Help] = "prints the usage text",
        [Program.Startup.Usage] = "an unknown argument: prints why and exits 64",
    };

    /// <summary>
    /// Modes that reach the data directory and have a rule of their own for a missing named root — and say it. <c>--ask-hook</c> must exit 0 with an empty stdout for EVERY fault
    /// (epoch 4 E1 SPEC B), so the writers' refusal (74) is wrong for it; <c>TheAskHookModeTests</c> runs the real binary against a missing root and holds the rule.
    /// </summary>
    private static readonly IReadOnlyDictionary<Program.Startup, string> HasItsOwnRule = new Dictionary<Program.Startup, string>
    {
        [Program.Startup.AskHook] = "fails open: a missing named data root prints nothing and exits 0, and makes no folder (Hooks/AskHookMode.cs; TheAskHookModeTests names --ask-hook)",
    };

    /// <summary>The flags the reader test runs against a missing root, read from its source — every literal it passes.</summary>
    private static IReadOnlySet<Program.Startup> HeldByTheReaderTest()
    {
        var source = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "tests", "AReaderModeNeverMakesTheDataDirectoryTests.cs"));

        return Regex.Matches(source, "\"(--[a-z-]+)\"").Select(match => Program.Classify([match.Groups[1].Value])).ToHashSet();
    }

    [Fact]
    public void EveryMode_IsAWriter_AReaderTheTestRuns_Serve_OrNamedHereWithWhy()
    {
        var readers = HeldByTheReaderTest();
        var unclassified = Enum.GetValues<Program.Startup>()
            .Where(mode => !Program.WriterModes.Contains(mode)
                && !readers.Contains(mode)
                && mode != Program.Startup.Serve
                && !NeverReachesTheDataDirectory.ContainsKey(mode)
                && !HasItsOwnRule.ContainsKey(mode))
            .ToList();

        unclassified.Should().BeEmpty(
            "a mode that is neither refused as a writer, nor run by the reader test against a missing root, nor serve, nor "
            + "named here with why, could make a missing named data folder unseen — classify it");
    }

    [Fact]
    public void NoMode_IsBothAWriterAndAReaderOrNamedAsNeverReachingIt()
    {
        var readers = HeldByTheReaderTest();

        Program.WriterModes.Where(mode => readers.Contains(mode) || NeverReachesTheDataDirectory.ContainsKey(mode) || HasItsOwnRule.ContainsKey(mode))
            .Should().BeEmpty("a writer the dispatch refuses cannot also be a mode that makes nothing");
    }
}
