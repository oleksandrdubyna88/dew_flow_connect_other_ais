using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Work;

namespace CoaiMcp.Server.Work;

/// <summary>One round of checks on a candidate: where it is, who asks, and where its logs go.</summary>
/// <param name="RepoPath">The main repository's work folder.</param>
/// <param name="RepositoryId">The repository id of the green records (<see cref="GreenTrees.IsRepositoryId"/>).</param>
/// <param name="RunId">The run's id (<see cref="CandidateWorktree.IsRunId"/>); the worktree and the check units are named from it.</param>
/// <param name="Number">The number of the candidate in its run, from 1.</param>
/// <param name="Candidate">The candidate commit: the tree that is checked.</param>
/// <param name="BaseCommit">The integration head B1 the candidate was made on: the base whose toolchain file and manifests the resolution reads.</param>
/// <param name="LogFolder">The run's folder for the logs and the unit records of this round.</param>
/// <param name="Source">The source the green record is written with: <c>candidate</c> (the default), or <c>base</c> for the check of a run's start commit (epoch 3 E5 s5 t5).</param>
internal sealed record CandidateCheckRequest(string RepoPath, string RepositoryId, string RunId, int Number, string Candidate, string BaseCommit, string LogFolder, string Source = GreenTrees.SourceCandidate);

/// <summary>
/// How a round of checks on a candidate ended. Only <see cref="Green"/> is green, and only a green round has a record; everything else is the reason a task does not merge, with the word the task ends with in <see cref="Stop"/>.
/// </summary>
/// <param name="State">One of the constants below.</param>
/// <param name="Stop">The word the task ends with; empty for green.</param>
/// <param name="Steps">What ran, in the shape of the envelope of a coder job.</param>
/// <param name="Digest">For <see cref="Red"/>: what a failed step goes back as (<see cref="FailureDigest"/>); empty for every other state.</param>
/// <param name="Note">One sentence: why nothing ran, which step failed, what the checks changed, or that everything passed.</param>
/// <param name="CheckId">For <see cref="Green"/>: the id the record was written for; empty otherwise.</param>
internal sealed record CandidateChecksResult(string State, string Stop, IReadOnlyList<CoderCheckStep> Steps, IReadOnlyList<DigestItem> Digest, string Note, string CheckId)
{
    /// <summary>Every step ran and passed, the tree and HEAD are what they were, and the record is written.</summary>
    public const string Green = "green";

    /// <summary>A step did not pass: the task ends <c>candidate-red</c> with the digest.</summary>
    public const string Red = "red";

    /// <summary>The checks changed the worktree or HEAD, so what they said is not trusted: never green.</summary>
    public const string ChecksChangedTree = "checks-changed-tree";

    /// <summary>Nothing was found to check: never green.</summary>
    public const string NotConfigured = "not-configured";

    /// <summary>The toolchain file is wrong or could not be read: never green, nothing ran.</summary>
    public const string ToolchainRefused = "toolchain-refused";

    /// <summary>The check boundary did not hold on this machine: never green, nothing ran.</summary>
    public const string BoundaryRefused = "boundary-refused";

    /// <summary>The worktree could not be made or opened: nothing ran.</summary>
    public const string WorktreeRefused = "worktree-refused";

    /// <summary>The seam gave no heavy slot: nothing was made and nothing ran.</summary>
    public const string NoSlot = "no-slot";

    /// <summary>The round was green and its record could not be written: not green for the caller, which would find no record.</summary>
    public const string RecordFailed = "record-failed";

    /// <summary>The records of the steps as the check runner made them (the boundary's properties of each unit); what the compare test reads.</summary>
    public IReadOnlyList<StepRecord> Records { get; init; } = [];

    /// <summary>Whether the round was green.</summary>
    public bool IsGreen => State == Green;
}

