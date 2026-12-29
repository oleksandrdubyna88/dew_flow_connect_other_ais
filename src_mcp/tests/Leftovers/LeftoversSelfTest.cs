using Xunit;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>The audit's teeth (S4 scenario 8). These tests LEAK on purpose, so they run ONLY when <c>COAI_LEFTOVERS_SELFTEST</c> is
/// set — by the CI step that runs them after the normal <c>Test</c> step and asserts the whole run FAILS with the audit's own
/// message, and that the temp root holds nothing of theirs afterwards. The normal run never sets it, and they skip.
///
/// <para>Value <c>1</c>: a folder made and never disposed. Value <c>failed-dispose</c>: a folder whose disposal is tried and gives up
/// (a held handle on Windows; on Linux a read-only subfolder, so the file inside cannot be unlinked), then made removable again, so
/// the audit's own second disposal removes it and the temp root is clean.</para></summary>
public sealed class LeftoversSelfTest
{
    private const string Variable = "COAI_LEFTOVERS_SELFTEST";

    [Fact]
    public void Leaves_one_owned_dir_undisposed()
    {
        RequireCase("1");

        _ = OwnedDir.Create("selftest");
    }

    private static void RequireCase(string value)
    {
        var set = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrEmpty(set)) Assert.Skip($"{Variable} is not set — the audit's self-test runs only in the CI step that asserts the audit fails the run");
        if (set != value) Assert.Skip($"{Variable}={set} selects the other case of the self-test");
    }
}
