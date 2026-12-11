namespace CoaiMcp.Server;

/// <summary>
/// What a stored manifest may name, by the format it was written in (code gate of E1, fix 2). A restore point is a record of what a backup set held WHEN IT WAS MADE: judging
/// it by the current inventory would tie every old restore point to today's set, and refuse the whole of one because a later build stopped backing up a single entry. The
/// current inventory is used only to choose the files of a NEW run (<see cref="BackupSet"/>).
/// </summary>
/// <remarks>Format 1: a path is a plain relative path (no drive, no colon, no NUL, no empty part, no <c>.</c> or <c>..</c>, <c>/</c> between parts) and is never <c>keys/</c> or <c>servers/</c> — the two folders no backup may ever hold, whatever any table says. A later format adds its own rule here.</remarks>
internal static class BackupManifestRules
{
    public static bool PathIsStorable(int format, string path) =>
        format == BackupManifest.CurrentFormat && BackupSet.IsPlainRelative(path) && !BackupSet.IsForbidden(path);
}