/// <summary>What the integrator asks of the checks of a candidate: its check id before anything is made, and the round.</summary>
internal interface ICandidateChecker
{
    /// <summary>The check id of <paramref name="candidate"/> on the base <paramref name="baseCommit"/>, or null when it has none (nothing would be planned, or a commit could not be read). Reads git only: no worktree and no slot.</summary>
    Task<string?> CheckIdOfAsync(string repoPath, string candidate, string baseCommit, CancellationToken ct = default);

    /// <summary>The round: restore, build, typecheck and test in a worktree at the candidate, in the check boundary.</summary>
    Task<CandidateChecksResult> RunAsync(CandidateCheckRequest request, CancellationToken ct = default);
}

/// <summary>
/// The checks of a candidate (epoch 3 E5 s3 t3; SPEC section E step 2, section I; security): code that a coder wrote runs OUTSIDE its coder job, in a worktree at the candidate commit — and it runs in the SAME boundary, not a wider one.
/// </summary>
/// <remarks>
/// <para><b>The road is a coder job's.</b> The round is <see cref="ChecksAtBase.RunCoderJobAsync"/> over a <see cref="BoundaryJob"/> made the way <c>CoderWork</c> makes a coder's (<see cref="BoundaryJob.ForCoder"/>, the key folder, the submodule mounts of the base): every step is one named <c>systemd-run --user</c> unit of <see cref="CheckBoundary"/>, with that job's
/// properties, network states and environment; no step starts another way and this file starts no process of its own. There is no format step. The key folder and the keys file are made by <see cref="CoderKeys"/> from the data folder of <see cref="GreenTrees"/> and the settings — the one function <c>CoderWork</c> uses — so no caller can leave them out, and a round with no data folder is <see cref="CandidateChecksResult.BoundaryRefused"/> before a worktree is made. The compare test of C8 runs both and holds the two lists of properties and the environment names against each other, item for item.</para>
/// <para><b>The round is the whole tree.</b> The facts say a full test run (<see cref="RoundFacts.FullFailedBefore"/>: a selected run of a few test files is never what stands for a candidate) and no re-run excuses a failing test (<c>FlakyReruns</c> 0): a candidate is green only when every step passed as it ran.</para>
/// <para><b>The tree is the commit, before and after.</b> Before the round the worktree is proved equal to the commit — <c>git clean -ffdx</c> through the hardened door, an empty <c>status --ignored</c>, no <c>.git</c> entry below the root, no odd toolchain entry — and HEAD is the candidate; after it, status and HEAD are read again and a difference is <see cref="CandidateChecksResult.ChecksChangedTree"/>, never green.
/// The <c>.git</c> pointer of the tree is compared before every git command and before and after the round.</para>
    /// <para><b>No git runs in a tree that holds a nested repository (E5-M4 of the security verify).</b> A check step can write a repository under a gitlink that no mount covers, and git would run what that repository's configuration names, on the host. So a candidate whose tree has a gitlink that no mount covers is <see cref="CandidateChecksResult.BoundaryRefused"/>, the walk for a <c>.git</c> entry and for a gitlink folder that is not empty comes BEFORE any git command, before the round and after it (<see cref="CandidateTreeGit"/>), and every git command of the tree goes through that door: no lazy fetch, no prompt, and <c>--ignore-submodules=all</c> on every status.</para>
/// <para><b>One slot, one worktree, in every case.</b> The heavy slot comes through a seam and is held from before the worktree is made until it is removed; the worktree and the job's folders are removed after green, after red and after an exception (C9). Only green writes the record of <see cref="GreenTrees"/>, with the source <c>candidate</c>.</para>
/// <para><b>The id is found without a worktree</b> (<see cref="CheckIdOfAsync"/>): the toolchain file of the base and of the candidate and their manifests are read from the object store through the hardened reads and resolved by <see cref="ToolchainResolve"/> — the function the round runs on — and <see cref="CheckId"/> hashes the plan.</para>
/// </remarks>
internal sealed class CandidateChecks(CandidateGit git, CandidateWorktree worktrees, CheckBoundary boundary, IProcessLauncher launcher, GreenTrees trees, string jobsRoot, Func<CancellationToken, Task<IAsyncDisposable?>> takeSlot, Func<string, string?> settings) : ICandidateChecker
{
    /// <summary>What <c>{jobs}</c> becomes in an argv: 2, the number a coder job with a sibling gets; the slot broker of s2 gives the real number when s5 wires the heavy-slot seam, and the check id does not depend on it.</summary>
    public const int Jobs = 2;

