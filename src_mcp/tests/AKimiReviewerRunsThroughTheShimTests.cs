using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A Kimi reviewer end to end — the real adapter, the real launch control over a fake person's home (a real junction, a real lock), the real
/// executor — with the launcher playing <c>kimi</c> and the shim (E4.4, S4.11's line, <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>). What is
/// asserted is what the launcher was asked: the version in the built environment on the owned home, then the shim with the seven built names.
/// </summary>
public sealed class AKimiReviewerRunsThroughTheShimTests : IDisposable
{
    private readonly KimiFixture _person = new();

    public void Dispose() => _person.Dispose();

    private static void OnWindows() => TheOwnersKimi.SkipUnlessWindowsAndFree("Kimi runs on Windows hosts only (D18)");

    private KimiRuntime Runtime() => new("kimi", HostKind.Windows, new KimiSeams(_person.PlacesAt, () => ("coai-mcp.exe", [])));

    private ReviewerInvocation Invocation(string model = "kimi-code/k3")
    {
        var settings = new ReviewerSettings("kimi") { Model = model, OwnedScratch = Path.Combine(_person.Folder, "round"), Timeout = TimeSpan.FromMinutes(5) };

        return Runtime().Build(RoleCatalog.ArchitectureRole, "review this", Directory.CreateDirectory(Path.Combine(_person.Folder, "worktree")).FullName, Path.Combine(_person.Folder, "s.json"), _person.Folder, settings);
    }

    private IDisposable Rooted() => KimiCredentialsLock.RootFor(Path.Combine(_person.Folder, "locks"));

    [Fact]
    public async Task AHomeTheRunLeftSomethingForbiddenIn_IsRefusedBeforeTheRepairStarts()
    {
        OnWindows();
        using var rooted = Rooted();
        var invocation = Invocation();
        var root = KimiEnvironment.FlagOf(invocation.Request, "--home");
        var launcher = new ScriptedKimi(_ =>
        {
            File.WriteAllText(Path.Combine(root, "home", "mcp.json"), "{}");

            return KimiShimScripts.Answered("not the schema's JSON");
        });

        var outcome = await new ReviewerExecutor(launcher).RunAsync(invocation, invocation, TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.NotStarted>().Which.Reason.Should().Contain("mcp.json").And.Contain("delete");
        launcher.Shims.Should().Be(1, "the repair never started on a home that was written to");
    }
}
