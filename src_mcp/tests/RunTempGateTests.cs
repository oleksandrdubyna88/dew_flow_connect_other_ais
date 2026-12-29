using CoaiMcp.Tests.Leftovers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The gate's other scenarios (E5 S3): the refusal table, the pure information flags, <c>--list-tests</c>, the fallback behind the gate, and a killed run's
/// collection by the sweep. The five forced-failure child runs the baseline's proof reads (a folder, a claim, and each of the three variables) are in <c>RunTempTests</c>, the suite's proof file.
/// </summary>
public sealed class RunTempGateTests : IDisposable
{
    private static readonly TimeSpan ChildTimeout = TimeSpan.FromSeconds(60);

    private const string Exe = "/the/test/exe";

    private readonly OwnedScope _owned = DarwinLayout.FreshOwnedScope();

    public void Dispose() => _owned.Dispose();

    private static Dictionary<string, string?> AllThreeAt(string path) => RunTempFolder.Variables.ToDictionary(name => name, _ => (string?)path);

    private static string[] LinesOf(string text) => text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

    private static string Dashless(string text) => text.Replace('\u2014', '-');

    private static string Said(string? refusal) => refusal ?? "<no refusal>";

    [Fact]
    public void TheFallback_RefusesAHostThatBypassedTheGate_AndNoTestBodyRuns()
    {
        var root = _owned.Dir("s3-bypass");
        var sentinel = Path.Combine(root, "sentinel");
        var env = AllThreeAt(root);
        env[RunTemp.SelfTestVariable] = "bypass-gate";
        env[RunTempChildren.SentinelVariable] = sentinel;

        var result = SuiteChild.Run(["--filter-class", "*GateBypassedSentinel"], env, ChildTimeout);
        TestContext.Current.SendDiagnosticMessage("bypass-gate: exit {0}", result.ExitCode);

        result.TimedOut.Should().BeFalse(result.StdErr);
        result.ExitCode.Should().NotBe(0, "the failed fixture fails the run");
        // This line reaches the parent through Microsoft.Testing.Platform's own console output (the assembly fixture's exception), in the CHILD's console encoding, which this
        // code does not control: on Windows the em dash arrives as '-'. The gate's own line (stderr) is exact in every test above; here the dash is compared in either spelling.
        Dashless(result.StdOut + result.StdErr).Should().Contain(Dashless(RunTemp.RefusalPrefix + "the gated entry point did not run"));
        // Discovery DOES run (the gate was bypassed), so the discovery line may be there; a test body must not have run.
        (File.Exists(sentinel) ? File.ReadAllText(sentinel) : string.Empty).Should().NotContain("test body", "no test body ran: the fixture failed first");
    }
}
