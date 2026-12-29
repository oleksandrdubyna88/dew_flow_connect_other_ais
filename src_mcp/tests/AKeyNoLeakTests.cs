using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server.Keys;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s7 t6, the part that covers t1, t2 and t4 — a key put in the pool is in no argv, log line, notice, answer, metadata file or exception text; the one file that holds it is its own <c>.key</c> (K1, K2, K3 and the
/// store-level half of K13 of KEY_POOL_SPEC.md section 10; the launch half of K13, K14 and K16 need the wiring of t5). The structural scans each have a companion that proves the scan matches something.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
[Collection("key-process-environment")]
public sealed partial class AKeyNoLeakTests
{
    // ---------- the canary through the real one-shot ----------

    [Fact]
    public void K13_TheCanary_IsInOneFileOnly_ItsOwnKeyFile_AfterEveryVerbAndEveryOutcome()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "this key pool test sets Unix file modes, which Windows has none of; the pool runs on Linux, macOS and WSL");

        using var data = TempDir.For("coai-keycanary-");
        var canary = KeyWorld.Token("canary");
        var id = KeyWorld.IdOf(canary);
        var seen = new StringBuilder();
        var argv = new List<string>();

        void Real(string stdin, params string[] args) => RealRun(record: true, stdin, args);

        void Attack(string stdin, params string[] args) => RealRun(record: false, stdin, args);

        void RealRun(bool record, string stdin, string[] args)
        {
            if (record)
            {
                argv.AddRange(args);
            }

            var run = KeysBinary.Run(data.Path, stdin, args);
            seen.AppendLine(run.Out).AppendLine(run.Err);
        }

        Real(canary + "\n", "--keys", "add", "--label", "canary key", "--json");
        Real(canary + "\n", "--keys", "add", "--label", "again");
        Real(string.Empty, "--keys", "list");
        Real(string.Empty, "--keys", "list", "--json");
        Real(string.Empty, "--keys", "relabel", "--id", id, "--label", "renamed");
        Real(string.Empty, "--keys", "disable", "--id", id);
        Real(string.Empty, "--keys", "enable", "--id", id);
        Real(string.Empty, "--keys", "scan", "--path", data.Path, "--json");
        Real(string.Empty, "--keys", "sync", "--json");
        Real($"{{\"label\":\"x\",\"token\":\"{canary}\"}}\n", "--keys", "import", "--json");
        Attack(canary + "\n", "--keys", "add", "--label", canary[..20]);
        Attack(canary + "\n", "--keys", "add", "--label", "x", "--token", canary);

        var notices = new List<ServerNotice>();
        var clock = new KeyClock(new DateTimeOffset(2026, 11, 24, 8, 0, 0, TimeSpan.Zero));
        var pool = new KeyPool(new KeyStoreAccess(data.Path, clock, notices.Add));
        var picked = pool.Pick().Should().BeOfType<PickResult.Picked>().Subject;
        seen.AppendLine(picked.ToString()).AppendLine(picked.Secret.ToString());
        seen.AppendLine(pool.Record(id, new KeyLaunchReport(KeyLaunchEnd.Limit, $"limit reached for {canary}, resets in 1h")).Value!.ToString());
        seen.AppendLine(pool.Record(id, new KeyLaunchReport(KeyLaunchEnd.AuthRefused, canary)).Value!.ToString());
        seen.AppendLine(pool.Record(id, new KeyLaunchReport(KeyLaunchEnd.Exposed)).Value!.ToString());
        seen.AppendLine(pool.Resume(id).ToString());
        clock.Advance(TimeSpan.FromHours(3));
        seen.AppendLine(pool.Pick().ToString());
        foreach (var notice in notices)
        {
            seen.AppendLine(ServerNoticeLine.Of(notice));
        }

        notices.Should().NotBeEmpty("the run reached the dead and exposed notices");
        argv.Should().NotContain(canary, "no mode takes the text on the command line; the runs that tried it (a label, a flag) were refused and said nothing of it");
        seen.ToString().Should().NotContain(KeyWorld.Sentinel, "no answer, sentence, notice or printed record holds any part of the key");
        var rest = Directory.GetFiles(data.Path, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".key", StringComparison.Ordinal)).Select(File.ReadAllText);
        string.Join('\n', rest).Should().NotContain(KeyWorld.Sentinel, "no metadata, cursor or lock file holds any part of the key");

        // The companion: the same search, run over the same folder, does see the canary where it is.
        var hits = KeyScanner.Walk(data.Path, [new ClaudeKeySecret(id, canary)], excluded: string.Empty);
        hits.Hits.Select(hit => hit.Path).Should().Equal(Path.Combine(data.Path, "keys", "claude", id + ".key"));
        File.GetUnixFileMode(Path.Combine(data.Path, "keys", "claude", id + ".key")).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [Fact]
    public void K13_TheLogsOfAStartThatSyncsASourceOfKeys_HoldCountsAndRules_NeverAValue()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "this key pool test sets Unix file modes, which Windows has none of; the pool runs on Linux, macOS and WSL");

        using var world = new KeyWorld();
        var said = new List<string>();
        var log = new Serilog.LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(new Said(said)).CreateLogger();
        var file = Path.Combine(world.DataDir, "keys.env");
        File.WriteAllText(file, $"COAI_CLAUDE_KEY_good={KeyWorld.Token("a")}\nCOAI_CLAUDE_KEY_BAD LABEL={KeyWorld.Token("b")}\nnonsense {KeyWorld.Token("c")}\n");
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        KeyStartup.Sync(world.DataDir, name => name == "COAI_CLAUDE_KEYS_FILE" ? file : null, log);
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
        KeyStartup.Sync(world.DataDir, name => name == "COAI_CLAUDE_KEYS_FILE" ? file : null, log);

        said.Should().NotBeEmpty();
        string.Join('\n', said).Should().NotContain(KeyWorld.Sentinel);
        string.Join('\n', said).Should().Contain("was not taken").And.Contain("readable by group or other");
    }

    [Fact]
    public void K2_EveryRefusalOfTheShapeCheck_NamesTheRuleAndTheLength_AndNoCharacterOfTheInput()
    {
        var inputs = new[]
        {
            string.Concat("sk-ant-api03-", KeyWorld.Sentinel, new string('q', 50)),
            string.Concat("sk-ant-", "oat01-", KeyWorld.Sentinel, " ", new string('q', 50)),
            string.Concat("sk-ant-", "oat01-", KeyWorld.Sentinel),
            string.Concat("zz-", KeyWorld.Sentinel, new string('q', 50)),
            string.Concat("sk-ant-", "oat01-", KeyWorld.Sentinel, new string('q', 600)),
        };

        foreach (var input in inputs)
        {
            var refusal = KeyShape.Refusal(input);

            refusal.Should().NotBeEmpty();
            refusal.Should().NotContain(KeyWorld.Sentinel).And.NotContain("qqq");
        }
    }

    // ---------- structural scans, each with its companion ----------

    private static IEnumerable<(string File, string Text)> ProductionSources()
    {
        var root = Path.Combine(RepoPaths.Root(), "src_mcp");

        return new[] { "src", "core", "runners", "service_defaults", "storage" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(path => (path, File.ReadAllText(path)));
    }

    [GeneratedRegex(@"\.Reveal\(\s*\)")]
    private static partial Regex RevealCall();

    [GeneratedRegex(@"\.ReadSecret\(")]
    private static partial Regex ReadSecretCall();

    [GeneratedRegex(@"\b(log\w*|Log\w*|logger|Console\s*\.\s*\w+|Note|WriteLine|Warning|Information|Error|Debug|Verbose|Fatal)\b[^;]*?(\bClaudeKeySecret\b|\bReveal\s*\(|\bTokenText\b|\bsecret\b)", RegexOptions.IgnoreCase)]
    private static partial Regex LoggedSecret();

    /// <summary>The files of <paramref name="sources"/> that call the member <paramref name="call"/> matches, with the number of call sites.</summary>
    private static List<(string File, int Sites)> Callers(IEnumerable<(string File, string Text)> sources, Regex call) =>
        [.. sources.Select(source => (source.File, Sites: call.Matches(source.Text).Count)).Where(source => source.Sites > 0)];

    [GeneratedRegex(@"sk-ant-(oat|api)\d{0,3}-[A-Za-z0-9_-]{8,}")]
    private static partial Regex TokenShape();

    private sealed class Said(List<string> lines) : Serilog.Core.ILogEventSink
    {
        public void Emit(Serilog.Events.LogEvent logEvent) => lines.Add(logEvent.RenderMessage() + (logEvent.Exception is { } fault ? " :: " + fault.GetType().Name : string.Empty));
    }
}
