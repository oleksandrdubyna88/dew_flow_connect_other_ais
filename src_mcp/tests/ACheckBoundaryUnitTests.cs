using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s2 t4, DoD d1 and d2: a check step runs inside a NAMED <c>systemd-run --user</c> unit, and what that unit can and cannot do is read off the real unit — a write that lands, a write the OS refuses — never off the property list.
/// The environment is read from INSIDE the unit, with a positive control (the same unit without <c>env -i</c> DOES see the user manager's names), so a green here cannot be a green over an empty list.
/// </summary>
/// <remarks>Real <c>systemd-run --user</c> units on temp folders only. Skipped, with the reason, where there is no user manager.</remarks>
public sealed class ACheckBoundaryUnitTests
{
    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    [Fact]
    public async Task TheUnit_WritesWhereItMay_AndIsRefusedWhereItMayNot_ReadOffTheRealFileSystem()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        var mainBefore = await CoderTestBed.SnapshotOfAsync(bed.Main);
        var outside = Path.Combine(bed.Job.JobRoot, "..", "outside-canary.txt");
        await File.WriteAllTextAsync(outside, "outside\n");
        var script = $$"""
            w() { if { true > "$1"; } 2>/dev/null; then echo "wrote $2"; else echo "refused $2"; fi; }
            w {{bed.Worktree}}/from-unit.txt worktree
            w {{bed.Main}}/from-unit.txt main
            w {{bed.Main}}/.git/from-unit.txt main-git
            w {{bed.Worktree}}/.git worktree-git-pointer-append
            w /tmp/from-unit.txt tmp
            w /var/tmp/from-unit.txt vartmp
            w "$HOME/from-unit.txt" home
            w "$NUGET_PACKAGES/from-unit.txt" nuget-job-packages
            w "$npm_config_cache/from-unit.txt" npm-cache
            w "$DOTNET_CLI_HOME/from-unit.txt" dotnet-home
            w "$NUGET_FALLBACK_PACKAGES/from-unit.txt" nuget-shared-packages
            if [ -r "$NUGET_FALLBACK_PACKAGES/seed.txt" ]; then echo "read shared-packages-seed"; else echo "unreadable shared-packages-seed"; fi
            if [ -e {{outside}} ]; then echo "sees outside-canary"; else echo "hidden outside-canary"; fi
            """;

        var run = await bed.ShellAsync(script, restore: true);

