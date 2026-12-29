using CoaiMcp.FakeCli;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The fake CLI reads its minimal-environment steering file from BESIDE ITS BINARY, never from the user's temp folder
/// (<c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c>, C1/D1, scenarios S1 and S2).
/// </summary>
/// <remarks>
/// <para>The temp folder is one folder per Windows user, so a second run from another worktree wrote and deleted the file the first
/// run's child was reading, and one run's fake answered as another run's agy. The child is started here with <c>TEMP</c>, <c>TMP</c>
/// and <c>TMPDIR</c> pointed at a PRIVATE folder through the request, never by moving the test process's own variables, and the
/// test never writes into the machine's real temp folder.</para>
/// <para>In the <c>fakecli-env</c> collection, as every class that writes the steering file must be
/// (<c>EveryWriterOfTheSteeringFileTests</c>).</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class AFakeCliSteeringFileIsBesideItsBinaryTests : IDisposable
{
    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private readonly ProcessLauncher _launcher = new();
    private readonly TempDir _usersTemp = TempDir.For("steering-temp-");
    private IDisposable _steering = FakeCliSteering.Unwritten;

    public AFakeCliSteeringFileIsBesideItsBinaryTests() => FakeCliSteering.Reset();

    public void Dispose()
    {
        _steering.Dispose();
        _usersTemp.Dispose();
    }
}
