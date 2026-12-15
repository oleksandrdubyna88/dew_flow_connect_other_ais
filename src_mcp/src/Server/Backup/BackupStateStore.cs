using System.Text.Json;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The local JSON files of a backup (state, identity, progress, run records, the manifest copies). Every write goes through <see cref="AtomicFile"/>: whole or
/// not at all. Every read answers a value: a file that is missing, unreadable or not the shape is "none", never a throw — a damaged state file must not stop a backup.
/// </summary>
internal static class BackupStateStore
{
    public static BackupState ReadState(BackupLayout layout) => Read(layout.State, ServerJsonContext.Default.BackupState) ?? BackupState.Empty;

    /// <summary>How long a reader waits between two tries of a state file that refused it.</summary>
    private const int RetryEveryMilliseconds = 5;

    /// <summary>
    /// The state as it is, or null when it could not be read within <paramref name="window"/>. <see cref="ReadState"/> answers "empty" for a file it cannot open, which is right for a
    /// status page and wrong for a worker that asks "am I still the current run?": on Windows a file that the supervisor is replacing at that very moment can refuse a reader
    /// (<see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>, or a name that is not there for an instant), and "empty" then reads as "another run took over". A file that cannot be read
    /// is tried again until the window ends; a file that IS read is the answer at once, whatever it says (one that is not the shape is null at once). A cancelled <paramref name="ct"/> ends the
    /// wait with <see cref="OperationCanceledException"/>, and it comes before the answer of a window that has run out: a cancelled worker is stopped, it did not find the state unreadable.
    /// <paramref name="readText"/> is a seam for a test.
    /// </summary>
    public static BackupState? ReadStateSettled(BackupLayout layout, TimeSpan window, CancellationToken ct = default, Func<string, string>? readText = null)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        while (true)
        {
            var (settled, state) = TryRead(layout.State, ServerJsonContext.Default.BackupState, readText);
            if (settled)
            {
                return state;
            }

            if (RanOut(started, window, ct))
            {
                return null;
            }

            PauseOrCancel(ct);
        }
    }

    /// <summary>One try: settled with the value (null for a file that is not the shape), or not settled when the file refused the reader.</summary>
    private static (bool Settled, T? Value) TryRead<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info, Func<string, string>? readText)
        where T : class
    {
        try
        {
            return (true, ReadAndParse(file, info, readText));
        }
        catch (JsonException)
        {
            return (true, null);
        }
        catch (Exception e) when (IsRefusal(e))
        {
            return (false, null);
        }
    }

    /// <summary>Whether the window is over. Cancellation is asked first: a cancelled worker is stopped, it did not find the state unreadable.</summary>
    private static bool RanOut(long started, TimeSpan window, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return System.Diagnostics.Stopwatch.GetElapsedTime(started) >= window;
    }

    private static bool IsRefusal(Exception e) => e is IOException or UnauthorizedAccessException;

    private static void PauseOrCancel(CancellationToken ct)
    {
        ct.WaitHandle.WaitOne(RetryEveryMilliseconds);
        ct.ThrowIfCancellationRequested();
    }

    /// <summary>The one place a JSON file of the store is opened and parsed. It throws what the file system and the parser throw; each caller says what that means.</summary>
    private static T? ReadAndParse<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info, Func<string, string>? readText)
        where T : class =>
        JsonSerializer.Deserialize((readText ?? File.ReadAllText)(file), info);

    public static void WriteState(BackupLayout layout, BackupState state) => Write(layout.State, state, ServerJsonContext.Default.BackupState);

    public static BackupIdentity? ReadIdentity(BackupLayout layout) => Read(layout.Identity, ServerJsonContext.Default.BackupIdentity);

    public static void WriteIdentity(BackupLayout layout, BackupIdentity identity) => Write(layout.Identity, identity, ServerJsonContext.Default.BackupIdentity);

    public static BackupProgress? ReadProgress(BackupLayout layout, string runId) => Read(layout.ProgressOf(runId), ServerJsonContext.Default.BackupProgress);

    public static void WriteProgress(BackupLayout layout, BackupProgress progress) => Write(layout.ProgressOf(progress.RunId), progress, ServerJsonContext.Default.BackupProgress);

    public static BackupRunning? ReadRun(BackupLayout layout, string runId) => Read(layout.RunOf(runId), ServerJsonContext.Default.BackupRunning);

    public static void WriteRun(BackupLayout layout, BackupRunning run) => Write(layout.RunOf(run.RunId), run, ServerJsonContext.Default.BackupRunning);

    /// <summary>Reads one JSON file; null when it is not there, cannot be read, or is not the shape.</summary>
    public static T? Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info)
        where T : class
    {
        try
        {
            return File.Exists(file) ? ReadAndParse(file, info, null) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Writes one JSON file whole or not at all; the folder above it is made.</summary>
    public static void Write<T>(string file, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        AtomicFile.Write(file, JsonSerializer.Serialize(value, info), AtomicFile.SharingRetry);
    }

    /// <summary>The JSON text a manifest is stored and hashed as — the one spelling, so the hash in <c>complete.json</c> is the hash of the file.</summary>
    public static string ManifestText(BackupManifest manifest) => JsonSerializer.Serialize(manifest, ServerJsonContext.Default.BackupManifest);

    public static BackupManifest? ParseManifest(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, ServerJsonContext.Default.BackupManifest);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
