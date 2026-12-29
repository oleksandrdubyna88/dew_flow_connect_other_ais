using System.Text.RegularExpressions;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Vibe prints in UTF-8 on every path (research/RESULTS_vibe_confinement.md §26, the first live plan round through
/// coai-mcp 0.53.0): under D17's built environment CPython 3.14 on Windows writes the console code page to a pipe, so a
/// review whose text held a <c>→</c> exited 2 — <c>'charmap' codec can't encode character '\u2192'</c> — after it was paid
/// for. Measured: <c>PYTHONUTF8=1</c> in the same environment, exit 0 and the answer <c>a → b</c>. The ONE builder
/// (<see cref="VibeLaunch.Built"/>) sets it, the launch control admits exactly that set, and the probe scripts build the same.
/// </summary>
public sealed class VibePrintsUtf8OnEveryPathTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-answers-vibeutf8-");

    public void Dispose() => _dir.Dispose();

    private const string Utf8 = "PYTHONUTF8";

    private static ProcessRequest BuiltRequest() =>
        VibeLaunch.Built(new ProcessRequest("vibe", ["-p"], @"C:\w"), @"C:\h", "glm-5-3");

    private ReviewerInvocation Reviewer() =>
        new VibeRuntime("vibe", HostKind.Windows).Build(RoleCatalog.ArchitectureRole, "review", @"C:\w", "C:/s.json", _dir,
            new ReviewerSettings("vibe") { Model = "glm-5-3", Timeout = TimeSpan.FromMinutes(10), OwnedScratch = _dir.At("round") });

    private ConsultantLaunch Consult() =>
        new(@"D:\repo", "why", string.Empty, _dir, new ReviewerSettings("vibe") { Timeout = TimeSpan.FromMinutes(5), OwnedScratch = _dir.At("conv") })
        {
            Workdir = _dir.At("conv", "tree"),
        };

    [Fact]
    public void TheLaunchControl_AdmitsExactlyTheBuiltSet_AndStillRefusesAnyOtherName()
    {
        var built = BuiltRequest();
        Dictionary<string, string?> Without(string name) => built.Environment.Where(pair => pair.Key != name).ToDictionary(pair => pair.Key, pair => pair.Value);
        Dictionary<string, string?> With(string name, string value) => new(built.Environment) { [name] = value };

        VibeLaunch.EnvironmentRefusal(built).Should().BeEmpty();
        VibeLaunch.EnvironmentRefusal(built with { Environment = Without(Utf8) }).Should().NotBeEmpty("the three of 0.53.0 alone are no longer the built set");
        VibeLaunch.EnvironmentRefusal(built with { Environment = With(Utf8, "0") }).Should().NotBeEmpty("UTF-8 mode switched off is not the built set");
        VibeLaunch.EnvironmentRefusal(built with { Environment = With("PYTHONIOENCODING", "utf-8") }).Should().NotBeEmpty("no other name, Python's included");
        VibeLaunch.EnvironmentRefusal(built with { Environment = With("VIBE_MCP_SERVERS", "[]") }).Should().NotBeEmpty("§22 A");
    }
}
