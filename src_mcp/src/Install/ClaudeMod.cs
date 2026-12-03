using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Install;

/// <summary>
/// The third target of the Claude client, kind <c>mod</c> (v2 epoch 4, E3 s3; <c>v2/epoch-4/e3-claude-mod/SPEC.md</c> section E): the coai band mod, whose files are carried INSIDE the binary and are written to
/// <c>&lt;claude dir&gt;/mods/coai-band</c>, then registered by the road B of the measure (<see cref="ClaudeModSettings"/>: one entry of <c>env.CLAUDE_CODE_PLUGIN_DIRS</c>, and the full path of <c>coai-mcp</c> in
/// <c>pluginConfigs["coai-band"].options.coaiPath</c>).
/// </summary>
/// <remarks>
/// <para><b>One transaction over the folder and the registration.</b> The steps are written down in a record BEFORE anything is created (<see cref="ModRecord"/>, in the state folder):
/// (a) the new files go to a temporary folder beside the mod folder; (b) the old folder is MOVED ASIDE (a rename over a folder that is not empty fails on Linux); (c) the new folder is renamed into place;
/// (d) the registration is spliced into <c>settings.json</c>; (e) the aside is deleted. The old folder and the old registration stay until (c) and (d) both succeeded. A failure at any step puts both back and says which step.</para>
/// <para><b>A stopped run</b> (the process ended between two steps, nothing cleaned) leaves the record. The next run reads it first: before (d) it puts the old folder back and removes the temporary folder, and when the registration
/// was already written it finishes by deleting the aside; then it goes on. <b>Only a folder the record names</b> is ever moved or deleted, and only when its name is the shape this class makes: a record that names
/// anything else is ignored whole, so a folder that merely looks like ours is never touched.</para>
/// <para><b>Refused before anything is written:</b> a <c>settings.json</c> that is not a JSON object (or whose keys the mod uses have the wrong type), a mods folder, or a mod folder, that is a link to another place, a Claude folder that is
/// not an absolute path or holds the list's delimiter, and a <c>mods/coai-band</c> that this installer did not make (it holds no marker file of ours — E3S-7): such a folder is never moved, replaced or deleted.</para>
/// <para><b>The record is written BEFORE each move</b> (E3S-6), and a later run decides what to undo from what is on the disk, so a run that ends between a move and the next record leaves nothing behind. <b>The settings are put back
/// only when they still hold exactly what this run wrote</b> (E3S-3), with the mode they had, and are never deleted.</para>
/// </remarks>
internal sealed partial class ClaudeMod(InstallHost? host = null) : IInstallTarget
{
    internal const string KindWord = "mod";

    /// <summary>The steps, as the <see cref="InstallFaults.AfterState"/> seam names them. A test ends the run, or fails the step, at each.</summary>
    internal static class Steps
    {
        internal const string TempWritten = "temp-written";
        internal const string AsideMoved = "aside-moved";
        internal const string FolderRenamed = "folder-renamed";

        /// <summary>The intent saved BEFORE the old folder is moved aside, and BEFORE the new one is renamed in (E3S-6): what the disk shows decides what a later run undoes.</summary>
        internal const string MovingAside = "moving-aside";
        internal const string RenamingIn = "renaming-in";

        /// <summary>Seams for a test: the move is done and the record does not say so yet.</summary>
        internal const string AsideMovedUnrecorded = "aside-moved-unrecorded";
        internal const string FolderRenamedUnrecorded = "folder-renamed-unrecorded";

        /// <summary>The registration step is FileEdit's own <c>written</c> (the bytes are in the file) — named here so a test reads the intent.</summary>
        internal const string RegistrationWritten = ManifestStates.Written;
        internal const string AsideDeleted = "aside-deleted";

        /// <summary>The seam right before the aside is deleted: a failure put in here stands for a delete that fails after a good registration.</summary>
        internal const string AsideDeleting = "aside-deleting";
    }

    private const string ResourcePrefix = "CoaiMcp.claude-mod/";

    /// <summary>A file at the root of the mod folder that says this installer made it (E3S-7). A folder without it is not ours, whatever else it holds.</summary>
    internal const string MarkerName = ".coai-installed";

    internal const string MarkerText = "this folder was written by coai-mcp --setup-clients and is removed by coai-mcp --setup-clients --remove\n";

