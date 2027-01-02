using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server.Gates;

/// <summary>One variant's card, as the architecture rail and the sidebar show it (plain text).</summary>
public sealed record GateCard(
    string Id, string Name, string Summary, IReadOnlyList<string> Good, IReadOnlyList<string> Bad, string Effort, string Risk);

/// <summary>
/// <c>meta.json</c> of one gate file (issue #1174, plan section 8). Written when the file is reviewed, completed when it is shown.
/// <c>Shown</c> (UTC) is absent in a file that a server before issue #1228 showed.
/// <c>RepoName</c> is the repository as a person knows it (<see cref="RepositoryName"/>); absent in an older file.
/// <c>Terminal</c> and <c>Caller</c> say who asks (<see cref="GateAsker"/>); they are absent when that is not known, and in a file of a server before issue #1254.
/// </summary>
public sealed record GateMeta(
    string FileId,
    string SessionId,
    string RepoPath,
    string Branch,
    string Gate,
    int FileNumber,
    string Title,
    string PlanSha256,
    string ReviewedSha256,
    string FinalSha256,
    string PageScriptHash,
    string FrameScriptHash,
    DateTime Created,
    string Picker,
    string State,
    DateTime? PickStarted,
    IReadOnlyList<GateCard> Cards,
    string Recommended,
    DateTime? Shown = null,
    string? Terminal = null,
    string? Caller = null,
    string? RepoName = null);

/// <summary>
/// <c>choice.json</c>: written once, create-new, so exactly one choice wins. It is the authority over the session. <c>Images</c> are the screenshots of the note
/// with the words under each (issue #1255), absent when it has none; <see cref="GateImages.Words(GateChoiceRecord)"/> is the whole text the person wrote.
/// </summary>
public sealed record GateChoiceRecord(
    int FileNumber, string FinalSha256, string Choice, string ChoiceText, string Note, string By, IReadOnlyList<string> Reasons, DateTime Time,
    IReadOnlyList<GateStoredImage>? Images = null);

/// <summary>A gate file that was shown to somebody: where it is, and what its <c>meta.json</c> says.</summary>
public sealed record ShownGateFile(string Folder, GateKind Gate, GateMeta Meta);

/// <summary>The states of a gate file.</summary>
public static class GateStates
{
    /// <summary>Where a file stands: its choice says it, also when the process that recorded the choice died before it wrote the meta.</summary>
    public static string Of(GateMeta meta, GateChoiceRecord? choice) =>
        choice is null ? meta.State : choice.Choice == GateChoices.Neither ? Redraw : Chosen;

    /// <summary>Reviewed, not shown yet.</summary>
    public const string Reviewed = "reviewed";

    /// <summary>Shown; the models are picking.</summary>
    public const string Picking = "picking";

    /// <summary>Shown; a person must choose.</summary>
    public const string Waiting = "waiting";

    /// <summary>A variant was chosen.</summary>
    public const string Chosen = "chosen";

    /// <summary>"Neither": a new file was asked for.</summary>
    public const string Redraw = "redraw";
}

/// <summary>
/// The gate files in the data folder: <c>gates/&lt;session&gt;/&lt;gate&gt;-&lt;n&gt;/</c> with <c>variants.reviewed.json</c>,
/// <c>variants.final.json</c>, <c>gate.html</c>, <c>meta.json</c>, <c>choice.json</c>, <c>note-images/</c> and the pick's lock file. Nothing is deleted.
/// </summary>
public static partial class GateFiles
{
    /// <summary>The page as the server that showed the file built it.</summary>
    public const string Page = "gate.html";

    /// <summary>The content that was shown: its SHA-256 is the <c>FinalSha256</c> of the meta.</summary>
    public const string Final = "variants.final.json";

    /// <summary>The decision.</summary>
    private const string Choice = "choice.json";

    /// <summary>The words the file id and the folder use for a gate.</summary>
    public static string Word(GateKind gate) => GateSentences.Word(gate);

    /// <summary>The gate a word names, or null.</summary>
    public static GateKind? GateOf(string word) => word switch
    {
        "design" => GateKind.Design,
        "architecture" => GateKind.Architecture,
        _ => null,
    };

    /// <summary><c>&lt;session&gt;.&lt;gate&gt;-&lt;n&gt;</c>.</summary>
    public static string FileIdOf(string sessionId, GateKind gate, int fileNumber) =>
        $"{sessionId}.{Word(gate)}-{fileNumber.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>A file id taken apart, or null for one that is not of that shape (nothing that could leave the folder).</summary>
    public static (string SessionId, GateKind Gate, int FileNumber)? Parse(string fileId)
    {
        var match = FileIdShape().Match(fileId);
        return match.Success && int.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0
            ? (match.Groups["session"].Value, GateOf(match.Groups["gate"].Value)!.Value, n)
            : null;
    }

