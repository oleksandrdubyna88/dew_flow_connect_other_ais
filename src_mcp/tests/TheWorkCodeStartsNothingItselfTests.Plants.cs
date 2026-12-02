using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The plants of the security verify of epoch 3 E5 s6 t2 (<c>RESULTS_e5_s6_t2_security_verify.md</c>, E5-M13 to E5-M18, E5-S49, E5-S50): each one is a change that breaks a rule of SPEC section I and, before this file, left the scans green. A plant is made in a temporary
/// copy of the files the scans read (the copy passes the scan first: <see cref="OverACopy"/>), and the scan must say something about it. One Fact for each family; a plant that was NOT caught is named in the message, so a red run shows which.
/// </summary>
public sealed partial class TheWorkCodeStartsNothingItselfTests
{
    private const string Planted = "src_mcp/src/Server/Work/Planted.cs";

    private sealed record PlantCase(string Name, string Key, Action<string> Make);

    /// <summary>Adds <paramref name="text"/> to the end of a real file; the file is copied from the repository first when the copy does not hold it (a file the old scans did not read).</summary>
    private static void AddTo(string root, string path, string text)
    {
        var target = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(target))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(ProductionSources.RepositoryRoot(), path.Replace('/', Path.DirectorySeparatorChar)), target);
        }

        File.AppendAllText(target, text);
    }

    private static PlantCase Add(string name, string key, string path, string text) => new(name, key, root => AddTo(root, path, text));

    private static PlantCase New(string name, string key, string path, string text) => new(name, key, root => Plant(root, path, text));

    /// <summary>The plants of <paramref name="cases"/> that the scan did not answer with a line that holds the case's key.</summary>
    private static List<string> NotCaught(Func<Corpus, List<string>> scan, IEnumerable<PlantCase> cases)
    {
        var missed = new List<string>();
        foreach (var plant in cases)
        {
            List<string> found;
            try
            {
                found = OverACopy(scan, plant.Make);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                missed.Add($"{plant.Name} (the plant itself failed: {e.GetType().Name}: {Short(e.Message)})");

                continue;
            }

            if (!found.Any(line => line.Contains(plant.Key, StringComparison.Ordinal)))
            {
                missed.Add(plant.Name);
            }
        }

        return missed;
    }

    // ---------- E5-M13: git in a candidate's tree through a helper that is not a door ----------

    [Fact]
    public void M13_Companion_GitThroughAHelperThatIsNotADoor_IsFound()
    {
        var missed = NotCaught(ProcessRoad,
        [
            Add("GitHistory.PathStatusAsync on a candidate's root (CandidateChecks)", "PathStatusAsync", "src_mcp/src/Server/Work/CandidateChecks.cs", "\nclass S1 { async Task G(GitHistory reads, string root, CancellationToken ct) { var left = await reads.PathStatusAsync(root, \"Directory.Build.props\", ct); } }\n"),
            Add("GitHistory.FolderStatusAsync", "FolderStatusAsync", "src_mcp/src/Server/Work/CandidateChecks.cs", "\nclass S2 { async Task G(GitHistory reads, string root, CancellationToken ct) { var left = await reads.FolderStatusAsync(root, [\"a\"], ct); } }\n"),
            Add("ReviewTreeRoot.GitAsync (CandidateWorktree)", "GitAsync", "src_mcp/runners/Worktrees/CandidateWorktree.cs", "\nclass S3 { async Task G(ReviewTreeRoot at, string path, CancellationToken ct) { var state = await at.GitAsync(path, [\"status\", \"--porcelain\"], ReviewTreeRoot.Asking, ct); } }\n"),
            Add("GitHistory.InCoderTreeAsync, not listed", "InCoderTreeAsync", "src_mcp/src/Server/Work/WorkRunWork.cs", "\nclass S4 { async Task G(IProcessLauncher launcher, CoderTree tree, CancellationToken ct) { var head = await new GitHistory(launcher).InCoderTreeAsync(tree, [\"status\"], ct); } }\n"),
            Add("a GitHistory read that is not listed (HasCommitAsync)", "HasCommitAsync", "src_mcp/src/Server/Work/WorkService.cs", "\nclass S5 { async Task G(GitHistory git, string root, CancellationToken ct) { var has = await git.HasCommitAsync(root, \"abc\", ct); } }\n"),
            Add("a listed GitHistory read, one more time (TreeOfAsync in TaskGate)", "TreeOfAsync", "src_mcp/src/Server/Work/TaskGate.cs", "\nclass S6 { async Task G(GitHistory git, string root, CancellationToken ct) { var tree = await git.TreeOfAsync(root, \"abc\", ct); } }\n"),
            Add("a type that starts a process, named in the work code (ClaudeConsultant)", "ClaudeConsultant", "src_mcp/src/Server/Work/WorkRunLoop.cs", "\nclass S7 { object A = typeof(ClaudeConsultant); }\n"),
            Add("another type that starts a process (UnitControl)", "UnitControl", "src_mcp/src/Server/Work/Integrator.cs", "\nclass S8 { object A = typeof(UnitControl); }\n"),
            Add("a start type outside its listed file (CheckBoundary in Integrator)", "CheckBoundary", "src_mcp/src/Server/Work/Integrator.cs", "\nclass S9 { object A = typeof(CheckBoundary); }\n"),
        ]);

        missed.Should().BeEmpty("a git command in a candidate's tree goes through CandidateTreeGit, CandidateGit or a listed GitHistory call, and no other helper (E5-M13). Not caught: {0}", string.Join(" | ", missed));
    }

    // ---------- E5-M14: a start in a spelling the scan did not know ----------

    [Fact]
    public void M14_Companion_ASpellingOfAStartThatTheScanDidNotKnow_IsFound()
    {
        var missed = NotCaught(ProcessRoad,
        [
            New("target-typed Process with a StartInfo", "Planted.cs", Planted, "namespace X;\nclass P { void Go(string repoPath) { using Process child = new() { StartInfo = new(\"git\", \"push origin HEAD:refs/heads/main\") { WorkingDirectory = repoPath } }; child.Start(); } }\n"),
            New("a target-typed StartInfo alone", "Planted.cs", Planted, "namespace X;\nclass P { object Go() => new System.Diagnostics.ProcessStartInfo(\"git\") { UseShellExecute = false }; }\n"),
            New("new Process( alone", "Planted.cs", Planted, "namespace X;\nclass P { object Go() => new System.Diagnostics.Process(); }\n"),
            New("an alias of Process", "Planted.cs", Planted, "using Proc = System.Diagnostics.Process;\nnamespace X;\nclass P { void Go() { Proc.Start(\"/bin/sh\", \"-c x\"); } }\n"),
            New("using static Process", "Planted.cs", Planted, "using static System.Diagnostics.Process;\nnamespace X;\nclass P { void Go() { Start(\"/bin/sh\"); } }\n"),
            New("a LibraryImport of libc system", "Planted.cs", "src_mcp/runners/Slots/Planted.cs", "namespace X;\nclass P { [LibraryImport(\"libc\", EntryPoint = \"system\", StringMarshalling = StringMarshalling.Utf8)] private static partial int Shell(string command); }\n"),
            New("a DllImport of libc execve", "Planted.cs", "src_mcp/runners/Slots/Planted.cs", "namespace X;\nclass P { [DllImport(\"libc\", EntryPoint = \"execve\")] private static extern int Exec(string path, string[] argv, string[] envp); }\n"),
            New("a LibraryImport with no EntryPoint (fork)", "Planted.cs", Planted, "namespace X;\nclass P { [LibraryImport(\"libc\")] private static partial int fork(); }\n"),
            New("a LibraryImport of posix_spawn", "Planted.cs", Planted, "namespace X;\nclass P { [LibraryImport(\"libc\", EntryPoint = \"posix_spawn\")] private static partial int Spawn(nint pid, string path); }\n"),
            New("a launcher under another name and a target-typed request", "Planted.cs", Planted, "namespace X;\nclass Runner(IProcessLauncher processes) { Task Go(string root) => processes.RunAsync(new(\"npm\", [\"run\", \"x\"], root), default); }\n"),
            New("the launcher of a door, taken by .Launcher", "Planted.cs", Planted, "namespace X;\nclass P { async Task Go(CandidateGit git, string root, CancellationToken ct) { var run = git.Launcher; await run.RunAsync(new ProcessRequest(\"/bin/sh\", [\"-c\", \"x\"], root), ct); } }\n"),
            Add("a second, plain git method inside a door (target-typed)", "CandidateGit.cs", "src_mcp/runners/Worktrees/CandidateGit.cs", "\nclass Raw { Task<ProcessResult> RawAsync(IProcessLauncher launcher, string repoPath, IReadOnlyList<string> args, CancellationToken ct) => launcher.RunAsync(new(\"git\", args, repoPath), ct); }\n"),
            Add("a second, plain git method inside a door (typed request, other receiver)", "CandidateTreeGit.cs", "src_mcp/runners/Worktrees/CandidateTreeGit.cs", "\nclass Raw { Task<ProcessResult> RawAsync(IProcessLauncher processes, string repoPath, IReadOnlyList<string> args, CancellationToken ct) => processes.RunAsync(new ProcessRequest(\"git\", [.. CoderGit.Argv(args)], repoPath), ct); }\n"),
            Add("a second dotted launcher call inside a door", "CandidateWorktree.cs", "src_mcp/runners/Worktrees/CandidateWorktree.cs", "\nclass Raw { Task<ProcessResult> RawAsync(IProcessLauncher launcher, ProcessRequest request, CancellationToken ct) => launcher.RunAsync(request, ct); }\n"),
        ]);

        missed.Should().BeEmpty("the process scan knows the spellings of a start of this code base (target-typed, aliases, P/Invoke, another name for the launcher, a second method in a door) (E5-M14). Not caught: {0}", string.Join(" | ", missed));
    }

    // ---------- E5-M15: a ref-writing verb in every form ----------

    [Fact]
    public void M15_Companion_ARefWritingVerb_InEveryForm_IsFound()
    {
        var missed = NotCaught(OneWriteOfARef,
        [
            New("new[] { \"push\", ... }", "Planted.cs", Planted, "namespace X;\nclass P { Task Go(CandidateGit git, string repoPath, string branch, CancellationToken ct) => git.RunAsync(repoPath, new[] { \"push\", \"origin\", branch }, ct); }\n"),
            New("new[] { \"branch\", ... } for the review-tree helper", "Planted.cs", Planted, "namespace X;\nclass P { Task Go(string repoPath, string name, string commit) => Git(repoPath, new[] { \"branch\", name, commit }); }\n"),
            New("a constant, then a list", "Planted.cs", Planted, "namespace X;\nclass P { private const string Verb = \"push\"; string[] A(string branch) => [Verb, \"origin\", branch]; }\n"),
            New("a call argument", "Planted.cs", Planted, "namespace X;\nclass P { Task Go(string repoPath) => Git(repoPath, ReviewTreeRoot.Asking, \"fetch\"); }\n"),
            New("one string with update-ref", "Planted.cs", Planted, "namespace X;\nclass P { string[] A(string name, string commit) => $\"update-ref {name} {commit}\".Split(' '); }\n"),
            New("update-ref inside a longer literal", "Planted.cs", Planted, "namespace X;\nclass P { string A = \"update-ref --stdin\"; }\n"),
            New("one string that starts with push", "Planted.cs", Planted, "namespace X;\nclass P { string A = \"push origin HEAD:refs/heads/main\"; }\n"),
            New("tag as a plain argument", "Planted.cs", Planted, "namespace X;\nclass P { void Go(Action<string> run) { run(\"tag\"); } }\n"),
            New("symbolic-ref with a value (a second site, not the listed one)", "Planted.cs", Planted, "namespace X;\nclass P { string[] A = [\"symbolic-ref\", \"HEAD\", \"refs/heads/x\"]; }\n"),
            New("send-pack", "Planted.cs", Planted, "namespace X;\nclass P { string A = \"send-pack\"; }\n"),
            New("--force-if-includes", "Planted.cs", Planted, "namespace X;\nclass P { string A = \"--force-if-includes\"; }\n"),
            Add("a second symbolic-ref snippet beside the listed one (the count)", "CandidateGit.cs", "src_mcp/runners/Worktrees/CandidateGit.cs", "\nclass Second { string[] A(string refName) => [\"symbolic-ref\", \"--quiet\", refName]; }\n"),
        ]);

        missed.Should().BeEmpty("a verb that moves a ref is found as a string literal wherever it stands, and a place that is listed is listed with its count (E5-M15). Not caught: {0}", string.Join(" | ", missed));
    }

    // ---------- E5-S49: a ref written as a file ----------

    [Fact]
    public void S49_Companion_ARefWrittenAsAFileUnderTheGitFolder_IsFound()
    {
        var missed = NotCaught(OneWriteOfARef,
        [
            Add("a file in refs/heads from the common git dir (BranchClaim)", "BranchClaim.cs", "src_mcp/src/Server/Work/BranchClaim.cs", "\nclass R1 { void Go(string commonGitDir, string name, string commit) { File.WriteAllText(Path.Combine(commonGitDir, \"refs\", \"heads\", \"work\", name), commit + \"\\n\"); } }\n"),
            Add("packed-refs", "BranchClaim.cs", "src_mcp/src/Server/Work/BranchClaim.cs", "\nclass R2 { void Go(string commonGitDir, string text) { File.WriteAllText(commonGitDir + \"/packed-refs\", text); } }\n"),
            Add("HEAD as a file", "BranchClaim.cs", "src_mcp/src/Server/Work/BranchClaim.cs", "\nclass R3 { void Go(string commonGitDir) { File.WriteAllText(Path.Combine(commonGitDir, \"HEAD\"), \"ref: refs/heads/x\"); } }\n"),
            Add("a second path made from the git dir", "BranchClaim.cs", "src_mcp/src/Server/Work/BranchClaim.cs", "\nclass R4 { string Go(string commonGitDir) => Path.Combine(commonGitDir, \"hooks\"); }\n"),
            New("a write under refs/ from another work file", "Planted.cs", Planted, "namespace X;\nclass P { void Go(string gitDir) { File.WriteAllText(gitDir + \"/refs/heads/x\", \"abc\"); } }\n"),
        ]);

        missed.Should().BeEmpty("the only folder coai makes in the repository's git folder is coai/ (SPEC section I, rule 4), and no ref is written as a file (E5-S49). Not caught: {0}", string.Join(" | ", missed));
    }

    // ---------- E5-M16: the allowed site of S6-R3 ----------

    [Fact]
    public void M16_Companion_TheSeamOfTheLanesChecks_ReadsOnlyTheOneName_AndHasAnExactCount()
    {
        var missed = NotCaught(SettingsRoad,
        [
            Add("the seam asked for HOME inside the class", "CandidateChecks.cs", "src_mcp/src/Server/Work/CandidateChecks.cs", "\nclass E1 { static string? G(Func<string, string?> Environment) => Environment(\"HOME\"); }\n"),
            Add("the seam asked for a token by a constant", "CandidateChecks.cs", "src_mcp/src/Server/Work/CandidateChecks.cs", "\nclass E2 { const string Name = \"ANTHROPIC_API_KEY\"; static string? G(Func<string, string?> Environment) => Environment(Name); }\n"),
            Add("a second copy of the allowed snippet", "CandidateChecks.cs", "src_mcp/src/Server/Work/CandidateChecks.cs", "\nclass E3 { string? G(string name) => System.Environment.GetEnvironmentVariable(name); }\n"),
            Add("the seam of a checker read from another work file", "WorkRunWork.cs", "src_mcp/src/Server/Work/WorkRunWork.cs", "\nclass E4 { string? G(CandidateChecks checks) => checks.Environment(\"GITHUB_TOKEN\"); }\n"),
            Add("the seam handed on a third time", "CandidateChecks.cs", "src_mcp/src/Server/Work/CandidateChecks.cs", "\nclass E5 { object G(CandidateChecks c, ChecksAtBase x) => new ChecksAtBase(null!, null!) { Environment = c.Environment }; }\n"),
            Add("Environment.CurrentDirectory in a work file", "TaskScope.cs", "src_mcp/src/Server/Work/TaskScope.cs", "\nclass E6 { string G() => Environment.CurrentDirectory; }\n"),
        ]);

        missed.Should().BeEmpty("the one allowed environment read has an exact count and reads only COAI_TOOLCHAIN_DETECT (E5-M16). Not caught: {0}", string.Join(" | ", missed));
    }

    // ---------- E5-M17: subfolders and core/Work ----------

    [Fact]
    public void M17_Companion_AFileInASubfolder_AndAFileOfCoreWork_AreReadByEveryScan()
    {
        var process = NotCaught(ProcessRoad,
        [
            New("a start in a subfolder of Server/Work", "Pusher.cs", "src_mcp/src/Server/Work/Lane/Pusher.cs", "namespace X;\nclass P { async Task Go(IProcessLauncher launcher, string repoPath, string name, CancellationToken ct) { await launcher.RunAsync(new ProcessRequest(\"git\", [\"push\", \"origin\", name], repoPath), ct); } }\n"),
            New("a start in a subfolder of runners/Slots", "Spawner.cs", "src_mcp/runners/Slots/Sub/Spawner.cs", "namespace X;\nclass P { void Go() { System.Diagnostics.Process.Start(\"/bin/sh\"); } }\n"),
            New("a start in core/Work", "WorkGraphX.cs", "src_mcp/core/Work/WorkGraphX.cs", "namespace X;\nclass P { void Go() { System.Diagnostics.Process.Start(\"git\", \"push\"); } }\n"),
            New("a start in a subfolder of core/Work", "Deep.cs", "src_mcp/core/Work/Sub/Deep.cs", "namespace X;\nclass P { void Go() { System.Diagnostics.Process.Start(\"git\", \"push\"); } }\n"),
        ]);
        var refs = NotCaught(OneWriteOfARef,
        [
            New("a push in a subfolder of Server/Work", "Pusher.cs", "src_mcp/src/Server/Work/Lane/Pusher.cs", "namespace X;\nclass P { string[] A(string name) => [\"push\", \"origin\", name]; }\n"),
            New("a push in core/Work", "WorkGraphX.cs", "src_mcp/core/Work/WorkGraphX.cs", "namespace X;\nclass P { string[] A(string name) => [\"push\", \"origin\", name]; }\n"),
            New("update-ref in a subfolder of runners/Slots", "Spawner.cs", "src_mcp/runners/Slots/Sub/Spawner.cs", "namespace X;\nclass P { string[] A = [\"update-ref\", \"refs/heads/x\", \"y\"]; }\n"),
        ]);
        var settings = NotCaught(SettingsRoad,
        [
            New("an environment read in a subfolder of Server/Work", "Pusher.cs", "src_mcp/src/Server/Work/Lane/Pusher.cs", "namespace X;\nclass P { string? A() => System.Environment.GetEnvironmentVariable(\"HOME\"); }\n"),
        ]);

        process.Concat(refs).Concat(settings).Should().BeEmpty("a file in a subfolder of Server/Work or runners/Slots, and a file of core/Work, are read by the process scan, the ref scan and the settings scan (E5-M17). Not caught: {0}", string.Join(" | ", process.Concat(refs).Concat(settings)));
    }

    // ---------- E5-S50: two files of E5 in other folders ----------

    [Fact]
    public void S50_Companion_HeavyRolesAndGitHistoryTree_AreReadByName()
    {
        var process = NotCaught(ProcessRoad,
        [
            Add("a process start in HeavyRoles", "HeavyRoles.cs", "src_mcp/src/Server/RoleJobs/HeavyRoles.cs", "\nclass H1 { object A = new System.Diagnostics.Process(); }\n"),
            Add("a second launcher in HeavyRoles", "HeavyRoles.cs", "src_mcp/src/Server/RoleJobs/HeavyRoles.cs", "\nclass H2 { object A = new ProcessLauncher(); }\n"),
            Add("a request in GitHistoryTree", "GitHistoryTree.cs", "src_mcp/runners/Collecting/GitHistoryTree.cs", "\nclass G1 { Task Go(IProcessLauncher launcher) => launcher.RunAsync(new ProcessRequest(\"git\", [\"status\"], \"/\"), default); }\n"),
        ]);
        var refs = NotCaught(OneWriteOfARef,
        [
            Add("update-ref in GitHistoryTree", "GitHistoryTree.cs", "src_mcp/runners/Collecting/GitHistoryTree.cs", "\nclass G2 { string[] A = [\"update-ref\", \"refs/heads/x\", \"y\"]; }\n"),
        ]);
        var settings = NotCaught(SettingsRoad,
        [
            Add("a second environment read in HeavyRoles", "HeavyRoles.cs", "src_mcp/src/Server/RoleJobs/HeavyRoles.cs", "\nclass H3 { string? A() => System.Environment.GetEnvironmentVariable(\"HOME\"); }\n"),
        ]);

        process.Concat(refs).Concat(settings).Should().BeEmpty("HeavyRoles (the road to the slots) and GitHistoryTree (a part of GitHistory that E5 added) are scanned by name (E5-S50). Not caught: {0}", string.Join(" | ", process.Concat(refs).Concat(settings)));
    }

    // ---------- E5-M18: the whole checks that had no plant ----------

    [Fact]
    public void M18_Companion_EveryWholeCheck_HasAPlant()
    {
        var process = NotCaught(ProcessRoad,
        [
            Add("CheckRunner named outside CandidateChecks", "names CheckRunner", "src_mcp/src/Server/Work/WorkRunWork.cs", "\nclass C1 { object A = new CheckRunner(null!, null!); }\n"),
            new PlantCase("a stale entry of the launcher makers (WorkService is gone)", "WorkService.cs", root => File.Delete(Path.Combine(root, "src_mcp/src/Server/Work/WorkService.cs".Replace('/', Path.DirectorySeparatorChar)))),
            new PlantCase("a stale entry of the allowed start types (a listed file is gone)", "list of start types", root => File.Delete(Path.Combine(root, "src_mcp/src/Server/Work/WorkRunWork.cs".Replace('/', Path.DirectorySeparatorChar)))),
            New("new Process( alone", "starts a process by itself", Planted, "namespace X;\nclass P { object A = new Process(); }\n"),
            New("ProcessStartInfo alone", "starts a process by itself", Planted, "namespace X;\nclass P { object A = new ProcessStartInfo(); }\n"),
        ]);
        var refs = NotCaught(OneWriteOfARef,
        [
            new PlantCase("the fence: a call of AdvanceAsync that is not inside fence.WriteAsync", "not inside fence.WriteAsync", root => ReplaceIn(root, "src_mcp/src/Server/Work/Integrator.cs", "fence.WriteAsync(BranchWrite, token => git.AdvanceAsync(request.RepoPath, request.Branch, candidate.Commit, b1, ct: token), ct)", "git.AdvanceAsync(request.RepoPath, request.Branch, candidate.Commit, b1, ct: ct)")),
            Add("the count of a listed site (a second snippet)", "found 2 time(s)", "src_mcp/runners/Worktrees/CandidateGit.cs", "\nclass Second { string[] A(string refName) => [\"symbolic-ref\", \"--quiet\", refName]; }\n"),
            new PlantCase("a stale entry of the places that write no ref (CandidateWorktree is gone)", "CandidateWorktree.cs", root => File.Delete(Path.Combine(root, Door2.Replace('/', Path.DirectorySeparatorChar)))),
            new PlantCase("a listed caller that does not call (WorkRunRequest)", "does not call it", root => ReplaceIn(root, "src_mcp/src/Server/Work/WorkRunRequest.cs", ".AdvanceAsync(", ".AdvanceNot(")),
        ]);
        var settings = NotCaught(SettingsRoad,
        [
            new PlantCase("a stale entry of the environment reads (CandidateChecks is gone)", "CandidateChecks.cs", root => File.Delete(Path.Combine(root, "src_mcp/src/Server/Work/CandidateChecks.cs".Replace('/', Path.DirectorySeparatorChar)))),
        ]);

        process.Concat(refs).Concat(settings).Should().BeEmpty("each whole check of the scans has a plant that makes it red (E5-M18). Not caught: {0}", string.Join(" | ", process.Concat(refs).Concat(settings)));
    }

    // ---------- E5-S51: a plant for every word of the lists ----------

    [Fact]
    public void S51_Companion_EveryWordOfTheRefList_IsFoundAsALiteral_InAnyForm()
    {
        var words = RefWords.Split('|');
        var missed = NotCaught(OneWriteOfARef, words.Select(word => New($"the word {word} as a whole literal", "Planted.cs", Planted, $"namespace X;\nclass P {{ string A = \"{word}\"; }}\n")));

        missed.Should().BeEmpty("every verb and flag of the list is found as a whole string literal, so a word that is added to the list needs no plant of its own (E5-S51). Not caught: {0}", string.Join(" | ", missed));
    }

    [Fact]
    public void S51_Companion_EveryProgramName_AndEveryStartType_IsFound()
    {
        var programs = new[] { "systemd-run", "systemctl", "bwrap", "setsid", "sh", "bash", "dash", "zsh", "dotnet", "claude", "codex", "agy", "gemini" };
        var missedPrograms = NotCaught(ProcessRoad, programs.Select(name => New($"the program {name}", "Planted.cs", Planted, $"namespace X;\nclass P {{ string[] A = [\"{name}\", \"-c\"]; }}\n")));
        var missedTypes = NotCaught(ProcessRoad, StartTypes.Value.Where(type => type != "CheckBoundary").Select(type => New($"the start type {type}", "Planted.cs", Planted, $"namespace X;\nclass P {{ object A = typeof({type}); }}\n")));
        var missedRoads = NotCaught(ProcessRoad, OtherRoads.Select(type => New($"the role road {type}", "Planted.cs", Planted, $"namespace X;\nclass P {{ object A = typeof({type}); }}\n")));
        var missedEnvironment = NotCaught(SettingsRoad, new[] { "GetEnvironmentVariable", "GetEnvironmentVariables", "ExpandEnvironmentVariables", "SetEnvironmentVariable" }.Select(name => New($"the call {name}", "Planted.cs", Planted, $"namespace X;\nclass P {{ object A() => System.Environment.{name}(\"HOME\"); }}\n")));

        missedPrograms.Concat(missedTypes).Concat(missedRoads).Concat(missedEnvironment).Should().BeEmpty("each program name, each type that starts a process, each road of a role and each call that reads the environment is found (E5-S51). Not caught: {0}", string.Join(" | ", missedPrograms.Concat(missedTypes).Concat(missedRoads).Concat(missedEnvironment)));
    }
}
