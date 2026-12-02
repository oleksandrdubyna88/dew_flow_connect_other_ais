using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t3, the security verify (E5-S8): no slot descriptor is inherited by a child that has done <c>exec</c>, MEASURED — a child is started and asked which descriptors it holds — not read off a constant. A child that kept one would hold a slot (or <c>slots.lock</c>) for as long as it lives,
/// and no coder job could end it by closing the file. The probe is proved able to say yes by a descriptor opened with no <c>O_CLOEXEC</c>, which the child does hold.
/// </summary>
/// <remarks>Serial, like the broker's class: a process that starts holds a copy of every open descriptor of this one between its fork and its exec, so a slot file of another class can look busy for that moment.</remarks>
[SupportedOSPlatform("linux")]
[Collection("fakecli-env")]
public sealed class ASlotDescriptorsAreNotInheritedTests : IDisposable
{
    private readonly TempDir _bed = TempDir.For("coai-slot-cloexec-");

    public ASlotDescriptorsAreNotInheritedTests()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the slot files are held with flock");
    }

    public void Dispose() => _bed.Dispose();

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int Open(string path, int flags);

    [DllImport("libc", EntryPoint = "close")]
    private static extern int Close(int fd);

    private static string Run(string script)
    {
        var start = new ProcessStartInfo("/bin/sh") { RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(script);
        using var child = Process.Start(start)!;
        var said = child.StandardOutput.ReadToEnd();
        child.WaitForExit();

        return said;
    }

    [Fact]
    public void S8_ASlotFileAndTheLockFile_AreNotInAChildAfterExec_WhileADescriptorWithNoCloexecIs()
    {
        var opened = SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? _bed.At("slots") : null, _bed.At("home"));
        var directory = opened.Should().BeOfType<SlotOpened.Ready>().Subject.Directory;
        var slot = directory.Take("heavy-0").Should().BeOfType<Hold.Taken>().Subject.Stream;
        var gate = directory.Take(SlotDirectory.LockName).Should().BeOfType<Hold.Taken>().Subject.Stream;
        var control = Open("/dev/null", 0);
        try
        {
            control.Should().BeGreaterThan(2, "the control descriptor was opened");
            var slotFd = (int)slot.SafeFileHandle.DangerousGetHandle();
            var lockFd = (int)gate.SafeFileHandle.DangerousGetHandle();

            var said = Run($"for n in {slotFd} {lockFd} {control}; do if [ -e /proc/self/fd/$n ]; then echo open-$n; else echo closed-$n; fi; done");

            said.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().Equal([$"closed-{slotFd}", $"closed-{lockFd}", $"open-{control}"], "the child does not hold a slot descriptor, and the probe can see a descriptor that was inherited");
        }
        finally
        {
            _ = Close(control);
            slot.Dispose();
            gate.Dispose();
        }
    }
}
