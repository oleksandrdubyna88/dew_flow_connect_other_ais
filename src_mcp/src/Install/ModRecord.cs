using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Install;

/// <summary>
/// The install record of the mod (<c>&lt;state&gt;/claude-mod-&lt;hash of the mod folder&gt;.json</c>, one for each Claude folder): the names of the temporary folder and of the aside, written BEFORE either is made, and the step the run reached. It is what a later run reads
/// to finish or undo a stopped run, and the only thing that lets a folder be moved or deleted: a name in it must be the shape <see cref="ClaudeMod"/> makes, beside the mod folder.
/// </summary>
internal sealed partial class ModRecord
{
    /// <summary>The step between writing the new folder in place and the registration being in the file: the registration may or may not be written, so a later run reads the settings to tell.</summary>
    internal const string Registering = "registering";

    private const string FilePrefix = "claude-mod-";

    private readonly string _temp;
    private readonly string _aside;
    private readonly string _binary;

    private ModRecord(string temp, string aside, string binary, string step)
    {
        _temp = temp;
        _aside = aside;
        _binary = binary;
        Reached = step;
    }

    /// <summary>The step the run reached (the last one saved).</summary>
    internal string Reached { get; private set; }

    internal static ModRecord Fresh(InstallHost host, string binary)
    {
        _ = host;
        var id = Guid.NewGuid().ToString("N");

        return new ModRecord($".coai-band.new-{id}", $".coai-band.old-{id}", binary, "nothing");
    }

    internal string TempPath(InstallHost host) => host.Join(host.ClaudeModsDir, _temp);

    internal string AsidePath(InstallHost host) => host.Join(host.ClaudeModsDir, _aside);

    /// <summary>
    /// The record of THIS Claude folder: one per folder, so a run in another Claude folder of the same home (another <c>CLAUDE_CONFIG_DIR</c>) never overwrites or deletes the record of a stopped run here. The name holds the
    /// first 16 hex digits of the SHA-256 of the mod folder's path.
    /// </summary>
    internal static string FileOf(InstallHost host) =>
        host.Join(host.StateDir, $"{FilePrefix}{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(host.ClaudeModDir)))[..16]}.json");

    internal void Save(InstallHost host, string step)
    {
        Reached = step;
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("folder", host.ClaudeModDir);
            writer.WriteString("temp", _temp);
            writer.WriteString("aside", _aside);
            writer.WriteString("binary", _binary);
            writer.WriteString("step", step);
            writer.WriteEndObject();
        }

