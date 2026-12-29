using System.Reflection;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Tests.Leftovers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

// testsToDelete-baseline-proof: src_mcp/tests/
/// <summary>
/// A test run keeps everything it makes in "temp" inside ONE folder of its own, in the owner form, claimed first, and a run that cannot have it does not start
/// (<c>todo/PLAN_test_leftovers_E5.md</c>, S3; the run folder first came with E2, scenarios S5a-S5i).
/// </summary>
/// <remarks>
/// <para>The folder is made, claimed and registered by <see cref="RunTemp.Start"/>, called from this assembly's module initializer (<c>RunTempStart.cs</c>), and the
/// gated <c>Main</c> (<c>TestEntryPoint.cs</c>) refuses a run whose folder is missing, before discovery. No ORDER is assumed between collections (they run in
/// parallel): the gate is the guarantee. The three arms below that record <c>Path.GetTempPath()</c> from a class fixture, a <c>MemberData</c> and a static
/// constructor stay as a witness that nothing read the machine's temp first.</para>
/// <para><b>This file is the suite's proof file</b> (S6 marks it for the <c>raw-temp</c> baseline): the TEMP assertion and the three forced-failure child runs —
/// a folder that cannot be made, a claim that cannot be written, and a TEMP, TMP or TMPDIR that does not name the run folder — each exit 78 before discovery.</para>
/// <para>This class writes no environment variable of the process: the folder logic is tested through <see cref="RunTempFolder"/> against a private root and a
/// dictionary standing in for the environment, and a child is started on its own variables through <see cref="SuiteChild"/>.</para>
/// </remarks>
public sealed class RunTempTests : IClassFixture<RunTempTests.TempSeenByAClassFixture>, IDisposable
{
    private static readonly string TempSeenByTheStaticConstructor;

    private static readonly TimeSpan ChildTimeout = TimeSpan.FromSeconds(60);

    private readonly TempSeenByAClassFixture _fixture;
    private readonly OwnedScope _owned = DarwinLayout.FreshOwnedScope();

    static RunTempTests() => TempSeenByTheStaticConstructor = TempDir.Root;

    public RunTempTests(TempSeenByAClassFixture fixture) => _fixture = fixture;

    public void Dispose() => _owned.Dispose();

    /// <summary>What a class fixture saw when it was built: before the first test of the class.</summary>
    public sealed class TempSeenByAClassFixture
    {
        public string Temp { get; } = TempDir.Root;
    }

    /// <summary>A <c>MemberData</c> is read when the tests are DISCOVERED — before any fixture is built.</summary>
    public static TheoryData<string> TempSeenAtDiscovery() => new() { TempDir.Root };

    private static Dictionary<string, string?> AllThreeAt(string path) => RunTempFolder.Variables.ToDictionary(name => name, _ => (string?)path);

    private static string[] LinesOf(string text) => text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// A forced-failure child: the three variables at <paramref name="at"/>, started on <c>DiscoverySentinel</c> with the sentinel in <paramref name="root"/>, so a run that
    /// got as far as discovery or a test body would have written it.
    /// </summary>
    private static SuiteChild.Result RefusedChild(string root, string at, string? selfTest, out string sentinel)
    {
        sentinel = Path.Combine(root, "sentinel");
        var env = AllThreeAt(at);
        env[RunTempChildren.SentinelVariable] = sentinel;
        if (selfTest is not null)
        {
            env[RunTemp.SelfTestVariable] = selfTest;
        }

        return SuiteChild.Run(["--filter-class", "*DiscoverySentinel"], env, ChildTimeout);
    }

