using System.Reflection;
using CoaiMcp.Tests;
using CoaiMcp.Tests.Leftovers;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

// testsToDelete-baseline-proof: src_server/tests/
/// <summary>
/// This suite's run folder, and the refusal of a run that cannot have one (E5 S3, <c>todo/PLAN_test_leftovers_E5.md</c>). The library
/// (<c>src_mcp/tests_leftovers</c>) is shared; what is proven HERE is this suite's own wiring: its <c>RunTempStart.cs</c> made, claimed and registered the folder
/// before any test, and its <c>TestEntryPoint.cs</c> is the gated <c>Main</c> (exit 78, one stderr line, before discovery).
/// </summary>
/// <remarks>
/// <para><b>This file is the suite's proof file</b> (S6 marks it for the <c>raw-temp</c> baseline): the TEMP assertion and the forced-failure child runs sit together —
/// a folder that cannot be made, a claim that cannot be written, and EACH of TEMP, TMP and TMPDIR changed alone. Each child exits 78 before discovery.</para>
/// <para>A child gets a filter that matches nothing unless it names the sentinel class, so a gate that fails to refuse ends with "zero tests ran" (exit 8): a clean red.</para>
/// </remarks>
public sealed class RunFolderTests : IDisposable
{
    private const string SentinelVariable = "COAI_S3_SENTINEL";

    private static readonly TimeSpan ChildTimeout = TimeSpan.FromSeconds(60);

    private readonly OwnedScope _owned = DarwinLayout.FreshOwnedScope();

    public void Dispose() => _owned.Dispose();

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
        env[SentinelVariable] = sentinel;
        if (selfTest is not null)
        {
            env[RunTemp.SelfTestVariable] = selfTest;
        }

        return SuiteChild.Run(["--filter-class", "*DiscoverySentinel"], env, ChildTimeout);
    }

    /// <summary>Exit 78, no result line on stdout, ONE stderr line starting with the prefix and holding <paramref name="mentions"/>, the sentinel untouched, nothing left in the root.</summary>
    private static void TheOneLineRefusal(SuiteChild.Result result, string root, string mentions, string sentinel)
    {
        result.TimedOut.Should().BeFalse("the child must end by itself: " + result.StdErr);
        result.ExitCode.Should().Be(RunTemp.RefusedExitCode, $"stdout: {result.StdOut} / stderr: {result.StdErr}");
        LinesOf(result.StdErr).Should().ContainSingle().Which.Should().StartWith(RunTemp.RefusalPrefix).And.Contain(mentions);
        result.StdOut.Should().NotContain("total:", "no test ran");
        File.Exists(sentinel).Should().BeFalse("discovery never ran: the refusal is before it");
        Directory.GetFileSystemEntries(root).Where(entry => !entry.EndsWith("missing", StringComparison.Ordinal)).Should().BeEmpty("the refused child left nothing in its root");
    }

    [Fact]
    public void ARunThatCannotMakeItsFolder_FailsBeforeAnyTest()
    {
        var root = _owned.Dir("s3-nofolder");
        var missing = Path.Combine(root, "missing");

        var result = RefusedChild(root, missing, null, out var sentinel);

        TheOneLineRefusal(result, root, missing, sentinel);
    }

    /// <summary>
    /// D9, merge condition (o) (E5 S6): the end-of-run audit reads the run folder BEFORE the run ends. A child plants an orphan claim (a claim whose folder is missing) inside
    /// its own run folder, absent from the registry and with no inherited <c>TESTSTODELETE_RUN</c>; only <c>Discover</c> sees it, and <c>Discover</c> answers nothing once the run folder is
    /// gone. So the audit must run first, and the run must fail with its message.
    /// </summary>
    [Fact]
    public void AnOrphanClaim_IsReportedByTheAudit_BeforeTheRunFolderEnds()
    {
        var root = _owned.Dir("s6-orphan");
        var env = AllThreeAt(root);
        env["COAI_S6_ORPHAN_CLAIM"] = "1";
        env["TESTSTODELETE_RUN"] = null; // SuiteChild removes a variable given as null: the child's own record is what the audit reads

        var result = SuiteChild.Run(["--filter-class", "*OrphanClaimChild"], env, ChildTimeout);

        result.TimedOut.Should().BeFalse(result.StdErr);
        result.ExitCode.Should().NotBe(0, "the audit fails the run");
        (result.StdOut + result.StdErr).Should().Contain("coai tests: this run left 1 folder(s) it claimed").And.Contain("1 claimed in the temp root");
        Directory.GetFileSystemEntries(root).Should().BeEmpty("the audit removes what it names, and the run's end removes the rest");
    }
}

/// <summary>A theory whose <c>MemberData</c> runs at DISCOVERY: with the sentinel variable set it appends a line, so a refused child proves discovery never ran. Skips in a normal run.</summary>
public sealed class DiscoverySentinel
{
    public static TheoryData<int> Rows()
    {
        Append("discovery");

        return new TheoryData<int> { 1 };
    }

    private static void Append(string what)
    {
        if (Environment.GetEnvironmentVariable("COAI_S3_SENTINEL") is { Length: > 0 } file)
        {
            File.AppendAllText(file, what + "\n");
        }
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void ReadsTheSentinel_OnlyWhenAChildIsAskedTo(int row)
    {
        if (Environment.GetEnvironmentVariable("COAI_S3_SENTINEL") is not { Length: > 0 })
        {
            Assert.Skip("child-only: RunFolderTests starts the suite on this class with COAI_S3_SENTINEL set");
        }

        Append("test body");
        row.Should().Be(1);
    }
}

/// <summary>A fact that plants an ORPHAN CLAIM inside its own run folder (a claim whose folder is missing), absent from the registry: the end-of-run audit must name it before the run folder ends (E5 S6, D8 (o)).</summary>
public sealed class OrphanClaimChild
{
    [Fact]
    public void PlantsAClaimWhoseFolderIsMissing()
    {
        if (Environment.GetEnvironmentVariable("COAI_S6_ORPHAN_CLAIM") != "1")
        {
            Assert.Skip("child-only: AnOrphanClaim_IsReportedByTheAudit_BeforeTheRunFolderEnds starts the suite on this class with COAI_S6_ORPHAN_CLAIM=1");
        }

        var claim = Path.Combine(RunTemp.Folder, Owned.NameFor("orphan") + ".owner");
        File.WriteAllText(claim, Owner.This.Format() + "\n");

        // An elevated Windows process makes files Administrators own, and the audit reads those as a stranger's (F31). Re-own this one, so the plant tests the ORDER.
        if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("COAI_S6_ORPHAN_CLAIM_UNTOUCHED") != "1")
        {
            using var windows = new WindowsOwnership();
            windows.OwnedByCaller(claim);
            if (!Scope.IsMine(claim))
            {
                throw new InvalidOperationException("the plant is not the caller's after re-owning: the profile key does not hold for " + claim);
            }
        }
    }
}
