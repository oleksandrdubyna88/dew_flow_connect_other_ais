using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The Kimi adapter (E4.4, S4.1–S4.4, S4.10, S4.11's card and the registration of S4.2 of <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>): the request it
/// builds for the shim, what it reads from the shim's REPORT, the version probe that never touches the person's home, and where it is registered.
/// </summary>
/// <remarks>
/// Hand-built places (no fake person's home, no junction): these scenarios are pure and run on every OS. The ones that need the launch control
/// — a fake person, a junction, the lock — are <c>AKimiReviewerRunsThroughTheShimTests</c>' (Windows).
/// </remarks>
public sealed class KimiRuntimeTests : IDisposable
{
    private static readonly string ShimExe = Path.Combine(TempDir.Root, "coai", "coai-mcp.exe");

    private readonly TempDir _dir = TempDir.For("kimi-runtime-");

    public void Dispose() => _dir.Dispose();

    private string PersonsBin => _dir.At("persons", ".kimi-code", "bin");

    private KimiPlaces Places(string root) => new(root, _dir.At("persons", ".kimi-code"), PersonsBin, [], string.Empty, Path.Combine(PersonsBin, "kimi.exe"));

    private KimiRuntime Runtime(IReadOnlyList<string>? prefix = null) =>
        new("kimi", HostKind.Windows, new KimiSeams(Places, () => (ShimExe, prefix ?? [])));

    private ReviewerSettings Settings(string model = "kimi-code/k3", string executable = "") =>
        new("kimi") { Model = model, ExecutablePath = executable, OwnedScratch = _dir.At("round"), Timeout = TimeSpan.FromMinutes(10) };

    private ReviewerInvocation Built(string prompt = "review this", ReviewerSettings? settings = null, IReadOnlyList<string>? prefix = null) =>
        Runtime(prefix).Build(RoleCatalog.ArchitectureRole, prompt, _dir.At("worktree"), _dir.At("schema.json"), _dir, settings ?? Settings());

    // ---------- S4.1 ----------

    [Fact]
    public void TheShimRequest_CarriesTheFlagsAndNeverThePrompt()
    {
        using var rooted = KimiCredentialsLock.RootFor(_dir.At("locks"));
        const string prompt = "review THIS\nSECRETWORD in the second line";

        var invocation = Built(prompt);

        var request = invocation.Request;
        var root = KimiHome.HomeFor(_dir.At("round"), "kimi", RoleCatalog.ArchitectureRole);
        request.Executable.Should().Be(ShimExe, "the shim is THIS binary, never the kimi");
        request.Arguments.Take(3).Should().Equal("--ask-acp", "--profile", "kimi");
        KimiEnvironment.FlagOf(request, "--model").Should().Be("kimi-code/k3");
        KimiEnvironment.FlagOf(request, "--cwd").Should().Be(_dir.At("worktree"));
        KimiEnvironment.FlagOf(request, "--home").Should().Be(root, "the owned ROOT, kh-<hash> inside the round's scratch, holding home/ and os/");
        KimiEnvironment.FlagOf(request, "--persons-bin").Should().Be(PersonsBin);
        KimiEnvironment.FlagOf(request, "--locks").Should().Be(KimiCredentialsLock.Root);
        KimiEnvironment.FlagOf(request, "--deadline-seconds").Should().Be("590", "the executor's ten minutes, less the shim's margin");
        KimiEnvironment.FlagOf(request, "--executable").Should().Be(Path.Combine(PersonsBin, "kimi.exe"), "the absolute kimi, resolved here in the unredirected parent");
        request.Arguments.Should().NotContain(argument => argument.Contains("SECRETWORD") || argument.Contains('\n'));
        request.StdIn.Should().Be(prompt);
        request.Timeout.Should().Be(TimeSpan.FromMinutes(10));
        request.WorkingDirectory.Should().Be(_dir.At("worktree"));
        invocation.Model.Should().Be("kimi-code/k3");
        invocation.Provider.Should().Be("kimi");
        invocation.Adapter.Should().BeOfType<KimiRuntime>();
        request.InheritsEnvironment.Should().BeFalse("the shim's own hop is built too (D19: on both hops)");
        KimiEnvironment.Refusal(request, Places(root)).Should().BeEmpty("what Build makes is exactly what the launch control admits");
    }

    [Fact]
    public void AReportThatEndedAnyOtherWay_IsNoAnswer()
    {
        var runtime = (IReviewerRuntime)Runtime();
        var ended = KimiShimScripts.Ended(69, AcpEnd.Deadline, "the agent did not answer within the 590s this turn was given");

        runtime.ReadAnswer(Built(), ended).Should().BeNull("only `answered` is an answer");
    }
}