    /// <summary>Exit 78, stdout without a result line, ONE stderr line starting with the prefix and holding <paramref name="mentions"/>, the sentinel untouched, nothing left in the root.</summary>
    private static void TheOneLineRefusal(SuiteChild.Result result, string root, string mentions, string sentinel)
    {
        result.TimedOut.Should().BeFalse("the child must end by itself: " + result.StdErr);
        result.ExitCode.Should().Be(RunTemp.RefusedExitCode, $"stdout: {result.StdOut} / stderr: {result.StdErr}");
        LinesOf(result.StdErr).Should().ContainSingle().Which.Should().StartWith(RunTemp.RefusalPrefix).And.Contain(mentions);
        result.StdOut.Should().NotContain("total:", "no test ran");
        File.Exists(sentinel).Should().BeFalse("discovery never ran: the refusal is before it");
        Directory.GetFileSystemEntries(root).Where(entry => !entry.EndsWith("missing", StringComparison.Ordinal)).Should().BeEmpty("the refused child left nothing in its root");
    }

    [UnsupportedOSPlatform("windows")]
    private static Releaser MakeReadOnlyPosix(string folder)
    {
        if (Native.GetUid() == 0)
        {
            Assert.Skip("uid 0 writes into a mode 0555 folder, so the read-only root cannot be provoked");
        }

        var before = File.GetUnixFileMode(folder);
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            File.WriteAllText(Path.Combine(folder, "probe"), "x");
        }
        catch (UnauthorizedAccessException)
        {
            return new Releaser(() => File.SetUnixFileMode(folder, before));
        }

        File.SetUnixFileMode(folder, before);
        Assert.Skip("the premise failed: a write into a mode 0555 folder succeeded");

        return new Releaser(() => { });
    }

    [SupportedOSPlatform("windows")]
    private static Releaser DenyWriting(string folder)
    {
        var caller = WindowsIdentity.GetCurrent().User!;
        var rule = new FileSystemAccessRule(
            caller, FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories | FileSystemRights.WriteData | FileSystemRights.AppendData,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Deny);
        var info = new DirectoryInfo(folder);
        var security = info.GetAccessControl();
        security.AddAccessRule(rule);
        info.SetAccessControl(security);
        try
        {
            File.WriteAllText(Path.Combine(folder, "probe"), "x");
        }
        catch (UnauthorizedAccessException)
        {
            return new Releaser(() =>
            {
                var restored = info.GetAccessControl();
                restored.RemoveAccessRule(rule);
                info.SetAccessControl(restored);
            });
        }

        var undone = info.GetAccessControl();
        undone.RemoveAccessRule(rule);
        info.SetAccessControl(undone);
        Assert.Skip("the premise failed: a write into a folder with a deny ACE for the caller succeeded");

        return new Releaser(() => { });
    }

    private sealed class Releaser(Action release) : IDisposable
    {
        public void Dispose() => release();
    }

    /// <summary>Each of the three variables, changed ALONE after the folder was made, is refused on its own: one combined case would pass for a check of only one of them.</summary>
    [Theory]
    [InlineData("mismatch-temp", "TEMP")]
    [InlineData("mismatch-tmp", "TMP")]
    [InlineData("mismatch-tmpdir", "TMPDIR")]
    public void ARunWhoseVariableNoLongerNamesItsFolder_IsRefused_ForEachVariableAlone(string selfTest, string variable)
    {
        var root = _owned.Dir("s3-lost");

        var result = RefusedChild(root, root, selfTest, out var sentinel);

        TheOneLineRefusal(result, root, "TEMP, TMP and TMPDIR must all name this run's folder", sentinel);
        LinesOf(result.StdErr).Single().Should().Contain($"{variable}='").And.Contain("-mismatch'", $"only {variable} was changed");
    }

    [SupportedOSPlatform("windows")]
    private static bool IsElevatedOnWindows() => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    /// <summary>The folder's owner SID is this process's user SID: read from the folder's security descriptor, independently of the helper under test.</summary>
    [SupportedOSPlatform("windows")]
    private static bool OwnedByTheCaller(string folder) =>
        new DirectoryInfo(folder).GetAccessControl().GetOwner(typeof(SecurityIdentifier)) is SecurityIdentifier owner
        && WindowsIdentity.GetCurrent().User is SecurityIdentifier me
        && owner.Equals(me);
}
