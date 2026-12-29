using CoaiMcp.Core.Work;
using CoaiMcp.Roles;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>A request that passed every refusal that needs no job: where the plan is, the scope, the integration branch and the start commit, what is merged already, and the stories of the scope.</summary>
/// <param name="RepoPath">The top folder of the repository.</param>
/// <param name="RepositoryId">The id of the green records, from the common git folder.</param>
/// <param name="CommonGitDir">The repository's common git folder: where the claim lives.</param>
/// <param name="FeatureFolder">The plan's folder from the top of the repository.</param>
/// <param name="FeatureId">The <c>id</c> of <c>feature.yaml</c>.</param>
/// <param name="EpochId">The epoch folder of the scope.</param>
/// <param name="ScopeFile">The scope file as the caller wrote it, from the top.</param>
/// <param name="ScopeNode">The scope's node.</param>
/// <param name="Branch">The integration branch, <c>refs/heads/work/&lt;feature id&gt;/&lt;epoch id&gt;</c>.</param>
/// <param name="BranchExists">Whether the branch was there when the request was read; when it was not, it is made at <paramref name="HeadCommit"/> by <see cref="WorkRunRequest.MakeBranchAsync"/>.</param>
/// <param name="HeadCommit">HEAD of <paramref name="RepoPath"/> when the request was read.</param>
/// <param name="StartCommit">The head of the branch, or HEAD when it is not there yet: the plan was read from this commit.</param>
/// <param name="Merged">The story nodes that the integration branch holds (R5).</param>
/// <param name="Graph">The graph of the scope, from the plan at the start commit.</param>
internal sealed record WorkRunPlanned(
    string RepoPath, string RepositoryId, string CommonGitDir, string FeatureFolder, string FeatureId, string EpochId, string ScopeFile, string ScopeNode, string Branch, bool BranchExists, string HeadCommit, string StartCommit,
    IReadOnlySet<string> Merged, WorkGraph Graph);

/// <summary>What the check of a request came to: planned, or the one sentence that refuses it. No folder was made and nothing was written either way.</summary>
internal abstract record WorkRunCheck
{
    private WorkRunCheck()
    {
    }

    public sealed record Planned(WorkRunPlanned Plan) : WorkRunCheck;

    public sealed record Refused(string Sentence) : WorkRunCheck;
}

/// <summary>
/// The request of a run and every refusal BEFORE a job is made (epoch 3 E5 s5 t2 d1 to d3; R4, R5, G6): nothing here makes a folder or writes a file but the integration branch (<see cref="MakeBranchAsync"/>, which the service calls after it holds the claim).
/// </summary>
/// <remarks>
/// <para><b>What is refused</b>, each by name: a scope file that is not the <c>epoch.yaml</c>, <c>epic.yaml</c> or <c>story.yaml</c> of a plan inside the repository (a story is the last level, issue #1161: an old <c>task.yaml</c> is refused with the name of its story); a plan that is not valid when it is READ FROM GIT at the start commit (<see cref="GitWorkFolder"/> and the validator of <c>validate_work</c>, with the
/// device's limits); a story of the scope that the binding rule of E2 s5 and E3 s3 does not bind (<see cref="CoderPlanBinding.CheckJobAsync"/>, the same function, asked with the record the coder job of that story would have; the story is named); an integration branch that a worktree has checked out; a story whose
/// name cannot be a trailer of a merge commit. A live run on the same branch is the claim's refusal (<see cref="BranchClaim"/>), made in the same start.</para>
/// <para><b>The integration branch</b> is <c>work/&lt;feature id&gt;/&lt;epoch id&gt;</c>. When it is not there it is made at HEAD of <c>repoPath</c> through <see cref="CandidateGit.AdvanceAsync"/> with the zero id; the start commit is its head, and the plan is read from that commit and from no other place.</para>
/// <para><b>What is merged already</b> (R5) is <see cref="CandidateGit.MergedTasksAsync"/>; a scope story that waits for an outside story that is not merged starts blocked with the name of that story (G6, <see cref="WorkRunState.Start"/>). A trailer holds the node with a <c>.</c> for each <c>/</c> (<see cref="TrailerOf"/>).</para>
/// </remarks>
internal sealed class WorkRunRequest(CandidateGit candidates, GitHistory git, SessionStore sessions, Func<string, string?> settings)
{
    private const int MostQuoted = 3;

