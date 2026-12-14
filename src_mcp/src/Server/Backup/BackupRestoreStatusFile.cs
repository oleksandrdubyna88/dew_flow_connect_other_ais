using System.Text;
using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>
/// The durable record of a restore that runs detached (<c>--backup-restore --status-file &lt;file&gt;</c>): one small JSON object, replaced whole (written beside and renamed over), so a reader never sees half of it.
/// A window that was closed while the restore ran reads the result back from it later; the state is <c>running</c> while the run lives (its <c>updatedUtc</c> moves every few seconds, so a reader can tell a run
/// that was killed from one that is slow), and <c>done</c> or <c>failed</c> when it ended. Written by the restore itself and never by the extension; read by both.
/// </summary>
internal sealed class BackupRestoreStatusFile
{
    public const string Running = "running";

    public const string Done = "done";

    public const string Failed = "failed";

    /// <summary>How often a live run says it is alive.</summary>
    public static readonly TimeSpan Heartbeat = TimeSpan.FromSeconds(5);

    private readonly string _path;

    private readonly TimeProvider _clock;

    private readonly string _runId = Guid.NewGuid().ToString("N")[..12];

    private readonly DateTimeOffset _started;

    private readonly BackupRestoreArgs _given;

    private readonly Action<string> _note;

    private readonly CancellationTokenSource _stop = new();

    private Task _beating = Task.CompletedTask;

    private int _placed;

    public BackupRestoreStatusFile(BackupRestoreArgs given, TimeProvider clock, Action<string> note)
    {
        _given = given;
        _path = Path.GetFullPath(given.StatusFile);
        _clock = clock;
        _note = note;
        _started = clock.GetUtcNow();
    }

    public string RunId => _runId;

    /// <summary>Writes <c>running</c> and starts the heartbeat. A file that cannot be written is said once and the restore goes on without a record.</summary>
    public void Begin(TimeSpan? beat = null)
    {
        Write(Running, string.Empty, string.Empty, string.Empty, null, null, string.Empty);
        _beating = Task.Run(() => BeatAsync(beat ?? Heartbeat), CancellationToken.None);
    }

    /// <summary>Counts a file placed (the restore says <c>place:&lt;path&gt;</c> before each one).</summary>
    public void Seen(string step)
    {
        if (step.StartsWith("place:", StringComparison.Ordinal))
        {
            Interlocked.Increment(ref _placed);
        }
    }

    /// <summary>Stops the heartbeat and writes how the restore ended.</summary>
    public async Task EndAsync(BackupRestoreResult result)
    {
        await _stop.CancelAsync();
        await _beating;
        Write(
            result.Ok ? Done : Failed,
            result.Result,
            result.Reason,
            result.Sentence,
            result.Ok ? result.Files : null,
            result.Ok ? result.Bytes : null,
            result.Target);
        _stop.Dispose();
    }

    private async Task BeatAsync(TimeSpan every)
    {
        using var timer = new PeriodicTimer(every, _clock);
        try
        {
            while (await timer.WaitForNextTickAsync(_stop.Token))
            {
                Write(Running, string.Empty, string.Empty, string.Empty, null, null, string.Empty);
            }
        }
        catch (OperationCanceledException)
        {
            // The restore ended; its last word is written by EndAsync.
        }
    }

    private bool _said;

    private void Write(string state, string result, string reason, string sentence, int? files, long? bytes, string target)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = $"{_path}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temporary, Json(state, result, reason, sentence, files, bytes, target), new UTF8Encoding(false));
            File.Move(temporary, _path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!_said)
            {
                _said = true;
                _note($"The status file {_path} could not be written ({e.Message}); the restore goes on without it.");
            }
        }
    }

    private string Json(string state, string result, string reason, string sentence, int? files, long? bytes, string target)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("state", state);
            writer.WriteString("runId", _runId);
            writer.WriteString("startedUtc", _started);
            writer.WriteString("updatedUtc", _clock.GetUtcNow());
            writer.WriteString("from", _given.From);
            writer.WriteString("id", _given.Id);
            writer.WriteString("target", target.Length > 0 ? target : _given.To);
            writer.WriteNumber("filesPlaced", Volatile.Read(ref _placed));
            if (state != Running)
            {
                writer.WriteString("endedUtc", _clock.GetUtcNow());
                writer.WriteString("result", result);
                writer.WriteString("reason", reason);
                writer.WriteString("sentence", sentence);
                WriteCount(writer, "files", files);
                WriteCount(writer, "bytes", bytes);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteCount(Utf8JsonWriter writer, string name, long? value)
    {
        if (value is { } known)
        {
            writer.WriteNumber(name, known);
        }
    }

    /// <summary>What a status file says, as far as the parent of a detached restore needs: its run, its state and, once it ended, the answer. Null when there is none or it cannot be read.</summary>
    public static (string RunId, string State, BackupRestoreAnswer? Ended)? Read(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            var state = Text(root, "state");
            var runId = Text(root, "runId");
            if (state.Length == 0 || runId.Length == 0)
            {
                return null;
            }

            return (runId, state, state == Running ? null : Answer(root));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static BackupRestoreAnswer Answer(JsonElement root) =>
        new(
            Text(root, "result"),
            Optional(root, "reason"),
            Text(root, "sentence"),
            Optional(root, "id"),
            Count(root, "files") is { } files ? (int)files : null,
            Count(root, "bytes"),
            Target: Text(root, "target"),
            RunId: Text(root, "runId"));

    private static string? Optional(JsonElement root, string name) => Text(root, name) is { Length: > 0 } text ? text : null;

    /// <summary>A count the file carries, or null: absent is not zero.</summary>
    private static long? Count(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt64(out var count) ? count : null;

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
}
