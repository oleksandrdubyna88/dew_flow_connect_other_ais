using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The one-shot homes' folder, its owner and its sweep (D1, D3 of <c>research/PLAN_vibe_live_round_fixes.md</c>; scenarios A12 and B1–B5).
/// Every root is a <c>vh-*</c> folder, never the machine's own.
/// </summary>
/// <remarks>
/// <para>In the serial <c>fakecli-env</c> collection: it calls <c>PanelService.ForgetTheLastSweep</c>, which resets a static of the PROCESS, and the next
/// <c>BuildWork</c> anywhere then walks the real temp folder — inside whatever round deadline that call runs under (C6 of
/// <c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c>).</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class VibeHomesTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("vh-sweep-");

    public void Dispose() => _root.Dispose();

    private static readonly DateTime Now = DateTime.UtcNow;

    /// <summary>A folder as a crashed owner leaves it: <c>coai-vh\&lt;8&gt;\&lt;6&gt;</c> with a read-only plugin folder, written <paramref name="age"/> ago.</summary>
    private string Leftover(TimeSpan age, string id = "0ddba11c")
    {
        var folder = VibeHomes.OneShotIn(_root, id);
        var plugin = Path.Combine(folder, "a1b2c3", "logs", "session", "plugins", "packages", "6b", "x", "skills", "vibe");
        Directory.CreateDirectory(plugin);
        File.WriteAllText(Path.Combine(plugin, "SKILL.md"), "x");
        var when = Now - age;
        foreach (var path in Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Prepend(folder))
        {
            Directory.SetLastWriteTimeUtc(path, when);
        }

        File.SetAttributes(plugin, FileAttributes.ReadOnly);

        return folder;
    }

    [Fact]
    public void AFolderWhoseLockAnOwnerHolds_IsKeptHoweverOld_AndTakenOnceTheOwnerEnds()
    {
        var folder = Leftover(TimeSpan.FromDays(2));
        var lockPath = Path.Combine(folder, VibeHomes.LockName);
        var owner = HeldFile.Take(lockPath).Should().BeOfType<Hold.Taken>().Subject;

        VibeHomes.SweepOneShot(_root, Now - TimeSpan.FromHours(6), _ => { }).Should().Be(0, "its owner is alive — in this process or another server's");
        Directory.Exists(folder).Should().BeTrue();
        owner.Stream.Dispose();

        VibeHomes.SweepOneShot(_root, Now - TimeSpan.FromHours(6), _ => { }).Should().Be(1, "the owner is gone, and the lock file's own write is not what the age reads");
        Directory.Exists(folder).Should().BeFalse();
    }

    [Fact]
    public void ALinkUnderCoaiVh_IsSaidAndLeftAlone_AndNeverEntered()
    {
        using var target = TempDir.For("vh-target-");
        File.WriteAllText(target.At("precious.txt"), "x");
        Directory.CreateDirectory(Path.Combine(_root, VibeHomes.OneShotFolder));
        var link = VibeHomes.OneShotIn(_root, "0badf00d");
        SnapshotTestKit.LinkNow(link, target);
        Directory.SetLastWriteTimeUtc(target, Now - TimeSpan.FromDays(9));
        var warnings = new List<string>();

        VibeHomes.SweepOneShot(_root, Now - TimeSpan.FromHours(6), warnings.Add).Should().Be(0);

        File.Exists(target.At("precious.txt")).Should().BeTrue("the target of the link is untouched");
        warnings.Where(said => !said.StartsWith("made ", StringComparison.Ordinal)).Should().ContainSingle().Which.Should().Contain(link).And.Contain("link");
    }

    [Fact]
    public void CoaiVhItselfALink_SweepsNothing_AndIsRefusedForAReservation_NothingMadeUnderIt()
    {
        using var target = TempDir.For("vh-target-");
        var vh = Path.Combine(_root, VibeHomes.OneShotFolder);
        SnapshotTestKit.LinkNow(vh, target);
        var warnings = new List<string>();

        VibeHomes.SweepOneShot(_root, Now + TimeSpan.FromDays(1), warnings.Add).Should().Be(0);
        var reserved = VibeHomes.ReserveOneShot(_root);

        warnings.Should().ContainSingle().Which.Should().Contain(vh);
        reserved.Should().BeOfType<OneShotReservation.Refused>().Which.Sentence.Should().Contain(vh).And.Contain("link");
        Directory.EnumerateFileSystemEntries(target).Should().BeEmpty("nothing was made through the link");
    }

    [Fact]
    public void AReservation_IsAFolderUnderCoaiVhHoldingItsLock_AndDisposingTakesItWholeWithAReadOnlyFolder()
    {
        var reserved = VibeHomes.ReserveOneShot(_root).Should().BeOfType<OneShotReservation.Reserved>().Subject;
        var folder = reserved.Home.Folder;

        Path.GetDirectoryName(folder).Should().Be(Path.Combine(_root, VibeHomes.OneShotFolder));
        Path.GetFileName(folder).Should().HaveLength(8);
        HeldFile.IsHeld(Path.Combine(folder, VibeHomes.LockName)).Should().BeTrue("the owner holds the lock for its life");
        var plugin = Directory.CreateDirectory(Path.Combine(folder, "a1b2c3", "logs", "session", "plugins", "packages", "6b", "x", "skills", "vibe"));
        File.SetAttributes(plugin.FullName, FileAttributes.ReadOnly);

        reserved.Home.Dispose();

        Directory.Exists(folder).Should().BeFalse();
        reserved.Home.Dispose();
    }

    private sealed class Pin : IDisposable
    {
        public bool Released { get; private set; }

        public void Dispose() => Released = true;
    }

    [Fact]
    public void AHomeThatCannotBeDeleted_WhenItsOwnerEnds_IsSaid_NotThrown_AndTheScratchSweepTakesItLater()
    {
        var folder = Directory.CreateDirectory(VibeHomes.OneShotIn(_root, "c0ffee00")).FullName;
        var warnings = new List<string>();
        var released = false;
        var home = new OneShotHome(folder, new Pin(), warnings.Add) { Io = HomeIo.Real with { Delete = _ => throw new IOException("in use") } };

        var ending = () =>
        {
            home.Dispose();
            released = true;
        };

        ending.Should().NotThrow();
        released.Should().BeTrue();
        warnings.Should().ContainSingle().Which.Should().Contain(folder).And.Contain("in use").And.Contain("scratch sweep");
        Directory.Exists(folder).Should().BeTrue("the failed delete left it for the sweep");
    }
}