    /// <summary>The value of the <c>Coai-Task</c> trailer of a story node (the trailer keeps its name: it is written in merge commits): each <c>/</c> is a <c>.</c> (no id of the plan has one), so it reads back to the node.</summary>
    public static string TrailerOf(string node) => node.Replace('/', '.');

    /// <summary>The story node a trailer value names.</summary>
    public static string NodeOf(string trailer) => trailer.Replace('.', '/');

    private static readonly string[] NodeFiles = ["epoch.yaml", "epic.yaml", "story.yaml"];

    public async Task<WorkRunCheck> CheckAsync(string repoPath, string scopeFile, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(repoPath) || !Directory.Exists(repoPath))
        {
            return Refused($"repoPath '{repoPath}' is not a folder on this machine");
        }

        var (file, fileRefusal) = RoleRequestChecks.RelativeFile(scopeFile, "scopeFile");
        if (fileRefusal.Length > 0 || file.Length == 0)
        {
            return Refused(fileRefusal.Length > 0 ? fileRefusal : "scopeFile is needed: the epoch.yaml, epic.yaml or story.yaml of a plan inside the repository");
        }

        if (WorkNames.StoryOfOldTaskFile(file) is { } story)
        {
            return Refused($"scopeFile '{file}' is an old task file: a story is the last level of a plan now, so name its story, {story}");
        }

        if (Place(file) is not var (featureFolder, epoch, scopeNode))
        {
            return Refused($"scopeFile '{file}' is not the epoch.yaml, epic.yaml or story.yaml of a plan: its path must end <feature>/epoch-N[/eN-x[/stories/sN-x]]/<{string.Join(" | ", NodeFiles)}>, and the feature folder must hold a feature.yaml");
        }

        var root = RealPath.Resolve(repoPath);
        var looked = await git.RootAndHeadAsync(repoPath, ct);
        if (!looked.Ran || !looked.Ok || looked.Lines.Count < 2 || !GitHistory.IsCommitish(looked.Lines[1]))
        {
            return Refused(looked.Ran ? $"repoPath '{repoPath}' is not a git repository with a commit at HEAD" : "git did not answer in time while the repository was looked at; try again in a moment");
        }

        if (!root.Ok || Runners.Context.RepositoryIdentity.KeyOf(root.Path) != Runners.Context.RepositoryIdentity.KeyOf(looked.Lines[0]))
        {
            return Refused($"repoPath '{repoPath}' is not the top folder of its repository ({looked.Lines[0]}): scopeFile is written from the top");
        }

        var head = looked.Lines[1];
        var featureId = await FeatureIdAsync(repoPath, head, featureFolder, ct);
        if (featureId.Length == 0)
        {
            return Refused($"{featureFolder}/feature.yaml at HEAD {head[..12]} has no readable id, so the integration branch cannot be named");
        }

        var branch = $"{CandidateGit.WorkPrefix}{featureId}/{epoch}";
        if (!CandidateGit.IsWritableRef(branch))
        {
            return Refused($"the integration branch {branch} is not a name coai may write: the feature id and the epoch id are letters, digits, '_' and '-' (single dots inside)");
        }

        var checkedOut = await candidates.IsCheckedOutAsync(repoPath, branch, ct);
        if (checkedOut is null)
        {
            return Refused("git did not say which branches the worktrees have checked out; try again in a moment");
        }

        if (checkedOut == true)
        {
            return Refused($"the integration branch {branch} is checked out in a worktree of this repository: a run moves it without that worktree, so a person's next commit there would take the merged work out again. Check out another branch there first");
        }

        var value = await candidates.ValueOfAsync(repoPath, branch, ct);
        if (!value.Ok && !CandidateGit.IsAbsent(value))
        {
            return Refused($"the integration branch {branch} could not be read: {value.Sentence}");
        }

        var start = value.Ok ? value.Value : head;
        var common = await candidates.CommonGitDirAsync(repoPath, ct);
        if (!common.Ok)
        {
            return Refused(common.Sentence);
        }

