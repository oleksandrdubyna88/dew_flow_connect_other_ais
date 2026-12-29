using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What a Vibe reviewer launch IS (S2 of <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>): the argv, the built environment, and
/// how the answer, the usage, a failure and the model are read back — each pinned to the cell of
/// research/RESULTS_vibe_confinement.md it rests on.
/// </summary>
/// <remarks>
/// In the serial <c>fakecli-env</c> collection: <c>AParentVibeVariable_NeverReachesTheLaunch</c> sets <c>VIBE_MCP_SERVERS</c> in the PROCESS, and outside a
/// collection that value was visible to every class running beside it (C11 of <c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c>).
/// </remarks>
[Collection("fakecli-env")]
public sealed class VibeRuntimeTests : IDisposable
{
    private readonly TempDir _out = TempDir.For("coai-answers-vibe-");

    private readonly TempDir _owned = TempDir.For("vh-owned-");

    public void Dispose()
    {
        _out.Dispose();
        _owned.Dispose();
    }

    private const string Snapshot = @"C:\Temp\coai-answers-x\snapshot-1";

    private ReviewerInvocation Built(ReviewerSettings? settings = null, string prompt = "review this\nall of it") =>
        new VibeRuntime("vibe", HostKind.Windows).Build(RoleCatalog.ArchitectureRole, prompt, Snapshot, "C:/s.json", _out,
            settings ?? new ReviewerSettings("vibe") { Model = "glm-5-3", Timeout = TimeSpan.FromMinutes(10), OwnedScratch = _owned.Path });

    private static string After(IReadOnlyList<string> args, string flag) => args[args.ToList().IndexOf(flag) + 1];

    [Fact]
    public void TheArgv_HoldsBothReadOnlyFlags_AndNeverTrust_AddDir_OrThePrompt()
    {
        var args = Built().Request.Arguments;

        // D2 (§4: 9 of 9 writes denied with both), D3 (§5: a trusted folder's hook runs; --add-dir trusts its folder).
        args.Should().ContainInConsecutiveOrder("--agent", "plan").And.ContainInConsecutiveOrder("--enabled-tools", "read_file");
        args.Should().NotContain("--trust").And.NotContain("--add-dir");
        args.Should().ContainInConsecutiveOrder("-p", "--output", "json");
        args.Should().NotContain(a => a.Contains("review this", StringComparison.Ordinal) || a.Contains('\n'), "the prompt rides stdin (D7, §13)");
        Built().Request.StdIn.Should().Be("review this\nall of it");
    }

    private static readonly ProcessResult Finished = new(0, "[]", string.Empty, TimedOut: false);

    private const string Home = "/home/p";

    /// <summary>The environment of a Linux host — only what a row sets.</summary>
    private static Func<string, string?> Env(params (string Name, string Value)[] set) => name => set.Where(pair => pair.Name == name).Select(pair => pair.Value).FirstOrDefault();
}
