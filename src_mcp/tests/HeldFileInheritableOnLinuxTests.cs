using System.Diagnostics;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Platform;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// L-N1 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c> (DL8; S-K4 and S-K5), on the primitive itself: <c>HeldFile.Take(path, inheritable: true)</c> on Linux. On Unix .NET turns a share mode into an
/// advisory <c>flock</c>; two facts are unproven there — (a) that the combined share mode <c>None | Inheritable</c> still takes an EXCLUSIVE lock, (b) that the descriptor reaches a child started after
/// the take and outlives its opener. Each arm is its own test, so a red names exactly the premise that broke.
/// </summary>
/// <remarks>
/// <para><b>Prediction, from the source and not yet from a run.</b> .NET's <c>SafeFileHandle.Unix.cs</c> (v10.0.11, read 2026-10-16) chooses <c>LOCK_EX</c> only when <c>share == FileShare.None</c> EXACTLY — otherwise
/// <c>LOCK_SH</c> — and adds <c>O_CLOEXEC</c> only when <c>Inheritable</c> is absent. So (a) is predicted to FAIL on Linux — an inheritable take is a shared lock: a second INHERITABLE take also succeeds,
/// while a non-inheritable one (<c>LOCK_EX</c>) is refused — and (b) to hold. The ubuntu CI job is the observation; the decision it feeds (the native take, or the pinned remark) is A2 §3.3's, not this file's.</para>
/// <para>The tree hold of the product, <c>KimiCredentialsLock.HoldTree</c>, is the same primitive keyed by a sign-in folder; its Linux test, over the identity key, is built on this one once the key exists.
/// No test holds an inheritable handle in the test host (<c>NoTestHoldsAnInheritableHandleTests</c>): every inheritable take here is a <c>FakeCli hold-file</c> child.</para>
/// </remarks>
public sealed class HeldFileInheritableOnLinuxTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly TempDir _dir = TempDir.For("heldfile-");

    private readonly List<Process> _children = [];

    private string LockFile => _dir.At("tree.lock");

    public void Dispose()
    {
        foreach (var child in _children.Where(child => !child.HasExited))
        {
            child.Kill();
        }

        _children.ForEach(child => child.Dispose());
        _dir.Dispose();
    }

    private static string FakeCli => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private Process Start(params string[] arguments)
    {
        var info = new ProcessStartInfo(FakeCli) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        var process = Process.Start(info)!;
        _children.Add(process);

        return process;
    }

    /// <summary>The holder as a child: <c>held &lt;grandchild pid&gt;</c> on stdout once it has taken the inheritable hold and started its sleeping grandchild.</summary>
    private async Task<(Process Holder, Process Grandchild)> HolderAsync()
    {
        var holder = Start("hold-file", "hold", LockFile);
        var line = await holder.StandardOutput.ReadLineAsync().WaitAsync(Patience, TestContext.Current.CancellationToken);
        if (line is null)
        {
            await holder.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.Fail($"the child ended (exit {holder.ExitCode}) without taking its hold: {await holder.StandardError.ReadToEndAsync()}");
        }

        line.Should().StartWith("held ", "the child takes its hold before it says so");
        var grandchild = Process.GetProcessById(int.Parse(line[5..]));
        _children.Add(grandchild);

        return (holder, grandchild);
    }

    /// <summary>A second inheritable take, in a child of its own: <c>taken</c>, <c>busy</c> or <c>unusable</c>.</summary>
    private async Task<string> InheritableTryAsync()
    {
        var attempt = Start("hold-file", "try", LockFile);
        var answer = await attempt.StandardOutput.ReadLineAsync().WaitAsync(Patience, TestContext.Current.CancellationToken);
        await attempt.WaitForExitAsync(TestContext.Current.CancellationToken);

        return answer ?? $"nothing (exit {attempt.ExitCode}): {await attempt.StandardError.ReadToEndAsync()}";
    }

    /// <summary>Whether the file is Held at EVERY probe for 1.5 s — never one probe: rundown after a process exit takes a moment.</summary>
    private static async Task<bool> StaysHeldAsync(string path)
    {
        var until = DateTime.UtcNow.AddMilliseconds(1500);
        while (DateTime.UtcNow < until)
        {
            if (HeldFile.Probe(path) != LockProbe.Held)
            {
                return false;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        return true;
    }

    [Fact]
    public void AnInheritableHold_IsOnlyEverWindowsOrLinuxs_NeverDotNetsSharedFlockOnAnotherHost()
    {
        HeldFile.InheritableSupported(HostKind.Windows).Should().BeTrue();
        HeldFile.InheritableSupported(HostKind.Linux).Should().BeTrue();
        HeldFile.InheritableSupported(HostKind.MacOs).Should().BeFalse("on any other host .NET's FileShare.None | Inheritable is a SHARED flock (L-N1): two holders, not one");

        var refused = HeldFile.UnsupportedInheritable().Should().BeOfType<Hold.Unusable>().Subject;

        refused.Cause.Should().BeOfType<PlatformNotSupportedException>().Which.Message.Should().Contain("Windows and Linux");
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    public async Task ATakeWhoseStreamCannotBeMade_ClosesItsDescriptor_AndLeavesTheFileFree()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the native take is Linux's");

        var hold = LinuxHeldFile.TakeInheritable(LockFile, _ => throw new IOException("the stream could not be made"));

        hold.Should().BeOfType<Hold.Unusable>().Which.Cause.Message.Should().Contain("the stream could not be made");
        // Free is waited for, a short time, and not asked once. O_CLOEXEC closes a descriptor at exec, not at fork: a process that a test on another thread forks between our open and our close holds
        // a copy of the open file description until its own exec, and the flock lives on for that moment after our close (run 49505767815: Held once, Free a moment later). A descriptor that REALLY
        // leaked is never free, so a leak still fails here, after the wait.
        (await Polls.Until(() => HeldFile.Probe(LockFile) == LockProbe.Free, TimeSpan.FromSeconds(2)))
            .Should().BeTrue("the descriptor leaked with its flock: nobody else can take the file until this process exits");
    }

    /// <summary>
    /// The product cause of the flake of the test above (it failed twice in the coverage run, where tests run in parallel and slowly): the descriptor was opened WITHOUT <c>O_CLOEXEC</c> from the start, so a process another test started on another thread
    /// between the <c>open</c> and the close on the failure path inherited the descriptor — and with it the open file description, whose <c>flock</c> then outlived the close. The descriptor must be close-on-exec until the take has succeeded; only then is it handed
    /// to every child.
    /// </summary>
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    public void TheDescriptor_IsCloseOnExec_WhileTheStreamIsBeingMade_AndInheritable_OnceTheTakeSucceeded()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the native take is Linux's");
        const long closeOnExec = 0x80000;
        long during = -1;
        var hold = LinuxHeldFile.TakeInheritable(LockFile, handle =>
        {
            during = FlagsOf(handle);

            return new FileStream(handle, FileAccess.ReadWrite, bufferSize: 0);
        });

        var taken = hold.Should().BeOfType<Hold.Taken>().Subject;
        try
        {
            (during & closeOnExec).Should().Be(closeOnExec, "a process started while the stream is being made must not inherit a descriptor whose take has not succeeded");
            (FlagsOf(taken.Stream.SafeFileHandle) & closeOnExec).Should().Be(0, "a take that succeeded is inherited by every child: that is what the tree hold wants");
        }
        finally
        {
            taken.Stream.Dispose();
        }
    }

    /// <summary>The <c>flags:</c> line of the descriptor in <c>/proc/self/fdinfo</c>: the octal open flags, <c>O_CLOEXEC</c> (<c>02000000</c>) among them.</summary>
    private static long FlagsOf(Microsoft.Win32.SafeHandles.SafeFileHandle handle) =>
        Convert.ToInt64(File.ReadAllLines($"/proc/self/fdinfo/{handle.DangerousGetHandle()}").Single(line => line.StartsWith("flags:", StringComparison.Ordinal))["flags:".Length..].Trim(), 8);

    [Fact]
    public async Task L_N1a_ANonInheritableTake_BesideAnInheritableHold_IsBusy()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "L-N1 asks what .NET does on Linux; the Windows share mode is the kernel's");
        await HolderAsync();

        var hold = HeldFile.Take(LockFile);
        try
        {
            hold.Should().BeOfType<Hold.Busy>("a non-inheritable take beside an inheritable hold succeeded — the hold is not a lock at all");
        }
        finally
        {
            if (hold is Hold.Taken taken)
            {
                taken.Stream.Dispose();
            }
        }
    }

    /// <summary>One <c>FLOCK</c> line of <c>/proc/locks</c> for the file: <c>1: FLOCK  ADVISORY  WRITE 1234 08:01:131073 0 EOF</c> — class, kind (<c>READ</c> shared, <c>WRITE</c> exclusive), and device:inode (hex, hex, decimal).</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    private static string[] FlockKindsOf(string path)
    {
        var status = ((StatxRead.Read)LinuxStatx.OfPath(path, 0, LinuxStatx.StatxType | LinuxStatx.StatxIno)).Status;

        return [.. File.ReadAllLines("/proc/locks")
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(fields => fields is [_, "FLOCK", "ADVISORY", _, _, var device, ..] && IsDevice(device, status))
            .Select(fields => fields[3])];
    }

    private static bool IsDevice(string field, FileStatus status) =>
        field.Split(':') is [var major, var minor, var inode]
        && Convert.ToUInt32(major, 16) == status.DeviceMajor && Convert.ToUInt32(minor, 16) == status.DeviceMinor && ulong.Parse(inode, System.Globalization.CultureInfo.InvariantCulture) == status.Inode;

    /// <summary>The DIRECT observation behind (a): not "was the second take busy" but what kind of lock the kernel's own table says the inheritable hold is.</summary>
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    public async Task L_N1a_ProcLocks_NamesTheKindOfFlockTheInheritableHoldTook()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "L-N1 asks what .NET does on Linux; /proc/locks is Linux's");
        await HolderAsync();

        var kinds = FlockKindsOf(LockFile);

        kinds.Should().ContainSingle("one open file description holds the hold, however many processes inherited it: /proc/locks lists ONE FLOCK ADVISORY line for the file")
            .Which.Should().BeOneOf("READ", "WRITE");
        TestContext.Current.SendDiagnosticMessage($"L-N1: the inheritable HeldFile take is FLOCK ADVISORY {kinds[0]} — READ is shared (LOCK_SH), WRITE is exclusive (LOCK_EX)");
        kinds[0].Should().Be("WRITE", "the inheritable hold is HeldFile's native flock(LOCK_EX) (A2 §3.3, LinuxHeldFile): /proc/locks must list FLOCK ADVISORY WRITE. It listed READ on the ubuntu CI job (2026-10-16) while .NET's own take "
            + "(FileShare.None | Inheritable is LOCK_SH there) was in use, which is what made a second inheritable take succeed — DL8 needs it exclusive");
    }

    [Fact]
    public async Task L_N1a_ASecondInheritableTake_IsBusy_TheLockIsExclusive()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "L-N1 asks what .NET does on Linux; the Windows share mode is the kernel's");
        await HolderAsync();

        var answer = await InheritableTryAsync();

        answer.Should().Be("busy", "a second take of an inheritable hold succeeded — the lock is shared, not exclusive (S-K4)");
    }

    [Fact]
    public async Task L_N1b_TheHold_SurvivesItsOpenersSigkill_WhileTheGrandchildLives()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "L-N1 asks what .NET does on Linux; the Windows handle inheritance is the kernel's");
        var (holder, grandchild) = await HolderAsync();

        holder.Kill();
        await holder.WaitForExitAsync(TestContext.Current.CancellationToken);

        (await StaysHeldAsync(LockFile)).Should().BeTrue("the hold did not survive its opener's SIGKILL while the grandchild lived — the descriptor was not inherited (O_CLOEXEC) (S-K5)");

        grandchild.Kill();
        await grandchild.WaitForExitAsync(TestContext.Current.CancellationToken);

        (await Polls.Until(() => HeldFile.Probe(LockFile) == LockProbe.Free, Patience)).Should().BeTrue("the hold should be free once the last inheritor is gone");
    }
}