        InstallFiles.PrivateDirectory(host.StateDir);
        InstallFiles.WritePrivateAtomically(FileOf(host), Encoding.UTF8.GetString(buffer.ToArray()));
    }

    internal void Delete(InstallHost host) => InstallFiles.TryDelete(FileOf(host));

    /// <summary>Whether the new folder is already the mod folder, as far as the record and the disk say: past the rename, or at the rename with the temporary folder gone.</summary>
    private bool NewIsInPlace(InstallHost host) =>
        Reached is ClaudeMod.Steps.FolderRenamed or Registering or ClaudeMod.Steps.RegistrationWritten
        || (Reached == ClaudeMod.Steps.RenamingIn && !Directory.Exists(TempPath(host)));

    /// <summary>
    /// Puts the folders as they were before the run, deciding from the DISK and not from the last step saved (E3S-6): an aside beside a mod folder means the mod folder is the new one; an aside with no mod folder goes back; a temporary
    /// folder goes. Only a mod folder that carries the marker of this installer is deleted, and it is deleted crash-safe (<see cref="DeleteModFolder"/>).
    /// </summary>
    internal void UndoFolders(InstallHost host, Action<string> after)
    {
        var asideThere = Directory.Exists(AsidePath(host));
        if (Directory.Exists(host.ClaudeModDir) && (asideThere || NewIsInPlace(host)) && ClaudeMod.IsOurs(host.ClaudeModDir))
        {
            DeleteModFolder(host, after);
        }

        if (asideThere && !Directory.Exists(host.ClaudeModDir))
        {
            SaveUndoing(host);
            Directory.Move(AsidePath(host), host.ClaudeModDir);
            after(ClaudeMod.Steps.AsideRestored);
        }

        DeleteTemp(host);
    }

    /// <summary>
    /// Deletes the mod folder without ever leaving it half deleted under its own name: it is first renamed to this record's temporary name, which a later run deletes by that name, and only then deleted. A delete in place goes
    /// in directory order, so a stop in it could take the marker first and leave a folder no run would touch again (refused as "not ours", its aside never put back).
    /// </summary>
    private void DeleteModFolder(InstallHost host, Action<string> after)
    {
        DeleteTemp(host);
        Directory.Move(host.ClaudeModDir, TempPath(host));
        after(ClaudeMod.Steps.ModFolderMovedOut);
        DeleteTemp(host);
    }

    /// <summary>Deletes this record's temporary folder, whole or what is left of it: the name is the record's, so it is ours without a marker.</summary>
    private void DeleteTemp(InstallHost host)
    {
        if (Directory.Exists(TempPath(host)))
        {
            GitScratch.DeleteLeavingLinkTargetsUnread(TempPath(host));
        }
    }

    /// <summary>
    /// Says <see cref="ClaudeMod.Steps.Undoing"/> before the aside goes back. When the record cannot be written the move still runs: the old folder back in place matters more than the note (a stop right after it is then read
    /// from the step before, the narrow case this note exists to close).
    /// </summary>
    private void SaveUndoing(InstallHost host)
    {
        try
        {
            Save(host, ClaudeMod.Steps.Undoing);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Reached = ClaudeMod.Steps.Undoing;
        }
    }

    /// <summary>Deletes the mod folder when it carries our marker (crash-safe, <see cref="DeleteModFolder"/>), what a stopped delete left under the temporary name, then the mods folder when it is left empty.</summary>
    internal void DeleteOurFolder(InstallHost host, Action<string> after)
    {
        if (Directory.Exists(host.ClaudeModDir) && ClaudeMod.IsOurs(host.ClaudeModDir))
        {
            DeleteModFolder(host, after);
        }

        DeleteTemp(host);
        if (Directory.Exists(host.ClaudeModsDir) && !Directory.EnumerateFileSystemEntries(host.ClaudeModsDir).Any())
        {
            Directory.Delete(host.ClaudeModsDir);
        }
    }

    /// <summary>The record of a stopped run, or none: a missing file, a file that is not the shape, and a record that names anything but the folders this class makes are all none.</summary>
    internal static ModRecord? Load(InstallHost host)
    {
        try
        {
            var path = FileOf(host);
            if (!File.Exists(path))
            {
                return null;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            string Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
            var (folder, temp, aside, step) = (Text("folder"), Text("temp"), Text("aside"), Text("step"));
            if (!folder.Equals(host.ClaudeModDir, StringComparison.Ordinal) || !NewName().IsMatch(temp) || !OldName().IsMatch(aside) || temp[^32..] != aside[^32..] || step.Length == 0)
            {
                return null;
            }

            return new ModRecord(temp, aside, Text("binary"), step);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null; // InvalidOperationException: a value that is not valid text (an escaped lone surrogate) reads as no record
        }
    }

    /// <summary>
    /// Puts right what a stopped run left, from the record alone. A committed install only finishes the delete of the aside; a stopped remove run deletes our folder. Before the registration step it undoes: the new folder is removed
    /// when it was already in place, the aside goes back, the temporary folder goes. When the registration step was reached and not committed, the settings say whether it was written: if they hold our entry the run is finished (the
    /// aside is deleted), if not it is undone as above. Then the record goes.
    /// </summary>
    internal static void Recover(InstallHost host, string settingsFile, Action<string> after)
    {
        if (Load(host) is not { } record)
        {
            return;
        }

        if (record.Reached is ClaudeMod.Steps.Committed or ClaudeMod.Steps.Removing)
        {
            record.FinishCommittedOrRemoved(host, after);

            return;
        }

        var registered = false;
        if (record.Reached == Registering || record.Reached == ClaudeMod.Steps.RegistrationWritten)
        {
            var text = File.Exists(settingsFile) ? File.ReadAllText(settingsFile) : null;
            try
            {
                var state = ClaudeModSettings.Read(text, host);
                registered = state.InDirs && string.Equals(state.ConfigPath, record._binary, StringComparison.Ordinal);
            }
            catch (JsonException)
            {
                registered = false;
            }
        }

        if (registered)
        {
            // The write landed: from here the run is committed, so a stop in the delete below is finished, never undone, whatever the settings say later.
            record.Save(host, ClaudeMod.Steps.Committed);
            after(ClaudeMod.Steps.AsideDeleting);
            record.FinishCommittedOrRemoved(host, after);

            return;
        }

        record.UndoFolders(host, after);
        record.Delete(host);
    }

    /// <summary>The end of a committed install (the aside goes) or of a remove run (our folder goes), and then the record.</summary>
    private void FinishCommittedOrRemoved(InstallHost host, Action<string> after)
    {
        if (Reached == ClaudeMod.Steps.Removing)
        {
            DeleteOurFolder(host, after);
        }
        else if (Directory.Exists(AsidePath(host)))
        {
            GitScratch.DeleteLeavingLinkTargetsUnread(AsidePath(host));
        }

        Delete(host);
    }

    [GeneratedRegex("^\\.coai-band\\.new-[0-9a-f]{32}$")]
    private static partial Regex NewName();

    [GeneratedRegex("^\\.coai-band\\.old-[0-9a-f]{32}$")]
    private static partial Regex OldName();
}
