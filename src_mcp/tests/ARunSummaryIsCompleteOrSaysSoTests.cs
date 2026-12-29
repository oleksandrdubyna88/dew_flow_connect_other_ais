using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s4 t5 (R6, R7, R8): the run summary of a failed test step, apart from the bounded digest: the tool's counts, the name of EVERY failure, the passed names when the tool prints them, and whether the list is complete. Section F (the re-run) reads this, never the digest.
/// </summary>
public sealed class ARunSummaryIsCompleteOrSaysSoTests
{
    private static RunSummary Summary(string recording, string adapter, string runner, bool logCut = false)
    {
        var digest = FailureDigest.Of(CheckStep.Test, adapter, DigestFixtures.Read(recording), runner: runner, logCut: logCut);

        return digest.Summary.Should().NotBeNull($"{recording} has a reader with a summary").And.Subject.As<RunSummary>();
    }

    [Fact]
    public void R6_JestAndVitest_CountTheTests_ButAreNotCompleteWhileASuiteFailedToRun()
    {
        var jest = Summary("node-jest-three-tests.txt", "node", "jest");
        var vitest = Summary("node-vitest-three-tests.txt", "node", "vitest");

        (jest.Total, jest.Failed, jest.Passed).Should().Be((3, 2, 1));
        jest.Failures.Should().Equal("fails on the value", "fails by throwing");
        jest.Complete.Should().BeFalse("'Test suite failed to run' is a failure the summary cannot name: no re-run may be decided from it");
        (vitest.Total, vitest.Failed, vitest.Passed).Should().Be((3, 2, 1));
        vitest.Failures.Should().Equal("sum.test.js > fails on the value", "sum.test.js > fails by throwing");
        vitest.Complete.Should().BeFalse();
    }

    [Fact]
    public void R7_NotComplete_TwoNamedFailuresBesideOneTheReaderCannotName()
    {
        var text = "VSTest version 18.0.2 (x64)\n  Failed A.One [1 ms]\n  Error Message:\n   x\n  Failed A.Two [1 ms]\n  Error Message:\n   y\n\nFailed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 1 ms - A.dll (net10.0)\n";

        var summary = FailureDigest.Of(CheckStep.Test, "dotnet", text, runner: "vstest").Summary!;

        (summary.Failed, summary.Failures.Count, summary.Complete).Should().Be((3, 2, false));
    }
}
