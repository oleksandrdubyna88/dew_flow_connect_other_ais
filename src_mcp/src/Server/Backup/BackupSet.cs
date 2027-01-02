namespace CoaiMcp.Server;

/// <summary>What a backup does with one entry of the data folder — the <c>backup</c> field of <c>shared/data-inventory.json</c>.</summary>
public enum BackupFate
{
    /// <summary>Never in a backup: <c>"backup": false</c>.</summary>
    Never,

    /// <summary>Copied, file by file, with a verified read-back: <c>"backup": true</c>.</summary>
    Copy,

    /// <summary>Taken as an online snapshot, never copied as a file: <c>"backup": "snapshot"</c> (only <c>coai.db</c>).</summary>
    Snapshot,
}

/// <summary>One entry of the set: a file, or a folder written with its trailing slash, as the inventory spells it.</summary>
/// <param name="Path">Relative to the data folder, <c>/</c> between parts; a folder ends with <c>/</c>.</param>
/// <param name="IsDirectory">Whether it is a folder.</param>
/// <param name="Fate">What a backup does with it.</param>
/// <param name="AppendOnly">Every file in it is only ever appended to (a ledger, a log): a copy that cannot get one still read is stored as read and says so (D9).</param>
/// <param name="OnlyFinished"><c>roles/jobs/</c>: only the job folders whose <c>job.json</c> says the job is over.</param>
/// <param name="Leave">The files of a copied child that are not copied (top level of the child).</param>
public sealed record BackupEntry(string Path, bool IsDirectory, BackupFate Fate, bool AppendOnly = false, bool OnlyFinished = false, IReadOnlyList<string>? Leave = null)
{
    /// <summary>The names left out of a copied child; empty when there is no such rule.</summary>
    public IReadOnlyList<string> Left => Leave ?? [];
}

/// <summary>
/// The server's backup set, as code, held level with <c>shared/data-inventory.json</c> by <c>BackupSetTests</c> (E1.S3.T2 of
/// the "data folder backup" plan). The one road that answers "may this path be in a backup": the manifest, the incremental
/// reference check, the prune and the restore all ask <see cref="Includes"/> (D19).
/// </summary>
/// <remarks>
/// <para><b>An entry nobody wrote down is never in a backup.</b> A path is judged by its LONGEST entry: <c>migrations/v1-archive/x</c> by
/// <c>migrations/v1-archive/</c> (copied) although <c>migrations/</c> is not; a top-level name the inventory has never heard of by nothing, so by no.</para>
/// <para><b><c>keys/</c> and <c>servers/</c> can never be in a manifest</b>, whatever this table or the inventory says: a backup on a share must not hold a key or a
/// sign-in. They are refused first, by name, so an edit to the table cannot let one through; a test names both and asserts the inventory agrees.</para>
/// <para>Which writer each entry has — the list D9 asks for — is in the server module notes; the one fact the copy needs, whether an entry is only
/// appended to, is <see cref="BackupEntry.AppendOnly"/>.</para>
/// </remarks>
public static class BackupSet
{
    /// <summary>Folders that no entry, table or inventory can put in a backup.</summary>
    private static readonly string[] Forbidden = ["keys/", "servers/"];

