using System.Text;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The security verify of E4 s5 (RESULTS_e4_s5_security_verify.md), must-change M1 to M4 and the shoulds S1, S3, S4 and S5: a file name taken from a test's OUTPUT never becomes an option of an argv; a green round says which step a re-run excused, and a narrowed re-run excuses only a step
/// whose first exit code is the tool's "tests failed" code; "nothing selected" is not a failed step; a unit that cannot be stopped ends the job in the re-run and in the formatter turn.
/// </summary>
[Collection("fakecli-env")]
public sealed class AS5VerifyFixesTests
{
    private const string Failing = "echo 'failed Flaky.Tests.Sometimes (3ms)'; echo '  boom'; echo '    at Flaky.Tests.Sometimes() in {FILE}:3'; echo; echo 'Test run summary: Failed!'; echo '  total: 5'; echo '  failed: 1'; echo '  succeeded: 4'; echo '  skipped: 0'; exit {EXIT}";

    private const string Passing = "echo 'Test run summary: Passed!'; echo '  total: 5'; echo '  failed: 0'; echo '  succeeded: 5'; echo '  skipped: 0'; exit 0";

    private static string FailingAt(string file, int exit) => Failing.Replace("{FILE}", file, StringComparison.Ordinal).Replace("{EXIT}", exit.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private static string Toolchain(string secondRun, string firstRun, string? narrowed = null, string extra = "")
    {
        var full = $"mkdir -p .flaky; if [ -f .flaky/seen ]; then {secondRun}; else touch .flaky/seen; {firstRun}; fi";
        var text = new StringBuilder("version: 1\n").Append(extra).Append("projects:\n  - path: \".\"\n    adapter: dotnet\n");
        text.Append("    build:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"echo built\"\n");
        text.Append($"    test:\n      - \"/bin/sh\"\n      - \"-c\"\n      - {ToolchainFixture.Quote(full)}\n");
        if (narrowed is not null)
        {
            text.Append($"    testFor:\n      - \"/bin/sh\"\n      - \"-c\"\n      - {ToolchainFixture.Quote(narrowed)}\n      - \"sel\"\n      - \"{{file}}\"\n    testFiles:\n      - \"tests\"\n");
        }

        return text.ToString();
    }

    private static Dictionary<string, string> Base(params (string Path, string Text)[] more) =>
        new(more.Select(file => KeyValuePair.Create(file.Path, file.Text))) { [".gitignore"] = ".flaky/\n", ["tests/FlakyTests.cs"] = "class FlakyTests {}\n" };

    private static CoderRig.Launch Green() => new(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report());

    private static IEnumerable<System.Text.Json.JsonElement> TestSteps(System.Text.Json.JsonElement envelope) =>
        envelope.GetProperty("checks").EnumerateArray().Where(step => step.GetProperty("step").GetString() == "test");

    // ---- M1: the names come from the output ----

    [Fact]
    public void M1_TheNarrowedArgv_NeverHoldsAnUnsafeName_WhoeverTheCallerIs()
    {
        TestSelection.Argv(["t", "{stem}", "{file}"], ["tests/--ignore-exit-code.cs", "tests/Ok.cs", "tests/../../x.cs", "tests/2 x.cs"], ".", 1)
            .Should().Equal("t", "Ok", "./tests/Ok.cs");
        TestSelection.IsSafe("tests/--ignore-exit-code.cs").Should().BeFalse();
        TestSelection.IsSafe("tests/./a.cs").Should().BeFalse();
        TestSelection.IsSafe("tests/Fine.cs").Should().BeTrue();
    }

    [Fact]
    public async Task M2_ANarrowedReRun_DoesNotTurnAStepGreen_WhoseFirstRunEndedWithACodeThatIsNotTestsFailed()
    {
        const string narrowed = "echo \"passed Flaky.Tests.Sometimes (1ms)\"; echo 'Test run summary: Passed!'; echo '  total: 1'; echo '  failed: 0'; echo '  succeeded: 1'; echo '  skipped: 0'";
        const string secondFails = "echo 'Test run summary: Passed!'; echo '  total: 5'; echo '  failed: 0'; echo '  succeeded: 5'; echo '  skipped: 0'; echo 'ERROR: coverage 41 below 80'; exit 3";
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(secondFails, FailingAt("tests/FlakyTests.cs", 3), narrowed), extra: Base());
        rig.Says("sonnet", Green());
        rig.Rig.Setting("COAI_FIX_ROUNDS", "0");
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "not-green"), ended.Reason);
        var steps = TestSteps(rig.Envelope(job)).ToList();
        steps.Select(step => step.GetProperty("scope").GetString()).Should().Equal("full", "rerun");
        steps[1].GetProperty("files").GetInt32().Should().Be(0, "the exit code 3 is no 'tests failed' code of the platform runner, so the whole step was run again");
        rig.Envelope(job).GetProperty("flaky").GetArrayLength().Should().Be(0);
    }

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
}
