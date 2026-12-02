using System.Runtime.Versioning;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Tests.Leftovers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t3 (<c>security: true</c>) — the host-level slot folder and its ledger: one place for the host (d1), no link followed, the owner and the modes (d2, S9), a strict ledger reader with a size limit (d3), and nothing read from the folder used as a path (d4).
/// </summary>
/// <remarks>
/// Made-up folders only. Every test names its own folder through <c>COAI_SLOTS_DIR</c> or a home of its own (a temp folder), never the real HOME and never the real slot folder; the class ends by proving that nothing of the real <c>~/.local/state/coai</c> changed.
/// A link is a symbolic link, so the tests need a machine that can make one.
/// </remarks>
[SupportedOSPlatform("linux")]
public sealed partial class ASlotDirectoryTests : IDisposable
{
    private const string Holder = "r20261130120000-aaaaaaaa";

    private static readonly DateTimeOffset Noon = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDir _bed = TempDir.For("coai-slot-directory-");

    private readonly IReadOnlyList<string> _realBefore = Fingerprint(RealState);

    private static string RealState => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "state", "coai");

    private string Home => _bed.At("home");

    private string Outside => _bed.At("outside");

    private string Marker => Path.Combine(Outside, "marker");

    public ASlotDirectoryTests()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the slot folder is judged through Linux descriptors");
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Outside);
    }

    public void Dispose()
    {
        try
        {
            Fingerprint(RealState).Should().Equal(_realBefore, "no test of this class may touch the real per-user folder ~/.local/state/coai");
        }
        finally
        {
            _bed.Dispose();
        }
    }

    // ---------- helpers ----------

    private static Func<string, string?> Settings(params (string Key, string? Value)[] values) =>
        key => values.FirstOrDefault(pair => pair.Key == key).Value;

    private static SlotEntry Entry(string slot, long mb = 1000, string holder = Holder) => new(slot, mb, holder, Noon);

    private SlotDirectory OpenAt(string folder)
    {
        var opened = SlotDirectory.Open(Settings((SlotDirectory.SettingKey, folder)), Home);

        return opened.Should().BeOfType<SlotOpened.Ready>(opened is SlotOpened.Refused refused ? refused.Sentence : string.Empty).Subject.Directory;
    }

    private SlotDirectory Fresh() => OpenAt(_bed.At("slots"));

    private SlotDirectory SharedAt(string folder, UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute)
    {
        Directory.CreateDirectory(folder);
        File.SetUnixFileMode(folder, mode);
        var place = SlotDirectory.Place(Settings(), Home, folder);
        place.Should().BeOfType<SlotPlace.Chosen>().Which.Kind.Should().Be(SlotPlaceKind.Shared);

        return SlotDirectory.Prepare((SlotPlace.Chosen)place).Should().BeOfType<SlotOpened.Ready>().Subject.Directory;
    }

    private string Refusal(SlotOpened opened) => opened.Should().BeOfType<SlotOpened.Refused>().Subject.Sentence;

    private static UnixFileMode ModeOf(string path) => File.GetUnixFileMode(path);

    /// <summary>The marker a link points at: bytes, mode and time, to be read again after the run.</summary>
    private (string Path, byte[] Bytes, UnixFileMode Mode, DateTime Time) PlantMarker(UnixFileMode mode = (UnixFileMode)0x1A4)
    {
        File.WriteAllBytes(Marker, "precious bytes of a host file\n"u8.ToArray());
        File.SetUnixFileMode(Marker, mode);
        File.SetLastWriteTimeUtc(Marker, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));

        return (Marker, File.ReadAllBytes(Marker), ModeOf(Marker), File.GetLastWriteTimeUtc(Marker));
    }

    private void MarkerIsUntouched((string Path, byte[] Bytes, UnixFileMode Mode, DateTime Time) marker)
    {
        File.ReadAllBytes(marker.Path).Should().Equal(marker.Bytes);
        ModeOf(marker.Path).Should().Be(marker.Mode);
        File.GetLastWriteTimeUtc(marker.Path).Should().Be(marker.Time);
        Directory.GetFileSystemEntries(Outside).Select(Path.GetFileName).Should().Equal(["marker"], "nothing was made outside the folder");
    }

    private static IReadOnlyList<string> Fingerprint(string root)
    {
        if (!Directory.Exists(root))
        {
            return ["absent"];
        }

        return [.. new DirectoryInfo(root).EnumerateFileSystemInfos("*", SearchOption.AllDirectories)
            .Select(info => $"{info.FullName}|{(info is FileInfo file ? file.Length : -1)}|{info.LastWriteTimeUtc.Ticks}|{(info.UnixFileMode)}")
            .Order(StringComparer.Ordinal)];
    }

    private static string Valid(string capacity = "7904", string entry = "{\"slot\":\"heavy-0\",\"mb\":4000,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}") =>
        $"{{\"capacityMb\":{capacity},\"entries\":[{entry}]}}";

    private string PlantLedger(SlotDirectory directory, string text, UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite)
    {
        var path = Path.Combine(directory.Path, SlotDirectory.LedgerName);
        File.WriteAllText(path, text);
        File.SetUnixFileMode(path, mode);

        return path;
    }

    private static string PlantBytes(SlotDirectory directory, byte[] bytes)
    {
        var path = Path.Combine(directory.Path, SlotDirectory.LedgerName);
        File.WriteAllBytes(path, bytes);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        return path;
    }

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int Link(string existing, string created);

    // ---------- d1: the place ----------

    [Fact]
    public void D1_CoaiSlotsDir_WhenSet_IsTheFolder_AndAnAbsolutePath()
    {
        var folder = _bed.At("named", "slots");

        var place = SlotDirectory.Place(Settings((SlotDirectory.SettingKey, folder), ("XDG_STATE_HOME", _bed.At("xdg"))), Home);

        place.Should().Be(new SlotPlace.Chosen(folder, SlotPlaceKind.Explicit));
    }

    [Theory]
    [InlineData("relative/slots")]
    [InlineData("./slots")]
    [InlineData("~/slots")]
    [InlineData("slots")]
    public void D1_ARelativeComaiSlotsDir_IsRefused_ByName(string text)
    {
        var place = SlotDirectory.Place(Settings((SlotDirectory.SettingKey, text)), Home);

        var sentence = place.Should().BeOfType<SlotPlace.Refused>().Subject.Sentence;
        sentence.Should().Contain("COAI_SLOTS_DIR").And.Contain($"'{text}'").And.Contain("absolute");
    }

    [Fact]
    public void D1_AnAbsolutePathIsNormalised_ADotDotCannotHideWhereItGoes()
    {
        var place = SlotDirectory.Place(Settings((SlotDirectory.SettingKey, _bed.At("a", "..", "slots") + "/")), Home);

        place.Should().Be(new SlotPlace.Chosen(_bed.At("slots"), SlotPlaceKind.Explicit));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void D1_AnEmptyCoaiSlotsDir_IsNotSet(string text)
    {
        var place = SlotDirectory.Place(Settings((SlotDirectory.SettingKey, text)), Home, sharedFolder: _bed.At("no-shared"));

        place.Should().Be(new SlotPlace.Chosen(Path.Combine(Home, ".local", "state", "coai", "slots"), SlotPlaceKind.PerUser));
    }

    [Fact]
    public void D1_TheSharedFolder_WhenItIsThere_BeatsTheUsersFolder_ButNotTheSetting()
    {
        var shared = _bed.At("shared");
        Directory.CreateDirectory(shared);

        SlotDirectory.Place(Settings(("XDG_STATE_HOME", _bed.At("xdg"))), Home, shared).Should().Be(new SlotPlace.Chosen(shared, SlotPlaceKind.Shared));
        SlotDirectory.Place(Settings((SlotDirectory.SettingKey, _bed.At("mine"))), Home, shared).Should().Be(new SlotPlace.Chosen(_bed.At("mine"), SlotPlaceKind.Explicit));
        SlotDirectory.Place(Settings((SlotDirectory.SettingKey, shared)), Home, shared).Should().Be(new SlotPlace.Chosen(shared, SlotPlaceKind.Shared), "the setting that names the shared folder IS the shared folder");
    }

    [Fact]
    public void D1_TheSharedFolder_IsNamedInTheSpec_AndNotMadeHere()
    {
        SlotDirectory.SharedFolder.Should().Be("/var/lib/coai/slots");
        var shared = _bed.At("missing-shared");

        var opened = SlotDirectory.Prepare(new SlotPlace.Chosen(shared, SlotPlaceKind.Shared));

        Refusal(opened).Should().Contain(shared);
        Directory.Exists(shared).Should().BeFalse("the shared folder is made by the install, never here");
    }

    [Fact]
    public void D1_AShared_FolderThatIsALink_IsStillTheSharedPlace_AndIsRefusedWhenJudged()
    {
        var real = _bed.At("real");
        Directory.CreateDirectory(real);
        var shared = _bed.At("shared-link");
        Directory.CreateSymbolicLink(shared, real);

        var place = SlotDirectory.Place(Settings(), Home, shared);

        place.Should().Be(new SlotPlace.Chosen(shared, SlotPlaceKind.Shared));
        Refusal(SlotDirectory.Prepare((SlotPlace.Chosen)place)).Should().Contain(shared).And.Contain("symbolic link");
    }

    [Fact]
    public void D1_TheUsersFolder_IsUnderXdgStateHome_WhenThatIsAbsolute_ElseUnderTheHome()
    {
        var none = _bed.At("no-shared");

        SlotDirectory.Place(Settings(("XDG_STATE_HOME", _bed.At("xdg"))), Home, none).Should().Be(new SlotPlace.Chosen(_bed.At("xdg", "coai", "slots"), SlotPlaceKind.PerUser));
        SlotDirectory.Place(Settings(("XDG_STATE_HOME", "relative/state")), Home, none).Should().Be(new SlotPlace.Chosen(Path.Combine(Home, ".local", "state", "coai", "slots"), SlotPlaceKind.PerUser), "the XDG rule: a relative value is ignored");
        SlotDirectory.Place(Settings(), Home, none).Should().Be(new SlotPlace.Chosen(Path.Combine(Home, ".local", "state", "coai", "slots"), SlotPlaceKind.PerUser));
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative")]
    public void D1_NoHome_AndNoSetting_IsRefusedByName(string home)
    {
        var place = SlotDirectory.Place(Settings(), home, _bed.At("no-shared"));

        place.Should().BeOfType<SlotPlace.Refused>().Which.Sentence.Should().Contain("COAI_SLOTS_DIR").And.Contain("home");
    }

    [Fact]
    public void D1_TheUsersFolder_IsMadeWithMode0700_AndSoIsEachFolderMadeAboveIt()
    {
        var opened = SlotDirectory.Open(Settings(), Home, _bed.At("no-shared"));

        var directory = opened.Should().BeOfType<SlotOpened.Ready>(opened is SlotOpened.Refused refused ? refused.Sentence : string.Empty).Subject.Directory;
        directory.Path.Should().Be(Path.Combine(Home, ".local", "state", "coai", "slots"));
        directory.Kind.Should().Be(SlotPlaceKind.PerUser);
        ModeOf(directory.Path).Should().Be((UnixFileMode)0x1C0);
        ModeOf(Path.Combine(Home, ".local", "state", "coai")).Should().Be((UnixFileMode)0x1C0);
        SlotDirectory.Open(Settings(), Home, _bed.At("no-shared")).Should().BeOfType<SlotOpened.Ready>("opening it again is no refusal");
    }

    [Fact]
    public void D1_ANamedFolderThatIsNotThere_IsMadeWithMode0700Too()
    {
        var directory = OpenAt(_bed.At("deep", "er", "slots"));

        ModeOf(directory.Path).Should().Be((UnixFileMode)0x1C0);
        directory.Kind.Should().Be(SlotPlaceKind.Explicit);
    }

    [Fact]
    public void D1_TwoDataFolders_GetOnePlace_AndNothingHereReadsADataFolder()
    {
        var one = SlotDirectory.Place(Settings(("COAI_DATA_DIR", _bed.At("data-one")), ("XDG_STATE_HOME", _bed.At("xdg"))), Home, _bed.At("no-shared"));
        var two = SlotDirectory.Place(Settings(("COAI_DATA_DIR", _bed.At("data-two")), ("XDG_STATE_HOME", _bed.At("xdg"))), Home, _bed.At("no-shared"));

        one.Should().Be(two);
        one.Should().BeOfType<SlotPlace.Chosen>().Which.Path.Should().NotStartWith(_bed.At("data-one")).And.NotStartWith(_bed.At("data-two"));
        foreach (var file in new[] { "SlotDirectory.cs", "SlotLedger.cs" })
        {
            var source = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "runners", "Slots", file));
            source.Should().NotContain("COAI_DATA_DIR").And.NotContain("DataDir").And.NotContain("dataDir", "the slot folder is for the host, never for a data folder");
        }
    }

    // ---------- d2: the folder and its files ----------

    [Fact]
    public void D2_AFolderThatIsALink_IsRefused_NamingThePathAndTheCure()
    {
        var real = _bed.At("real");
        Directory.CreateDirectory(real);
        File.SetUnixFileMode(real, (UnixFileMode)0x1C0);
        var link = _bed.At("link");
        Directory.CreateSymbolicLink(link, real);

        var sentence = Refusal(SlotDirectory.Open(Settings((SlotDirectory.SettingKey, link)), Home));

        sentence.Should().Contain(link).And.Contain("symbolic link").And.Contain("COAI_SLOTS_DIR");
        Directory.GetFileSystemEntries(real).Should().BeEmpty();
    }

    [Fact]
    public void D2_ADanglingLinkAtTheFolder_IsRefused_AndNothingIsMadeThroughIt()
    {
        var link = _bed.At("link");
        var target = _bed.At("not-made");
        Directory.CreateSymbolicLink(link, target);

        var sentence = Refusal(SlotDirectory.Open(Settings((SlotDirectory.SettingKey, link)), Home));

        sentence.Should().Contain(link).And.Contain("symbolic link");
        Directory.Exists(target).Should().BeFalse();
    }

    [Fact]
    public void D2_AFile_WhereTheFolderShouldBe_IsRefused_AsNotAFolder()
    {
        var path = _bed.At("a-file");
        File.WriteAllText(path, "x");

        Refusal(SlotDirectory.Open(Settings((SlotDirectory.SettingKey, path)), Home)).Should().Contain(path).And.Contain("not a folder");
    }

    [Fact]
    public void D2_APerUserFolder_OwnedByAnotherUser_IsRefused_NamingTheOwnerAndTheCure()
    {
        Assert.SkipWhen(RegularFiles.EffectiveUid() == 0, "root owns what it is told to, so there is no other user here");
        Assert.SkipUnless(Directory.Exists("/usr/lib"), "needs a folder that another user owns");

        var sentence = Refusal(SlotDirectory.Open(Settings((SlotDirectory.SettingKey, "/usr/lib")), Home));

        sentence.Should().Contain("/usr/lib").And.Contain("owned by uid").And.Contain("not by you").And.Contain("COAI_SLOTS_DIR");
    }

    [Fact]
    public void D2_TheSharedFolder_MayBeOwnedByAnotherUser_ThatIsWhatItIsFor()
    {
        Assert.SkipWhen(RegularFiles.EffectiveUid() == 0, "root owns what it is told to, so there is no other user here");
        Assert.SkipUnless(Directory.Exists("/usr/lib"), "needs a folder that another user owns");

        var opened = SlotDirectory.Open(Settings(), Home, sharedFolder: "/usr/lib");

        opened.Should().BeOfType<SlotOpened.Ready>(opened is SlotOpened.Refused refused ? refused.Sentence : string.Empty).Which.Directory.Shared.Should().BeTrue();
    }

    [Fact]
    public void D2_APerUserFolder_ThatTheGroupOrOthersMayWrite_IsRefused()
    {
        var folder = _bed.At("loose");
        Directory.CreateDirectory(folder);

        foreach (var mode in new[] { (UnixFileMode)0x1F8, (UnixFileMode)0x1C2, (UnixFileMode)0x1FF })
        {
            File.SetUnixFileMode(folder, mode);

            var sentence = Refusal(SlotDirectory.Open(Settings((SlotDirectory.SettingKey, folder)), Home));

            sentence.Should().Contain(folder).And.Contain("writable").And.Contain("chmod");
        }
    }

    [Fact]
    public void D2_TheSharedFolder_MayBeGroupWritable_ButNotWorldWritable()
    {
        var folder = _bed.At("shared");
        SharedAt(folder).Shared.Should().BeTrue();
        Directory.Delete(folder);
        Directory.CreateDirectory(folder);
        File.SetUnixFileMode(folder, (UnixFileMode)0x1FF);

        var place = (SlotPlace.Chosen)SlotDirectory.Place(Settings(), Home, folder);

        Refusal(SlotDirectory.Prepare(place)).Should().Contain(folder).And.Contain("others").And.Contain("o-w");
    }

    [Fact]
    public void D2_AFileMadeInAPerUserFolder_HasMode0600_AndTheShared_Folder0660_WhateverTheUmask()
    {
        var mine = Fresh();
        var shared = SharedAt(_bed.At("shared"));

        foreach (var name in new[] { "heavy-0", "heavy-1", "heavy-2", SlotDirectory.LockName })
        {
            using var own = mine.Take(name).Should().BeOfType<Hold.Taken>(name).Subject.Stream;
            using var theirs = shared.Take(name).Should().BeOfType<Hold.Taken>(name).Subject.Stream;

            ModeOf(Path.Combine(mine.Path, name)).Should().Be((UnixFileMode)0x180, name);
            ModeOf(Path.Combine(shared.Path, name)).Should().Be((UnixFileMode)0x1B0, name + " in the shared folder");
        }
    }

    [Fact]
    public void D2_ASlotFile_IsRegular_AndAFifoAtItsNameIsRefused_NotWaitedOn()
    {
        var directory = Fresh();
        var path = Path.Combine(directory.Path, "heavy-1");
        PosixFifo.Make(path);

        var hold = directory.Take("heavy-1");

        hold.Should().BeOfType<Hold.Unusable>().Which.Cause.Message.Should().Contain(path).And.Contain("not a regular file");
        directory.Probe("heavy-1").Should().Be(LockProbe.Unknown);
    }

    [Fact]
    public void D2_ASlotFile_ThatIsAFolder_IsRefused()
    {
        var directory = Fresh();
        Directory.CreateDirectory(Path.Combine(directory.Path, "heavy-2"));

        directory.Take("heavy-2").Should().BeOfType<Hold.Unusable>();
    }

    [Fact]
    public void D2_AnExistingFile_ThatOthersMayWrite_IsRefused_AndLeftAlone()
    {
        var directory = Fresh();
        var path = Path.Combine(directory.Path, "heavy-0");
        File.WriteAllText(path, string.Empty);
        File.SetUnixFileMode(path, (UnixFileMode)0x1B6);

        directory.Take("heavy-0").Should().BeOfType<Hold.Unusable>().Which.Cause.Message.Should().Contain(path).And.Contain("writable");
        ModeOf(path).Should().Be((UnixFileMode)0x1B6, "the file is refused, not repaired");
    }

    [Fact]
    public void D2_ASlotFile_IsHeldExclusively_AndLetGoWhenItsStreamIsClosed()
    {
        var directory = Fresh();

        var first = directory.Take("heavy-0").Should().BeOfType<Hold.Taken>().Subject;
        directory.Take("heavy-0").Should().BeOfType<Hold.Busy>();
        directory.Probe("heavy-0").Should().Be(LockProbe.Held);
        directory.Take("heavy-1").Should().BeOfType<Hold.Taken>().Which.Stream.Dispose();
        first.Stream.Dispose();

        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
        directory.Take("heavy-0").Should().BeOfType<Hold.Taken>().Which.Stream.Dispose();
    }

    [Fact]
    public void D2_AFileThatIsNotThere_IsFree_AndProbingMakesNothing()
    {
        var directory = Fresh();

        foreach (var name in new[] { "heavy-0", "heavy-1", "heavy-2", SlotDirectory.LockName })
        {
            directory.Probe(name).Should().Be(LockProbe.Free);
        }

        Directory.GetFileSystemEntries(directory.Path).Should().BeEmpty();
    }

    [Theory]
    [InlineData("heavy-3")]
    [InlineData("HEAVY-0")]
    [InlineData("heavy-0 ")]
    [InlineData("../heavy-0")]
    [InlineData("sub/heavy-0")]
    [InlineData("other")]
    [InlineData("reservations.json.tmp")]
    [InlineData("")]
    public void D2_NoOtherFileNameIsMade_AndTheSlotFolderRefusesTheName(string name)
    {
        var directory = Fresh();

        directory.OpenFile(name, create: true).Should().BeOfType<SlotFile.Refused>();
        directory.Take(name).Should().BeOfType<Hold.Unusable>();
        directory.Probe(name).Should().Be(LockProbe.Unknown);
        Directory.GetFileSystemEntries(directory.Path).Should().BeEmpty();
        Directory.GetFileSystemEntries(_bed.Path).Select(Path.GetFileName).Should().BeEquivalentTo(["home", "outside", "slots"], "no file was made beside the folder either");
    }

    [Fact]
    public void D2_AFullDay_OfTakesAndWrites_MakesOnlyTheFiveNames()
    {
        var directory = Fresh();
        var ledger = new SlotLedger(directory);

        foreach (var name in new[] { "heavy-0", "heavy-1", "heavy-2", SlotDirectory.LockName })
        {
            directory.Take(name).Should().BeOfType<Hold.Taken>().Which.Stream.Dispose();
        }

        ledger.Write(new SlotBook(7904, [Entry("heavy-0", 4000)])).Should().BeEmpty();
        ledger.Write(SlotBook.Empty).Should().BeEmpty();

        Directory.GetFileSystemEntries(directory.Path).Select(Path.GetFileName).Should().BeEquivalentTo(["heavy-0", "heavy-1", "heavy-2", "slots.lock", "reservations.json"]);
    }

    [Fact]
    public void D2_TheSlotFilesAreExactlyHeavy0ToHeavy2()
    {
        SlotDirectory.SlotNames.Should().Equal("heavy-0", "heavy-1", "heavy-2");
        SlotDirectory.IsSlotName("heavy-2").Should().BeTrue();
        SlotDirectory.IsSlotName("heavy-3").Should().BeFalse();
        SlotDirectory.IsSlotName(null).Should().BeFalse();
    }

    // ---------- d3: the ledger ----------

    [Fact]
    public void D3_ALedgerThatIsNotThere_IsTheEmptyLedger()
    {
        var read = new SlotLedger(Fresh()).Read();

        var book = read.Should().BeOfType<LedgerRead.Book>().Subject.Value;
        book.Entries.Should().BeEmpty();
        book.CapacityMb.Should().Be(0);
    }

    [Fact]
    public void D3_ABookWritten_IsReadBackItem_ForItem()
    {
        var directory = Fresh();
        var ledger = new SlotLedger(directory);
        var book = new SlotBook(7904, [Entry("heavy-0", 4000), new SlotEntry("heavy-2", 3000, "r20261130120001-bbbbbbbb", Noon.AddMilliseconds(123))]);

        ledger.Write(book).Should().BeEmpty();

        var back = ledger.Read().Should().BeOfType<LedgerRead.Book>().Subject.Value;
        back.CapacityMb.Should().Be(7904);
        back.Entries.Should().Equal(book.Entries);
        File.ReadAllText(Path.Combine(directory.Path, SlotDirectory.LedgerName)).Should().Contain("\"capacityMb\":7904").And.Contain("\"slot\":\"heavy-0\"").And.Contain("2026-11-30T12:00:00.123Z");
    }

    [Fact]
    public void D3_TheLedger_IsWrittenByATemporaryFileAndARename_InTheSameFolder()
    {
        var directory = Fresh();
        var ledger = new SlotLedger(directory);
        ledger.Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().BeEmpty();
        var before = new FileInfo(Path.Combine(directory.Path, SlotDirectory.LedgerName));
        var inodeBefore = InodeOf(before.FullName);

        ledger.Write(new SlotBook(5000, [Entry("heavy-0", 2000)])).Should().BeEmpty();

        InodeOf(before.FullName).Should().NotBe(inodeBefore, "a rename put a new file at the name; the old file was never written into");
        Directory.GetFileSystemEntries(directory.Path).Select(Path.GetFileName).Should().Equal(["reservations.json"], "the temporary file is gone");
        ModeOf(before.FullName).Should().Be((UnixFileMode)0x180);
    }

    private static ulong InodeOf(string path) => (LinuxStatx.OfPath(path, LinuxStatx.AtSymlinkNoFollow, LinuxStatx.StatxIno | LinuxStatx.StatxType) as StatxRead.Read)!.Status.Inode;

    [Fact]
    public void D3_TheLedgerOfTheSharedFolder_Is0660()
    {
        var shared = SharedAt(_bed.At("shared"));

        new SlotLedger(shared).Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().BeEmpty();

        ModeOf(Path.Combine(shared.Path, SlotDirectory.LedgerName)).Should().Be((UnixFileMode)0x1B0);
    }

    [Fact]
    public void D3_AStaleTemporaryFile_OfAKilledWriter_IsReplaced_NotAppendedTo()
    {
        var directory = Fresh();
        var temp = Path.Combine(directory.Path, "reservations.json.tmp");
        File.WriteAllText(temp, "{half a ledger");
        File.SetUnixFileMode(temp, (UnixFileMode)0x180);

        new SlotLedger(directory).Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().BeEmpty();

        File.Exists(temp).Should().BeFalse();
        new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>();
    }

    [Fact]
    public void D3_ABookTheReaderWouldRefuse_IsNeverWritten()
    {
        var directory = Fresh();
        var ledger = new SlotLedger(directory);
        ledger.Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().BeEmpty();
        var path = Path.Combine(directory.Path, SlotDirectory.LedgerName);
        var before = File.ReadAllText(path);

        foreach (var bad in new SlotBook[]
        {
            new(5000, [Entry("heavy-9")]),
            new(5000, [Entry("heavy-0"), Entry("heavy-0")]),
            new(5000, [Entry("heavy-0", 0)]),
            new(5000, [Entry("heavy-0", holder: "../../x")]),
            new(0, [Entry("heavy-0")]),
            new(5000, []),
            new(5000, [Entry("heavy-0"), Entry("heavy-1"), Entry("heavy-2"), Entry("heavy-0")]),
        })
        {
            ledger.Write(bad).Should().Contain("would not read back").And.Contain("nothing was written");
        }

        File.ReadAllText(path).Should().Be(before);
    }

    [Fact]
    public void D3_ALedgerOverTheLimit_IsRefused_NeverParsed_AndTheEdgeIsAccepted()
    {
        var directory = Fresh();
        var good = Valid();
        var edge = good + new string(' ', SlotLedger.MaxBytes - good.Length);
        var over = good + new string(' ', SlotLedger.MaxBytes - good.Length + 1);
        edge.Length.Should().Be(65536);

        PlantLedger(directory, edge);
        new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>("64 KiB itself is allowed");

        PlantLedger(directory, over);
        var refused = new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Refused>().Subject.Sentence;
        refused.Should().Contain("reservations.json").And.Contain("larger than 65536 bytes");
    }

    public static TheoryData<string, string, string> Strict => new()
    {
        { "not an object", "[]", "not a JSON object" },
        { "not JSON", "nope", "not JSON" },
        { "empty file", "", "not JSON" },
        { "two values", "{\"capacityMb\":0,\"entries\":[]} {}", "not JSON" },
        { "a comment", "{\"capacityMb\":0,/* x */\"entries\":[]}", "not JSON" },
        { "a trailing comma", "{\"capacityMb\":0,\"entries\":[],}", "not JSON" },
        { "too deep", "{\"capacityMb\":0,\"entries\":[[[[[]]]]]}", "not JSON" },
        { "an unknown root key", "{\"capacityMb\":0,\"entries\":[],\"extra\":1}", "unknown key 'extra'" },
        { "a repeated root key", "{\"capacityMb\":0,\"capacityMb\":0,\"entries\":[]}", "key 'capacityMb' twice" },
        { "a missing capacity", "{\"entries\":[]}", "lacks the key 'capacityMb'" },
        { "a missing entries", "{\"capacityMb\":0}", "lacks the key 'entries'" },
        { "a negative capacity", "{\"capacityMb\":-1,\"entries\":[]}", "capacityMb is not a whole number" },
        { "a text capacity", "{\"capacityMb\":\"0\",\"entries\":[]}", "capacityMb is not a whole number" },
        { "a fraction capacity", "{\"capacityMb\":0.5,\"entries\":[]}", "capacityMb is not a whole number" },
        { "a capacity over the range", "{\"capacityMb\":16777217,\"entries\":[]}", "capacityMb is not a whole number" },
        { "entries not a list", "{\"capacityMb\":0,\"entries\":{}}", "entries is not a list" },
        { "four entries", "{\"capacityMb\":9,\"entries\":[{},{},{},{}]}", "entries is not a list of at most 3" },
        { "an entry not an object", "{\"capacityMb\":9,\"entries\":[1]}", "an entry is not an object" },
        { "an unknown entry key", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\",\"path\":\"/etc\"}"), "an entry has an unknown key 'path'" },
        { "a repeated entry key", Valid(entry: "{\"slot\":\"heavy-0\",\"slot\":\"heavy-1\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "key 'slot' twice" },
        { "an entry with a missing key", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\"}"), "lacks the key 'at'" },
        { "a slot outside the three", Valid(entry: "{\"slot\":\"heavy-3\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "slot is not one of heavy-0, heavy-1, heavy-2" },
        { "a slot in capitals", Valid(entry: "{\"slot\":\"HEAVY-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "slot is not one of" },
        { "a slot that is a path", Valid(entry: "{\"slot\":\"../heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "slot is not one of" },
        { "a slot that is a number", Valid(entry: "{\"slot\":0,\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "slot is not one of" },
        { "mb zero", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":0,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "mb is not a whole number from 1 to 1048576" },
        { "mb negative", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":-5,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "mb is not a whole number" },
        { "mb over the range", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1048577,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "mb is not a whole number" },
        { "mb a fraction", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1.5,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "mb is not a whole number" },
        { "mb an exponent", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":4e3,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "mb is not a whole number" },
        { "mb a text", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":\"4000\",\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "mb is not a whole number" },
        { "mb null", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":null,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "mb is not a whole number" },
        { "a holder that is a relative path", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"../../outside/marker\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "holder is not a job id" },
        { "a holder that is an absolute path", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"/etc/passwd\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "holder is not a job id" },
        { "a holder in capitals", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-AAAAAAAA\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "holder is not a job id" },
        { "a holder that is short", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r2026113012000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "holder is not a job id" },
        { "a holder with a newline", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaa\\n\",\"at\":\"2026-11-30T12:00:00.000Z\"}"), "holder is not a job id" },
        { "a holder that is a number", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":5,\"at\":\"2026-11-30T12:00:00.000Z\"}"), "holder is not a job id" },
        { "a time with no milliseconds", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00Z\"}"), "at is not a UTC time" },
        { "a time with an offset", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000+02:00\"}"), "at is not a UTC time" },
        { "a day for a time", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30\"}"), "at is not a UTC time" },
        { "a time that is a number", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":5}"), "at is not a UTC time" },
        { "two entries for one slot", "{\"capacityMb\":9000,\"entries\":[{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"},{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120001-bbbbbbbb\",\"at\":\"2026-11-30T12:00:00.000Z\"}]}", "two entries hold one slot" },
        { "a capacity with no entry", "{\"capacityMb\":5,\"entries\":[]}", "no entry but keeps a capacity" },
        { "an entry with no capacity", Valid(capacity: "0"), "entries but no capacity" },
    };

    [Theory]
    [MemberData(nameof(Strict))]
    public void D3_TheStrictReader_RefusesByName_AndNeverRepairs(string why, string text, string expected)
    {
        var directory = Fresh();
        var path = PlantLedger(directory, text);

        var read = new SlotLedger(directory).Read();

        var sentence = read.Should().BeOfType<LedgerRead.Refused>(why).Subject.Sentence;
        sentence.Should().Contain("reservations.json", why).And.Contain(expected, why).And.Contain("never repaired");
        File.ReadAllText(path).Should().Be(text, "the file is refused, not repaired");
    }

    [Fact]
    public void D3_AValidLedger_PassesTheSameReader_SoTheRefusalsAboveAreAboutTheirOneDefect()
    {
        var directory = Fresh();
        PlantLedger(directory, Valid());

        var book = new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Subject.Value;

        book.CapacityMb.Should().Be(7904);
        book.Entries.Should().Equal(Entry("heavy-0", 4000));
    }

    [Fact]
    public void D3_TheHolderShape_IsTheShapeOfARoleJobId_ForEveryIdTheJobsMake()
    {
        var clock = TimeProvider.System;
        foreach (var id in Enumerable.Range(0, 50).Select(_ => RoleJobIds.New(clock)))
        {
            SlotLedger.IsJobId(id).Should().BeTrue(id);
            RoleJobIds.IsValid(id).Should().BeTrue(id);
        }

        foreach (var not in new[] { "", "r", "R20261130120000-aaaaaaaa", "r20261130120000_aaaaaaaa", "r20261130120000-aaaaaaa", "r20261130120000-aaaaaaaaa", "r2026113012000a-aaaaaaaa", "r20261130120000-aaaaaaag", "r20261130120000-aaaaaaaa\n", "../r20261130120000-aaaaaaaa" })
        {
            SlotLedger.IsJobId(not).Should().BeFalse($"'{not}'");
        }
    }

    // ---------- d4: nothing read from the folder is used as a path ----------

    private static readonly string[] AllFiveNames = ["heavy-0", "heavy-1", "heavy-2", "slots.lock", "reservations.json"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void D4_ALinkPlantedAtEachFileName_IsNeverFollowed_ByAnyVerb(bool dangling)
    {
        var directory = Fresh();
        var marker = PlantMarker();
        var ledger = new SlotLedger(directory);

        foreach (var name in AllFiveNames)
        {
            var target = dangling ? Path.Combine(Outside, "dangling-" + name) : marker.Path;
            File.CreateSymbolicLink(Path.Combine(directory.Path, name), target);
        }

        foreach (var name in AllFiveNames)
        {
            directory.OpenFile(name, create: true).Should().BeOfType<SlotFile.Refused>(name).Which.Sentence.Should().Contain(Path.Combine(directory.Path, name)).And.Contain("symbolic link");
            directory.OpenFile(name, create: false).Should().BeOfType<SlotFile.Refused>(name);
            if (name != SlotDirectory.LedgerName)
            {
                directory.Take(name).Should().BeOfType<Hold.Unusable>(name);
                directory.Probe(name).Should().Be(LockProbe.Unknown, name);
            }
        }

        ledger.Read().Should().BeOfType<LedgerRead.Refused>().Which.Sentence.Should().Contain("symbolic link");
        ledger.Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().Contain("symbolic link", "a ledger name that is a link is refused, not replaced");

        foreach (var name in AllFiveNames)
        {
            new FileInfo(Path.Combine(directory.Path, name)).LinkTarget.Should().NotBeNull($"the link at {name} is still the link: nothing replaced it");
        }

        MarkerIsUntouched(marker);
    }

    [Fact]
    public void D4_ALinkAtTheLedgersTemporaryName_IsRemovedNotFollowed_AndTheLedgerIsWritten()
    {
        var directory = Fresh();
        var marker = PlantMarker();
        File.CreateSymbolicLink(Path.Combine(directory.Path, "reservations.json.tmp"), marker.Path);

        new SlotLedger(directory).Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().BeEmpty();

        MarkerIsUntouched(marker);
        Directory.GetFileSystemEntries(directory.Path).Select(Path.GetFileName).Should().Equal(["reservations.json"]);
        new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>();
    }

    [Fact]
    public void D4_ADanglingLinkAtTheLedgersTemporaryName_MakesNothingAtItsTarget()
    {
        var directory = Fresh();
        var target = Path.Combine(Outside, "made-through-the-link");
        File.CreateSymbolicLink(Path.Combine(directory.Path, "reservations.json.tmp"), target);

        new SlotLedger(directory).Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().BeEmpty();

        File.Exists(target).Should().BeFalse();
        Directory.GetFileSystemEntries(Outside).Should().BeEmpty();
    }

    [Fact]
    public void D4_ALedgerWithAPathInTheHolder_IsRefused_AndNothingOutsideTheFolderIsReadOrWritten()
    {
        var directory = Fresh();
        var marker = PlantMarker();
        var ledger = new SlotLedger(directory);

        foreach (var holder in new[] { "../../outside/marker", marker.Path, "r20261130120000-aaaaaaaa/../../outside/marker", "/proc/self/environ", "$(touch x)", "a; rm -rf /" })
        {
            var path = PlantLedger(directory, Valid(entry: $"{{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"{System.Text.Json.JsonEncodedText.Encode(holder)}\",\"at\":\"2026-11-30T12:00:00.000Z\"}}"));

            ledger.Read().Should().BeOfType<LedgerRead.Refused>(holder).Which.Sentence.Should().Contain("holder is not a job id");
            File.Exists(path).Should().BeTrue();
        }

        MarkerIsUntouched(marker);
        Directory.GetFileSystemEntries(directory.Path).Select(Path.GetFileName).Should().Equal(["reservations.json"], "only the ledger file is there");
    }

    [Fact]
    public void D4_ASlotNameInTheLedger_IsNeverJoinedToAPath_APlantedFileOutsideIsNotOpened()
    {
        var directory = Fresh();
        var marker = PlantMarker();
        PlantLedger(directory, Valid(entry: "{\"slot\":\"../../outside/marker\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}"));

        new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Refused>().Which.Sentence.Should().Contain("slot is not one of");

        MarkerIsUntouched(marker);
    }

    [Fact]
    public void D4_NothingTheLedgerSaysReachesAProcessOrAPath_TheReaderStartsNoProcess()
    {
        foreach (var file in new[] { "SlotLedger.cs", "SlotDirectory.cs", "SlotJsonContext.cs" })
        {
            var source = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "runners", "Slots", file));

            source.Should().NotContain("Process.Start").And.NotContain("ProcessStartInfo").And.NotContain("Environment.GetEnvironmentVariable");
        }

        // The companion: the scan reads the files it names (the ledger has its one JSON reader and the directory its own native opens).
        File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "runners", "Slots", "SlotLedger.cs")).Should().Contain("JsonDocument.Parse");
        File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "runners", "Slots", "SlotDirectory.cs")).Should().Contain("Native.Open(");
    }

    [Fact]
    public void D4_TheRealPerUserFolder_IsNotTouched_ByAWholeWorkflowInTheTestsHome()
    {
        var before = Fingerprint(RealState);
        var opened = SlotDirectory.Open(Settings(), Home, _bed.At("no-shared"));
        var directory = opened.Should().BeOfType<SlotOpened.Ready>().Subject.Directory;
        directory.Path.Should().StartWith(Home, "the home of the test, never the real one");

        foreach (var name in new[] { "heavy-0", "slots.lock" })
        {
            directory.Take(name).Should().BeOfType<Hold.Taken>().Which.Stream.Dispose();
        }

        new SlotLedger(directory).Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().BeEmpty();

        Fingerprint(RealState).Should().Equal(before);
    }
}