    public static IReadOnlyList<BackupEntry> Entries { get; } =
    [
        new("coai.db", false, BackupFate.Snapshot),
        new("coai.db-wal", false, BackupFate.Never),
        new("coai.db-shm", false, BackupFate.Never),
        new("sessions/", true, BackupFate.Copy),
        new("unparseable/", true, BackupFate.Copy),
        new("empty/", true, BackupFate.Copy),
        new("prompts/", true, BackupFate.Copy),
        new("usage.jsonl", false, BackupFate.Copy, AppendOnly: true),
        new("documents/", true, BackupFate.Copy),
        new("escalations/", true, BackupFate.Copy),
        new("consultations/", true, BackupFate.Copy),
        new("question-consults/", true, BackupFate.Copy),
        new("cadence/", true, BackupFate.Copy),
        new("qphase/", true, BackupFate.Copy),
        new("callers/", true, BackupFate.Copy),
        new("chat-conversations/", true, BackupFate.Copy),
        new("chat-usage.jsonl", false, BackupFate.Copy, AppendOnly: true),
        new("chat-doors.jsonl", false, BackupFate.Copy, AppendOnly: true),
        new("probe-usage.jsonl", false, BackupFate.Copy, AppendOnly: true),
        new("notifications.jsonl", false, BackupFate.Copy, AppendOnly: true),
        new(ServerNotices.Name, false, BackupFate.Copy, AppendOnly: true),
        new("notifications-seen.jsonl", false, BackupFate.Copy, AppendOnly: true),
        new("pictures/", true, BackupFate.Copy),
        new("gates/", true, BackupFate.Copy),
        new("manual-tests/", true, BackupFate.Copy, Leave: ["manual.lock"]),
        new("config-backups/", true, BackupFate.Copy),
        new("logs/", true, BackupFate.Copy, AppendOnly: true),
        new("rounds.md", false, BackupFate.Copy),
        new("migrations/v1-archive/", true, BackupFate.Copy),
        new("roles/jobs/", true, BackupFate.Copy, OnlyFinished: true, Leave: ["lease", "heartbeat", "job.lock", "env.json"]),
        new("worktrees/", true, BackupFate.Never),
        new("servers/", true, BackupFate.Never),
        new("keys/", true, BackupFate.Never),
        new("roles/", true, BackupFate.Never),
        new("work/", true, BackupFate.Never),
        new("claims/", true, BackupFate.Never),
        new("running/", true, BackupFate.Never),
        new("runs/", true, BackupFate.Never),
        new("settings.json", false, BackupFate.Never),
        new("settings.json.bak", false, BackupFate.Never),
        new("settings.lock", false, BackupFate.Never),
        new("phrases.json", false, BackupFate.Never),
        new("settings.v1-removed.json", false, BackupFate.Never),
        new("migrations/", true, BackupFate.Never),
        new("schemas/", true, BackupFate.Never),
        new("finding-schema.json", false, BackupFate.Never),
        new("finding-schema-feature.json", false, BackupFate.Never),
        new("claude-models.json", false, BackupFate.Never),
        new("fast-mode/", true, BackupFate.Never),
        new("engines/", true, BackupFate.Never),
        new("bin/", true, BackupFate.Never),
        new("round-counts-snapshot.json", false, BackupFate.Never),
        new("backup/", true, BackupFate.Never),
    ];

    /// <summary>The entry that judges <paramref name="relativePath"/> — the longest one that names it or a folder above it — or none.</summary>
    public static BackupEntry? EntryOf(string relativePath) =>
        !IsPlainRelative(relativePath)
            ? null
            : Entries.Where(entry => Covers(entry, relativePath)).MaxBy(entry => entry.Path.Length);

    /// <summary>Whether a file (or a folder) may be in a backup at all, by its path relative to the data folder.</summary>
    public static bool Includes(string relativePath) =>
        !IsForbidden(relativePath) && EntryOf(relativePath) is { Fate: not BackupFate.Never };

    /// <summary>Whether the file lies in an entry that is only ever appended to.</summary>
    public static bool IsAppendOnly(string relativePath) => Includes(relativePath) && EntryOf(relativePath) is { AppendOnly: true };

    internal static bool IsForbidden(string relativePath) =>
        Forbidden.Any(folder => relativePath.StartsWith(folder, StringComparison.OrdinalIgnoreCase) || string.Equals(relativePath + "/", folder, StringComparison.OrdinalIgnoreCase));

    private static bool Covers(BackupEntry entry, string relativePath) =>
        entry.IsDirectory
            ? relativePath.StartsWith(entry.Path, StringComparison.Ordinal) || string.Equals(relativePath + "/", entry.Path, StringComparison.Ordinal)
            : string.Equals(relativePath, entry.Path, StringComparison.Ordinal);

    /// <summary>A path that is relative, spelled with <c>/</c>, with no empty part, no <c>.</c> or <c>..</c>, no drive, no colon and no NUL: the part of D19 that needs no disk.</summary>
    internal static bool IsPlainRelative(string path) =>
        path.Length > 0 && path[0] != '/' && !HasForbiddenCharacter(path) && path.TrimEnd('/').Split('/').All(IsPlainPart);

    private static bool HasForbiddenCharacter(string path) => path.Contains('\\') || path.Contains('\0') || path.Contains(':');

    private static bool IsPlainPart(string part) => part.Length > 0 && part is not ("." or "..");
}