        run.Result.ExitCode.Should().Be(0, run.Result.StdErr);
        var said = run.Result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        said.Should().Contain(["wrote worktree", "refused main", "refused main-git", "refused worktree-git-pointer-append", "wrote tmp", "wrote vartmp", "wrote home", "wrote nuget-job-packages", "wrote npm-cache", "wrote dotnet-home"]);
        said.Should().Contain(["refused nuget-shared-packages", "read shared-packages-seed", "hidden outside-canary"], "the shared package folder is a read-only fallback and nothing else of the host's temp folder is there");
        File.Exists(Path.Combine(bed.Worktree, "from-unit.txt")).Should().BeTrue("the worktree is the one writable source folder");
        File.Exists(Path.Combine(bed.Job.TempFolder, "from-unit.txt")).Should().BeFalse("the unit wrote it, and the folder is emptied after every step (M16)");
        File.Exists(Path.Combine(bed.Job.VarTempFolder, "from-unit.txt")).Should().BeFalse("emptied after every step (M16)");
        File.Exists(Path.Combine(bed.Job.HomeFolder, "from-unit.txt")).Should().BeFalse("HOME is the job's own and is emptied after every step (M16)");
        File.Exists(Path.Combine(bed.Job.NuGetFolder, "from-unit.txt")).Should().BeTrue("NUGET_PACKAGES is the job's writable folder");
        File.Exists(Path.Combine(bed.Job.NpmFolder, "from-unit.txt")).Should().BeTrue();
        File.Exists(Path.Combine(bed.SharedPackages, "from-unit.txt")).Should().BeFalse("the shared package folder was read-only");
        (await CoderTestBed.SnapshotOfAsync(bed.Main)).Should().BeEquivalentTo(mainBefore, "not one byte of the main checkout changed");
        File.Exists(Path.Combine(bed.Main, ".git", "from-unit.txt")).Should().BeFalse();
        File.ReadAllText(bed.Tree.GitEntry).Should().Be(bed.Tree.ExpectedPointer, "the .git pointer of the worktree was not touched");
    }

    [Fact]
    public async Task TheUnit_HidesTheHostsHome_RunsInAUserNamespace_WithNoNewPrivileges_AndAMemoryCeilingThatKills()
    {
        NeedAUserManager();
        Assert.SkipWhen(Directory.GetFileSystemEntries("/home").Length == 0 && Directory.GetFileSystemEntries("/root").Length == 0, "this host has nothing in /home or /root, so hiding them cannot be seen");
        await using var bed = await BoundaryBed.CreateAsync();
        const string script = """
            echo "home=$(ls -A /home /root /run/user /mnt 2>/dev/null | tr -d '\n')"
            echo "uid_map=$(tr -s ' ' < /proc/self/uid_map)"
            echo "$(grep NoNewPrivs /proc/self/status | tr -d '\t')"
            cg=$(cut -d: -f3 /proc/self/cgroup)
            echo "memory.max=$(cat /sys/fs/cgroup$cg/memory.max)"
            echo "memory.swap.max=$(cat /sys/fs/cgroup$cg/memory.swap.max)"
            """;

        var run = await bed.ShellAsync(script);

        var said = run.Result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        said.Should().Contain("home=/home:/mnt:/root:/run/user:", "ProtectHome=tmpfs and the empty /run/user and /mnt: the four folders are there and not one entry of the host's is in them");
        said.Should().Contain("uid_map= 1000 1000 1", "a user namespace with the one user in it, not the host's full range");
        said.Should().Contain("NoNewPrivs:1");
        said.Should().Contain($"memory.max={bed.Job.MemoryMegabytes * 1024L * 1024L}", "the cgroup of the unit has the ceiling");
        said.Should().Contain("memory.swap.max=0", "without it the swap absorbs the excess and nothing is killed (RESULTS_spikes_2026-11-23 §2)");
    }

    [Fact]
    public async Task TheEnvironment_InsideTheUnit_IsTheAllowListAlone_NoVendorKey_NoCoaiName_NoSocket()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        var mark = Guid.NewGuid().ToString("N")[..10];
        var canaries = new[] { $"COAI_T4_CANARY_{mark}", $"T4_CANARY_{mark}_API_KEY", $"T4_CANARY_{mark}_TOKEN" };
        await SetManagerEnvironmentAsync(bed, canaries);
        try
        {
            var inside = await EnvironmentNamesAsync(bed, bed.Boundary());
            var withoutEnvI = await EnvironmentNamesWithoutEnvIAsync(bed);

            withoutEnvI.Should().Contain(canaries, "POSITIVE CONTROL: the unit gets the user manager's environment, so without env -i the canaries are in it");
            inside.Should().NotContain(canaries);
            inside.Should().NotContain(name => name.StartsWith("COAI_", StringComparison.Ordinal) || name.Contains("API_KEY", StringComparison.Ordinal) || name.Contains("TOKEN", StringComparison.Ordinal));
            inside.Should().NotContain(["SSH_AUTH_SOCK", "DBUS_SESSION_BUS_ADDRESS", "GPG_AGENT_INFO", "XDG_RUNTIME_DIR"]);
            inside.Should().BeEquivalentTo(["PATH", "HOME", "DOTNET_CLI_HOME", "NUGET_PACKAGES", "NUGET_FALLBACK_PACKAGES", "npm_config_cache", "TMPDIR", "LANG", "TERM", "GIT_TERMINAL_PROMPT", "NO_COLOR"], "exactly the allow-list");
        }
        finally
        {
            await UnsetManagerEnvironmentAsync(bed, canaries);
        }
    }

    private static async Task<IReadOnlyList<string>> EnvironmentNamesAsync(BoundaryBed bed, CheckBoundary boundary)
    {
        var run = await bed.CommandAsync(["/usr/bin/env"], new Dictionary<string, string?> { ["NO_COLOR"] = "1" }, "env", boundary: boundary);
        run.Result.ExitCode.Should().Be(0, run.Result.StdErr);

        return [.. run.Result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('=')[0])];
    }

    /// <summary>The positive control: the SAME unit with <c>-i</c> taken from <c>env</c>, started straight through the launcher — the preflight would (rightly) refuse it, so it is not admitted — prints what the user manager hands every unit.</summary>
    private static async Task<IReadOnlyList<string>> EnvironmentNamesWithoutEnvIAsync(BoundaryBed bed)
    {
        var arguments = BoundaryUnit.Arguments(bed.Host, bed.Job, $"coai-check-{bed.JobId}-ctl", CheckNetwork.Private, TimeSpan.FromSeconds(60), new Dictionary<string, string?>(), ["/usr/bin/env"], all => [.. all.Where(argument => argument != "-i")]);
        var run = await bed.Launcher.RunAsync(new ProcessRequest("systemd-run", arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60) });
        run.ExitCode.Should().Be(0, run.StdErr);

        return [.. run.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('=')[0])];
    }

    private static async Task SetManagerEnvironmentAsync(BoundaryBed bed, string[] names)
    {
        var set = await bed.Launcher.RunAsync(new ProcessRequest("systemctl", ["--user", "set-environment", .. names.Select(name => $"{name}=canary")], bed.Worktree));
        set.ExitCode.Should().Be(0, set.StdErr);
    }

    private static async Task UnsetManagerEnvironmentAsync(BoundaryBed bed, string[] names) =>
        await bed.Launcher.RunAsync(new ProcessRequest("systemctl", ["--user", "unset-environment", .. names], bed.Worktree));
}
