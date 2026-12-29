using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The one type that enters <c>&lt;homes root&gt;\coai-*</c> (D7 of <c>research/PLAN_vibe_live_round_fixes.md</c>, per the security
/// review of 2026-10-15): the folder is made with a protected DACL of the person, SYSTEM and Administrators — or an existing one
/// is verified BY HANDLE (its path, its owner, its DACL), re-ACLed when only its DACL is wrong, and refused when its owner is
/// another — and the handle is held for the reservation's life.
/// </summary>
/// <remarks>
/// Windows only (E1–E8), plus E9 on the Unix legs. Every root is a <c>vh-*</c> folder, never the machine's own. The
/// CI runner is ELEVATED, so a folder it makes may be owned by Administrators rather than the user: E1 asserts the owner is either.
/// </remarks>
public sealed class PrivateFolderTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("vh-private-");

    public void Dispose() => _root.Dispose();

    private static PrivateFolderOutcome.Opened Opened(PrivateFolderOutcome outcome) =>
        outcome.Should().BeOfType<PrivateFolderOutcome.Opened>(outcome is PrivateFolderOutcome.Refused r ? r.Sentence : string.Empty).Subject;
    private const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>
    /// E9 on a real Unix file system: a missing folder is made 0700, and a pre-existing 0755 folder of the test user's is MIGRATED —
    /// chmod 0700, Opened, one line saying what the mode was — as the same case is re-ACLed on Windows. (The refusal needs a folder
    /// somebody else owns, which a test without root cannot make: it is covered through the seam below.)
    /// </summary>
    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void E9_OnUnix_AFolderIsMade0700_AndAWiderOneOfOursIsMigrated()
    {
        Assert.SkipUnless(!OperatingSystem.IsWindows(), "the Windows legs are E1–E8");
        var notes = new List<string>();
        using (Opened(PrivateFolder.Open(_root, "coai-vh", notes.Add)).Held)
        {
            File.GetUnixFileMode(Path.Combine(_root, "coai-vh")).Should().Be(Private);
            notes.Should().BeEmpty("a folder made private says nothing");
        }

        var wide = Directory.CreateDirectory(Path.Combine(_root, "coai-vibe"));
        File.SetUnixFileMode(wide.FullName, (UnixFileMode)0b111_101_101);

        using var held = Opened(PrivateFolder.Open(_root, "coai-vibe", notes.Add)).Held;

        File.GetUnixFileMode(wide.FullName).Should().Be(Private);
        notes.Should().ContainSingle().Which.Should().Contain(wide.FullName).And.Contain("made").And.Contain("755");
    }

    [Fact]
    public void TheUnixRule_AChmodThatLeavesBitsBehind_IsRefused_NotTrusted()
    {
        var notes = new List<string>();

        var outcome = PrivateFolder.UnixVerdict("/homes/coai-vh", (UnixFileMode)0b111_101_101, () => (UnixFileMode)0b111_101_000, notes.Add);

        outcome.Should().BeOfType<PrivateFolderOutcome.Refused>().Which.Sentence.Should().Contain("755");
        notes.Should().BeEmpty("nothing was made private, so nothing is said to have been");
    }

    /// <summary>E6 on every OS: a conversation on a root whose <c>coai-vibe</c> is a link is refused, and nothing is made behind the link.</summary>
    [Fact]
    public async Task AConversationOnARootWhoseHomesFolderIsALink_IsRefused_NamingTheLink_AndNothingIsMadeBehindIt()
    {
        using var target = TempDir.For("vh-target-");
        var link = Path.Combine(_root, ConsultantHomes.Vibe);
        SnapshotTestKit.LinkNow(link, target);
        var places = new ConsultantPlaces(_root, "store", new ProcessLauncher(), _ => { });

        using var place = await places.ForConversationAsync(new VibeConsultant(new VibeRuntime()), ConsultationStore.NewId(), _root, TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);

        place.Refusal.Should().Contain(link);
        Directory.EnumerateFileSystemEntries(target).Should().BeEmpty("nothing was made or removed through the link");
        Directory.Delete(link);
    }
}
