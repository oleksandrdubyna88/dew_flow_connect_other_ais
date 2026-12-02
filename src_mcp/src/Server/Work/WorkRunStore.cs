using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server.Work;

/// <summary>
/// <c>work/run.json</c> of a run's job folder (epoch 3 E5 s5 t2 d4): what the start decided — the repository, the plan folder, the scope, the integration branch, the start commit, <c>maxParallel</c> and the clock — and what the run moves: the integration head, the end of the run and its stop word.
/// </summary>
/// <param name="WorkId">The run's job id.</param>
/// <param name="RepoPath">The repository's top folder.</param>
/// <param name="RepositoryId">The id of the green records and the claim (<see cref="GreenTrees.RepositoryIdOf"/>).</param>
/// <param name="FeatureFolder">The plan's folder, from the top of the repository.</param>
/// <param name="ScopeFile">The node file of the scope, from the top of the repository.</param>
/// <param name="ScopeNode">The scope's node (<c>epoch-N</c>, <c>epoch-N/eN-x</c>, <c>…/sN-x</c> or <c>…/tN-x</c>).</param>
/// <param name="Branch">The integration branch, <c>refs/heads/work/&lt;feature id&gt;/&lt;epoch id&gt;</c>.</param>
/// <param name="StartCommit">The head of the branch when the run started: the plan is read from this commit and from no other place.</param>
/// <param name="MaxParallel">1 to 3.</param>
/// <param name="TimeoutMinutes">The run's wall clock.</param>
/// <param name="DataDir">The data folder the run lives in.</param>
/// <param name="CreatedAt">ISO 8601.</param>
/// <param name="Head">The integration head the run knows: the start commit, then the candidate of each merge.</param>
/// <param name="End">Empty while the run goes on; else <c>cancelled</c>, <c>timeout</c>, <c>failed</c>, <c>lost</c>, <c>done</c> or <c>partial</c>.</param>
/// <param name="Stop">The stop word of a run that ended <c>failed</c>.</param>
/// <param name="OutsideMerged">The tasks outside the scope that the branch held when the run started.</param>
internal sealed record WorkRunRecord(
    string WorkId, string RepoPath, string RepositoryId, string FeatureFolder, string ScopeFile, string ScopeNode, string Branch, string StartCommit, int MaxParallel, int TimeoutMinutes, string DataDir, string CreatedAt,
    string Head, string End, string Stop, IReadOnlyList<string> OutsideMerged);

/// <summary>One task's file: its state and reason, the id of its child job (written BEFORE that job is started), what the loop last saw of it, the stop word of its job, the candidate that was merged, and notes (one sentence each).</summary>
internal sealed record WorkTaskRecord(
    string Node, string State, string Reason, string ChildJobId, string LastChildState, int NoSlotRetries, string Root, string Stop, string Candidate, IReadOnlyList<string> Notes)
{
    public static WorkTaskRecord Of(WorkTaskState state) => new(state.Node, state.State, state.Reason, state.ChildJobId, state.LastChildState, state.NoSlotRetries, state.Root, string.Empty, string.Empty, []);

    public WorkTaskState ToState() => new(Node, State, Reason, ChildJobId, LastChildState, NoSlotRetries, Root);
}

/// <summary>What reading the run's own files found.</summary>
internal abstract record WorkRunRead
{
    private WorkRunRead()
    {
    }

    public sealed record Found(WorkRunRecord Run, IReadOnlyList<WorkTaskRecord> Tasks) : WorkRunRead;

    /// <summary>There is no <c>work/run.json</c>: not a run's folder, or one the start did not finish.</summary>
    public sealed record Absent : WorkRunRead;

    /// <summary>A file of the run is there and is not one (too big, a link, not strict JSON, values that do not fit): named, and nothing is guessed.</summary>
    public sealed record Unreadable(string Name, string Why) : WorkRunRead;
}

/// <summary>
/// The run's own files in its job folder (epoch 3 E5 s5 t2 d4): <c>work/run.json</c> and one file for each task, <c>work/tasks/&lt;task&gt;.json</c> (in a file name the <c>/</c> of the node is a <c>.</c>: no id has one). The id of each child job is written in the task's file BEFORE that job is started.
/// </summary>
/// <remarks>
/// <para><b>Whole or not at all.</b> Each write is a temporary file and a rename (<see cref="AtomicFile"/>), so a new process reads the same state (line 6 of "clean"): <see cref="Read"/> gives the files back and <see cref="WorkRunState.Restore"/> makes the state from them.</para>
/// <para><b>Every write goes through the fence</b> (<see cref="IWorkFence"/>, C11): <see cref="Save"/> and <see cref="SaveTask"/> take it, run the write as one step with the compare of the generation, and answer a sentence when the run no longer holds its job — then nothing was written. The one write that does not is
/// <see cref="WriteStart"/>, made by the start BEFORE the runner exists (no lease is held by anybody yet); the scan of the suite names it as the one exception.</para>
/// <para><b>Reads are strict and bounded</b> (<see cref="MaxFileBytes"/>, no link, no doubled or unknown member, no null): an unreadable file is named by <see cref="WorkRunRead.Unreadable"/>.</para>
/// </remarks>
internal sealed class WorkRunStore(string jobFolder)
{
    /// <summary>The most bytes of one file of the run that are read.</summary>
    public const int MaxFileBytes = 256 * 1024;

    private string WorkDir => Path.Combine(jobFolder, "work");

    public string RunFile => Path.Combine(WorkDir, "run.json");

