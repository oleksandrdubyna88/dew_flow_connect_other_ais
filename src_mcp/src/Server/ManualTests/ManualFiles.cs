using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server.Gates;

namespace CoaiMcp.Server.ManualTests;

/// <summary>
/// The manual tests in the data folder (issue #1264): <c>manual-tests/&lt;record&gt;/record.json</c> and, for each round, <c>round-&lt;n&gt;/</c> with <c>tests.json</c>, <c>meta.json</c>,
/// <c>result.json</c> and the pictures in <c>note-images/</c>. Nothing is deleted. Every writer holds <see cref="Lock"/>; a reader needs none, because each file takes its name whole.
/// </summary>
internal static partial class ManualFiles
{
    /// <summary>How long a writer waits for the others; each of them works for milliseconds.</summary>
    internal static TimeSpan LockWait { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>The folder of every record.</summary>
    public static string Root(string dataDir) => Path.Combine(dataDir, "manual-tests");

    /// <summary><c>&lt;record&gt;.manual-&lt;n&gt;</c>.</summary>
    public static string FileIdOf(string record, int round) => $"{record}.manual-{round.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>A file id taken apart, or null for one that is not of that shape (nothing that could leave the folder).</summary>
    public static (string Record, int Round)? Parse(string fileId)
    {
        var match = FileIdShape().Match(fileId);

        return match.Success && int.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? (match.Groups["record"].Value, n) : null;
    }

    /// <summary>The folder of a round.</summary>
    public static string FolderOf(string dataDir, string record, int round) =>
        Path.Combine(Root(dataDir), record, $"round-{round.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>The one lock of every writer of this data folder, or null when it is not free in time. The kernel frees it when its holder dies.</summary>
    public static FileStream? Lock(string dataDir)
    {
        Directory.CreateDirectory(Root(dataDir));
        var until = DateTime.UtcNow + LockWait;
        while (true)
        {
            if (HeldFile.TryHold(Path.Combine(Root(dataDir), "manual.lock")) is { } held)
            {
                return held;
            }

            if (DateTime.UtcNow >= until)
            {
                return null;
            }

            Thread.Sleep(50);
        }
    }

    /// <summary>A record with its rounds, or null when there is none of this id or it cannot be read.</summary>
    public static ManualHistory? Read(string dataDir, string record) =>
        RecordShape().IsMatch(record) && ReadFile(Path.Combine(Root(dataDir), record, "record.json"), ServerJsonContext.Default.ManualRecord) is { } found
            ? new ManualHistory(found, RoundsIn(Path.Combine(Root(dataDir), record)))
            : null;

    /// <summary>Every record of this data folder.</summary>
    public static IReadOnlyList<ManualHistory> All(string dataDir) =>
        Directory.Exists(Root(dataDir))
            ? [.. Directory.EnumerateDirectories(Root(dataDir)).Select(folder => Read(dataDir, Path.GetFileName(folder))).OfType<ManualHistory>()]
            : [];

    private static IReadOnlyList<ManualRound> RoundsIn(string folder) =>
        [.. Directory.EnumerateDirectories(folder, "round-*").Select(RoundIn).OfType<ManualRound>()];

    /// <summary>A round that was written whole: its meta is the last of its files.</summary>
    private static ManualRound? RoundIn(string folder) =>
        ReadFile(Path.Combine(folder, "meta.json"), ServerJsonContext.Default.ManualMeta) is { } meta
        && ReadFile(Path.Combine(folder, "tests.json"), ServerJsonContext.Default.ManualTestsFile) is { } file
            ? new ManualRound(meta, file, ReadFile(Path.Combine(folder, "result.json"), ServerJsonContext.Default.ManualResult))
            : null;

    /// <summary>Writes a record (atomically). The caller holds <see cref="Lock"/>.</summary>
    public static void Write(string dataDir, ManualRecord record)
    {
        var folder = Path.Combine(Root(dataDir), record.Id);
        Directory.CreateDirectory(folder);
        AtomicFile.Write(Path.Combine(folder, "record.json"), JsonSerializer.Serialize(record, ServerJsonContext.Default.ManualRecord));
    }

    /// <summary>The text of a round's <c>tests.json</c>; its SHA-256 is in the meta.</summary>
    public static string TextOf(ManualTestsFile file) => JsonSerializer.Serialize(file, ServerJsonContext.Default.ManualTestsFile);

    /// <summary>Writes a new round: the tests, and then the meta that makes it one. The caller holds <see cref="Lock"/>.</summary>
    public static void WriteRound(string dataDir, ManualMeta meta, string tests)
    {
        var folder = FolderOf(dataDir, meta.Record, meta.Round);
        GateFiles.WriteText(folder, "tests.json", tests);
        GateFiles.WriteText(folder, "meta.json", JsonSerializer.Serialize(meta, ServerJsonContext.Default.ManualMeta));
    }

    /// <summary>Publishes what the person sent: written beside the round and moved to its name, never over an existing one. Only a file of that name is an answer.</summary>
    public static bool TryPublish(string folder, ManualResult result)
    {
        foreach (var rest in Directory.EnumerateFiles(folder, "result.*.tmp"))
        {
            File.Delete(rest);
        }

        var target = Path.Combine(folder, "result.json");
        var scratch = Path.Combine(folder, $"result.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(scratch, JsonSerializer.Serialize(result, ServerJsonContext.Default.ManualResult));
        try
        {
            File.Move(scratch, target, overwrite: false);
            return true;
        }
        catch (IOException) when (File.Exists(target))
        {
            File.Delete(scratch);
            return false;
        }
    }

    /// <summary>The pictures of an answer with their absolute paths here; null for none.</summary>
    public static IReadOnlyList<GateImagePath>? PicturesOf(string dataDir, ManualRound round, IReadOnlyList<ManualPicture> images) =>
        GateImages.Of(FolderOf(dataDir, round.Meta.Record, round.Meta.Round), [.. images.Select(one => new GateStoredImage(one.N, one.File, one.Text))]);

    private static T? ReadFile<T>(string file, JsonTypeInfo<T> type)
        where T : class
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize(SharedRead.Text(file), type) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"\A(?<record>[A-Za-z0-9_-]{1,64})\.manual-(?<n>[0-9]{1,6})\z", RegexOptions.CultureInvariant)]
    private static partial Regex FileIdShape();

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{1,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RecordShape();
}
