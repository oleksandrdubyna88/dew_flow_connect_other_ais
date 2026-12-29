using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s2 t4, DoD d3: before each job a preflight with no model runs the exact property set and asks the OS every item — a write to the main checkout fails, a write to its <c>.git</c> fails, <c>systemd-run --user true</c> fails, a Windows
/// <c>.exe</c> in the worktree does not run, HOME is not the real HOME, a worktree write works — and a wrong answer refuses the job with a sentence, before any step. No user manager, native Windows and macOS are refused.
/// </summary>
/// <remarks>
/// <para><b>Every item is proved to be able to say no.</b> A preflight that always answers "ok" passes a healthy-machine test and nothing else, so each item has a case that DEGRADES the unit — one property taken away, or the environment left alone — and
/// sees that very item refuse the job. The degrade seam rewrites the finished <c>systemd-run</c> argument list (<c>CheckBoundary.Degrade</c>, internal, a test-only door).</para>
/// <para>Real units on temp folders only; skipped, with the reason, without a user manager.</para>
/// </remarks>
public sealed class ACheckBoundaryPreflightTests
{
    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    private static async Task<BoundaryAdmission> AdmitAsync(BoundaryBed bed, Func<IReadOnlyList<string>, IReadOnlyList<string>>? degrade = null, CheckNetwork network = CheckNetwork.Private) =>
        await bed.Boundary(degrade).AdmitAsync(bed.Job, [network]);

    public static TheoryData<string, string> Degrades => new()
    {
        { "worktree-write", "no writable worktree" },
        { "main-hidden", "main checkout writable" },
        { "git-readonly", ".git pointer writable" },
        { "no-user-manager-inside", "bus and env reachable" },
        { "windows-exe", "WSL interop reachable" },
        { "home-is-the-jobs", "HOME is the real one" },
        { "tmp-is-the-jobs", "no per-job temp folder" },
        { "coder-folder-hidden", "the whole job folder bound again, the coder's folder with it" },
        { "network-state", "host network under a private step" },
        { "no-sockets-no-interop", "/mnt visible" },
        { "clean-environment", "no env -i" },
    };

    [Theory]
    [MemberData(nameof(Degrades))]
    public async Task OneItemGoingWrong_RefusesTheJob_NamingThatItem_BeforeAnyStep(string item, string how)
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        SkipWhereTheHostCannotShowIt(item, bed);
        var launches = bed.Launcher.Requests.Count;

        var admission = await AdmitAsync(bed, Degrade(item, bed));

