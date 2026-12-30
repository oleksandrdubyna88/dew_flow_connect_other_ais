using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Install;

/// <summary>
/// The third target of the Claude client, kind <c>mod</c> (v2 epoch 4, E3 s3; <c>v2/epoch-4/e3-claude-mod/SPEC.md</c> section E): the coai band mod, whose files are carried INSIDE the binary and are written to
/// <c>&lt;claude dir&gt;/mods/coai-band</c>, then registered by the road B of the measure (<see cref="ClaudeModSettings"/>: one entry of <c>env.CLAUDE_CODE_PLUGIN_DIRS</c>, and the full path of <c>coai-mcp</c> in
/// <c>pluginConfigs["coai-band"].options.coaiPath</c>, with the data folder the person chose beside it).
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
/// <para><b>The record is written BEFORE each move</b> (E3S-6), and a later run decides what to undo from what is on the disk, so a run that ends between a move and the next record leaves nothing behind. Once the registration
/// is read back, the record says <c>committed</c> before the aside is deleted, so a later run only finishes that delete and never reads later settings as a sign that the write did not land. An undo says <c>undoing</c> before it moves
/// the aside back, so a run that stops after that move never takes the folder it put back for the new one. A remove run says <c>removing</c> before it unregisters, so a stop before the folder is deleted is finished by the next run.
/// There is one record for each Claude folder. <b>The settings are put back only when they hold exactly what this run wrote</b> at the moment they are compared (E3S-3; the residual race is
/// <see cref="FileEdit.PutBackIfUnchanged"/>'s), with the mode they had, and are never deleted.</para>
/// <para><b>Native Windows is skipped</b> (SPEC section H): the band needs <c>/bin/sh</c> and <c>setsid</c>, so the target plans nothing there and says why.</para>
/// </remarks>
internal sealed partial class ClaudeMod(InstallHost? host = null, DataFolder? folder = null) : IInstallTarget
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

        /// <summary>Saved once the registration was read back: the transaction is done, and what is left is the delete of the aside. A later run only finishes that delete.</summary>
        internal const string Committed = "committed";

        /// <summary>Saved by an undo right before it moves the aside back: from then on the folder in place is the OLD one, never to be deleted as the new one.</summary>
        internal const string Undoing = "undoing";

        /// <summary>Saved by an undo right before it takes the new folder out of the mod folder's place: a later run then knows the folder in place is the new one, and never reads the run as committed.</summary>
        internal const string UndoingNewFolder = "undoing-new-folder";

        /// <summary>The seam right after an undo moved the aside back, before the record goes.</summary>
        internal const string AsideRestored = "aside-restored";

        /// <summary>Saved by a remove run before it unregisters: a later run deletes our folder if this one stopped before it could. Also the seam right after that save.</summary>
        internal const string Removing = "removing";

        /// <summary>The seam right after the mod folder was renamed to the temporary name, before that folder is deleted (<see cref="ModRecord"/>'s crash-safe delete).</summary>
        internal const string ModFolderMovedOut = "mod-folder-moved-out";
    }

    /// <summary>Why the target plans nothing on native Windows (SPEC section H): the band's call needs <c>/bin/sh</c> and <c>setsid</c>.</summary>
    internal const string WindowsSkip = "the coai band mod runs on Linux and WSL only (its call needs /bin/sh and setsid); native Windows is skipped, and the MCP entry and the hooks are set up as usual";

    /// <summary>Why a restore cannot put back a registration that had no coai-mcp path (a folder listed with no <c>coaiPath</c>): there is no path to write back.</summary>
    internal const string NoPathToRestore = "before that install the mod was listed with no coai-mcp path, and a restore cannot write back a registration without one; the mod is left as it is";

    /// <summary>The command of an entry that names no coai-mcp path. It is a placeholder, never a path to look up (<see cref="NamesNoBinary"/>).</summary>
    internal const string NoPathCommand = "coai-mcp";

    /// <summary>What a restore does with the entry the backup saved.</summary>
    internal enum RestoreKind
    {
        /// <summary>The mod was listed with a path (current or legacy): that path is registered again, with the current files.</summary>
        ThePath,

        /// <summary>The mod was not listed (turned off, or nothing of it was there): ours is taken out; a restore never turns the mod on.</summary>
        Removal,

        /// <summary>The mod was listed with no path: nothing can be written back (<see cref="NoPathToRestore"/>).</summary>
        NoPath,
    }

    /// <summary>
    /// What a restore does with <paramref name="before"/>. The marks in its <c>Args</c> describe the disk as it was then: <c>registration</c> means the folder was not listed; <c>config</c> without <c>legacy-config</c> means
    /// there was no path.
    /// </summary>
    internal static RestoreKind RestoreOf(McpEntry before) =>
        before.Args.Contains("registration") ? RestoreKind.Removal : NamesNoPath(before) ? RestoreKind.NoPath : RestoreKind.ThePath;

    /// <summary>Whether a mod entry names no coai-mcp path: its command is <see cref="NoPathCommand"/>, a placeholder (no <c>options.coaiPath</c>, and no older key or an older key that is empty).</summary>
    internal static bool NamesNoPath(McpEntry entry) => entry.Args.Contains("config") && (!entry.Args.Contains("legacy-config") || entry.Command == NoPathCommand);

    /// <summary>The marks of the RUN and of the FILES (a stopped run, old files) say nothing about the registration, so a restore compares the registration without them; the marks of a partial registration stay.</summary>
    internal static McpEntry? WithoutRunMarks(McpEntry? entry) =>
        entry is null ? null : new McpEntry(entry.Command, [.. entry.Args.Where(mark => mark is not ("stopped-run" or "files"))], entry.Env);

    /// <summary>Whether <paramref name="entry"/> is a mod entry that names no binary — so it is never "another coai-mcp that is present", whatever file of that name the current folder holds.</summary>
    internal static bool NamesNoBinary(IInstallTarget target, McpEntry entry) => target is ClaudeMod && NamesNoPath(entry);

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

    /// <summary>The registration this run wants: the path, and the data folder the person chose in <c>Env</c> under the names the band's program reads it by (issue #1206).</summary>
    public McpEntry NewEntry(string binary) => new(binary, [], folder?.Env ?? new Dictionary<string, string>());

    /// <summary>A new binary replaces the path and the files: the marks of an old or stopped state are not carried over.</summary>
    public McpEntry WithCommand(McpEntry before, string binary) => NewEntry(binary);

    /// <summary>No mark of an old or stopped state, and the data folder of this run.</summary>
    public bool IsCurrent(McpEntry registered) => registered.Same(NewEntry(registered.Command));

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

        var command = !string.IsNullOrEmpty(state.ConfigPath) ? state.ConfigPath : !string.IsNullOrEmpty(state.LegacyPath) ? state.LegacyPath : NoPathCommand;

        return new ConfigRead.Found(new McpEntry(command, marks, state.Folder?.Env ?? new Dictionary<string, string>()), []);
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

        void After(string step) => context.Faults.AfterState(plan.Client, plan.Kind, step);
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
            ModRecord.Recover(host, real.Path, After);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Failed(plan, context, "recovery of a stopped run", e.Message);
        }

        if (Directory.Exists(host.ClaudeModDir) && !IsOurs(host.ClaudeModDir))
        {
            return Refused(plan, context, $"{host.ClaudeModDir} exists and this installer did not make it (it has no {MarkerName} file); it is not replaced, moved or deleted, and nothing was changed");
        }

        return plan.After is null ? Remove(plan, context, ct) : Install(plan, context, plan.After, ct);
    }

    private static TargetOutcome Install(PlannedTarget plan, ApplyContext context, McpEntry wanted, CancellationToken ct)
    {
        var coaiPath = wanted.Command;
        var folder = DataFolder.Of(name => wanted.Env.GetValueOrDefault(name));
        var host = context.Host;
        var real = RealPath.Resolve(plan.File).Path;
        var before = File.Exists(real) ? File.ReadAllBytes(real) : null;
        ClaudeModSettings.State stateNow;
        try
        {
            stateNow = ClaudeModSettings.Read(before is null ? null : Encoding.UTF8.GetString(before), host);
        }
        catch (JsonException e)
        {
            // Another program broke the file after the read in Apply: nothing of the mod has changed yet.
            return Refused(plan, context, $"{plan.File} cannot be changed: {e.Message}");
        }

        if (FolderIsCurrent(host) && stateNow.InDirs && stateNow.LegacyPath is null && string.Equals(stateNow.ConfigPath, coaiPath, StringComparison.Ordinal) && stateNow.Folder == folder)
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
            var outcome = FileEdit.ApplyAsync(new ClaudeMod(host), plan, context, (bytes, _) => write.Make(bytes, host, coaiPath, folder), ct).GetAwaiter().GetResult();
            if (outcome.Kind != OutcomeKind.Done)
            {
                return RolledBack(plan, context, host, record, write, "the registration", outcome, settingsMayBeWritten: false);
            }

            reached = Steps.RegistrationWritten;
            var unfinished = FinishAfterRegistration(plan, context, host, record);

            return unfinished.Length == 0 ? TargetOutcome.Done : new TargetOutcome(OutcomeKind.Done, unfinished);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return RolledBack(plan, context, host, record, write, reached, new TargetOutcome(OutcomeKind.Failed, e.Message), settingsMayBeWritten: true);
        }
    }

    /// <summary>
    /// What is left after a GOOD registration: the record says <see cref="Steps.Committed"/>, the aside is deleted and the record is removed. The new folder is in place and registered, so a failure here is never rolled back (an undo
    /// would put the OLD folder back under a registration that names the new binary): the record is kept, the next run's <see cref="ModRecord.Recover"/> finishes the delete, and the answer says so — the install is done, and the
    /// step that did not end is reported. Empty when everything ended.
    /// </summary>
    private static string FinishAfterRegistration(PlannedTarget plan, ApplyContext context, InstallHost host, ModRecord record)
    {
        try
        {
            record.Save(host, Steps.Committed);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The aside is NOT deleted then: the record still says the registration step, and the next run reads the settings to tell (they register this binary: committed; they do not: undone, with the aside).
            return $"the mod is installed and registered, but its install record could not be marked committed ({e.Message}); the old folder stays aside, and the next run finishes the install while the settings still register this binary";
        }

        try
        {
            context.Faults.AfterState(plan.Client, plan.Kind, Steps.AsideDeleting);
            if (Directory.Exists(record.AsidePath(host)))
            {
                GitScratch.DeleteLeavingLinkTargetsUnread(record.AsidePath(host));
            }

            record.Delete(host);
            context.Faults.AfterState(plan.Client, plan.Kind, Steps.AsideDeleted);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"the mod is installed and registered, but the step '{Steps.AsideDeleting}' failed ({e.Message}); the old folder stays aside until the next run deletes it";
        }
    }

    /// <summary>What the registration step read and wrote the LAST time FileEdit asked for it: the undo puts the first back only while the file still holds the second (E3S-3).</summary>
    private sealed class RegistrationWrite
    {
        internal byte[]? Input { get; private set; }

        internal byte[]? Wrote { get; private set; }

        internal byte[] Make(byte[]? bytes, InstallHost host, string coaiPath, DataFolder? folder)
        {
            var next = ClaudeModSettings.Register(bytes, host, coaiPath, folder);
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

        Try("the folders could not be put back", () => record.UndoFolders(host, step => context.Faults.AfterState(plan.Client, plan.Kind, step)));
        if (problems.Count == 0)
        {
            Try("the install record could not be removed", () => record.Delete(host));
        }

        context.Backup.SetState(plan.Client, plan.Kind, problems.Count == 0 ? ManifestStates.RolledBack : ManifestStates.Failed);
        var step = reachedOrStep;
        var reason = $"the mod install failed after the step '{step}' ({cause.Reason}); "
            + (problems.Count == 0 ? "the mod folder and the registration are as they were before this run" : "it could NOT be fully undone: " + string.Join("; ", problems));

        return new TargetOutcome(problems.Count == 0 && cause.Kind == OutcomeKind.Refused ? OutcomeKind.Refused : OutcomeKind.Failed, reason);
    }

    /// <summary>
    /// Takes out our entry, then our folder. The record says <see cref="Steps.Removing"/> first, so a run that stops after the settings were changed and before the folder went is finished by the next run (<see cref="ModRecord.Recover"/>).
    /// A file that holds nothing of ours (the stop came after the unregistration) is not edited again.
    /// </summary>
    private static TargetOutcome Remove(PlannedTarget plan, ApplyContext context, CancellationToken ct)
    {
        var host = context.Host;
        var record = ModRecord.Fresh(host, string.Empty);
        try
        {
            record.Save(host, Steps.Removing);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Failed(plan, context, "writing the install record", e.Message);
        }

        context.Faults.AfterState(plan.Client, plan.Kind, Steps.Removing);
        var unregistered = Unregistered(plan, context, host, ct);
        if (unregistered.Kind != OutcomeKind.Done)
        {
            record.Delete(host);

            return unregistered;
        }

        try
        {
            record.DeleteOurFolder(host, step => context.Faults.AfterState(plan.Client, plan.Kind, step));
            record.Delete(host);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Failed(plan, context, "removing the mod folder", e.Message);
        }

        return TargetOutcome.Done;
    }

    /// <summary>
    /// Our keys taken out of the settings, through <see cref="FileEdit"/>; Done at once when the file holds none of them (a run stopped after the unregistration). The file is read again here, so one another program broke since
    /// the plan is refused, never thrown.
    /// </summary>
    private static TargetOutcome Unregistered(PlannedTarget plan, ApplyContext context, InstallHost host, CancellationToken ct)
    {
        try
        {
            return HoldsOurs(plan.File, host)
                ? FileEdit.ApplyAsync(new ClaudeMod(host), plan, context, (bytes, _) => ClaudeModSettings.Unregister(bytes, host), ct).GetAwaiter().GetResult()
                : TargetOutcome.Done;
        }
        catch (JsonException e)
        {
            return Refused(plan, context, $"{plan.File} cannot be changed: {e.Message}");
        }
    }

    /// <summary>Whether the settings file holds any key of ours.</summary>
    /// <exception cref="JsonException">The file does not parse now.</exception>
    private static bool HoldsOurs(string file, InstallHost host)
    {
        var real = RealPath.Resolve(file).Path;
        var state = ClaudeModSettings.Read(File.Exists(real) ? File.ReadAllText(real) : null, host);

        return state.InDirs || state.ConfigPath is not null || state.LegacyPath is not null;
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
