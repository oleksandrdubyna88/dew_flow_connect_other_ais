using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>The kernel owner is the scope key (rule §3, "scope evidence"): the name selects, the file system
/// authorises. POSIX: the entry's own uid is the caller's real uid. Windows (owner decision 2): the entry is
/// inside the caller's profile AND its owner SID is the caller's user SID — both read from one handle that opens
/// the entry itself. Any failure is "not mine".</summary>
public sealed class ScopeTests : IDisposable
{
    private readonly OwnedScope _owned = DarwinLayout.FreshOwnedScope();

    public void Dispose() => _owned.Dispose();

    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    private static void PosixFifoSwappedIn(string scratch)
    {
        var claim = Path.Combine(scratch, "claim");
        File.WriteAllText(claim, "u1:h@linux:1\n");
        var fifo = Path.Combine(scratch, "fifo");
        PosixFifo.Make(fifo);

        // The scope-key seam runs after the identity check and before the first byte is read: the swap lands exactly between the two.
        var read = Task.Run(() => Scope.ReadClaimText(claim, _ =>
        {
            File.Move(fifo, claim, overwrite: true);
            return true;
        }));
        try
        {
            read.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue("a FIFO is refused by its type; the open must not wait for a writer");
            read.Result.Should().BeOfType<ClaimRead.Unreadable>().Which.Reason.Should().BeNull();
        }
        finally
        {
            PosixFifo.ReleaseReaders(claim); // a hung open (the defect) would hold its thread for ever
        }
    }

    [SupportedOSPlatform("windows")]
    private static void WindowsVerifiedRead(string scratch)
    {
        var claim = Path.Combine(scratch, "claim");
        File.WriteAllText(claim, "u1:h@windows:1\n");
        var judged = Native.IdentityOf(claim)!.Value;
        Encoding.UTF8.GetString(Native.ReadVerifiedRegular(claim, judged, 513)!).Should().Be("u1:h@windows:1\n", "premise: the judged file reads");

        var name = "mcp-leftovers-" + Guid.NewGuid().ToString("N");
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1); // nobody writes to it: a read would block for ever
        var pipe = Task.Run(() => Native.ReadVerifiedRegular(@"\\.\pipe\" + name, judged, 513));
        pipe.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue("a named pipe is refused by its file type, not read");
        pipe.Result.Should().BeNull();
        Native.ReadVerifiedRegular(@"\\.\NUL", judged, 513).Should().BeNull("a device is not a disk file");

        var swapped = Path.Combine(scratch, "swapped");
        File.WriteAllText(swapped, "u1:h@windows:2\n");
        Native.ReadVerifiedRegular(swapped, judged, 513).Should().BeNull("another file than the one judged: the 128-bit id differs");
    }

    [SupportedOSPlatform("windows")]
    private static bool WindowsMeasuredIsMine(string file)
    {
        // The measured answer from independent reads: the managed ACL API for the owner, full paths for the profile.
        var user = WindowsIdentity.GetCurrent().User;
        var owner = new FileInfo(file).GetAccessControl().GetOwner(typeof(SecurityIdentifier));
        var profile = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).FullName.TrimEnd('\\');
        var inside = new FileInfo(file).FullName.StartsWith(profile + "\\", StringComparison.OrdinalIgnoreCase);
        return inside && owner is not null && owner.Equals(user);
    }

    [SupportedOSPlatform("windows")]
    private static (string Target, IDisposable Cleanup) WindowsForeignTarget(string scratch)
    {
        var ownership = new WindowsOwnership();
        var made = Path.Combine(scratch, "target.txt");
        File.WriteAllText(made, "x");
        return (ownership.ForeignToCaller(made), ownership);
    }

    [SupportedOSPlatform("windows")]
    private static void WindowsLinkToOwnTarget(string scratch)
    {
        using var ownership = new WindowsOwnership();
        var made = Path.Combine(scratch, "target.txt");
        File.WriteAllText(made, "x");
        var target = ownership.OwnedByCaller(made);
        var link = Path.Combine(scratch, "link");
        CreateFileLinkOrSkip(link, target);
        var plain = Path.Combine(scratch, "plain.txt");
        File.WriteAllText(plain, "x");

        Scope.IsMine(target).Should().BeTrue("premise: the target is the caller's, in the caller's profile");
        Native.IdentityOf(link)!.Value.IsLink.Should().BeTrue();
        Scope.IsMine(link).Should().Be(Scope.IsMine(plain), "the link's own owner decides, exactly as a file made beside it, whatever its target's owner is");
    }

    [SupportedOSPlatform("windows")]
    private static void WindowsBothOutcomes(string scratch)
    {
        using var ownership = new WindowsOwnership();
        var mine = Path.Combine(scratch, "mine.txt");
        File.WriteAllText(mine, "x");
        var foreign = Path.Combine(scratch, "foreign.txt");
        File.WriteAllText(foreign, "x");

        ownership.OwnedByCaller(mine);
        var foreignPath = ownership.ForeignToCaller(foreign);

        Scope.IsMine(mine).Should().BeTrue("the owner SID is the caller's and the file lies in the profile");
        Native.OwnerSidOf(mine).Should().Be(WindowsIdentity.GetCurrent().User!);
        Scope.IsMine(foreignPath).Should().BeFalse($"taken branch: {ownership.LastForeignBranch}");
    }

    private static void CreateFileLinkOrSkip(string link, string target)
    {
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            Assert.Skip($"cannot create symbolic links here ({ex.Message})");
        }
    }
}
