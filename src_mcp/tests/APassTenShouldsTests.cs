using CoaiMcp.Core.Roles;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.CodexScript;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3, pass 10, the shoulds before the merge toward main: S72 (the sentence of the look before the round says what is known), S73 (a check that makes the toolchain file unreadable ends the job with a stop word, not <c>runner-error</c>), S74 (the look after the round, and the look before it, have a test of their own, and
/// <c>noFollow</c> of the job's copy), S26, R-S7 and S54 (the refresh unit hides the key pool and every real sign-in file, and asks the home rule). The rig cases go through the product's road with real units; made-up folders only.
/// </summary>
[Collection("fakecli-env")]
public sealed class APassTenShouldsTests
{
    private const string ToolchainName = ".coai/toolchain.yaml";

    // ---------- S26, R-S7, S54: the refresh unit ----------

    [Fact]
    public void S26_TheRefreshUnit_HidesTheKeyPool_AndEveryRealSignInFile_AtTheirRealPaths()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a systemd unit is given Linux paths: a Windows path (a drive colon, a backslash) cannot be one, and /w/... is not absolute there");
        using var dir = TempDir.For("s26-");
        var home = Path.Combine(dir.Path, "home");
        var keys = Path.Combine(dir.Path, "data", "keys");
        Directory.CreateDirectory(home);
        Directory.CreateDirectory(keys);
        var job = new BoundaryJob("job-x", new CoaiMcp.Runners.Worktrees.CoderTree(Path.Combine(dir.Path, "wt"), Path.Combine(dir.Path, "main"), string.Empty), Path.Combine(dir.Path, "jobs", "job-x"), NetworkChoice.None("t"), NetworkChoice.None("t")) { KeysFolder = keys };
        var host = BoundaryHost.Current() with { RealHome = home };

        var properties = SignInRefresh.Properties(host, job, job.RefreshFolder, new CoderProgram("/usr/bin/true", string.Empty, string.Empty));

        properties.Should().Contain($"InaccessiblePaths=-{job.KeysFolder}", "the key pool is in no unit of the family (KEY_POOL_SPEC)");
        foreach (var relative in BoundaryUnit.RealSignInFiles)
        {
            properties.Should().Contain($"InaccessiblePaths=-{BoundaryJob.RealOrSpelled(Path.Combine(host.ResolvedHome, relative))}", $"the real file {Path.GetFileName(relative)} is read by no unit — the scratch home holds the one copy this unit needs");
        }
    }

    [Fact]
    public async Task S54_ARefreshOfAProgramThatLiesDirectlyInTheHome_IsRefusedBeforeAnyUnitStarts()
    {
        await using var unit = await AgyUnit.CreateAsync(realExpiry: DateTime.UtcNow.AddMinutes(3));
        var inHome = Path.Combine(unit.Bed.RealHome, "agy-program");
        File.Copy("/usr/bin/true", inHome);
        var boundary = new CoderBoundary(unit.Bed.Launcher, unit.Bed.Host) { Vendor = unit.Vendor };
        var before = unit.Bed.Launcher.Requests.Count;

        var said = await boundary.PrepareSignInAsync(unit.Bed.Job, inHome, TimeSpan.FromMinutes(46), new SignInJobs(), DateTime.UtcNow, TestContext.Current.CancellationToken);

        said.Should().Contain("person's home", "the home rule refuses the program, for the refresh unit as for the launch: the sentence is the home rule's, not another refusal that came first");
        unit.Bed.Launcher.Requests.Count.Should().Be(before, "no refresh unit was started, so none ran with the owner's refresh token and the home bound back");
    }
}
