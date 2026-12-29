using System.Diagnostics;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Whether the installed codex can be told the standard tier is read off its own <c>--version</c>, on every ask, against
/// the range in <c>shared/feature-availability.json</c> (research/PLAN_codex_tier_floor.md, change 3).
/// </summary>
/// <remarks>
/// <para>Why it is asked at all (research/RESULTS_codex_service_tier_versions_2026-10-07.md): codex 0.110.0 through 0.130.0
/// refuse <c>-c service_tier=default</c> at config load and fail the whole launch; 0.107.0 and older ignore the key, 0.131.0
/// and newer accept it.</para>
/// <para>Driven through the REAL fake CLI and the real launcher, as <see cref="VendorProbeTests"/> is: what is being tested
/// is what a process's streams, exit and silence MEAN — and that a hung one is actually gone afterwards, which a mocked
/// launcher could only agree with. In the <c>fakecli-env</c> collection because it steers the stand-in by environment.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class CodexTierSupportTests : IDisposable
{
    private static readonly string[] Steering =
        ["FAKECLI_MODE", "FAKECLI_VERSION_STDOUT", "FAKECLI_VERSION_EXIT", "FAKECLI_VERSION_SLEEP_MS", "FAKECLI_VERSION_COUNT", "FAKECLI_VERSION_PID"];

    private readonly string _dir = TempDir.For("coai-codextier-").Path;

    public CodexTierSupportTests() => Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");

    public void Dispose()
    {
        foreach (var name in Steering)
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        Directory.Delete(_dir, recursive: true);
    }

    private static void Answers(string version) => Environment.SetEnvironmentVariable("FAKECLI_VERSION_STDOUT", version);

    private Task<CodexTierSupport> Probed(IProcessLauncher launcher, string exe = "", TimeSpan? timeout = null) =>
        CodexTierSupport.ProbeAsync(
            launcher, exe.Length > 0 ? exe : FakeCliInvocations.Exe, _dir, timeout ?? CodexTierSupport.ProbeTimeout, TestContext.Current.CancellationToken);

    private static bool Running(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    [Theory]
    [InlineData("codex-cli 0.110.0\n", StandardTier.RefusesStandard)]
    [InlineData("codex-cli 0.120.0\n", StandardTier.RefusesStandard)]
    [InlineData("codex-cli 0.130.0\n", StandardTier.RefusesStandard)]
    [InlineData("codex-cli 0.131.0\n", StandardTier.Accepts)]
    [InlineData("codex-cli 0.107.0\n", StandardTier.Accepts)]
    [InlineData("codex-cli 0.160.0\n", StandardTier.Accepts)]
    [InlineData("codex-cli 0.12.0\n", StandardTier.Accepts)]
    public async Task TheReleaseItPrints_IsReadAgainstTheFilesRange(string printed, StandardTier answer)
    {
        Answers(printed);

        var tier = await Probed(new ProcessLauncher());

        tier.Answer.Should().Be(answer, $"`{printed.Trim()}` against 0.110.0–0.130.0, compared as numbers");
        tier.RefusesStandard.Should().Be(answer == StandardTier.RefusesStandard);
    }
}
