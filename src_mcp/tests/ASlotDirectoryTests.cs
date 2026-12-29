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

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int Link(string existing, string created);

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
}
