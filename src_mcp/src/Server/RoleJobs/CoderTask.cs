using CoaiMcp.Core.Work;
using CoaiMcp.Roles;
using CoaiMcp.Runners.Files;
using CoaiMcp.Work;

namespace CoaiMcp.Server.RoleJobs;

/// <summary>
/// The story a coder job works on (a story is the unit of work, issue #1161), found from <c>start_role(role: "coder", repoPath, taskFile: &lt;story.yaml&gt;)</c> and judged BEFORE any folder or launch is made: what its file says, and the prompt's view of it.
/// </summary>
/// <param name="RepoRoot">The repository, resolved to its real path.</param>
/// <param name="TaskFile">The story file as a real path (it was not a link out of the repository).</param>
/// <param name="TaskRel">The story file from the repository's top, written with <c>/</c> — what a prompt calls it.</param>
/// <param name="Security">True only when the story says <c>security: true</c>; the router also treats kind <c>security</c> and complexity 10 as important (<see cref="ImportantRule"/>).</param>
internal sealed record CoderTaskSite(
    string RepoRoot, string TaskFile, string TaskRel, string Id, string Title, string Kind, int Complexity, bool Security, IReadOnlyList<string> Files, IReadOnlyList<WorkDod> Dod)
{
    /// <summary>The dod ids of the story: the ids the coder's report must answer, one entry each (<see cref="Core.Coder.CoderReportReader"/>).</summary>
    public IReadOnlyList<string> DodIds => [.. Dod.Select(item => item.Id)];

    /// <summary>What the prompt says of this story.</summary>
    public CoderPromptInputs PromptInputs => new(TaskRel, Id, Title, Kind, Files, Dod);
}

/// <summary>
/// Finds and judges the story of a coder job (<c>server.md</c> § 19: the coder is a role case of <c>start_role</c>). It must be a file called <c>story.yaml</c> inside the repository, in a work plan
/// (<c>…/epoch-N/eN-x/stories/sN-x/</c> below a feature folder that has a <c>feature.yaml</c>), and the plan must pass the work-plan rules AS THEY APPLY TO THIS STORY. An old <c>task.yaml</c> is refused
/// with the name of its story. Nothing here writes.
/// </summary>
/// <remarks>
/// <para><b>The same rules, not a copy.</b> The feature folder is validated by <see cref="WorkPlanValidator"/> — the road <c>validate_work</c> and the BA take — and only the errors whose path is THIS story file (or an old task file it is folded
/// from) count: a fault in another story or epic is not a reason to refuse this one. The limits it is validated with are the shipped ones (the request check has no settings, and a limit is a fault of an epic or an epoch, never of one story file).</para>
/// <para>Complexity and security are read by the same loader, so the router gets what the validator saw; <see cref="CoderRoute"/> then narrows the route to claude.</para>
/// </remarks>
internal static class CoderTask
{
    private const string StoryFileName = "story.yaml";

    /// <summary>How many rule errors a refusal quotes; the rest are counted.</summary>
    private const int MostQuoted = 3;

    private static StringComparison PathComparison => OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <summary>The start's look at a coder request: empty when it is fit, else the sentence that refuses it.</summary>
    public static string Refusal(RoleJobRequest request) => Locate(request.RepoPath, request.TaskFile).Refusal;

    /// <summary>The task <paramref name="taskFile"/> names in <paramref name="repoPath"/>, or the sentence that says why there is none.</summary>
    public static (CoderTaskSite? Site, string Refusal) Locate(string repoPath, string taskFile)
    {
        if (taskFile.Length == 0)
        {
            return (null, $"the coder works on one story: send taskFile, the path of its {StoryFileName} inside the repository (not a brief)");
        }

        if (WorkNames.StoryOfOldTaskFile(taskFile) is { } story)
        {
            return (null, $"taskFile '{taskFile}' is an old task file: a story is the last level of a plan now, so the coder works on its story, {story}");
        }

        if (taskFile != StoryFileName && !taskFile.EndsWith("/" + StoryFileName, StringComparison.Ordinal))
        {
            return (null, $"taskFile '{taskFile}' is not a file called {StoryFileName}: the coder works on the {StoryFileName} of one story of a work plan");
        }

        var root = RealPath.Resolve(repoPath);
        var file = root.Ok ? RealPath.ResolveBelow(root.Path, Path.Combine(root.Path, taskFile), PathComparison) : root;
        if (!file.Ok || !File.Exists(file.Path) || Path.GetFileName(file.Path) != StoryFileName)
        {
            return (null, $"taskFile '{taskFile}' is not a {StoryFileName} file inside the repository{(file.Ok ? string.Empty : $": {file.Why}")}");
        }

        return PlanFolder(file.Path) is { } feature ? Judged(root.Path, feature, file.Path) : (null, NotInAPlan(taskFile));
    }

    private static string NotInAPlan(string taskFile) =>
        $"taskFile '{taskFile}' is not a story of a work plan: its path must end <feature>/epoch-N/eN-<epic>/stories/sN-<story>/{StoryFileName}, and the feature folder must hold a feature.yaml";

    /// <summary>The names of the folders between a story file and its feature folder, innermost first: a story, <c>stories</c>, an epic, an epoch.</summary>
    private static readonly Func<string, bool>[] Levels =
    [
        WorkNames.IsStory, name => name == "stories", WorkNames.IsEpic, WorkNames.IsEpoch,
    ];

    /// <summary>The feature folder above a story file, when every folder on the way has the name of its level and the feature folder has a <c>feature.yaml</c>; null otherwise.</summary>
    private static string? PlanFolder(string storyFile)
    {
        var folder = Path.GetDirectoryName(storyFile);
        foreach (var isLevel in Levels)
        {
            if (folder is null || !isLevel(Path.GetFileName(folder)))
            {
                return null;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return folder is not null && File.Exists(Path.Combine(folder, "feature.yaml")) ? folder : null;
    }

    private static (CoderTaskSite? Site, string Refusal) Judged(string root, string feature, string file)
    {
        var below = Path.GetRelativePath(feature, file).Replace('\\', '/');
        var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
        var disk = new DiskWorkFolder(feature);
        var limits = RolesAnswer.Compute(_ => null, string.Empty, string.Empty, claudeHook: false).WorkMethod.ToLimits();
        var read = new WorkPlanValidator(new StrictYamlReader()).Read(disk, limits);
        var story = read.Feature?.AllStories.FirstOrDefault(candidate => candidate.Path == below);
        HashSet<string> own = story is null ? [below] : [.. story.LegacyTaskPaths.Prepend(below)];
        var errors = read.Report.Errors.Where(error => own.Contains(error.Path)).ToList();
        if (errors.Count > 0)
        {
            return (null, Broken(rel, errors));
        }

        return story is { Loaded: true }
            ? (new CoderTaskSite(root, file, rel, story.Folder, story.Title, story.Kind, story.Complexity, story.Security == SecurityFlag.True, story.Files, story.Dod), string.Empty)
            : (null, $"{rel} could not be read as a story of the plan; run validate_work on the feature first");
    }

    private static string Broken(string rel, List<WorkError> errors)
    {
        var quoted = string.Join("; ", errors.Take(MostQuoted).Select(error => $"[{error.Code}] {error.Message}"));
        var more = errors.Count > MostQuoted ? $" (and {errors.Count - MostQuoted} more)" : string.Empty;

        return $"{rel} fails the work-plan story rules: {quoted}{more}; fix the story file (validate_work lists every error of the plan)";
    }
}
