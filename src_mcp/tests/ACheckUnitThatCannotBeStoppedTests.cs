using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The E2 nested-repository re-check, E2G-M1: a check step whose unit could not be stopped may still hold a process that writes the worktree. Before, that step only made the round red, and a fix turn and <c>git add -A</c> started beside it — with the walk
/// of the nested-repository door as the only wall. Now the job ENDS (<c>coder-boundary</c>, the words of E4's rule), and no fix turn starts. The same rule as for the coder's own unit (<see cref="ACoderUnitThatCannotBeStoppedTests"/>).
/// Real units on temp folders only; skipped, with the reason, where there is no user manager.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACheckUnitThatCannotBeStoppedTests
{
    /// <summary>A build that ignores the stop signal (an ignored signal is inherited through exec), with a short timeout so the step ends soon.</summary>
    private const string Toolchain = "version: 1\ntimeouts:\n  build: 3s\nprojects:\n  - path: \"app\"\n    adapter: dotnet\n    build:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"trap '' TERM; sleep 300\"\n    test:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"echo tested\"\n";

    private static IReadOnlyList<string> WithoutStopTimeout(IReadOnlyList<string> arguments)
    {
        var list = arguments.ToList();
        var at = list.FindIndex(argument => argument.StartsWith("TimeoutStopSec=", StringComparison.Ordinal));
        if (at > 0)
        {
            list.RemoveRange(at - 1, 2);
        }

        return list;
    }

    [Fact]
    public async Task ACheckUnitThatCannotBeStopped_EndsTheJobCoderBoundary_NoFixTurnStartsBesideIt()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain);
        rig.Degrade = arguments => arguments.Any(argument => argument.StartsWith("coai-check-", StringComparison.Ordinal)) ? WithoutStopTimeout(arguments) : arguments;
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report()));
        var job = rig.NewJob();
        try
        {
            var (_, ended) = await rig.RunAsync(job);

            (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, RoleStopWords.CoderBoundary), ended.Reason);
            ended.Reason.Should().Contain("could not be stopped").And.Contain("the job ends here");
            rig.Envelope(job).GetProperty("checksState").GetString().Should().Be(CheckState.BoundaryRefused.Wire());
            rig.Launches(job).Should().ContainSingle("no fix turn starts while a process of a check unit may live");
        }
        finally
        {
            foreach (var unit in await rig.UnitsOfAsync(job))
            {
                await new ProcessLauncher().RunAsync(new ProcessRequest("systemctl", ["--user", "kill", "--signal=SIGKILL", "--kill-whom=all", unit.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]], rig.Repo) { Timeout = TimeSpan.FromSeconds(20) });
            }
        }
    }
}
