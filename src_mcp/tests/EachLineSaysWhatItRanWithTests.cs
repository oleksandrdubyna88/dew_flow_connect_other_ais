using System.Collections.Concurrent;
using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Each ledger line says what its launch RAN WITH — story 3.4 of <c>research/PLAN_every_round_is_counted.md</c>, the local half:
/// which CLI and which release of it, and the effort and tier as actually sent, each with its source.
/// </summary>
/// <remarks>
/// <para><b>What was wrong</b> (the plan's symptom 6). A codex row's effort is kept and never sent
/// (<c>RosterBuilder.EffortFor</c>), so every local codex launch ran at whatever <c>~/.codex/config.toml</c> said — <c>high</c>
/// on the operator's machine — and its tier came from the same file until fast mode shipped. The ledger recorded neither
/// the effort nor the tier nor the CLI, so the plan's measurement had to reconstruct them by hand.</para>
/// <para><b>What must hold.</b> A line's effort and tier are what the launch SENT, labelled <c>row</c>; a value the row set
/// and the path never sends is labelled <c>ignored</c> and is empty; a value nothing set or sent is labelled from the CLI's
/// own configuration — and reading that configuration never adds a flag to the launch. The comparison is with the argv
/// and the environment the launcher actually RECEIVED, never with the row's configured values.</para>
/// <para>Every test here steers <c>CODEX_HOME</c> or the fake CLI through the process environment, so the class runs in the
/// collection that does not run in parallel.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class EachLineSaysWhatItRanWithTests : IAsyncLifetime
{

    private static readonly string[] Steering =
        ["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_OUTFILE_TEXT", "FAKECLI_VERSION_STDOUT", "CODEX_HOME"];

    private readonly string? _codexHomeBefore = Environment.GetEnvironmentVariable("CODEX_HOME");
    private readonly TempDir _dir = TempDir.For("coai-ran-with-");
    private readonly ProcessLauncher _git = new();

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private string Repo => Made("repo");

    private string Data => Made("data");

    /// <summary>A folder under this test's own, made on first use.</summary>
    private string Made(string name) => Directory.CreateDirectory(_dir.At(name)).FullName;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync()
    {
        foreach (var name in Steering)
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        Environment.SetEnvironmentVariable("CODEX_HOME", _codexHomeBefore);
        _dir.Dispose();

        return ValueTask.CompletedTask;
    }

    /// <summary>A codex home holding <paramref name="config"/> — or none at all — made the process's for this test.</summary>
    private string CodexHome(string name, string config)
    {
        var home = Made(name);
        if (config.Length > 0)
        {
            File.WriteAllText(Path.Combine(home, "config.toml"), config);
        }

        Environment.SetEnvironmentVariable("CODEX_HOME", home);

        return home;
    }

    private PanelService Service(IProcessLauncher launcher, params ProviderSettings[] providers) => new(
        new PanelSettings
        {
            Providers = providers,
            DataDir = Data,
            ReviewerTimeout = TimeSpan.FromSeconds(30),
            RateLimitBackoff = TimeSpan.FromMilliseconds(5),
        },
        VaultKeys.None("no vault in tests"), default, launcher, Logger.None, Noticing.None);

    private IReadOnlyList<ReviewerWork> Work(params ProviderSettings[] providers) =>
        Service(new ProcessLauncher(), providers).Roster.BuildWork(
            [RoleCatalog.ArchitectureRole], string.Empty, "ctx", round: 1, stage: Stage.PlanReview, readsCheckout: false,
            codexTiers: CodexTiers.None).Reviewers;

    private static ProviderSettings Codex(string id = "codex") => new(id) { Enabled = true, Runtime = "codex" };

    private static string Text(JsonElement line, string name) =>
        line.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : "<absent>";

    /// <summary>The value of a codex <c>-c key=value</c> override on the argv, or empty.</summary>
    private static string Setting(IReadOnlyList<string> argv, string key) =>
        argv.Zip(argv.Skip(1)).Where(pair => pair.First == "-c" && pair.Second.StartsWith(key + "=", StringComparison.Ordinal))
            .Select(pair => pair.Second[(key.Length + 1)..]).FirstOrDefault() ?? string.Empty;

    private static string After(IReadOnlyList<string> argv, string flag) =>
        argv.Zip(argv.Skip(1)).Where(pair => pair.First == flag).Select(pair => pair.Second).FirstOrDefault() ?? string.Empty;

    private async Task Git(params string[] args)
    {
        var result = await _git.RunAsync(new ProcessRequest(
            "git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args], Repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
    }

    /// <summary>The real launcher, with every request it was handed kept — the argv AND the environment.</summary>
    private sealed class Recording(IProcessLauncher inner) : IProcessLauncher
    {
        private readonly ConcurrentQueue<ProcessRequest> _requests = new();

        public IEnumerable<string> VersionsAsked => _requests.Where(r => r.Arguments is ["--version"]).Select(r => r.Executable);

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            _requests.Enqueue(request);

            return inner.RunAsync(request, ct);
        }

        /// <summary>
        /// The review launch of one row and role: a codex launch by its answer file (<c>&lt;provider&gt;-&lt;role&gt;.json</c>),
        /// claude's by its <c>-p</c> — every claude launch of the round is the one claude row's.
        /// </summary>
        public ProcessRequest LaunchOf(string provider, string role) =>
            _requests.First(r => provider == "claude"
                ? r.Arguments is ["-p", ..]
                : r.Arguments.Contains("exec") && Path.GetFileName(After(r.Arguments, "-o")) == $"{provider}-{role}.json");
    }
}
