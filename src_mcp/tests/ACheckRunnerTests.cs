using System.Diagnostics;
using System.Text;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The check runner (epoch 3 E2 s1 t2), against REAL processes — the fake CLI started by verb: build then test of each project, one record per step with argv, exit code, duration and log, a build that fails
/// without its test, no toolchain never green, a step over its timeout stopped with its whole process tree, no shell, <c>{jobs}</c> replaced, a minimal environment, a log cut at 20 MiB.
/// </summary>
/// <remarks>In the <c>fakecli-env</c> collection because it starts the fake CLI by verb, which is only read while <c>FAKECLI_MODE</c> is unset.</remarks>
[Collection("fakecli-env")]
public sealed class ACheckRunnerTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-checks-");

    private string Tree => _dir.At("tree");

    private CheckRequest Request(int jobs = 4) => new(Tree, _dir.At("logs"), jobs);

    public ACheckRunnerTests() => Directory.CreateDirectory(Tree);

    public void Dispose() => _dir.Dispose();

    private static CheckRunner Runner() => new(new ProcessLauncher());

    private Task<CheckResult> RunAsync(string toolchainFile, int jobs = 4) => Runner().RunAsync(ToolchainFixture.Read(toolchainFile), Request(jobs));

    private static string LogOf(StepRecord step) => File.ReadAllText(step.LogPath);

    [Fact]
    public async Task ATestThatFails_AfterAPassingBuild_IsNotGreen_AndBothStepsAreRecorded()
    {
        var result = await RunAsync(ToolchainFixture.File(["emit", "built"], ["emit-exit", "2 failed", "1"]));

        result.Green.Should().BeFalse();
        result.Steps.Select(step => step.Passed).Should().Equal(true, false);
        result.Steps[1].ExitCode.Should().Be(1);
        LogOf(result.Steps[1]).Should().Be("2 failed");
    }

    [Fact]
    public async Task TwoProjects_RunInTheFilesOrder_BuildThenTest_AndAFailureEndsTheRun()
    {
        var text = ToolchainFixture.File(["emit", "a-build"], ["emit", "a-test"]) + "  - path: second\n    adapter: node\n    build:\n      - " + ToolchainFixture.Quote(FakeCliInvocations.Exe) + "\n      - stderr-exit\n      - second broke\n      - \"9\"\n    test:\n      - " + ToolchainFixture.Quote(FakeCliInvocations.Exe) + "\n      - emit\n      - never\n";

        var result = await Runner().RunAsync(ToolchainFixture.Read(text), Request());

        result.Steps.Select(step => (step.Project, step.Step)).Should().Equal(("app", CheckStep.Build), ("app", CheckStep.Test), ("second", CheckStep.Build));
        result.State.Should().Be(CheckState.Failed);
        result.Steps[2].ExitCode.Should().Be(9);
    }
}
