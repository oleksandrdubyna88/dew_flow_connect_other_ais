using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What `providers` — and, later, the Team server's catalog — says about a vendor before anybody
/// trusts it with a round.
/// </summary>
/// <remarks>
/// Driven through the real fake CLI rather than a mocked launcher: the thing being tested is what a
/// process's exit code and streams MEAN, and a mock would let the test agree with itself.
/// </remarks>
[Collection("fakecli-env")]
public sealed class VendorProbeTests : IDisposable
{
    private readonly IProcessLauncher _launcher = new ProcessLauncher();

    public VendorProbeTests()
    {
        // Vendor mode, so the stand-in answers `--version` like a CLI instead of refusing an
        // unknown verb.
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", "fake-cli 9.9.9");
    }

    public void Dispose()
    {
        foreach (var name in (string[])["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_SLEEP_MS", "FAKECLI_VERSION_SLEEP_MS"])
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    private static VendorIdentity Vendor(string provider, string runtime = "", string baseUrl = "") =>
        new(provider, runtime, baseUrl);

    private Task<VendorHealth> Probe(
        VendorIdentity vendor,
        string exe = "",
        string model = "",
        bool enabled = true,
        bool hasKey = false,
        TimeSpan? timeout = null) =>
        VendorProbe.RunAsync(_launcher, vendor, enabled, exe, model, hasKey, TestContext.Current.CancellationToken, timeout);
}
