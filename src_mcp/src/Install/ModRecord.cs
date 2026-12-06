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

    /// <summary>
    /// Whether the new folder is already the mod folder, as far as the record and the disk say: past the rename, at the rename with the temporary folder gone, or an undo that said it was about to take the new folder out
    /// (<see cref="ClaudeMod.Steps.UndoingNewFolder"/>) and did not yet. <see cref="ClaudeMod.Steps.Undoing"/> is NOT here: it is saved after the new folder went, so the folder in place then is the old one.
    /// </summary>
    private bool NewIsInPlace(InstallHost host) =>
        Reached is ClaudeMod.Steps.FolderRenamed or Registering or ClaudeMod.Steps.RegistrationWritten or ClaudeMod.Steps.UndoingNewFolder
        || (Reached == ClaudeMod.Steps.RenamingIn && !Directory.Exists(TempPath(host)));

    /// <summary>
    /// Puts the folders as they were before the run, deciding from the DISK and not from the last step saved (E3S-6): an aside beside a mod folder means the mod folder is the new one; an aside with no mod folder goes back; a temporary
    /// folder goes. Only a mod folder that carries the marker of this installer is deleted, and it is deleted crash-safe (<see cref="DeleteModFolder"/>). Each move is preceded by a saved step
    /// (<see cref="ClaudeMod.Steps.UndoingNewFolder"/>, then <see cref="ClaudeMod.Steps.Undoing"/>), and a step that cannot be saved stops the undo before its move: the record on the disk then still describes the folders, so a later
    /// run can never read the old folder for the new one or a run being undone for a committed one.
    /// </summary>
    /// <exception cref="IOException">A step could not be saved, or a folder could not be moved or deleted; what is on the disk is what the record says.</exception>
    internal void UndoFolders(InstallHost host, Action<string> after)
    {
        var asideThere = Directory.Exists(AsidePath(host));
        if (ModFolderIsTheNewOne(host, asideThere))
        {
            Save(host, ClaudeMod.Steps.UndoingNewFolder);
            DeleteModFolder(host, after);
        }

        if (asideThere && !Directory.Exists(host.ClaudeModDir))
        {
            Save(host, ClaudeMod.Steps.Undoing);
            Directory.Move(AsidePath(host), host.ClaudeModDir);
            after(ClaudeMod.Steps.AsideRestored);
        }

        DeleteTemp(host);
    }

    private bool ModFolderIsTheNewOne(InstallHost host, bool asideThere) =>
        Directory.Exists(host.ClaudeModDir) && (asideThere || NewIsInPlace(host)) && ClaudeMod.IsOurs(host.ClaudeModDir);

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

    /// <summary>Deletes the mod folder when it carries our marker (crash-safe, <see cref="DeleteModFolder"/>), what a stopped delete left under the temporary name, then the mods folder when it is left empty.</summary>
    internal void DeleteOurFolder(InstallHost host, Action<string> after)
    {
        if (Directory.Exists(host.ClaudeModDir) && ClaudeMod.IsOurs(host.ClaudeModDir))
        {
            DeleteModFolder(host, after);
        }

        DeleteTemp(host);
        DeleteModsFolderWhenEmpty(host);
    }

    private static void DeleteModsFolderWhenEmpty(InstallHost host)
    {
        if (Directory.Exists(host.ClaudeModsDir) && !Directory.EnumerateFileSystemEntries(host.ClaudeModsDir).Any())
        {
            Directory.Delete(host.ClaudeModsDir);
        }
    }

    /// <summary>
    /// The record of a stopped run, or none: a missing file, a file that is not the shape, and a record that names anything but the folders this class makes are all none. A file that exists but cannot be read is none too: the record
    /// is written whole (a temporary file and a rename), so such a file was changed by another program, and the most it costs is an aside of our own files that no record names any more.
    /// </summary>
    internal static ModRecord? Load(InstallHost host)
    {
        var path = FileOf(host);
        try
        {
            return File.Exists(path) ? FromText(File.ReadAllText(path), host) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null; // InvalidOperationException: a value that is not valid text (an escaped lone surrogate) reads as no record
        }
    }

    private static ModRecord? FromText(string text, InstallHost host)
    {
        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var record = new ModRecord(TextOf(root, "temp"), TextOf(root, "aside"), TextOf(root, "binary"), TextOf(root, "step"));

        return record.IsTheShapeFor(host, TextOf(root, "folder")) ? record : null;
    }

    private static string TextOf(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    private bool IsTheShapeFor(InstallHost host, string folder) =>
        folder.Equals(host.ClaudeModDir, StringComparison.Ordinal) && NamesAreOurs() && Reached.Length > 0;

    /// <summary>Both names are the shape this class makes, with one id: a record can never name a folder anywhere else.</summary>
    private bool NamesAreOurs() =>
        NewName().IsMatch(_temp) && OldName().IsMatch(_aside) && _temp[^32..] == _aside[^32..];

    /// <summary>What a later run does with a stopped run's record.</summary>
    private enum Recovery
    {
        /// <summary>Put the folders back as they were before the run.</summary>
        Undo,

        /// <summary>The registration landed: save the run as committed, then finish it.</summary>
        Commit,

        /// <summary>A committed install (the aside goes) or an unregistered remove run (our folder goes).</summary>
        Finish,

        /// <summary>A remove run that stopped before its unregistration landed: the settings still list our folder, so it stays, and only the record goes.</summary>
        KeepTheListedFolder,
    }

    /// <summary>
    /// Puts right what a stopped run left, from the record alone. A committed install only finishes the delete of the aside. A remove run deletes our folder only when the settings no longer list it (the unregistration landed);
    /// otherwise the folder stays for the next remove run. Before the registration step it undoes: the new folder is removed when it was already in place, the aside goes back, the temporary folder goes. When the registration step
    /// was reached and not committed, the settings say whether it was written: if they register this run's binary, list the folder and hold no older key, the run is committed and finished; if not it is undone as above. Then the
    /// record goes.
    /// </summary>
    internal static void Recover(InstallHost host, string settingsFile, Action<string> after)
    {
        Load(host)?.RecoverThis(host, settingsFile, after);
    }

    private void RecoverThis(InstallHost host, string settingsFile, Action<string> after)
    {
        var decision = Decide(host, settingsFile);
        if (decision == Recovery.Undo)
        {
            UndoFolders(host, after);
            Delete(host);

            return;
        }

        if (decision == Recovery.KeepTheListedFolder)
        {
            Delete(host);

            return;
        }

        if (decision == Recovery.Commit)
        {
            // The write landed: from here the run is committed, so a stop in the delete below is finished, never undone, whatever the settings say later.
            Save(host, ClaudeMod.Steps.Committed);
            after(ClaudeMod.Steps.AsideDeleting);
        }

        FinishCommittedOrRemoved(host, after);
    }

    private Recovery Decide(InstallHost host, string settingsFile)
    {
        if (Reached == ClaudeMod.Steps.Committed)
        {
            return Recovery.Finish;
        }

        if (Reached == ClaudeMod.Steps.Removing)
        {
            return RemovalDecision(host, settingsFile);
        }

        return Reached is Registering or ClaudeMod.Steps.RegistrationWritten ? RegistrationDecision(host, settingsFile) : Recovery.Undo;
    }

    /// <summary>A remove run deletes our folder only once the settings no longer list it (its unregistration landed).</summary>
    private static Recovery RemovalDecision(InstallHost host, string settingsFile) =>
        StateIn(settingsFile, host) is { InDirs: true } ? Recovery.KeepTheListedFolder : Recovery.Finish;

    /// <summary>Committed only when the settings hold exactly what this run's write makes: our folder listed, this binary's path where Claude Code reads it, and no older key (the write moves it).</summary>
    private Recovery RegistrationDecision(InstallHost host, string settingsFile) =>
        StateIn(settingsFile, host) is { InDirs: true, LegacyPath: null } state && string.Equals(state.ConfigPath, _binary, StringComparison.Ordinal) ? Recovery.Commit : Recovery.Undo;

    /// <summary>The mod's keys in the settings file, or none when it does not parse (then nothing is taken as written).</summary>
    private static ClaudeModSettings.State? StateIn(string settingsFile, InstallHost host)
    {
        try
        {
            return ClaudeModSettings.Read(File.Exists(settingsFile) ? File.ReadAllText(settingsFile) : null, host);
        }
        catch (JsonException)
        {
            return null;
        }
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
