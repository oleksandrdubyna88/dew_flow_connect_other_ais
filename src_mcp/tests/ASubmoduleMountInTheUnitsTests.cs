using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s6, the recorded change: a submodule's content at the base commit is bound READ-ONLY at its worktree path in the units of a coder job. The boundary must not widen otherwise, so the first two tests compare the property list with the one E2 recorded
/// (<c>RESULTS_s2_check_boundary.md</c>: t4 for the checks, t5 for the coder), element by element: with no mount it is that list, with one it is that list and ONE more element. The rest read the effect off real units (skipped, with the reason, where there is no
/// user manager).
/// </summary>
public sealed class ASubmoduleMountInTheUnitsTests
{

    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    private const string W = "/w/coai-coder-j1";

    private const string M = "/w/main";

    private const string J = "/w/job";

    private const string TempName = "tmp";

    private static BoundaryHost NoHome() => new(BoundaryPlatform.Linux, "/nonexistent/home", string.Empty, string.Empty, "systemd-run", "systemctl", string.Empty, string.Empty);

    private static BoundaryJob Job(params ReadOnlyMount[] mounts) =>
        new("j1", new CoderTree(W, M, "gitdir: /w/main/.git/worktrees/j1\n"), J, NetworkChoice.None("t"), NetworkChoice.None("t"), 2000) { Mounts = mounts };

    private static readonly ReadOnlyMount OneMount = new("/w/job.mounts/m0", W + "/.agents/conventions");

    private static readonly string[] E2Isolation =
    [
        "ProtectSystem=strict", "ProtectHome=tmpfs", "TemporaryFileSystem=/run/user", "TemporaryFileSystem=/mnt", "TemporaryFileSystem=/dev/shm", "InaccessiblePaths=-/run/WSL", "InaccessiblePaths=-/var/lib/coai/slots",
    ];

    private static readonly string[] E2Hardening =
    [
        "NoNewPrivileges=yes", "PrivateUsers=yes", "RestrictSUIDSGID=yes", "LockPersonality=yes", "ProtectKernelTunables=yes", "ProtectControlGroups=yes", "Nice=10", "LimitCORE=0",
    ];

    private static readonly string[] E2Limits = ["RuntimeMaxSec=300", "TimeoutStopSec=10", "MemoryMax=2000M", "MemorySwapMax=0"];

    /// <summary>What a check unit has of the job folder since the coder's folder was taken out of it: an empty read-only tmpfs over it, and the folders the checks use bound on top — the one change to the list E2 recorded.</summary>
    private static readonly string[] JobView =
    [
        $"TemporaryFileSystem={J}:ro", $"BindPaths={J}/home", $"BindPaths={J}/nuget-packages", $"BindPaths={J}/npm-cache", $"BindPaths={J}/dotnet-home",
    ];

    /// <summary>The person's sign-in file at the (stand-in) real home's path, hidden from a check unit: the one property a check unit got besides the job view and the pids.</summary>
    /// <summary>The real sign-in file of codex, hidden in every unit (C3 item 2 of the fourth security verify of s7 t6).</summary>
    private static readonly string[] CodexHidden = ["InaccessiblePaths=-/nonexistent/home/.codex/auth.json"];

    /// <summary>The real sign-in file of agy, hidden in every unit.</summary>
    private static readonly string[] AgyHidden = ["InaccessiblePaths=-/nonexistent/home/.gemini/antigravity-cli/antigravity-oauth-token"];

    private static readonly string[] SignInHidden = ["InaccessiblePaths=-/nonexistent/home/.claude/.credentials.json", .. CodexHidden, .. AgyHidden];

    /// <summary>A real folder with a link beside it that points at it — the data folder spelled through a link. Returns (link, real) with the real path as the disk answers it.</summary>
    private static (string Link, string Real) LinkedFolder(TempDir temp)
    {
        var real = Path.Combine(Runners.Files.RealPath.Resolve(temp.Path).Path, "real-data");
        Directory.CreateDirectory(Path.Combine(real, "keys"));
        File.WriteAllText(Path.Combine(real, "keys.txt"), "made-up\n");
        var link = Path.Combine(temp.Path, "linked-data");
        Directory.CreateSymbolicLink(link, real);

        return (link, real);
    }

    [Fact]
    public void TheKeyPaths_AreResolvedWhereTheJobIsMade_SoEveryUnitHidesTheRealPath_NotTheSpelling()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a privilege on Windows");
        using var temp = TempDir.For("coai-m3-");
        var (link, real) = LinkedFolder(temp);

        var job = Job() with { KeysFolder = Path.Combine(link, "keys"), KeysFile = Path.Combine(link, "keys.txt") };