    /// <summary>Whether <paramref name="folder"/> holds the marker of this installer: only such a folder is ever replaced or deleted.</summary>
    internal static bool IsOurs(string folder)
    {
        try
        {
            var marker = Path.Combine(folder, MarkerName);

            return File.Exists(marker) && new FileInfo(marker).LinkTarget is null && File.ReadAllText(marker) == MarkerText;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static readonly Lazy<IReadOnlyDictionary<string, byte[]>> Embedded = new(ReadEmbedded);

    public Client Cli => Client.Claude;

    public string Kind => KindWord;

    public bool FollowsBinary => true;

    public string FileOf(InstallHost host) => host.ClaudeSettings;

    public string Via(PlanAction action) => action == PlanAction.None ? string.Empty : "write of the mod folder and edit of settings.json (env.CLAUDE_CODE_PLUGIN_DIRS, pluginConfigs)";

    public McpEntry NewEntry(string binary) => new(binary, [], new Dictionary<string, string>());

    /// <summary>A new binary replaces the path and the files: the marks of an old or stopped state are not carried over.</summary>
    public McpEntry WithCommand(McpEntry before, string binary) => NewEntry(binary);

    public bool IsCurrent(McpEntry registered) => registered.Args.Count == 0;

    // ---------- reading ----------

    /// <summary>The pure read: the settings only. It needs the host's folder and delimiter to know which entry is ours, so an instance made for an apply holds one (<see cref="FileEdit"/> reads back through this).</summary>
    public ConfigRead Read(string? text) => ReadSettings(text, host ?? Anywhere, withDisk: false);

    public ConfigRead Read(string? text, InstallHost onHost) => ReadSettings(text, onHost, withDisk: true);

    /// <summary>
    /// The entry the settings hold, or none. With a host, the disk is read as well (nothing is written): a registered entry whose folder is not the embedded files, whose registration is partial, or whose
    /// run was stopped carries a mark in its <c>Args</c>, so it is not current and the plan updates it.
    /// </summary>
    private static ConfigRead ReadSettings(string? text, InstallHost host, bool withDisk)
    {
        ClaudeModSettings.State state;
        try
        {
            state = ClaudeModSettings.Read(text, host);
        }
        catch (JsonException e)
        {
            return new ConfigRead.Unreadable($"it cannot be changed: {e.Message}");
        }

        var marks = new List<string>();
        if (withDisk)
        {
            if (host.ModDirRefusal is { Length: > 0 } dirRefusal)
            {
                return new ConfigRead.Unreadable(dirRefusal);
            }

            if (LinkRefusal(host) is { Length: > 0 } link)
            {
                return new ConfigRead.Unreadable(link);
            }

            if (ModRecord.Load(host) is not null)
            {
                marks.Add("stopped-run");
            }

            if ((state.InDirs || state.ConfigPath is not null || state.LegacyPath is not null) && !FolderIsCurrent(host))
            {
                marks.Add("files");
            }
        }

        if (state.LegacyPath is not null)
        {
            marks.Add("legacy-config");
        }

        if (!state.InDirs && state.ConfigPath is null && state.LegacyPath is null && marks.Count == 0)
        {
            return ConfigRead.None;
        }

        if (!state.InDirs)
        {
            marks.Add("registration");
        }

        if (string.IsNullOrEmpty(state.ConfigPath))
        {
            marks.Add("config");
        }

        var command = !string.IsNullOrEmpty(state.ConfigPath) ? state.ConfigPath : !string.IsNullOrEmpty(state.LegacyPath) ? state.LegacyPath : "coai-mcp";

        return new ConfigRead.Found(new McpEntry(command, marks, new Dictionary<string, string>()), []);
    }

    /// <summary>A host for the pure read: the delimiter and the folder are not used when no host was given, but the signature needs one.</summary>
    private static InstallHost Anywhere { get; } = new(false, "/", string.Empty, string.Empty, string.Empty, string.Empty, new Dictionary<string, string?>());

    /// <summary>Why the mods folder, or the mod folder, cannot be written: either is a link to another place (SPEC F3). Empty when neither is.</summary>
    internal static string LinkRefusal(InstallHost host)
    {
        foreach (var path in new[] { host.ClaudeModsDir, host.ClaudeModDir })
        {
            var info = new DirectoryInfo(path);
            if (info.LinkTarget is not null || (File.Exists(path) && new FileInfo(path).LinkTarget is not null))
            {
                return $"{path} is a link to another place; the mod is not written through a link, and nothing was changed";
            }
        }

        return string.Empty;
    }

    // ---------- the embedded files ----------

    /// <summary>The files of the mod as the binary carries them: path inside the folder (with <c>/</c>) → bytes.</summary>
    internal static IReadOnlyDictionary<string, byte[]> EmbeddedFiles => Embedded.Value;

    private static Dictionary<string, byte[]> ReadEmbedded()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Where(one => one.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            files[name[ResourcePrefix.Length..]] = buffer.ToArray();
        }

        return files;
    }

    private static void WriteFiles(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (relative, bytes) in EmbeddedFiles)
        {
            var path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
            }
        }

