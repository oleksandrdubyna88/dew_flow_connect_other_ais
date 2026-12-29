namespace CoaiMcp.Core.Work;

/// <summary>Whether a story said <c>security</c> at all, and which way. Absent and false are different facts: only false contradicts kind <c>security</c>.</summary>
public enum SecurityFlag
{
    Absent,
    True,
    False,
}

/// <summary>One <c>dod</c> item.</summary>
public sealed record WorkDod(string Id, string Item);

/// <summary>
/// A story folder: the LAST level of the plan and its unit of work (owner decision 2026-12-29, issue #1161 — a story is no longer split into tasks). <see cref="Folder"/> is the folder's name and
/// is the node's identity everywhere (a file whose id differs is already an error), so a node whose file did not read still takes part by name. <see cref="Loaded"/> is false when the file was
/// missing or had errors; the rules then skip what they would read from it. A coder job, a code gate, a status and a merge are each of one story.
/// </summary>
/// <remarks>
/// A story whose <c>story.yaml</c> has none of the work keys and whose folder holds the <c>tasks/</c> folders of a plan written before the change is read from those old task files, FOLDED into
/// the work fields here (<see cref="WorkLegacyTasks"/>); <see cref="LegacyTaskPaths"/> names them. Nothing writes or asks for a task folder any more.
/// </remarks>
public sealed record WorkStory(
    string Folder, string Node, string Path, bool Loaded, string Title, IReadOnlyList<string> DependsOn, string Kind, int Complexity, bool Parallel,
    IReadOnlyList<string> Files, IReadOnlyList<WorkDod> Dod, SecurityFlag Security)
{
    /// <summary>The <c>status</c> the file declares (<c>open</c>, <c>in-progress</c> or <c>done</c>), or empty when it says none or the file did not read clean. Declared is not computed: <see cref="WorkStatusRule"/> decides the status.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>The old <c>task.yaml</c> files this story was folded from, from the feature folder, in folder-number order; empty for a story that carries its own work keys.</summary>
    public IReadOnlyList<string> LegacyTaskPaths { get; init; } = [];

    /// <summary>True for a story that carries work keys of its own while its folder still holds old <c>tasks/</c> folders: those are not read (a note says so).</summary>
    public bool TaskFoldersIgnored { get; init; }
}

/// <summary>An epic folder and its stories. <c>Spec</c> is the file name its <c>spec</c> key gives (relative to the epic folder), or empty.</summary>
public sealed record WorkEpic(string Folder, string Node, string Path, bool Loaded, bool Mvp, IReadOnlyList<string> DependsOn, IReadOnlyList<WorkStory> Stories, string Title = "", string Spec = "");

/// <summary>An epoch folder, the epics its file lists, and the epic folders found.</summary>
public sealed record WorkEpoch(string Folder, string Node, string Path, bool Loaded, IReadOnlyList<string> DependsOn, IReadOnlyList<string> DeclaredEpics, IReadOnlyList<WorkEpic> Epics, string Title = "");

/// <summary>The feature: the epochs its file lists, the work-method numbers it records (for a note) and the epoch folders found. The files named by its <c>plan</c> and <c>architecture</c> keys are members below.</summary>
public sealed record WorkFeature(bool Loaded, IReadOnlyList<string> DeclaredEpochs, IReadOnlyDictionary<string, long> MethodNumbers, IReadOnlyList<WorkEpoch> Epochs)
{
    /// <summary>The feature's <c>title</c>, or empty when the file says none or did not read clean.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>The file the <c>plan</c> key names, relative to the feature folder; empty when there is none.</summary>
    public string Plan { get; init; } = string.Empty;

    /// <summary>The files of the <c>architecture</c> list, relative to the feature folder.</summary>
    public IReadOnlyList<string> Architecture { get; init; } = [];

    public IEnumerable<WorkEpic> AllEpics => Epochs.SelectMany(epoch => epoch.Epics);

    public IEnumerable<WorkStory> AllStories => AllEpics.SelectMany(epic => epic.Stories);
}