    public string TasksFolder => Path.Combine(WorkDir, "tasks");

    /// <summary>The run's folder of logs (candidate rounds).</summary>
    public string LogsFolder => Path.Combine(WorkDir, "logs");

    public string TaskFile(string node) =>
        PendingResolutions.IsTask(node) ? Path.Combine(TasksFolder, node.Replace('/', '.') + ".json") : throw new ArgumentException("the node is not a task node of the plan: epoch-N/eN-x/sN-x/tN-x", nameof(node));

    // ---------- writes ----------

    /// <summary>The START's write, before any runner is there: <c>run.json</c> and the task files, no fence (nobody holds a lease yet). Throws for the disk.</summary>
    public void WriteStart(WorkRunRecord run, IEnumerable<WorkTaskRecord> tasks)
    {
        Directory.CreateDirectory(TasksFolder);
        foreach (var task in tasks)
        {
            AtomicFile.Write(TaskFile(task.Node), JsonSerializer.Serialize(task, WorkJsonContext.Default.WorkTaskRecord), AtomicFile.SharingRetry);
        }

        AtomicFile.Write(RunFile, JsonSerializer.Serialize(run, WorkJsonContext.Default.WorkRunRecord), AtomicFile.SharingRetry);
    }

    /// <summary>Writes <c>run.json</c> inside the fence. Empty when written; else the sentence (nothing was written).</summary>
    public string Save(IWorkFence fence, WorkRunRecord run) =>
        Stepped(fence, "run.json", () => AtomicFile.Write(RunFile, JsonSerializer.Serialize(run, WorkJsonContext.Default.WorkRunRecord), AtomicFile.SharingRetry));

    /// <summary>Writes the file of a task inside the fence. Empty when written; else the sentence (nothing was written).</summary>
    public string SaveTask(IWorkFence fence, WorkTaskRecord task) =>
        PendingResolutions.IsTask(task.Node)
            ? Stepped(fence, Path.GetFileName(TaskFile(task.Node)), () =>
            {
                Directory.CreateDirectory(TasksFolder);
                AtomicFile.Write(TaskFile(task.Node), JsonSerializer.Serialize(task, WorkJsonContext.Default.WorkTaskRecord), AtomicFile.SharingRetry);
            })
            : "the task is not a task node of the plan: epoch-N/eN-x/sN-x/tN-x";

    private static string Stepped(IWorkFence fence, string what, Action write)
    {
        try
        {
            return fence.Step(() =>
            {
                write();

                return true;
            }) is FenceStep<bool>.Refused refused ? $"{what} was not written: {refused.Sentence}" : string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"{what} could not be written: {e.GetType().Name}: {e.Message}";
        }
    }

    /// <summary>Writes <c>result.json</c> of the run's job folder inside the fence (the cancel and the timeout write their result here, before the runner closes the job; a run that ends succeeded has it published by the runner in the same step as the state). Empty when written.</summary>
    public string SaveResult(IWorkFence fence, string json) => Stepped(fence, "result.json", () => AtomicFile.Write(Path.Combine(jobFolder, "result.json"), json, AtomicFile.SharingRetry));

    // ---------- reads ----------

    /// <summary>The run's files as they are on disk now.</summary>
    public WorkRunRead Read()
    {
        var (run, runWhy) = ReadFile(RunFile, WorkJsonContext.Default.WorkRunRecord);
        if (run is null)
        {
            return runWhy is null ? new WorkRunRead.Absent() : new WorkRunRead.Unreadable("run.json", runWhy);
        }

        var tasks = new List<WorkTaskRecord>();
        if (Directory.Exists(TasksFolder))
        {
            foreach (var file in Directory.EnumerateFiles(TasksFolder, "*.json").Order(StringComparer.Ordinal))
            {
                var (task, why) = ReadFile(file, WorkJsonContext.Default.WorkTaskRecord);
                if (task is null || !PendingResolutions.IsTask(task.Node) || TaskFile(task.Node) != file)
                {
                    return new WorkRunRead.Unreadable(Path.GetFileName(file), why ?? "the file is not the file of the task it names");
                }

                tasks.Add(task);
            }
        }

        return new WorkRunRead.Found(run, tasks);
    }

    /// <summary>The state of the run as the files say it, for the graph of the run: a task with no file waits.</summary>
    public static WorkRunState Restore(WorkGraph graph, WorkRunRecord run, IReadOnlyList<WorkTaskRecord> tasks) =>
        WorkRunState.Restore(graph, run.OutsideMerged.ToHashSet(StringComparer.Ordinal), [.. tasks.Select(task => task.ToState())], run.Head, EndOf(run.End), run.Stop);

    /// <summary>The run's <c>End</c> is an outcome word; only the words that end a run by an event are the state's own.</summary>
    private static string EndOf(string end) => end is "cancelled" or "timeout" or "failed" or "lost" ? end : string.Empty;

    /// <summary>The value of a file, or (null, null) when it is not there, or (null, why) when it is there and is not fit.</summary>
    private static (T? Value, string? Why) ReadFile<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info)
        where T : class
    {
        try
        {
            return WorkJson.ReadWhole(file, MaxFileBytes) switch
            {
                BoundedRead.Absent => (null, null),
                BoundedRead.Text text => WorkJson.TryRead(text.Value, info) is { } value ? (value, null) : (null, "it is not a strict document of its kind"),
                BoundedRead.Refused refused => (null, refused.Failure),
                _ => (null, "it could not be read"),
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"the disk refused the read: {e.GetType().Name}");
        }
    }
}
