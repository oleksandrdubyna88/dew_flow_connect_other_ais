using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The Kimi shim as it actually runs (S3.2, S3.14, S3.15 and carries (a)/(b) of the "vibe and kimi runtimes E4" plan): the REAL
/// <c>coai-mcp --ask-acp --profile kimi</c> in its own process, its agent the fake CLI, on an owned home in the test's own folder whose
/// <c>credentials</c> is a junction to a fake person's.
/// </summary>
/// <remarks>
/// <para><b>The shim is a child, never the test host</b> — what it takes is an INHERITABLE hold, and an inheritable handle in the test host
/// would be lent to every process the seven parallel tests start (<see cref="NoTestHoldsAnInheritableHandleTests"/>). The test re-reads the two
/// lock files only with the non-inheriting <see cref="HeldFile.Probe"/>.</para>
/// <para><b>The agent sees what the shim built.</b> It is started with its environment BUILT from scratch, so no <c>FAKECLI_*</c> variable
/// reaches it: the fake agent finds its script beside its working folder, writes its own environment and probes the two lock files at start
/// (<see cref="FakeAcpAgent.EnvField"/>) — the hold is observed from where Kimi would be, inside the tree.</para>
/// </remarks>
public sealed class AKimiShimScenarioTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly KimiFixture _person = new();

    public void Dispose() => _person.Dispose();

    private string Locks => Path.Combine(_person.Folder, "locks");

    private static void OnWindows() => TheOwnersKimi.SkipUnlessWindowsAndFree("Kimi runs on Windows hosts only (D18)");

    private ProcessRequest ShimRequest(
        KimiPlaces places, FakeAcpAgent agent, IReadOnlyDictionary<string, string?> environment, string deadlineSeconds = "60", params string[] more) =>
        new(
            ServerBinary.Path,
            [
                "--ask-acp", "--profile", "kimi", "--executable", FakeAcpAgent.FakeCliExe, "--model", "kimi-code/k3", "--cwd", agent.Cwd,
                "--deadline-seconds", deadlineSeconds, "--home", places.OwnedRoot, "--persons-bin", places.PersonsBin, "--locks", Locks, .. more,
            ],
            agent.Cwd)
        {
            StdIn = "say hello",
            Timeout = TimeSpan.FromMinutes(2),
            Environment = new Dictionary<string, string?>(environment),
        };

    private static Task<ProcessResult> RunAsync(ProcessRequest request) => new ProcessLauncher().RunAsync(request, TestContext.Current.CancellationToken);

    private static FakeAcpAgent AgentFor(params string[] extra) => new([FakeAcpAgent.Chunk("done")], FakeAcpAgent.Models("kimi-code/k3") + string.Concat(extra));

    /// <summary>The agent's environment as it wrote it: names to values (compared as Windows compares names), and the probe lines.</summary>
    private static (Dictionary<string, string> Variables, Dictionary<string, string> Probes) ReadEnvFile(FakeAcpAgent agent)
    {
        File.Exists(agent.EnvFile).Should().BeTrue("the agent writes its environment before it reads a line");
        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var probes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(agent.EnvFile))
        {
            if (line.StartsWith("PROBE ", StringComparison.Ordinal))
            {
                var at = line.LastIndexOf(' ');
                probes[line[6..at]] = line[(at + 1)..];
            }
            else if (line.IndexOf('=', 1) is var equals and > 0)
            {
                variables[line[..equals]] = line[(equals + 1)..];
            }
        }

        return (variables, probes);
    }

    // ---------- S3.2 ----------

    [Fact]
    public async Task TheAgentGetsTheBuiltEnvironment_NotTheParents()
    {
        OnWindows();
        var places = _person.MadeHome("kh-env");
        using var agent = AgentFor();
        using var elsewhere = TempDir.For("kimi-elsewhere-");
        agent.WithFields(agent.EnvField());
        var request = ShimRequest(places, agent, new Dictionary<string, string?>
        {
            ["KIMI_CODE_HOME"] = elsewhere.Path,
            ["VIBE_MCP_SERVERS"] = "x",
            ["USERPROFILE"] = Environment.GetEnvironmentVariable("USERPROFILE"),
        });

        var result = await RunAsync(request);

        result.ExitCode.Should().Be(0, result.StdErr);
        var (variables, _) = ReadEnvFile(agent);
        variables.ContainsKey("VIBE_MCP_SERVERS").Should().BeFalse("the parent’s environment is not inherited (its names are never listed in a failure: they hold tokens)");
        variables["KIMI_CODE_HOME"].Should().Be(places.Home, "the owned home, not the parent’s " + elsewhere.Path);
        variables["KIMI_CODE_NO_AUTO_UPDATE"].Should().Be("1");
        variables["USERPROFILE"].Should().Be(places.Os);
        variables["HOME"].Should().Be(places.Os);
        (variables["HOMEDRIVE"] + variables["HOMEPATH"]).Should().Be(places.Os);
        variables["PATH"].Split(Path.PathSeparator)[0].Should().Be(places.PersonsBin, "the person’s own bin comes first");
        var allowed = ProcessEnvironment.Minimal.Concat(["KIMI_CODE_HOME", "KIMI_CODE_NO_AUTO_UPDATE", "HOME"]).Concat(ChildEnvironmentTests.AddedByTheLauncher).ToHashSet(StringComparer.OrdinalIgnoreCase);
        variables.Keys.Where(name => !allowed.Contains(name)).Should().BeEmpty("only the minimal names, the seven the launch builds and the launcher's own");
    }
}
