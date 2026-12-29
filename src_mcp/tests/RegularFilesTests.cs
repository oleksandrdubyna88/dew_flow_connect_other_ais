using System.Diagnostics;
using System.Net.Sockets;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <see cref="RegularFiles"/>, the Linux leg ported from wsl_care (DL2 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>; S-V14): a file a
/// person NAMED is read only when it is a regular file their own account alone may write, only up to the cap of bytes actually read, and
/// never through a link — all judged from one open descriptor. A FIFO, a socket or a device is refused at once, never waited on.
/// </summary>
/// <remarks>
/// The pure rows (the cap, the ownership Theory, the <c>statx</c> offsets) run everywhere. The rows that need a Linux file — a FIFO,
/// <c>/dev/zero</c>, a unix socket, a mode, a symbolic link — skip on Windows and run on the ubuntu CI job; no host here can make
/// another uid's file without root, so that arm is the pure ownership row.
/// </remarks>
public sealed class RegularFilesTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("regular-files-");

    public void Dispose() => _root.Dispose();

    private static uint Me => RegularFiles.EffectiveUid();

    private string Own(string name, byte[] bytes, UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite)
    {
        var path = _root.At(name);
        File.WriteAllBytes(path, bytes);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }

        return path;
    }

    private static void OnLinux() => Assert.SkipUnless(OperatingSystem.IsLinux(), "a Linux file (a FIFO, a socket, a mode, a symlink): runs on the Linux legs");

    /// <summary>A file coai links is its owner's alone: another uid, or a group / other write bit, is a refusal naming which.</summary>
    [Theory]
    [InlineData(1000u, 0x81A4, 1000u, "")]
    [InlineData(1000u, 0x8180, 1000u, "")]
    [InlineData(1000u, 0x81A0, 1000u, "")]
    [InlineData(1000u, 0x81A4, 0u, "owned by uid 1000, not uid 0")]
    [InlineData(1000u, 0x81B4, 1000u, "writable by group or others (mode 664)")]
    [InlineData(1000u, 0x81A6, 1000u, "writable by group or others (mode 646)")]
    public void A_file_of_another_owner_or_a_wide_mode_is_refused(uint fileOwner, int mode, uint owner, string problem) =>
        RegularFiles.OwnershipProblem(fileOwner, mode, owner).Should().Be(problem, "a file owned by uid 1000 was admitted for another user, or a group-writable one was admitted");

    [Fact]
    public async Task A_fifo_a_socket_and_a_device_are_refused_at_once_never_waited_on_nor_streamed()
    {
        OnLinux();
        var fifo = _root.At("shown.fifo");
        using (var made = Process.Start(new ProcessStartInfo("mkfifo", [fifo]) { UseShellExecute = false })!)
        {
            await made.WaitForExitAsync(TestContext.Current.CancellationToken);
            made.ExitCode.Should().Be(0, "the fixture's FIFO must exist, or this proves nothing");
        }

        // A Unix socket path holds at most 108 characters. The run folder is owner-form (E5 S3: seven longer than before), so a socket under it or under _root overran on
        // machines whose TMPDIR is 27-33 characters long; this one lives in a SHORT owned folder made directly in the machine's temp, and is removed with it.
        using var socketRoot = Leftovers.OwnedDir.Create("s", RunTemp.Real);
        var socket = Path.Combine(socketRoot.Path, "shown.sock");
        using var bound = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        bound.Bind(new UnixDomainSocketEndPoint(socket));

        var read = Task.Run(() => (RegularFiles.ReadOwned(fifo, 64, Me), RegularFiles.ReadOwned("/dev/zero", 64, Me), RegularFiles.ReadOwned("/dev/null", 64, Me), RegularFiles.ReadOwned(socket, 64, Me)),
            TestContext.Current.CancellationToken);
        var finished = await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)) == read;
        if (!finished)
        {
            await using var writer = new FileStream(fifo, FileMode.Open, FileAccess.Write); // releases the blocked reader
        }

        finished.Should().BeTrue("the judgement blocked on a FIFO: an open that could block is never made");
        var (fromFifo, fromZero, fromNull, fromSocket) = await read;
        fromFifo.Should().BeOfType<FileReadResult.Unreadable>().Which.Reason.Should().Contain("a FIFO");
        fromZero.Should().BeOfType<FileReadResult.Unreadable>().Which.Reason.Should().Contain("a device", "/dev/zero streams for ever if the type is not asked first");
        fromNull.Should().BeOfType<FileReadResult.Unreadable>().Which.Reason.Should().Contain("a device");
        fromSocket.Should().BeOfType<FileReadResult.Unreadable>().Which.Reason.Should().Contain("a socket");
    }

    [Fact]
    public void A_symbolic_link_is_refused_never_followed()
    {
        OnLinux();
        var target = Own("target", "MISTRAL_API_KEY=sk-test-canary\n"u8.ToArray());
        var link = _root.At("link");
        File.CreateSymbolicLink(link, target);

        RegularFiles.ReadOwned(link, DotenvNames.MaxBytes, Me).Should().BeOfType<FileReadResult.Unreadable>().Which.Reason.Should().StartWith("a symbolic link, never followed");
        RegularFiles.ReadOwned(target, DotenvNames.MaxBytes, Me).Should().BeOfType<FileReadResult.Content>("the positive companion: the same bytes, read by the file's own name");
    }
}