        File.WriteAllText(Path.Combine(folder, MarkerName), MarkerText);
    }

    /// <summary>Whether the mod folder holds exactly the embedded files, byte for byte.</summary>
    internal static bool FolderIsCurrent(InstallHost host)
    {
        var folder = host.ClaudeModDir;
        if (!Directory.Exists(folder) || !IsOurs(folder))
        {
            return false;
        }

        try
        {
            var found = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .ToDictionary(path => Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/'), path => path, StringComparer.Ordinal);
            found.Remove(MarkerName);

            return found.Count == EmbeddedFiles.Count
                && EmbeddedFiles.All(one => found.TryGetValue(one.Key, out var path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(one.Value));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // ---------- applying ----------

    public Task<TargetOutcome> ApplyAsync(PlannedTarget plan, ApplyContext context, CancellationToken ct) => Task.FromResult(Apply(plan, context, ct));

    private TargetOutcome Apply(PlannedTarget plan, ApplyContext context, CancellationToken ct)
    {
        var host = context.Host;
        if (host.ModDirRefusal is { Length: > 0 } dirRefusal)
        {
            return Refused(plan, context, dirRefusal);
        }

        if (LinkRefusal(host) is { Length: > 0 } link)
        {
            return Refused(plan, context, link);
        }

        var real = RealPath.Resolve(plan.File);
        if (!real.Ok)
        {
            return Refused(plan, context, $"{plan.File} cannot be changed: {real.Why}");
        }

        byte[]? original;
        try
        {
            original = File.Exists(real.Path) ? File.ReadAllBytes(real.Path) : null;
            _ = ClaudeModSettings.Read(original is null ? null : Encoding.UTF8.GetString(original), host);
        }
        catch (JsonException e)
        {
            return Refused(plan, context, $"{plan.File} cannot be changed: {e.Message}");
        }

        try
        {
            ModRecord.Recover(host, real.Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Failed(plan, context, "recovery of a stopped run", e.Message);
        }

        if (Directory.Exists(host.ClaudeModDir) && !IsOurs(host.ClaudeModDir))
        {
            return Refused(plan, context, $"{host.ClaudeModDir} exists and this installer did not make it (it has no {MarkerName} file); it is not replaced, moved or deleted, and nothing was changed");
        }

        return plan.After is null ? Remove(plan, context, ct) : Install(plan, context, plan.After.Command, ct);
    }

    private static TargetOutcome Install(PlannedTarget plan, ApplyContext context, string coaiPath, CancellationToken ct)
    {
        var host = context.Host;
        var real = RealPath.Resolve(plan.File).Path;
        var before = File.Exists(real) ? File.ReadAllBytes(real) : null;
        var stateNow = ClaudeModSettings.Read(before is null ? null : Encoding.UTF8.GetString(before), host);
        if (FolderIsCurrent(host) && stateNow.InDirs && stateNow.LegacyPath is null && string.Equals(stateNow.ConfigPath, coaiPath, StringComparison.Ordinal))
        {
            return Done(plan, context);
        }

        var record = ModRecord.Fresh(host, coaiPath);
        var reached = "nothing";
        var write = new RegistrationWrite();
        try
        {
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(host.ClaudeModsDir);
            record.Save(host, "planned");

            WriteFiles(record.TempPath(host));
            reached = Steps.TempWritten;
            record.Save(host, Steps.TempWritten);
            context.Faults.AfterState(plan.Client, plan.Kind, Steps.TempWritten);

            if (Directory.Exists(host.ClaudeModDir))
            {
                record.Save(host, Steps.MovingAside);
                Directory.Move(host.ClaudeModDir, record.AsidePath(host));
                reached = Steps.MovingAside;
                context.Faults.AfterState(plan.Client, plan.Kind, Steps.AsideMovedUnrecorded);
                record.Save(host, Steps.AsideMoved);
                reached = Steps.AsideMoved;
                context.Faults.AfterState(plan.Client, plan.Kind, Steps.AsideMoved);
            }

            record.Save(host, Steps.RenamingIn);
            Directory.Move(record.TempPath(host), host.ClaudeModDir);
            reached = Steps.RenamingIn;
            context.Faults.AfterState(plan.Client, plan.Kind, Steps.FolderRenamedUnrecorded);
            record.Save(host, Steps.FolderRenamed);
            reached = Steps.FolderRenamed;
            context.Faults.AfterState(plan.Client, plan.Kind, Steps.FolderRenamed);

            // The registration is FileEdit's: three reads against another writer, the temporary file beside, the read-back. Its `written` state is the seam for the step.
            record.Save(host, ModRecord.Registering);
            reached = ModRecord.Registering;
            var outcome = FileEdit.ApplyAsync(new ClaudeMod(host), plan, context, (bytes, _) => write.Make(bytes, host, coaiPath), ct).GetAwaiter().GetResult();
            if (outcome.Kind != OutcomeKind.Done)
            {
                return RolledBack(plan, context, host, record, write, "the registration", outcome, settingsMayBeWritten: false);
            }

            reached = Steps.RegistrationWritten;
            FinishAfterRegistration(plan, context, host, record);

            return TargetOutcome.Done;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return RolledBack(plan, context, host, record, write, reached, new TargetOutcome(OutcomeKind.Failed, e.Message), settingsMayBeWritten: true);
        }
    }

    /// <summary>
    /// What is left after a GOOD registration: the aside is deleted and the record is removed. The new folder is in place and registered, so a failure here is never rolled back (an undo would put the OLD folder back under a registration
    /// that names the new binary): the record is kept, and the next run's <see cref="ModRecord.Recover"/> sees the registration and finishes the delete (the low item of the re-check).
    /// </summary>
    private static void FinishAfterRegistration(PlannedTarget plan, ApplyContext context, InstallHost host, ModRecord record)
    {
        try
        {
            context.Faults.AfterState(plan.Client, plan.Kind, Steps.AsideDeleting);
            if (Directory.Exists(record.AsidePath(host)))
            {
                GitScratch.DeleteLeavingLinkTargetsUnread(record.AsidePath(host));
            }

            record.Delete(host);
            context.Faults.AfterState(plan.Client, plan.Kind, Steps.AsideDeleted);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Kept on purpose: the record names the aside, and the next run finishes the delete.
        }
    }

    /// <summary>What the registration step read and wrote the LAST time FileEdit asked for it: the undo puts the first back only while the file still holds the second (E3S-3).</summary>
    private sealed class RegistrationWrite
    {
        internal byte[]? Input { get; private set; }

        internal byte[]? Wrote { get; private set; }

        internal byte[] Make(byte[]? bytes, InstallHost host, string coaiPath)
        {
            var next = ClaudeModSettings.Register(bytes, host, coaiPath);
            Input = bytes;
            Wrote = next;

            return next;
        }
    }

    /// <summary>Puts the old folder and the old registration back after a step failed, and says which step it was. Each part is tried even when another cannot be undone.</summary>
    private static TargetOutcome RolledBack(PlannedTarget plan, ApplyContext context, InstallHost host, ModRecord record, RegistrationWrite write, string reachedOrStep, TargetOutcome cause, bool settingsMayBeWritten)
    {
        var problems = new List<string>();
        void Try(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                problems.Add($"{what}: {e.Message}");
            }
        }

        var real = RealPath.Resolve(plan.File);
        // The settings are touched only when this run's own write may have landed (an exception after the registration step: FileEdit's own refusal wrote nothing, and its failed read-back put the file back itself).
        if (settingsMayBeWritten && real.Ok && write.Wrote is not null && record.Reached is ModRecord.Registering or Steps.RegistrationWritten)
        {
            Try("the settings file could not be put back", () =>
            {
                // Only while the file still holds what THIS run wrote; the mode it has is kept; a file is never deleted (E3S-3).
                var now = File.Exists(real.Path) ? File.ReadAllBytes(real.Path) : null;
                if (now is not null && write.Input is not null && now.AsSpan().SequenceEqual(write.Input))
                {
                    return; // the write never landed: the file is as it was
                }

                var undone = write.Input ?? ClaudeModSettings.Unregister(write.Wrote, host);
                if (!FileEdit.PutBackIfUnchanged(real.Path, write.Wrote, undone))
                {
                    problems.Add("the settings file was changed by another program after the mod wrote it, so it was left as that program made it");
                }
            });
        }

        Try("the folders could not be put back", () => record.UndoFolders(host));
        if (problems.Count == 0)
        {
            Try("the install record could not be removed", () => record.Delete(host));
        }

        context.Backup.SetState(plan.Client, plan.Kind, problems.Count == 0 ? ManifestStates.RolledBack : ManifestStates.Failed);
        var step = reachedOrStep;
        var reason = $"the mod install failed after the step '{step}' ({cause.Reason}); "
            + (problems.Count == 0 ? "the old folder and the old registration are back" : "it could NOT be fully undone: " + string.Join("; ", problems));

        return new TargetOutcome(problems.Count == 0 && cause.Kind == OutcomeKind.Refused ? OutcomeKind.Refused : OutcomeKind.Failed, reason);
    }

    private static TargetOutcome Remove(PlannedTarget plan, ApplyContext context, CancellationToken ct)
    {
        var host = context.Host;
        var outcome = FileEdit.ApplyAsync(new ClaudeMod(host), plan, context, (bytes, _) => ClaudeModSettings.Unregister(bytes, host), ct).GetAwaiter().GetResult();
        if (outcome.Kind != OutcomeKind.Done)
        {
            return outcome;
        }

        try
        {
            if (Directory.Exists(host.ClaudeModDir) && IsOurs(host.ClaudeModDir))
            {
                GitScratch.DeleteLeavingLinkTargetsUnread(host.ClaudeModDir);
            }

            if (Directory.Exists(host.ClaudeModsDir) && !Directory.EnumerateFileSystemEntries(host.ClaudeModsDir).Any())
            {
                Directory.Delete(host.ClaudeModsDir);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Failed(plan, context, "removing the mod folder", e.Message);
        }

        return TargetOutcome.Done;
    }

    private static TargetOutcome Done(PlannedTarget plan, ApplyContext context)
    {
        context.Backup.SetState(plan.Client, plan.Kind, ManifestStates.Verified);

        return TargetOutcome.Done;
    }

    private static TargetOutcome Refused(PlannedTarget plan, ApplyContext context, string reason)
    {
        context.Backup.SetState(plan.Client, plan.Kind, ManifestStates.RolledBack);

        return new TargetOutcome(OutcomeKind.Refused, reason);
    }

    private static TargetOutcome Failed(PlannedTarget plan, ApplyContext context, string step, string message)
    {
        context.Backup.SetState(plan.Client, plan.Kind, ManifestStates.Failed);

        return new TargetOutcome(OutcomeKind.Failed, $"the mod install failed at '{step}': {message}");
    }
}

/// <summary>
/// The install record of the mod (<c>&lt;state&gt;/claude-mod.json</c>): the names of the temporary folder and of the aside, written BEFORE either is made, and the step the run reached. It is what a later run reads
/// to finish or undo a stopped run, and the only thing that lets a folder be moved or deleted: a name in it must be the shape <see cref="ClaudeMod"/> makes, beside the mod folder.
/// </summary>
internal sealed partial class ModRecord
{
    /// <summary>The step between writing the new folder in place and the registration being in the file: the registration may or may not be written, so a later run reads the settings to tell.</summary>
    internal const string Registering = "registering";

    private const string FileName = "claude-mod.json";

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

    private static string FileOf(InstallHost host) => host.Join(host.StateDir, FileName);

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
    /// folder goes. Only a mod folder that carries the marker of this installer is deleted.
    /// </summary>
    internal void UndoFolders(InstallHost host)
    {
        var asideThere = Directory.Exists(AsidePath(host));
        if (Directory.Exists(host.ClaudeModDir) && (asideThere || NewIsInPlace(host)) && ClaudeMod.IsOurs(host.ClaudeModDir))
        {
            GitScratch.DeleteLeavingLinkTargetsUnread(host.ClaudeModDir);
        }

        if (asideThere && !Directory.Exists(host.ClaudeModDir))
        {
            Directory.Move(AsidePath(host), host.ClaudeModDir);
        }

        if (Directory.Exists(TempPath(host)))
        {
            GitScratch.DeleteLeavingLinkTargetsUnread(TempPath(host));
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
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Puts right what a stopped run left, from the record alone. Before the registration step it undoes: the new folder is removed when it was already in place, the aside goes back, the temporary folder goes. When the registration
    /// step was reached, the settings say whether it was written: if they hold our entry the run is finished (the aside is deleted), if not it is undone as above. Then the record goes.
    /// </summary>
    internal static void Recover(InstallHost host, string settingsFile)
    {
        if (Load(host) is not { } record)
        {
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
            if (Directory.Exists(record.AsidePath(host)))
            {
                GitScratch.DeleteLeavingLinkTargetsUnread(record.AsidePath(host));
            }
        }
        else
        {
            record.UndoFolders(host);
        }

        record.Delete(host);
    }

    [GeneratedRegex("^\\.coai-band\\.new-[0-9a-f]{32}$")]
    private static partial Regex NewName();

    [GeneratedRegex("^\\.coai-band\\.old-[0-9a-f]{32}$")]
    private static partial Regex OldName();
}