    /// <summary>The folder of one gate file.</summary>
    public static string FolderOf(string dataDir, string sessionId, GateKind gate, int fileNumber) =>
        Path.Combine(dataDir, "gates", sessionId, $"{Word(gate)}-{fileNumber.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>The folder a file id names, or null when it is not a file id.</summary>
    public static string? FolderOf(string dataDir, string fileId) =>
        Parse(fileId) is var (sessionId, gate, fileNumber) ? FolderOf(dataDir, sessionId, gate, fileNumber) : null;

    /// <summary>The file an id names, when it was shown; null for any other.</summary>
    public static ShownGateFile? Shown(string dataDir, string fileId) =>
        Parse(fileId) is var (sessionId, gate, fileNumber)
        && FolderOf(dataDir, sessionId, gate, fileNumber) is var folder
        && ReadMeta(folder) is { FinalSha256.Length: > 0 } meta
            ? new ShownGateFile(folder, gate, meta)
            : null;

    /// <summary>Whether a choice was recorded in a folder, also one that cannot be read.</summary>
    public static bool HasChoice(string folder) => File.Exists(Path.Combine(folder, Choice));

    /// <summary>The SHA-256 of a text as lower hex.</summary>
    public static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>The meta of a folder, or null when it has none or it cannot be read.</summary>
    public static GateMeta? ReadMeta(string folder) =>
        Read(Path.Combine(folder, "meta.json"), ServerJsonContext.Default.GateMeta);

    /// <summary>Writes the meta of a folder (atomically).</summary>
    public static void WriteMeta(string folder, GateMeta meta)
    {
        Directory.CreateDirectory(folder);
        Runners.Files.AtomicFile.Write(Path.Combine(folder, "meta.json"), JsonSerializer.Serialize(meta, ServerJsonContext.Default.GateMeta));
    }

    /// <summary>Writes a text file of a folder (atomically).</summary>
    public static void WriteText(string folder, string name, string text)
    {
        Directory.CreateDirectory(folder);
        Runners.Files.AtomicFile.Write(Path.Combine(folder, name), text);
    }

    /// <summary>The choice of a folder, or null.</summary>
    public static GateChoiceRecord? ReadChoice(string folder) =>
        Read(Path.Combine(folder, Choice), ServerJsonContext.Default.GateChoiceRecord);

    /// <summary>
    /// Writes <c>choice.json</c> only when none exists: the record goes to a scratch file and is moved without replacing, so a
    /// second writer fails and a reader never sees half a choice. False when a choice was already there.
    /// </summary>
    public static bool TryWriteChoice(string folder, GateChoiceRecord choice)
    {
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Choice);
        var scratch = Path.Combine(folder, $"choice.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(scratch, JsonSerializer.Serialize(choice, ServerJsonContext.Default.GateChoiceRecord));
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

    /// <summary>
    /// The session with every choice already on disk applied (plan section 4): a process that died after writing <c>choice.json</c>
    /// and before saving the session is repaired by the next load, exactly once — <see cref="RoundMachine.Choose"/> leaves a session
    /// that already moved as it is.
    /// </summary>
    public static SessionState Replayed(string dataDir, SessionState state)
    {
        // At most one step per gate: architecture, then design.
        for (var step = 0; step < 3 && RoundMachine.GateOf(state.Stage) is { } gate; step++)
        {
            var track = state.TrackOf(gate);
            var choice = ReadChoice(FolderOf(dataDir, state.SessionId, gate, track.FileNumber));
            if (choice is null || choice.FileNumber != track.FileNumber || track.Chosen)
            {
                break;
            }

            state = RoundMachine.Choose(state, gate, track.FileNumber, choice.Choice, choice.ChoiceText, GateImages.Words(choice), choice.By);
        }

        return state;
    }

    /// <summary>The lock a model pick holds for its whole run; the kernel frees it when the process dies. Null when it is held.</summary>
    public static FileStream? TryTakePickLock(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            return new FileStream(Path.Combine(folder, "pick.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Every meta in the data folder.</summary>
    public static IEnumerable<(string Folder, GateMeta Meta)> All(string dataDir)
    {
        var root = Path.Combine(dataDir, "gates");
        if (!Directory.Exists(root))
        {
            yield break;
        }

        foreach (var session in Directory.EnumerateDirectories(root))
        {
            foreach (var folder in Directory.EnumerateDirectories(session))
            {
                if (ReadMeta(folder) is { } meta)
                {
                    yield return (folder, meta);
                }
            }
        }
    }

    private static T? Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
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

    [GeneratedRegex(@"^(?<session>[A-Za-z0-9_-]{1,64})\.(?<gate>design|architecture)-(?<n>[0-9]{1,6})$")]
    private static partial Regex FileIdShape();
}