        return await PlannedAsync(repoPath, file, scopeNode, featureFolder, featureId, epoch, branch, value.Ok, head, start, common.Value, ct);
    }

    private async Task<WorkRunCheck> PlannedAsync(string repoPath, string scopeFile, string scopeNode, string featureFolder, string featureId, string epoch, string branch, bool exists, string head, string start, string common, CancellationToken ct)
    {
        var opened = await GitWorkFolder.OpenAsync(git, repoPath, start, featureFolder, ct);
        if (opened is not FolderOpen.Opened open)
        {
            return Refused($"the plan {featureFolder} cannot be read from git at the start commit {start[..12]}: {((FolderOpen.Refused)opened).Sentence}");
        }

        var limits = RolesAnswer.Compute(settings, string.Empty, string.Empty, claudeHook: false).WorkMethod.ToLimits();
        var report = new WorkPlanValidator(new StrictYamlReader()).Validate(open.Folder, limits);
        if (!report.Valid)
        {
            return Refused(Invalid(featureFolder, start, report));
        }

        var errors = new List<WorkError>();
        var feature = new WorkPlanLoader(open.Folder, new StrictYamlReader(), errors).Load();
        if (feature is null || errors.Count > 0)
        {
            return Refused($"the plan {featureFolder} at the start commit {start[..12]} could not be read as a plan; run validate_work on it");
        }

        var graph = WorkGraph.Of(feature, scopeNode);
        if (!graph.Found || graph.Stories.Count == 0)
        {
            return Refused(graph.Found ? $"'{scopeNode}' holds no story, so there is nothing to run" : graph.Refusal);
        }

        if (graph.Stories.FirstOrDefault(task => !CandidateGit.IsTrailerValue(TrailerOf(task.Node))) is { } tooLong)
        {
            return Refused($"the story {tooLong.Node} has a name that cannot be the Coai-Task trailer of a merge commit (80 characters of letters, digits, '.', '_' and '-' at most), so it could not be merged and tracked");
        }

        var merged = new HashSet<string>(StringComparer.Ordinal);
        if (exists)
        {
            switch (await candidates.MergedTasksAsync(repoPath, branch, ct))
            {
                case MergedTasksOutcome.Found found:
                    merged.UnionWith(found.Tasks.Select(NodeOf));
                    break;
                case MergedTasksOutcome.TooMany many:
                    return Refused($"the first-parent history of {branch} has {many.Count} commits, more than the {CandidateGit.HistoryLimit} a run reads for the stories that are merged; nothing is read from a history that long");
                case MergedTasksOutcome.Unknown unknown:
                    return Refused($"what {branch} holds could not be read: {unknown.Sentence}");
            }
        }

        if (await UnboundAsync(repoPath, featureFolder, graph, merged, start, ct) is { Length: > 0 } unbound)
        {
            return Refused(unbound);
        }

        return new WorkRunCheck.Planned(new WorkRunPlanned(repoPath, GreenTrees.RepositoryIdOf(common), common, featureFolder, featureId, epoch, scopeFile, scopeNode, branch, exists, head, start, merged, graph));
    }

    /// <summary>
    /// The graph of <paramref name="scopeNode"/> from the plan as git holds it at <paramref name="commit"/> (the start commit), with no validation: the start validated the plan, and the run reads it again from the same commit and from no other place. The sentence when it cannot be read.
    /// </summary>
    public static async Task<(WorkGraph? Graph, string Refusal)> GraphAtAsync(GitHistory git, string repoPath, string commit, string featureFolder, string scopeNode, CancellationToken ct)
    {
        var opened = await GitWorkFolder.OpenAsync(git, repoPath, commit, featureFolder, ct);
        if (opened is not FolderOpen.Opened open)
        {
            return (null, $"the plan {featureFolder} cannot be read from git at the start commit {commit[..12]}: {((FolderOpen.Refused)opened).Sentence}");
        }

        var errors = new List<WorkError>();
        var feature = new WorkPlanLoader(open.Folder, new StrictYamlReader(), errors).Load();
        if (feature is null || errors.Count > 0)
        {
            return (null, $"the plan {featureFolder} at the start commit {commit[..12]} could not be read as a plan");
        }

        var graph = WorkGraph.Of(feature, scopeNode);

        return graph.Found ? (graph, string.Empty) : (null, graph.Refusal);
    }

    /// <summary>
    /// The binding rule (E2 s5, E3 s3), the same function as the gate's, for each story the run would start: the record the coder job of that story would have — started at the start commit, from the branch <c>repoPath</c> is on — must be bound to a plan that proceeded. The first story that is not is named.
    /// </summary>
    private async Task<string> UnboundAsync(string repoPath, string featureFolder, WorkGraph graph, IReadOnlySet<string> merged, string start, CancellationToken ct)
    {
        var link = await CoderPlanBinding.CaptureAsync(sessions, new RoleJobRequest { RepoPath = repoPath }, ct);
        foreach (var task in graph.Stories.Where(task => !merged.Contains(task.Node)))
        {
            var taskFile = $"{featureFolder}/{task.Path}";
            var job = new RoleJobRecord { JobId = "r20000101000000-00000000", Role = RoleDescriptors.Coder, Repo = repoPath, TaskFile = taskFile, BaseSha = start, Plan = link };
            if (await CoderPlanBinding.CheckJobAsync(job, sessions, repoPath, ct) is PlanBindingOutcome.Refused refused)
            {
                return $"the story {task.Node} ({taskFile}) is not bound to an approved plan, so no coder job could be started for it: {refused.Sentence}";
            }
        }

        return string.Empty;
    }

    /// <summary>The integration branch is made at HEAD of the repository when it is not there (the one write of the request: a ref, through the one function that writes refs, with the zero id as its old value). Empty when it is there or was made; else the sentence.</summary>
    public async Task<string> MakeBranchAsync(WorkRunPlanned plan, CancellationToken ct)
    {
        if (plan.BranchExists)
        {
            return string.Empty;
        }

        var made = await candidates.AdvanceAsync(plan.RepoPath, plan.Branch, plan.HeadCommit, CandidateGit.ZeroId, ct: ct);

        return made switch
        {
            AdvanceOutcome.Moved => string.Empty,
            // another start made it at this very moment: it is there, and that is what a run needs
            AdvanceOutcome.Stale => string.Empty,
            AdvanceOutcome.Refused refused => $"the integration branch {plan.Branch} could not be made at HEAD: {refused.Sentence}",
            _ => $"the integration branch {plan.Branch} could not be made at HEAD",
        };
    }

    private static string Invalid(string featureFolder, string start, WorkReport report)
    {
        if (!report.FeatureFound)
        {
            return $"{featureFolder} has no feature.yaml at the start commit {start[..12]}, so it is not a plan";
        }

        var quoted = string.Join("; ", report.Errors.Take(MostQuoted).Select(error => $"[{error.Code}] {error.Path}: {error.Message}"));
        var more = report.Errors.Count > MostQuoted ? $" (and {report.Errors.Count - MostQuoted} more)" : string.Empty;

        return $"the plan {featureFolder} is not valid at the start commit {start[..12]} (validate_work lists every error): {quoted}{more}";
    }

    private async Task<string> FeatureIdAsync(string repoPath, string commit, string featureFolder, CancellationToken ct)
    {
        var read = await git.FileAtAsync(repoPath, commit, $"{featureFolder}/feature.yaml", ct);

        return read is { Ran: true, Ok: true } && new StrictYamlReader().Read(read.Out) is YamlRead.Parsed { Root: YamlMap map } && (map.Find("id")?.Value as YamlScalar)?.Text is { Length: > 0 } id ? id : string.Empty;
    }

    /// <summary>The feature folder, the epoch and the node of a node file by its path; null for a path that is not the layout of a plan.</summary>
    private static (string FeatureFolder, string Epoch, string Node)? Place(string file)
    {
        var parts = file.Split('/');
        if (parts.Length < 3 || !NodeFiles.Contains(parts[^1]))
        {
            return null;
        }

        var folders = parts[..^1];
        var levels = parts[^1] switch
        {
            "epoch.yaml" => 1,
            "epic.yaml" => 2,
            _ => 3,
        };
        // the folders from the epoch down: epoch, epic, [stories] story
        var depth = levels switch { 1 => 1, 2 => 2, _ => 4 };
        if (folders.Length <= depth)
        {
            return null;
        }

        var below = folders[^depth..];
        var featureFolder = string.Join('/', folders[..^depth]);
        var ok = WorkNames.IsEpoch(below[0])
            && (levels < 2 || WorkNames.IsEpic(below[1]))
            && (levels < 3 || (below[2] == "stories" && WorkNames.IsStory(below[3])));
        if (!ok)
        {
            return null;
        }

        var names = levels switch
        {
            1 => new[] { below[0] },
            2 => [below[0], below[1]],
            _ => [below[0], below[1], below[3]],
        };

        return (featureFolder, below[0], string.Join('/', names));
    }

    private static WorkRunCheck.Refused Refused(string sentence) => new(sentence);
}