        job.KeysFolder.Should().Be(Path.Combine(real, "keys"));
        job.KeysFile.Should().Be(Path.Combine(real, "keys.txt"));
        var hidden = new[] { $"InaccessiblePaths=-{real}/keys", $"InaccessiblePaths=-{real}/keys.txt" };
        BoundaryUnit.Properties(NoHome(), job, CheckNetwork.Host, TimeSpan.FromMinutes(5)).Should().Contain(hidden).And.NotContain(property => property.Contains("linked-data", StringComparison.Ordinal));
        CoderUnit.KeysHidden(NoHome() with { BindSignIn = false }, job).Should().Equal(hidden);
        BoundaryPreflight.Command(job, NoHome(), CheckNetwork.Host, string.Empty).Should().Contain($"{real}/keys {real}/keys.txt", "the row reads the real paths too");
    }

    [Fact]
    public void TheChecksUnit_WithNoMount_IsTheListE2Recorded_AndWithOne_ThatListPlusOneReadOnlyBindAndNothingElse()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the unit properties are Linux paths of a systemd unit: on Windows a path such as /w/x is not absolute, and the units run on Linux only");

        string[] e2 =
        [
            .. E2Isolation,
            $"TemporaryFileSystem={M}:ro", $"BindReadOnlyPaths={M}/.git", $"BindPaths={W}", $"BindReadOnlyPaths={W}/.git", .. JobView, $"BindPaths={J}/{TempName}:{BoundaryUnit.UnitTemp}", $"BindPaths={J}/vartmp:{BoundaryUnit.UnitVarTemp}",
            .. SignInHidden,
            .. E2Hardening,
            "PrivateNetwork=yes",
            .. E2Limits,
        ];

        BoundaryUnit.Properties(NoHome(), Job(), CheckNetwork.Private, TimeSpan.FromMinutes(5)).Should().Equal(e2, "no mount: not one element more or less than E2's list");

        var with = BoundaryUnit.Properties(NoHome(), Job(OneMount), CheckNetwork.Private, TimeSpan.FromMinutes(5));
        with.Should().HaveCount(e2.Length + 1);
        with.Except([$"BindReadOnlyPaths={OneMount.Source}:{OneMount.Target}"]).Should().Equal(e2, "every other element is E2's, in E2's order");
        with.Should().Contain($"BindReadOnlyPaths={OneMount.Source}:{OneMount.Target}");
        with.Where(property => property.StartsWith("BindPaths=", StringComparison.Ordinal) && property.Contains(OneMount.Source, StringComparison.Ordinal)).Should().BeEmpty("the source is never bound writable");
    }

    [Fact]
    public void TheCodersUnit_WithNoMount_IsTheListE2Recorded_AndWithOne_ThatListPlusOneReadOnlyBindAndNothingElse()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the unit properties are Linux paths of a systemd unit: on Windows a path such as /w/x is not absolute, and the units run on Linux only");

        var program = new CoderProgram("/usr/bin/true", string.Empty, string.Empty);
        string[] e2 =
        [
            .. E2Isolation,
            $"TemporaryFileSystem={M}:ro", $"BindReadOnlyPaths={M}/.git", "BindReadOnlyPaths=/w", $"BindPaths={W}", $"BindReadOnlyPaths={W}/.git", $"TemporaryFileSystem={J}:ro", $"BindPaths={J}/coder/claude", $"BindPaths={J}/coder-temp/claude/{TempName}:{BoundaryUnit.UnitTemp}", $"BindPaths={J}/coder-temp/claude/vartmp:{BoundaryUnit.UnitVarTemp}",
            .. CodexHidden,
            .. AgyHidden,
            .. E2Hardening,
            "PrivateNetwork=no",
            .. E2Limits,
        ];

        CoderUnit.Properties(NoHome(), Job(), program, TimeSpan.FromMinutes(5)).Should().Equal(e2);

        var with = CoderUnit.Properties(NoHome(), Job(OneMount), program, TimeSpan.FromMinutes(5));
        with.Should().HaveCount(e2.Length + 1);
        with.Except([$"BindReadOnlyPaths={OneMount.Source}:{OneMount.Target}"]).Should().Equal(e2);
        with.Should().Contain($"BindReadOnlyPaths={OneMount.Source}:{OneMount.Target}");
    }

    [Fact]
    public void AMountThatCouldWidenTheBoundary_RefusesTheJobBeforeAnyUnitIsDescribed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the unit properties are Linux paths of a systemd unit: on Windows a path such as /w/x is not absolute, and the units run on Linux only");

        Job(new ReadOnlyMount("/w/job/inside-the-job-folder", W + "/x")).Problem().Should().Contain("mount");
        Job(new ReadOnlyMount("/w/job.mounts/m0", "/w/elsewhere")).Problem().Should().Contain("mount", "a target outside the worktree");
        Job(new ReadOnlyMount("/w/job.mounts/m 0", W + "/x")).Problem().Should().Contain("mount", "a space cannot be spelled into a bind");
        Job(new ReadOnlyMount("/w/job.mounts/m0", W + "/a:b")).Problem().Should().Contain("mount");
        Job(new ReadOnlyMount(W + "/inside", W + "/x")).Problem().Should().Contain("mount", "a source inside the writable worktree could be changed by the coder");
        Job(OneMount).Problem().Should().BeEmpty("a mount of the right shape is no problem on its own (its folder is looked at by the admission)");
    }
}