    /// <summary>
    /// <c>{jobs}</c> of a round, read at the START of each round (SPEC section C, S8): the run hands the broker's answer here (4 when the round's own slot entry is the only live one, else 2). The default is <see cref="Jobs"/>, the conservative 2; the check id does not depend on it.
    /// </summary>
    public Func<int>? JobsNow { get; init; }

    /// <summary>Reads a setting by name; the process environment unless a test hands in its own. Only <c>COAI_TOOLCHAIN_DETECT</c> is read.</summary>
    public Func<string, string?> Environment { get; init; } = name => System.Environment.GetEnvironmentVariable(name);

    /// <summary>A test seam: called with the worktree's path once it is made and opened, before the round. The product never sets it.</summary>
    public Func<string, Task>? AfterWorktree { get; init; }

    private GitHistory Reads => new(launcher);

    /// <summary>The inputs of the check id of <paramref name="commit"/> on <paramref name="baseCommit"/>, or null; see <see cref="CheckIdOfAsync"/>.</summary>
    public async Task<CheckIdInputs?> InputsOfAsync(string repoPath, string commit, string baseCommit, CancellationToken ct = default)
    {
        if (!CandidateGit.IsFullId(commit) || !CandidateGit.IsFullId(baseCommit))
        {
            return null;
        }

        var commitTree = await git.TreeOfAsync(repoPath, commit, ct);
        var baseTree = await git.TreeOfAsync(repoPath, baseCommit, ct);
        if (!commitTree.Ok || !baseTree.Ok)
        {
            return null;
        }

        var checks = new ChecksAtBase(Reads, new CheckRunner(launcher, boundary)) { Environment = Environment };
        var baseFile = await checks.ToolchainAtBaseAsync(repoPath, baseCommit, ct);
        var headFile = await checks.ToolchainAtBaseAsync(repoPath, commit, ct);
        var setting = Environment(ToolchainResolve.DetectVariable);
        var table = ToolchainDefaults.Current;
        var needs = ToolchainResolve.DetectOn(setting, []) && headFile is not ToolchainRead.Refused && (headFile is not ToolchainRead.Configured configured || configured.Toolchain.Projects.Any(project => !project.StatesACommand));
        ManifestRead atBase = new ManifestRead.Refused("the manifests of the base commit were not read");
        ManifestRead atHead = new ManifestRead.Refused("the manifests of the candidate commit were not read");
        if (needs)
        {
            var manifests = new ManifestsAtCommit(Reads);
            atBase = await manifests.ReadAsync(repoPath, baseCommit, table, ct);
            atHead = await manifests.ReadAsync(repoPath, commit, table, ct);
        }

        var resolution = ToolchainResolve.Resolve(headFile, () => atBase, () => atHead, setting, table, baseFile);

        return CheckId.InputsOf(resolution, table, commitTree.Value, baseTree.Value);
    }

    /// <inheritdoc />
    public async Task<string?> CheckIdOfAsync(string repoPath, string candidate, string baseCommit, CancellationToken ct = default) =>
        await InputsOfAsync(repoPath, candidate, baseCommit, ct) is { } inputs ? CheckId.Hash(inputs) : null;

