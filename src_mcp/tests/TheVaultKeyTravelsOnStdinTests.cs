using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The vault's config key reaches <c>creds</c> on STDIN — never in its command line, which every
/// user inside WSL and every process of the same user on Windows can read
/// (research/PLAN_creds_config_key_on_stdin.md).
/// </summary>
/// <remarks>
/// <para>Driven against the real fake CLI, which records each launch's argv and stdin
/// (<c>FAKECLI_RECORD_DIR</c>) and answers a bare <c>--help</c> without recording it. So a record
/// is exactly a launch that could have carried the key.</para>
/// <para>Every key here is a fake value; none was ever minted by a vault.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheVaultKeyTravelsOnStdinTests : IDisposable
{
    private const string FakeKey = "cfgk_FAKEFAKEFAKEFAKEFAKEFAKEFAKE";

    private const string NewHelp = "creds — …\n  creds config -   …\n  (config-key-stdin)\n";

    private const string OldHelp = "creds — …\n  creds config <key>                 print one config file (for an app at startup)\n";

    private readonly string _records = Path.Combine(TempDir.Root, "coai-vault-stdin-" + Guid.NewGuid().ToString("N"));

    private static string FakeCliExe => Path.Combine(
        AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public TheVaultKeyTravelsOnStdinTests()
    {
        FakeCliSteering.Reset();
        Directory.CreateDirectory(_records);
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", """{"grok": "sk-fake"}""");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", _records);
        Environment.SetEnvironmentVariable("FAKECLI_HELP_STDOUT", NewHelp);
    }

    public void Dispose()
    {
        FakeCliSteering.Reset();
        Directory.Delete(_records, recursive: true);
    }

    /// <summary>Each recorded launch: its argv, then its stdin as the last field.</summary>
    private List<string[]> Launches() =>
        [.. Directory.EnumerateFiles(_records, "*.argv").Select(path => LaunchRecords.Read(path).Split('\0'))];

    private static Task<VaultKeys> Read(KeyVault vault) =>
        vault.ReadFromConfigurationAsync(VaultConfiguration.Holding(FakeKey), TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_current_CLI_is_started_with_a_dash_and_given_the_key_on_stdin()
    {
        var keys = await Read(new KeyVault(new ProcessLauncher(), FakeCliExe));

        keys.Available.Should().BeTrue();
        keys.Keys["grok"].Should().Be("sk-fake");
        var launch = Launches().Should().ContainSingle("the probe is not a read, and there is exactly one read").Subject;
        launch[..^1].Should().Equal("config", "-");
        launch[^1].Should().Be(FakeKey + "\n");
    }

    [Fact]
    public async Task An_old_CLI_is_refused_and_never_given_the_key_in_any_form()
    {
        // The one fallback this must never take: an old creds reads the key only from argv.
        Environment.SetEnvironmentVariable("FAKECLI_HELP_STDOUT", OldHelp);

        var keys = await Read(new KeyVault(new ProcessLauncher(), FakeCliExe));

        keys.Available.Should().BeFalse();
        keys.Unavailability.Should().Contain("update the creds CLI").And.Contain(KeyVault.StdinMarker);
        Launches().Should().BeEmpty("nothing but the --help probe was started");
    }

    [Fact]
    public async Task No_sentence_on_any_path_carries_the_key()
    {
        // Positive control first: the sweep must see a planted copy, or an empty result proves nothing.
        Carries(["a sentence with " + FakeKey], FakeKey).Should().BeTrue();

        var sentences = new List<string>();
        foreach (var (help, exit, sleep, stdout, cliExit, expected) in new (string, string?, string?, string, string, string)[]
        {
            (OldHelp, null, null, "{}", "0", "update the creds CLI"),
            (NewHelp, "3", null, "{}", "0", "--help exited 3"),
            (NewHelp, null, "20000", "{}", "0", "did not answer --help"),
            (NewHelp, null, null, "{}", "92", "refused (exit 92)"),
            (NewHelp, null, null, "not json", "0", "not valid JSON"),
        })
        {
            Environment.SetEnvironmentVariable("FAKECLI_HELP_STDOUT", help);
            Environment.SetEnvironmentVariable("FAKECLI_HELP_EXIT", exit);
            Environment.SetEnvironmentVariable("FAKECLI_HELP_SLEEP_MS", sleep);
            Environment.SetEnvironmentVariable("FAKECLI_STDOUT", stdout);
            Environment.SetEnvironmentVariable("FAKECLI_EXIT", cliExit);
            // Only the hang gets the short bound: a cold start on a loaded machine must not turn the
            // other four into "did not answer" and skip the sentences they exist to reach.
            var bound = sleep is null ? KeyVault.DefaultProbeTimeout : TimeSpan.FromMilliseconds(800);
            var keys = await Read(new KeyVault(new ProcessLauncher(), FakeCliExe, probeTimeout: bound));
            keys.Unavailability.Should().Contain(expected);
            sentences.Add(keys.Unavailability);
        }

        sentences.Should().OnlyContain(sentence => sentence.Length > 0, "every one of these paths is a refusal");
        Carries(sentences, FakeKey).Should().BeFalse();
    }

    private static bool Carries(IEnumerable<string> lines, string key) =>
        lines.Any(line => line.Contains(key, StringComparison.Ordinal) || line.Contains(key["cfgk_".Length..], StringComparison.Ordinal));
}

/// <summary>
/// The vault against a launcher that records every request and answers by script — for what the real
/// fake CLI cannot stage: a cancelled probe, a binary that vanishes between probe and read, and the
/// exact shape of each request.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheVaultsRequestsAreShapedForTheKeyTests
{
    private const string FakeKey = "cfgk_FAKEFAKEFAKEFAKEFAKEFAKEFAKE";

    private sealed class Scripted(Func<ProcessRequest, ProcessResult> answer) : IProcessLauncher
    {
        public List<ProcessRequest> Requests { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            return Task.FromResult(answer(request));
        }
    }

    private static ProcessResult Help(string text) => new(0, text, string.Empty, false);

    private static Task<VaultKeys> Read(KeyVault vault) =>
        vault.ReadFromConfigurationAsync(VaultConfiguration.Holding(FakeKey), TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_null_environment_value_really_removes_an_inherited_variable()
    {
        // What the line above relies on, checked against a real child: the launcher inherits this
        // process's environment, and a null in the request removes the name. A uniquely named variable,
        // so no other test in the run can see it.
        const string Name = "COAI_TEST_INHERITED_7F3A";
        Environment.SetEnvironmentVariable(Name, "inherited-value");
        try
        {
            var (shell, args) = OperatingSystem.IsWindows()
                ? ("cmd.exe", new[] { "/d", "/c", "echo [%" + Name + "%]" })
                : ("/bin/sh", new[] { "-c", "echo \"[${" + Name + "-unset}]\"" });
            var launcher = new ProcessLauncher();

            var kept = await launcher.RunAsync(new ProcessRequest(shell, args, Environment.CurrentDirectory), TestContext.Current.CancellationToken);
            var removed = await launcher.RunAsync(
                new ProcessRequest(shell, args, Environment.CurrentDirectory) { Environment = new Dictionary<string, string?> { [Name] = null } },
                TestContext.Current.CancellationToken);

            kept.StdOut.Should().Contain("[inherited-value]", "the control: without the null the child does inherit it");
            removed.StdOut.Should().NotContain("inherited-value");
        }
        finally
        {
            Environment.SetEnvironmentVariable(Name, null);
        }
    }
}