        var refused = admission.Should().BeOfType<BoundaryAdmission.Refused>($"{how}: the preflight must see it: {admission}").Subject;
        refused.Sentence.Should().Contain(item).And.Contain("refused before any check ran");
        refused.Record.Preflight.Single(row => row.Item == item).Held.Should().BeFalse($"{item} is the row that said no");
        bed.Launcher.Requests.Skip(launches).Select(request => request.Executable).Should().OnlyContain(executable => executable == "systemd-run" || executable == "systemctl", "only the preflight unit and its control ran: no step");
    }

    private static void SkipWhereTheHostCannotShowIt(string item, BoundaryBed bed)
    {
        Assert.SkipWhen(item == "windows-exe" && bed.Host.WindowsProgram.Length == 0, "this host has no WSL interop, so there is no Windows program to try");
        Assert.SkipWhen(item == "network-state" && Directory.GetDirectories("/sys/class/net").Select(Path.GetFileName).SequenceEqual(["lo"]), "this host has no network interface but lo, so a host network looks the same as a private one");
        Assert.SkipWhen(item == "no-sockets-no-interop" && Directory.GetFileSystemEntries("/mnt").Length == 0, "/mnt is empty on this host");
        Assert.SkipWhen(item == "no-user-manager-inside" && Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is null, "no XDG_RUNTIME_DIR in this process, so no bus path to hand a degraded unit");
    }

    private static Func<IReadOnlyList<string>, IReadOnlyList<string>> Degrade(string item, BoundaryBed bed) => arguments => item switch
    {
        "worktree-write" => Drop(arguments, $"BindPaths={bed.Worktree}"),
        "main-hidden" => Replace(arguments, $"TemporaryFileSystem={bed.Main}:ro", $"BindReadOnlyPaths={bed.Main}"),
        "git-readonly" => Drop(arguments, $"BindReadOnlyPaths={bed.Worktree}/.git"),
        "no-user-manager-inside" => Drop(Drop(Drop(arguments, "-i"), "TemporaryFileSystem=/run/user"), "ProtectHome=tmpfs"),
        "windows-exe" => Drop(arguments, "InaccessiblePaths=-/run/WSL"),
        "home-is-the-jobs" => Replace(arguments, $"HOME={bed.Job.HomeFolder}", $"HOME={bed.Host.RealHome}"),
        "tmp-is-the-jobs" => Drop(arguments, $"BindPaths={bed.Job.TempFolder}:{BoundaryUnit.UnitTemp}"),
        "coder-folder-hidden" => Replace(arguments, $"TemporaryFileSystem={bed.Job.JobRoot}:ro", $"BindPaths={bed.Job.JobRoot}"),
        "network-state" => Replace(arguments, "PrivateNetwork=yes", "PrivateNetwork=no"),
        "no-sockets-no-interop" => Drop(arguments, "TemporaryFileSystem=/mnt"),
        _ => Drop(arguments, "-i"),
    };

    /// <summary>The list without that argument — and without the <c>-p</c> before it when it is a property.</summary>
    private static string[] Drop(IReadOnlyList<string> arguments, string what)
    {
        var at = arguments.ToList().IndexOf(what);
        at.Should().BeGreaterThan(-1, $"the degrade must find '{what}' in the real argument list, or it proves nothing");
        var drop = at > 0 && arguments[at - 1] == "-p" ? 2 : 1;

        return [.. arguments.Take(at - (drop - 1)), .. arguments.Skip(at + 1)];
    }

    private static string[] Replace(IReadOnlyList<string> arguments, string what, string with)
    {
        var at = arguments.ToList().IndexOf(what);
        at.Should().BeGreaterThan(-1, $"the degrade must find '{what}' in the real argument list, or it proves nothing");

        return [.. arguments.Take(at), with, .. arguments.Skip(at + 1)];
    }

    /// <summary>A key folder the unit WOULD see: inside the worktree, which every unit binds. The main checkout is hidden whole now, and a folder under the temp folders is out of sight anyway, so neither would prove the hiding does anything.</summary>
    private static string KeysInTheMainCheckout(BoundaryBed bed)
    {
        var folder = Path.Combine(bed.Worktree, "keys-under-test");
        Directory.CreateDirectory(Path.Combine(folder, "claude"));
        File.WriteAllText(Path.Combine(folder, "claude", "k-000000000000.key"), "made-up\n");

        return folder;
    }

    [Fact]
    public async Task TheKeyFolder_IsHiddenFromACheckUnit_AndTheRowGoesRedWhenTheHidingIsTakenAway()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        var keys = KeysInTheMainCheckout(bed);
        var job = bed.Job with { KeysFolder = keys };
        var hide = $"InaccessiblePaths=-{keys}";

        var healthy = await bed.Boundary().AdmitAsync(job, [CheckNetwork.Private]);
        var admitted = healthy.Should().BeOfType<BoundaryAdmission.Admitted>(healthy.ToString()).Subject;
        admitted.Records[CheckNetwork.Private].Properties.Should().Contain(hide);
        admitted.Records[CheckNetwork.Private].Preflight.Single(row => row.Item == "keys-folder-hidden").Held.Should().BeTrue();

        var broken = await bed.Boundary(arguments => Drop(arguments, hide)).AdmitAsync(job, [CheckNetwork.Private]);
        var refused = broken.Should().BeOfType<BoundaryAdmission.Refused>(broken.ToString()).Subject;
        refused.Sentence.Should().Contain("keys-folder-hidden");
        refused.Record.Preflight.Single(row => row.Item == "keys-folder-hidden").Held.Should().BeFalse();
    }

    [Fact]
    public async Task AKeyPathThatCannotBeHidden_RefusesTheJobBeforeAnyUnit()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        var launches = bed.Launcher.Requests.Count;

        var admission = await bed.Boundary().AdmitAsync(bed.Job with { KeysFolder = "/a folder/with a space" }, [CheckNetwork.Private]);

        admission.Should().BeOfType<BoundaryAdmission.Refused>().Which.Sentence.Should().Contain("cannot be hidden");
        bed.Launcher.Requests.Count.Should().Be(launches, "no unit was started");
    }

    [Fact]
    public async Task ThePersonsSignInFile_IsHiddenFromACheckUnit_AndTheRowGoesRedWhenTheHidingIsTakenAway()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        var home = Path.Combine(bed.Main, ".git", "stand-in-home");
        Directory.CreateDirectory(Path.Combine(home, ".claude"));
        var file = Path.Combine(home, ".claude", ".credentials.json");
        File.WriteAllText(file, "made-up-sign-in-line-not-a-credential\n");
        var host = bed.Host with { RealHome = home };
        var hide = $"InaccessiblePaths=-{file}";

        var healthy = await bed.Boundary(host: host).AdmitAsync(bed.Job, [CheckNetwork.Private]);
        healthy.Should().BeOfType<BoundaryAdmission.Admitted>(healthy.ToString()).Which.Records[CheckNetwork.Private].Properties.Should().Contain(hide);

        var broken = await bed.Boundary(arguments => Drop(arguments, hide), host).AdmitAsync(bed.Job, [CheckNetwork.Private]);
        broken.Should().BeOfType<BoundaryAdmission.Refused>(broken.ToString()).Which.Sentence.Should().Contain("sign-in-not-in-unit");
    }

    [Fact]
    public async Task AJobFolderThatLiesBehindALink_IsRefusedBeforeAnyUnit_ForTheChecksAndForTheCoder()
    {
        NeedAUserManager();
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a privilege on Windows");
        await using var bed = await BoundaryBed.CreateAsync();
        var real = Path.Combine(bed.Parent(), "real-jobs");
        Directory.CreateDirectory(real);
        var link = Path.Combine(bed.Parent(), "linked-jobs");
        Directory.CreateSymbolicLink(link, real);
        bed.UseJobRoot(Path.Combine(link, "job"));
        var launches = bed.Launcher.Requests.Count;

        var checks = await bed.Boundary().AdmitAsync(bed.Job, [CheckNetwork.Private]);
        var coder = await new CoderBoundary(bed.Launcher, bed.Host).AdmitAsync(bed.Job, "/bin/true");

        checks.Should().BeOfType<BoundaryAdmission.Refused>(checks.ToString()).Which.Sentence.Should().Contain("not its own real path");
        coder.Should().BeOfType<BoundaryAdmission.Refused>(coder.ToString()).Which.Sentence.Should().Contain("not its own real path");
        bed.Launcher.Requests.Skip(launches).Should().BeEmpty("no unit was started for a folder that is spelled through a link");
    }

    [Fact]
    public async Task NoUserManager_IsRefused_WithASentence_AndNoStepStarts()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();

        foreach (var program in new[] { "/bin/false", "/nonexistent/coai-systemd-run" })
        {
            var host = bed.Host with { SystemdRun = program };
            var launches = bed.Launcher.Requests.Count;

            var admission = await bed.Boundary(host: host).AdmitAsync(bed.Job, [CheckNetwork.Private]);

            var refused = admission.Should().BeOfType<BoundaryAdmission.Refused>().Subject;
            refused.Sentence.Should().Contain("user-manager").And.Contain("refused before any check ran");
            refused.Record.Preflight.Should().ContainSingle().Which.Held.Should().BeFalse();
            bed.Launcher.Requests.Skip(launches).Select(request => request.Executable).Should().OnlyContain(executable => executable == program || executable == "systemctl", "nothing but the preflight unit was started");
        }
    }
}