    /// <inheritdoc />
    public async Task<CandidateChecksResult> RunAsync(CandidateCheckRequest request, CancellationToken ct = default)
    {
        if (!GreenTrees.IsRepositoryId(request.RepositoryId) || !CandidateGit.IsFullId(request.Candidate) || !CandidateGit.IsFullId(request.BaseCommit))
        {
            return Stopped(CandidateChecksResult.WorktreeRefused, "worktree-refused", "The repository id and the commits of the round must be of their strict shapes, so nothing was made.");
        }

        if (CoderKeys.FolderOf(trees.DataDir).Length == 0)
        {
            return Stopped(CandidateChecksResult.BoundaryRefused, RoleStopWords.CoderBoundary, "There is no data folder, so the key pool's folder cannot be hidden from the units of the checks; nothing was made and nothing ran.");
        }

        if (CoderKeys.SlotsOf(settings).Length == 0)
        {
            return Stopped(CandidateChecksResult.BoundaryRefused, RoleStopWords.CoderBoundary, "The settings name no slot folder that can be hidden from the units of the checks (set COAI_SLOTS_DIR to a folder with an absolute, plain path); nothing was made and nothing ran.");
        }

        await using var slot = await takeSlot(ct);
        if (slot is null)
        {
            return Stopped(CandidateChecksResult.NoSlot, "no-slot", "No heavy slot was given for the round, so nothing was made and nothing ran.");
        }

        var started = await worktrees.StartAsync(request.RepoPath, request.RunId, request.Number, request.Candidate, ct, holdLive: true);
        if (started is not CandidateWorktreeOutcome.Started worktree)
        {
            return Stopped(CandidateChecksResult.WorktreeRefused, "worktree-refused", started is CandidateWorktreeOutcome.Refused refused ? refused.Sentence : "The worktree could not be made.");
        }

        var jobId = $"cand-{request.RunId}-{request.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        var jobRoot = Path.Combine(jobsRoot, jobId);
        CandidateChecksResult result;
        CandidateWorktreeOutcome removed;
        try
        {
            result = await RoundAsync(request, worktree, jobId, jobRoot, ct);
        }
        finally
        {
            // Cancelled or not, the tree and the folders of a round are coai's to take away: this never takes the caller's token.
            removed = await worktrees.RemoveAsync(request.RepoPath, request.RunId, request.Number, CancellationToken.None);
            RemoveFolders(jobRoot, jobId);
            worktree.Live?.Dispose();
        }

        // A tree that could not be removed is said (E5-S15), with the sweep as the way it goes: the answer of the removal is not dropped.
        return removed is CandidateWorktreeOutcome.Refused notRemoved
            ? result with { Note = $"{result.Note} The worktree of this round could not be removed and stays for the sweep: {notRemoved.Sentence}" }
            : result;
    }

    private async Task<CandidateChecksResult> RoundAsync(CandidateCheckRequest request, CandidateWorktreeOutcome.Started worktree, string jobId, string jobRoot, CancellationToken ct)
    {
        var looked = await Reads.RootAndHeadAsync(request.RepoPath, ct);
        if (!looked.Ran || !looked.Ok || looked.Lines.Count < 1)
        {
            return Stopped(CandidateChecksResult.WorktreeRefused, "worktree-refused", "The main repository's folder could not be read.");
        }

        if (CoderTree.Open(worktree.Path, looked.Lines[0]) is not CoderTreeOpening.Opened opened)
        {
            return Stopped(CandidateChecksResult.WorktreeRefused, "worktree-refused", "The worktree of the candidate could not be opened as a worktree of the main repository.");
        }

        var tree = opened.Tree;
        var logs = request.LogFolder;
        var unit = CoderKeys.Hide(BoundaryJob.ForCoder(jobId, tree, jobRoot), trees.DataDir, settings);
        var mounts = await new CoderSubmodules(launcher).ProvideAsync(tree.MainCheckout, request.BaseCommit, tree.Root, unit.MountsFolder, ct);
        var job = unit with { Tree = tree with { Protected = mounts.Protected }, Mounts = mounts.Binds(tree.Root) };
        tree = job.Tree;
        if (AfterWorktree is not null)
        {
            await AfterWorktree(tree.Root);
        }

        var gitlinks = await git.GitlinksOfAsync(request.RepoPath, request.Candidate, ct);
        if (!gitlinks.Ok)
        {
            return Stopped(CandidateChecksResult.WorktreeRefused, "worktree-refused", gitlinks.Sentence);
        }

        if (gitlinks.Paths.Where(path => !mounts.Declared.Any(mount => mount.Provided && string.Equals(mount.Path, path, StringComparison.Ordinal))).ToList() is { Count: > 0 } uncovered)
        {
            return Stopped(CandidateChecksResult.BoundaryRefused, RoleStopWords.CoderBoundary, $"The candidate holds a gitlink that no mount of coai covers ({PathSpelling.SpellMany(uncovered)}); a check step could write a repository into its folder, so nothing ran.");
        }

        if (EntryProblem(tree) is { Length: > 0 } odd)
        {
            return Stopped(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", odd);
        }

        // The walk comes BEFORE any git command in the tree (E5-M4): git would look into a nested repository and run what its configuration names.
        if (CandidateTreeGit.Problem(tree, gitlinks.Paths) is { Length: > 0 } nested)
        {
            return Stopped(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", nested);
        }

        var treeGit = new CandidateTreeGit(launcher);
        var reads = Reads;
        if (await ProveEqualToTheCommitAsync(treeGit, tree, ct) is { Length: > 0 } unclean)
        {
            return Stopped(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", unclean);
        }

        var before = await StateAsync(treeGit, tree, ct);
        if (before.Sentence.Length > 0 || before.Head != request.Candidate)
        {
            return Stopped(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", before.Sentence.Length > 0 ? before.Sentence : $"the worktree is at {before.Head}, not at the candidate {request.Candidate}; nothing was run");
        }

        var result = await new ChecksAtBase(reads, new CheckRunner(launcher, boundary)) { Environment = Environment }
            .RunCoderJobAsync(new DiskWorkFolder(tree.Root), request.BaseCommit, job, logs, JobsNow?.Invoke() ?? Jobs, ct, step => RecordStep(logs, job, mounts, step), new RoundFacts { FullFailedBefore = true, FlakyReruns = 0 });
        RecordRefusal(logs, job, mounts, result);
        ct.ThrowIfCancellationRequested();
        var steps = StepsOf(logs, result.Steps);
        if (EntryProblem(tree) is { Length: > 0 } made)
        {
            return Stopped(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", $"{made} (a check of this round left it, so what the round said is not trusted)", steps, result.Steps);
        }

        if (CandidateTreeGit.Problem(tree, gitlinks.Paths) is { Length: > 0 } leftNested)
        {
            return Stopped(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", $"{leftNested} (a check of this round left it, so what the round said is not trusted)", steps, result.Steps);
        }

        var after = await StateAsync(treeGit, tree, ct);
        if (CoderChecks.Moved(before, after) is { Length: > 0 } moved)
        {
            return Stopped(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", moved, steps, result.Steps);
        }

        return result.State switch
        {
            CheckState.Green => await GreenAsync(request, result, steps),
            CheckState.Failed => new CandidateChecksResult(CandidateChecksResult.Red, "candidate-red", steps, DigestOf(result, tree), result.Note, string.Empty) { Records = result.Steps },
            CheckState.NotConfigured => new CandidateChecksResult(CandidateChecksResult.NotConfigured, "not-configured", steps, [], result.Note, string.Empty) { Records = result.Steps },
            CheckState.ToolchainRefused => new CandidateChecksResult(CandidateChecksResult.ToolchainRefused, "toolchain-refused", steps, [], result.Note, string.Empty) { Records = result.Steps },
            _ => new CandidateChecksResult(CandidateChecksResult.BoundaryRefused, RoleStopWords.CoderBoundary, steps, [], result.Note, string.Empty) { Records = result.Steps },
        };
    }

    private async Task<CandidateChecksResult> GreenAsync(CandidateCheckRequest request, CheckResult result, IReadOnlyList<CoderCheckStep> steps)
    {
        var commitTree = await git.TreeOfAsync(request.RepoPath, request.Candidate);
        var baseTree = await git.TreeOfAsync(request.RepoPath, request.BaseCommit);
        var inputs = result.Toolchain is { } toolchain && commitTree.Ok && baseTree.Ok
            ? CheckId.InputsOf(new ToolchainResolution.Resolved(toolchain), ToolchainDefaults.Current, commitTree.Value, baseTree.Value)
            : null;
        if (inputs is null)
        {
            return Stopped(CandidateChecksResult.RecordFailed, "record-failed", "The round was green and the id of its checks could not be made, so no record was written and the round does not stand.", steps, result.Steps);
        }

        var written = trees.Record(request.RepositoryId, inputs, request.Candidate, request.Source);

        return written is GreenWrite.Written
            ? new CandidateChecksResult(CandidateChecksResult.Green, string.Empty, steps, [], result.Note, CheckId.Hash(inputs)) { Records = result.Steps }
            : Stopped(CandidateChecksResult.RecordFailed, "record-failed", written is GreenWrite.Refused refused ? refused.Sentence : "The record could not be written.", steps, result.Steps);
    }

    // ---------- the tree is the commit ----------

    /// <summary>
    /// The worktree is proved equal to the commit, ignored files included: <c>git clean -ffdx</c> through the candidate door, then <c>status --porcelain --ignored</c> must be empty. The caller has walked the tree first (<see cref="CandidateTreeGit.Problem"/>): git's clean and status do not look into a <c>.git</c> entry, and git must not be run before that is known. Empty when the tree is clean.
    /// </summary>
    private static async Task<string> ProveEqualToTheCommitAsync(CandidateTreeGit git, CoderTree tree, CancellationToken ct)
    {
        var cleaned = await git.RunAsync(tree, ["clean", "-ffdxq"], ct);
        if (!cleaned.Ran || !cleaned.Ok)
        {
            return cleaned.Refusal.Length > 0 ? cleaned.Refusal : "git could not clean the worktree before the checks, so the checks are not trusted and nothing was run";
        }

        var status = await git.RunAsync(tree, ["--no-optional-locks", "status", "--porcelain=v1", "-z", "--untracked-files=all", "--ignored", "--ignore-submodules=all"], ct);
        if (!status.Ran || !status.Ok)
        {
            return status.Refusal.Length > 0 ? status.Refusal : "git could not read the worktree's status before the checks, so the checks are not trusted and nothing was run";
        }

        return status.Out.Length != 0
            ? "the worktree is not equal to the candidate (after git clean -ffdx, git status --ignored still shows changes), so the checks are not trusted and nothing was run"
            : string.Empty;
    }

    /// <summary>The worktree as git sees it — HEAD and the porcelain status — through the candidate door, or the sentence that says git could not answer. A gitlink is never entered (<c>--ignore-submodules=all</c>): <see cref="CandidateTreeGit.Problem"/> is what sees a change there.</summary>
    private static async Task<CoderTreeState> StateAsync(CandidateTreeGit git, CoderTree tree, CancellationToken ct)
    {
        var head = await git.RunAsync(tree, ["rev-parse", "HEAD"], ct);
        if (!head.Ran || !head.Ok || head.Lines.Count == 0 || !GitHistory.IsCommitish(head.Lines[0]))
        {
            return new CoderTreeState(string.Empty, string.Empty, $"coai could not read the worktree's HEAD, so the checks are not trusted{(head.Refusal.Length > 0 ? ": " + head.Refusal : string.Empty)}");
        }

        var status = await git.RunAsync(tree, ["--no-optional-locks", "status", "--porcelain=v1", "-z", "--untracked-files=all", "--ignore-submodules=all"], ct);

        return status.Ran && status.Ok
            ? new CoderTreeState(head.Lines[0], status.Out, string.Empty)
            : new CoderTreeState(head.Lines[0], string.Empty, status.Refusal.Length > 0 ? status.Refusal : "git could not read the worktree's status, so the checks are not trusted");
    }

    /// <summary>The sentence that says the worktree's toolchain file is an entry that is not a regular file that can be read, or empty. The read is by the one road for entries a unit can write (<see cref="DiskWorkFolder"/>), so it never waits.</summary>
    private static string EntryProblem(CoderTree tree)
    {
        string reason;
        try
        {
            if (new DiskWorkFolder(tree.Root).Read(ToolchainTables.FilePath, ToolchainTables.MaxBytes) is not CoaiMcp.Core.Work.WorkFile.NotRegular odd)
            {
                return string.Empty;
            }

            reason = odd.Reason;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            reason = $"the disk refused the read, {e.GetType().Name}";
        }

        return $"the worktree's {ToolchainTables.FilePath} is not a regular file that can be read ({reason})";
    }

    // ---------- what the round leaves ----------

    private static IReadOnlyList<DigestItem> DigestOf(CheckResult result, CoderTree tree)
    {
        if (result.FailedStep is not { } step)
        {
            return [];
        }

        var runner = result.Toolchain?.Projects.FirstOrDefault(project => project.Id == step.Project || project.Detected?.Id == step.Project)?.Detected?.Fact("runner") ?? string.Empty;
        string log;
        try
        {
            log = File.ReadAllText(step.LogPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log = string.Empty;
        }

        return FailureDigest.Of(step.Step, step.Adapter, log, tree.Root, runner, step.LogCut).Items;
    }

    private static IReadOnlyList<CoderCheckStep> StepsOf(string logs, IEnumerable<StepRecord> records) =>
    [
        .. records.Select(step => new CoderCheckStep(step.Project, step.Step.Wire(), step.Argv, step.ExitCode, (long)step.Duration.TotalMilliseconds, Path.GetRelativePath(logs, step.LogPath).Replace(Path.DirectorySeparatorChar, '/'))
        {
            Network = step.Boundary.Network,
            WorkingFolder = step.WorkingFolder,
            Scope = step.Scope,
            ScopeFiles = step.ScopeFiles,
            Excused = step.Excused,
        }),
    ];

    /// <summary>The record of a check unit, beside its log (<see cref="CoderUnitRecord"/>), written the moment the step has ended. A record that cannot be written is not a fault of the checks.</summary>
    private static void RecordStep(string logs, BoundaryJob job, CoderMounts mounts, StepRecord step)
    {
        if (step.Boundary.Boundary == BoundaryRecord.UnitBoundary && step.Number > 0)
        {
            var part = $"s{step.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            CoderUnitRecord.Write(logs, part, CoderUnitRecord.CheckUnitName(job, part), step.Boundary, mounts, started: true, $"{step.Project} {step.Step.Wire()}");
        }
    }

    private static void RecordRefusal(string logs, BoundaryJob job, CoderMounts mounts, CheckResult result)
    {
        if (result.State == CheckState.BoundaryRefused && result.Boundary.Boundary == BoundaryRecord.UnitBoundary)
        {
            CoderUnitRecord.Write(logs, "preflight", CoderUnitRecord.CheckUnitName(job, "pre"), result.Boundary, mounts, started: false, "the preflight of the checks");
        }
    }

    /// <summary>The folders of a round, by name: the job's own folder, its mounts folder and the stand-in of the preflight beside it. A link in their place is left, and no link inside is followed.</summary>
    private void RemoveFolders(string jobRoot, string jobId)
    {
        foreach (var folder in new[] { jobRoot, jobRoot + ".mounts", Path.Combine(jobsRoot, CheckBoundary.StandInName(jobId)) })
        {
            try
            {
                if (RealPath.Lstat(folder).Kind == CoaiMcp.Runners.Files.EntryKind.Directory)
                {
                    GitScratch.DeleteLeavingLinkTargetsUnread(folder);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A folder that cannot be removed stays; the retention of the job folders finds it by its name.
            }
        }
    }

    private static CandidateChecksResult Stopped(string state, string stop, string note, IReadOnlyList<CoderCheckStep>? steps = null, IReadOnlyList<StepRecord>? records = null) =>
        new(state, stop, steps ?? [], [], note, string.Empty) { Records = records ?? [] };
}
