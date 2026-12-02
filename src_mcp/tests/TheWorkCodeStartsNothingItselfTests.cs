using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s6 t2 (<c>v2/epoch-3/e5-work-scheduler/stories/s6-proof/tasks/t2-one-road-scans/task.yaml</c>; SPEC section I, rules 1, 3 and 4): the work code starts NOTHING by itself, writes a ref in ONE place, reads the environment
/// only through the settings road, and puts none of its types into the server's JSON context. Each rule is a scan over the source, and each scan has a companion that PLANTS a violation in a temporary copy of the files it read and sees
/// the scan go red — so a reformat of the code, or a scan that matches nothing, cannot turn a rule into a pass. The plants of the security verify (E5-M13 to E5-M18, E5-S49, E5-S50) are in <c>TheWorkCodeStartsNothingItselfTests.Plants.cs</c>.
/// </summary>
/// <remarks>
/// <para><b>The work code</b> is <c>src_mcp/src/Server/Work</c> and <c>src_mcp/runners/Slots</c> with every subfolder, the candidate files of <c>src_mcp/runners/Worktrees</c> (<c>Candidate*.cs</c>) and two files of E5 that lie in other folders and are read by name:
/// <c>src_mcp/src/Server/RoleJobs/HeavyRoles.cs</c> (the road to the slots) and <c>src_mcp/runners/Collecting/GitHistoryTree.cs</c> (a part of <c>GitHistory</c>). The process scan, the ref scan and the settings scan all read those files and <c>src_mcp/core/Work</c> (with its subfolders) too.
/// Comments and string contents are removed before a CODE shape is searched, the lines are joined on one (<see cref="ProductionSources"/>), so a wrapped call is found; a NAME that is a literal (<c>"update-ref"</c>)
/// is searched in the other view, the one that keeps strings. The style is that of <see cref="TheLinkResolverIsOneRoadTests"/>: a site that is allowed is listed with its reason and its count, a stale entry fails too. The scans stop a mistake, not a person who hides a start (string
/// concatenation, reflection and a Unicode escape in a name are not caught by any pattern).</para>
/// <para><b>Rule 1, one road for a process.</b> A coder starts through <c>RoleJobService.StartAsync</c> or its twin <c>StartWithIdAsync</c> (the start of <c>start_role</c>, with the id a run wrote down first: its runner, its unit, its boundary), a round of checks through <c>CheckBoundary</c>, and git
/// through the hardened doors: <c>CandidateGit</c> (the object store of the main repository), <c>CandidateWorktree</c> (the tree is made and removed) and <c>CandidateTreeGit</c> (a command inside a candidate tree; the same flags and
/// environment as <c>GitHistory.InCoderTreeAsync</c> and the attribute source switched off). The scan finds no word <c>Process</c> (so no <c>Process.Start</c>, no alias, no <c>using static</c>, no target-typed <c>new()</c>), no <c>StartInfo</c>, no native import that is not listed
/// (<c>LibraryImport</c> and <c>DllImport</c>, by entry point), no <c>ProcessRequest</c> outside those three files, no launcher call that makes its request by <c>new(</c>, and in a door exactly one <c>ProcessRequest</c> (for <c>"git"</c>, with <c>CoderGit.Argv(</c> inside) and one dotted launcher call.
/// Git in a tree goes through those doors or through a listed call of <c>GitHistory</c> (each with its file and count; <c>PathStatusAsync</c>, <c>FolderStatusAsync</c>, <c>InCoderTreeAsync</c> and <c>.GitAsync(</c> are in none). A type that is a file's own type and starts a process (derived from
/// the production code, not listed here) may be named in the work code only where its file is listed; no name of a program that is not git; none of the types that start a role's own child.</para>
/// <para><b>Rule 4, one function writes a ref.</b> <c>git update-ref</c> is spelled once, inside <c>CandidateGit.AdvanceAsync</c>, and in no longer string; no other verb of git that moves or makes a ref, and no force flag, is spelled as a string literal in the work code — whatever the form: a list element, a constant, a call argument or the start of one string — but where
/// a listed site says why it writes none and how often (<c>worktree remove --force</c>, a read-only <c>symbolic-ref</c>, the attribute NAME <c>merge</c> of <c>check-attr</c>, the JSON keys <c>branch</c>, <c>commit</c> and <c>notes</c>); no call passes <c>force: true</c>; no ref is written as a file under the git folder (the only
/// path made from the git folder is <c>coai/</c>); and the callers of <c>AdvanceAsync</c> are the lane's two writes, each inside the fence, and the branch the start makes.</para>
/// <para><b>Rule 3 and the settings road.</b> The work code asks for no variable of the environment itself: it takes a <c>Func&lt;string, string?&gt;</c> (the run's settings). The sites that read it are listed, with their count and why; the one seam of the lane's checks reads ONLY
/// <c>COAI_TOOLCHAIN_DETECT</c> and is handed on exactly twice. Every name of a setting that the work code spells is one the detached runner is handed (<c>RoleRunEnvironment.Allowed</c>), so a setting a person made reaches the run that reads it. The server's JSON context names no type of the work code: each story has its own context file.</para>
/// </remarks>
public sealed partial class TheWorkCodeStartsNothingItselfTests
{
    private const string Door1 = "src_mcp/runners/Worktrees/CandidateGit.cs";
    private const string Door2 = "src_mcp/runners/Worktrees/CandidateWorktree.cs";
    private const string Door3 = "src_mcp/runners/Worktrees/CandidateTreeGit.cs";
    private const string ServerContext = "src_mcp/src/Server/ServerJsonContext.cs";
    private const string Checks = "src_mcp/src/Server/Work/CandidateChecks.cs";
    private const string Heavy = "src_mcp/src/Server/RoleJobs/HeavyRoles.cs";
    private const string HistoryTree = "src_mcp/runners/Collecting/GitHistoryTree.cs";

    private static readonly string[] Doors = [Door1, Door2, Door3];

    /// <summary>The folders of the work code, with every subfolder.</summary>
    private static readonly string[] WorkFolders = ["src_mcp/src/Server/Work/", "src_mcp/runners/Slots/"];

    /// <summary>Two files of E5 in other folders, read by name (E5-S50).</summary>
    private static readonly string[] NamedFiles = [Heavy, HistoryTree];

    private const string CandidateFolder = "src_mcp/runners/Worktrees/";

    private const string PureFolder = "src_mcp/core/Work/";

    private static Regex Re(string pattern) => new(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    // ---------- what the scans read ----------

    /// <summary>One file as the scans see it: its path from the repository's root, its code (no comments, no string contents) and its code with the string literals, each on one line.</summary>
    private sealed record Source(string Path, string Code, string Text);

    /// <summary>Every file the scans read, from <c>root</c>: the work code, the pure work files, the server's JSON context and the files outside the work code that call <c>AdvanceAsync</c>.</summary>
    private sealed record Corpus(IReadOnlyList<Source> Work, IReadOnlyList<Source> Wide, Source Context, IReadOnlyList<Source> Callers)
    {
        /// <summary>The paths of everything this corpus read, sorted — what the task's result lists.</summary>
        public IEnumerable<string> Paths => Work.Concat(Wide).Append(Context).Concat(Callers).Select(source => source.Path).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
    }

    private static bool IsWork(string path) =>
        path.EndsWith(".cs", StringComparison.Ordinal)
        && (WorkFolders.Any(folder => path.StartsWith(folder, StringComparison.Ordinal))
            || (path.StartsWith(CandidateFolder, StringComparison.Ordinal) && !path[CandidateFolder.Length..].Contains('/', StringComparison.Ordinal) && path[CandidateFolder.Length..].StartsWith("Candidate", StringComparison.Ordinal))
            || NamedFiles.Contains(path));

    private static bool IsWide(string path) => IsWork(path) || (path.StartsWith(PureFolder, StringComparison.Ordinal) && path.EndsWith(".cs", StringComparison.Ordinal));

    private static Source Read(string root, string path)
    {
        var raw = File.ReadAllText(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));

        return new Source(path, ProductionSources.Joined(raw), ProductionSources.JoinedWithText(raw));
    }

    /// <summary>The corpus of the real repository: the files the scans are about, and the production files that mention <c>.AdvanceAsync(</c>.</summary>
    private static Corpus Real()
    {
        var root = ProductionSources.RepositoryRoot();
        var all = ProductionSources.Files();
        var callers = ProductionSources.FilesMentioning(".AdvanceAsync(").Keys.Where(path => !IsWide(path));

        return Load(root, [.. all.Where(IsWide), ServerContext, .. callers]);
    }

    private static Corpus Load(string root, IEnumerable<string> paths)
    {
        var sources = paths.Distinct(StringComparer.Ordinal).Select(path => Read(root, path)).ToList();

        return new Corpus(
            [.. sources.Where(source => IsWork(source.Path))],
            [.. sources.Where(source => IsWide(source.Path))],
            sources.Single(source => source.Path == ServerContext),
            [.. sources.Where(source => !IsWide(source.Path) && source.Path != ServerContext)]);
    }

    // ---------- rule 1: one road for a process ----------

    /// <summary>The files that make a launcher, with how many each makes and why: a launcher is handed to the doors and to the check boundary, and starts nothing by itself.</summary>
    private static readonly Dictionary<string, (int Count, string Reason)> LaunchersMade = new()
    {
        ["src_mcp/src/Server/Work/WorkService.cs"] = (3, "the start's own reads of git (the request check, the claim judge's recovery, the branch), each handed to a hardened git door or to GitHistory"),
        ["src_mcp/src/Server/Work/WorkRunWork.cs"] = (1, "the one launcher of a run: handed to GitHistory, CandidateGit, CandidateWorktree and the CheckBoundary of the lane"),
        ["src_mcp/src/Server/Work/TaskGate.cs"] = (1, "the launcher of the code gate's service (the factory of a detached process), handed to the service the server builds the same way"),
        [Heavy] = (1, "the toolchain of a start commit is read by ChecksAtBase over a GitHistory and a CheckRunner of one launcher (E5-S50: this road to the slots lies in RoleJobs, so it is read by name)"),
    };

    /// <summary>The types that start a role's own child; the work code names none of them, because a coder or a resolver starts only through <c>RoleJobService.StartAsync</c>.</summary>
    private static readonly string[] OtherRoads = ["CoderWork", "CoderBoundary", "CoderUnit", "CoderTurns", "RoleRunner", "RoleModelLauncher", "RoleFailover", "DetachedLauncher", "BoundaryUnit"];

    /// <summary>Names of a program or a unit manager that a string literal of the work code never is.</summary>
    private static readonly Regex ProgramLiteral = Re("\"(?:systemd-run|systemctl|bwrap|setsid|sh|bash|dash|zsh|dotnet|claude|codex|agy|gemini)\"");

    /// <summary>The word <c>Process</c> (an alias, a <c>using static</c> and a target-typed <c>new()</c> all need it or <c>StartInfo</c>) and the types around it. None is in the work code: 0 today.</summary>
    private static readonly Regex Starts = Re(@"\bProcessStartInfo\b|\bStartInfo\b|\bProcess\b");

    private static readonly Regex LauncherCall = Re(@"\b(?:launcher|Launcher|_launcher)\s*\.\s*(?:RunAsync|StartAsync|Start|Run)\s*\(");

    /// <summary>A launcher call whose request is made by a target-typed <c>new(</c>: the type is not spelled, whatever the launcher is called.</summary>
    private static readonly Regex TargetTypedRequest = Re(@"\b(?:RunAsync|StartAsync|Start|Run)\s*\(\s*new\s*\(");

    /// <summary>The launcher of a door taken out (<c>git.Launcher</c>): used to start anything.</summary>
    private static readonly Regex DoorsLauncher = Re(@"\.\s*Launcher\b");

    /// <summary>The name of the type, whatever follows it: <c>new ProcessRequest(</c>, <c>ProcessRequest x = new(</c>, a parameter, a return type.</summary>
    private static readonly Regex RequestType = Re(@"\bProcessRequest\b");

    private static readonly Regex GitRequest = Re(@"\bnew\s+ProcessRequest\s*\(\s*""git""\s*,");

    /// <summary>A call of anything named <c>RunAsync</c> or <c>StartAsync</c> through a dot, on any receiver: a door has exactly one (its launcher).</summary>
    private static readonly Regex DottedLaunch = Re(@"\.\s*(?:RunAsync|StartAsync)\s*\(");

    /// <summary>A helper of the host that runs git in a working tree, and is no door. <c>.GitAsync(</c> is <c>ReviewTreeRoot</c>'s, and <c>PathStatusAsync</c> and <c>FolderStatusAsync</c> are <c>GitHistory</c>'s.</summary>
    private static readonly Regex GitHelperOfATree = Re(@"\.\s*(?:GitAsync|PathStatusAsync|FolderStatusAsync)\s*\(");

    /// <summary>A native import: the attribute that makes one.</summary>
    private static readonly Regex NativeImport = Re(@"\b(?:LibraryImport|DllImport)\b");

    private static readonly Regex Extern = Re(@"\bextern\b");

    private static readonly Regex EntryPoint = Re(@"EntryPoint\s*=\s*""(\w+)""");

    /// <summary>The native imports of the work code, by file and entry point: <c>open</c> (no follow) and <c>flock</c> of the slot folder. Another import, or an import with no entry point, is a violation.</summary>
    private static readonly (string File, string[] EntryPoints, string Reason)[] NativeImports =
    [
        ("src_mcp/runners/Slots/SlotDirectory.cs", ["open", "flock"], "the slot folder opens its files without following a link and takes the kernel lock of a slot (E5 section C)"),
    ];

    /// <summary>
    /// The types that are a file's own type and that start a process, found in the production code (a file that holds <c>ProcessRequest</c>, <c>ProcessStartInfo</c> or <c>Process.Start</c> and declares the type of its own name). Not the doors, <c>GitHistory</c> (its calls are the list below), the launcher
    /// (its makers are counted) and the types of <see cref="OtherRoads"/> (named nowhere).
    /// </summary>
    private static readonly Lazy<IReadOnlyList<string>> StartTypes = new(() =>
    {
        var skip = new[] { "CandidateGit", "CandidateTreeGit", "CandidateWorktree", "GitHistory", "ProcessLauncher" }.Concat(OtherRoads).ToHashSet(StringComparer.Ordinal);
        var found = new List<string>();
        foreach (var path in ProductionSources.Files().Where(path => path.StartsWith("src_mcp/", StringComparison.Ordinal)))
        {
            var stem = Path.GetFileName(path).Split('.')[0];
            var code = ProductionSources.CodeOf(path);
            if (!skip.Contains(stem) && Re(@"\bProcessRequest\b|\bProcessStartInfo\b|\bProcess\s*\.\s*Start\b").IsMatch(code) && Re($@"\b(?:class|record|struct|interface)\s+{Regex.Escape(stem)}\b").IsMatch(code))
            {
                found.Add(stem);
            }
        }

        return found.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
    });

    /// <summary>Where each start type may be named in the work code, and why. A type that is not here is named nowhere in it.</summary>
    private static readonly (string Type, string[] Files, string Reason)[] StartTypeUses =
    [
        ("CheckBoundary", [Checks, "src_mcp/src/Server/Work/WorkRunWork.cs"], "the lane's checks run over a CheckBoundary, made by the composition of a run and held by the candidate checks"),
        ("CheckRunner", [Checks, Heavy], "the checks of the lane and the toolchain read at a start commit are run by a CheckRunner over the one launcher"),
        ("CoderSubmodules", [Checks], "the candidate's submodule mounts are read for the checks, in a unit"),
        ("CoderOsLayer", ["src_mcp/src/Server/Work/WorkRunWork.cs"], "the static JobFolder(settings, ...) that names the folder of the jobs, so the run can tell which of them is its own; it starts nothing"),
        ("CoderWorktree", [Door2, "src_mcp/src/Server/Work/WorkRunWork.cs", "src_mcp/src/Server/Work/WorkService.cs"], "the static names and limits of the coder's worktree; the work code makes none (the coder job does, through RoleJobService)"),
        ("KeyVault", ["src_mcp/src/Server/Work/TaskGate.cs"], "the vault key reader of the factory of the code gate's service, built the way the server builds it"),
        ("ReviewTreeRoot", [Door2], "the folder of the candidate trees; its .GitAsync is never called (the door has its own)"),
    ];

    /// <summary>
    /// The calls of <c>GitHistory</c> in the work code, by file, method and count: every one reads an OBJECT of the main repository (a tree id, a file at a commit, the root and the head), never a working tree. A call that is not listed, and every call of
    /// <c>InCoderTreeAsync</c> (git in a coder's tree) and of <see cref="GitHelperOfATree"/>, is a violation: git in a candidate's tree goes through <c>CandidateTreeGit</c>.
    /// </summary>
    private static readonly (string File, string Method, int Times, string Reason)[] GitHistoryReads =
    [
        ("src_mcp/src/Server/Work/BaseCheck.cs", "TreeOfAsync", 1, "the tree id of the start commit, in the object store"),
        (Checks, "TreeOfAsync", 4, "the tree ids of a candidate and its base for the check id, in the object store"),
        (Checks, "RootAndHeadAsync", 1, "the root of the repository and its head"),
        ("src_mcp/src/Server/Work/TaskGate.cs", "TreeOfAsync", 1, "the tree of the round's commit"),
        ("src_mcp/src/Server/Work/TaskScope.cs", "FileAtAsync", 3, "a task file and its parents at the base commit"),
        ("src_mcp/src/Server/Work/WorkRunRequest.cs", "FileAtAsync", 1, "the feature file at the start commit"),
        ("src_mcp/src/Server/Work/WorkRunRequest.cs", "RootAndHeadAsync", 1, "the root of the repository and its head at the start"),
    ];

    /// <summary>The public async members of <c>GitHistory</c> (both files), read from the production code.</summary>
    private static readonly Lazy<IReadOnlyList<string>> GitHistoryMembers = new(() =>
        [.. new[] { "src_mcp/runners/Collecting/GitHistory.cs", HistoryTree }
            .SelectMany(path => Re(@"\bpublic\s+[^;{=]*?\b(\w+Async)\s*\(").Matches(ProductionSources.CodeOf(path)).Select(match => match.Groups[1].Value))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)]);

    private static List<string> ProcessRoad(Corpus corpus)
    {
        var found = new List<string>();
        foreach (var source in corpus.Wide)
        {
            Add(found, source, Starts, "starts a process by itself (the word Process, ProcessStartInfo or StartInfo): a role starts only through RoleJobService.StartAsync, a check through CheckBoundary, git through the hardened doors");
            Add(found, source with { Code = source.Text }, ProgramLiteral, "names a program or a unit manager as a string: the work code starts no program itself");
            foreach (var name in OtherRoads.Where(name => Re($@"(?<!RoleStopWords\s*\.\s*)\b{name}\b").IsMatch(source.Code)))
            {
                found.Add($"{source.Path}: names {name}, a road below RoleJobService.StartAsync");
            }

            Add(found, source, TargetTypedRequest, "calls a launcher with a target-typed request, new(...): the type of the request is not spelled");
            Add(found, source, GitHelperOfATree, "calls a helper that runs git in a working tree and is no door (.GitAsync, PathStatusAsync, FolderStatusAsync): a candidate's tree is read through CandidateTreeGit");
            if (Doors.Contains(source.Path))
            {
                RequestsOfADoor(found, source);
            }
            else
            {
                Add(found, source, RequestType, "names ProcessRequest outside the three hardened git doors");
                Add(found, source, LauncherCall, "calls a launcher outside the three hardened git doors");
                Add(found, source, DoorsLauncher, "takes the launcher of a door (.Launcher) outside the three hardened git doors");
            }

            var made = Re(@"\bnew\s+ProcessLauncher\s*\(").Count(source.Code);
            var allowed = LaunchersMade.TryGetValue(source.Path, out var entry) ? entry.Count : 0;
            if (made != allowed)
            {
                found.Add($"{source.Path}: makes {made} ProcessLauncher(s), the list allows {allowed}");
            }

            if (Re(@"\bCheckRunner\b").IsMatch(source.Code) && source.Path != Checks && source.Path != Heavy)
            {
                found.Add($"{source.Path}: names CheckRunner, which only the lane's checks (CandidateChecks, over a CheckBoundary) and the read of a start commit's toolchain (HeavyRoles) may");
            }

            NativeImportsOf(found, source);
            StartTypesOf(found, source);
            GitHistoryOf(found, source);
        }

        foreach (var stale in LaunchersMade.Keys.Where(path => corpus.Wide.All(source => source.Path != path)))
        {
            found.Add($"{stale}: is in the list of launcher makers and is not in the work code any more");
        }

        foreach (var stale in NativeImports.Where(entry => corpus.Wide.All(source => source.Path != entry.File)))
        {
            found.Add($"{stale.File}: is in the list of native imports and is not in the work code any more");
        }

        foreach (var stale in StartTypeUses.SelectMany(use => use.Files.Where(file => corpus.Wide.All(source => source.Path != file || !Re($@"\b{use.Type}\b").IsMatch(source.Code))).Select(file => (use.Type, File: file))))
        {
            found.Add($"{stale.File}: is in the list of start types allowed in the work code and does not name {stale.Type} (or is not in the work code any more)");
        }

        foreach (var stale in GitHistoryReads.Where(read => corpus.Wide.All(source => source.Path != read.File || Calls(source.Code, read.Method) == 0)))
        {
            found.Add($"{stale.File}: is in the list of GitHistory reads and does not call {stale.Method} (or is not in the work code any more)");
        }

        return found;
    }

    private static int Calls(string code, string method) => Re($@"\.\s*{method}\s*\(").Count(code);

    /// <summary>A door: one <c>ProcessRequest</c>, for git, with the hardened argv (<c>CoderGit.Argv(</c>) inside, and one dotted launcher call — no second, plain git method for every caller.</summary>
    private static void RequestsOfADoor(List<string> found, Source door)
    {
        var all = RequestType.Count(door.Code);
        var git = GitRequest.Count(door.Text);
        var launches = DottedLaunch.Count(door.Code);
        if (all != 1 || git != 1 || launches != 1)
        {
            found.Add($"{door.Path}: has {all} ProcessRequest name(s), {git} of them a request for \"git\", and {launches} dotted launcher call(s); a door has exactly one of each, and the request is git");
        }

        foreach (Match match in Re(@"\bnew\s+ProcessRequest\s*\(").Matches(door.Code))
        {
            var arguments = door.Code[match.Index..(ClosingParen(door.Code, match.Index + match.Length - 1) + 1)];
            if (!arguments.Contains("CoderGit.Argv(", StringComparison.Ordinal))
            {
                found.Add($"{door.Path}: a ProcessRequest of the door is made without CoderGit.Argv(...), the hardened argument list");
            }
        }
    }

    private static void NativeImportsOf(List<string> found, Source source)
    {
        var imports = NativeImport.Count(source.Code);
        var names = EntryPoint.Matches(source.Text).Select(match => match.Groups[1].Value).ToList();
        var listed = NativeImports.FirstOrDefault(entry => entry.File == source.Path).EntryPoints ?? [];
        if (Extern.IsMatch(source.Code))
        {
            found.Add($"{source.Path}: declares an extern function; the native imports of the work code are listed by entry point");
        }

        if (imports != listed.Length || names.Count != listed.Length || names.Any(name => !listed.Contains(name, StringComparer.Ordinal)))
        {
            found.Add($"{source.Path}: has {imports} native import(s) with the entry points [{string.Join(", ", names)}]; the list allows [{string.Join(", ", listed)}] (an import with no EntryPoint is none the list can allow)");
        }
    }

    private static void StartTypesOf(List<string> found, Source source)
    {
        foreach (var type in StartTypes.Value.Where(type => Re($@"\b{type}\b").IsMatch(source.Code)))
        {
            if (!StartTypeUses.Any(use => use.Type == type && use.Files.Contains(source.Path, StringComparer.Ordinal)))
            {
                found.Add($"{source.Path}: names {type}, a type that starts a process, and is not in the list of start types allowed in the work code for this file");
            }
        }
    }

    private static void GitHistoryOf(List<string> found, Source source)
    {
        foreach (var method in GitHistoryMembers.Value)
        {
            var calls = Calls(source.Code, method);
            var listed = GitHistoryReads.Where(read => read.File == source.Path && read.Method == method).Sum(read => read.Times);
            if (calls != listed)
            {
                found.Add($"{source.Path}: calls GitHistory.{method} {calls} time(s), the list of GitHistory reads allows {listed}; git in a tree goes through CandidateTreeGit, and a read of the main repository's objects is listed with its count");
            }
        }
    }

    private static void Add(List<string> found, Source source, Regex shape, string why)
    {
        foreach (Match match in shape.Matches(source.Code))
        {
            found.Add($"{source.Path}: {why} (`{Short(match.Value)}`)");
        }
    }

    private static string Short(string text) => text.Length > 60 ? text[..60] + "…" : text;

    /// <summary>The index of the parenthesis that closes the one at <paramref name="open"/>; the end of the text when none does.</summary>
    private static int ClosingParen(string code, int open)
    {
        var depth = 0;
        for (var at = open; at < code.Length; at++)
        {
            depth += code[at] switch { '(' => 1, ')' => -1, _ => 0 };
            if (depth == 0)
            {
                return at;
            }
        }

        return code.Length - 1;
    }

    // ---------- rule 4: one function writes a ref ----------

    /// <summary>The verbs and flags of git that move or make a ref, or force one — and a few more (E5-S51). A string literal that is exactly one of them is a find wherever it stands: a list element, a constant, a call argument.</summary>
    internal const string RefWords = "push|fetch|pull|branch|tag|reset|checkout|switch|commit|merge|rebase|cherry-pick|revert|stash|am|replace|fast-import|pack-refs|symbolic-ref|--force|--force-with-lease|--force-if-includes|-f|--mirror|-B|-b|-D|-d|--delete|--prune|--orphan|send-pack|notes|remote|reflog|bisect|filter-branch";

    private static readonly Regex RefWriters = Re($"\"(?:{RefWords})\"");

    /// <summary>One string that is a whole command line: it starts with a verb that only git has (<c>"push origin HEAD"</c>).</summary>
    private static readonly Regex RefCommandLine = Re("\"(?:push|fetch|pull|symbolic-ref|cherry-pick|pack-refs|fast-import|rebase|send-pack|filter-branch|reflog)[ \\t][^\"]*\"");

    /// <summary><c>update-ref</c> in any literal: as the whole literal in the one function, and nowhere inside a longer string (<c>"update-ref --stdin"</c>, <c>$"update-ref {name}"</c>).</summary>
    private static readonly Regex UpdateRefLiteral = Re("\"[^\"]*update-ref[^\"]*\"");

    /// <summary>The places of the work code where one of those words is spelled and writes no ref, each with the snippet that shows it and how often (a JSON key, not a verb).</summary>
    private static readonly (string File, string Snippet, int Times, string Reason)[] NoRefWritten =
    [
        (Door2, "[\"worktree\", \"remove\", \"--force\", path]", 1, "removes a candidate's tree and its record in .git/worktrees; no ref is written"),
        (Door1, "[\"symbolic-ref\", \"--quiet\", refName]", 1, "READS: with --quiet and no value it only asks whether the ref is symbolic (the exit code), which the advance refuses"),
        (Door1, "\"--stdin\", \"merge\"]", 2, "\"merge\" is the NAME of an attribute that check-attr is asked about, not a verb"),
        ("src_mcp/src/Server/Work/WorkService.cs", "WriteString(\"branch\"", 3, "the JSON key of the answer of start_work and work_status"),
        ("src_mcp/src/Server/Work/WorkService.cs", "WriteString(\"commit\"", 1, "the JSON key of a pending round in work_status"),
        ("src_mcp/src/Server/Work/WorkService.cs", "WriteStartArray(\"notes\")", 1, "the JSON key of the notes of a task in work_status"),
        ("src_mcp/src/Server/Work/WorkRunLoop.cs", "WriteString(\"branch\"", 1, "the JSON key of the run's result"),
        ("src_mcp/src/Server/Work/WorkRunLoop.cs", "WriteString(\"commit\"", 1, "the JSON key of a pending round in the run's result"),
        ("src_mcp/src/Server/Work/WorkRunLoop.cs", "WriteStartArray(\"notes\")", 2, "the JSON key of the notes of a task and of the run in the result"),
        ("src_mcp/src/Server/Work/WorkRecovery.cs", "WriteString(\"commit\"", 1, "the JSON key of a pending round in the recovery's result"),
        ("src_mcp/src/Server/Work/Integrator.cs", "BranchWrite = \"branch\"", 1, "the NAME of a fenced write (a label for the fence's record), not a verb: the write itself is CandidateGit.AdvanceAsync"),
        ("src_mcp/src/Server/Work/WorkTaskJobs.cs", "Text(result, \"branch\")", 1, "the member 'branch' of a coder job's result, read"),
        ("src_mcp/core/Work/BaOutput.cs", "\"stories\", \"notes\"]", 1, "the key 'notes' of the BA's output, not the git command"),
        ("src_mcp/core/Work/BaOutput.cs", "Strings(root, \"notes\",", 1, "the key 'notes' of the BA's output, read"),
    ];

    /// <summary>The two sentences of an error of the door that name the command (not a command line): each is the whole literal, once.</summary>
    private static readonly (string File, string Literal, string Reason)[] UpdateRefSentences =
    [
        (Door1, "\"git update-ref did not finish in time.\"", "the sentence of a timeout of the one write"),
        (Door1, "\"git update-ref failed: {LastLine(written.Err)}\"", "the sentence of a failure of the one write, with the last line of git's own error"),
    ];

    private static readonly Regex Force = Re(@"\bforce\s*:\s*true\b");

    private static readonly Regex Declaration = Re(@"\b(?:public|private|internal|protected)\s+(?:static\s+|async\s+|sealed\s+|override\s+|virtual\s+|partial\s+)*[\w<>\[\],.?\s()]+?\s(\w+)\s*\(");

    /// <summary>A call that writes, makes or moves a file or a folder (or opens a held file).</summary>
    private static readonly Regex FileWrite = Re(@"\b(?:File\s*\.\s*(?:Write\w*|Create\w*|Open\w*|Append\w*|Move|Copy|Replace|Delete|Set\w+)|Directory\s*\.\s*(?:Create\w*|Move|Delete)|FileStream|HeldFile)\b");

    /// <summary>A name that is a ref or the git folder's own state: <c>refs</c>, <c>packed-refs</c>, <c>HEAD</c>, <c>logs</c> as an argument, or <c>/refs</c> and <c>packed-refs</c> inside a longer path string.</summary>
    private static readonly Regex GitFileName = Re(@"""(?:refs|packed-refs|HEAD|logs)""|[/\\]refs\b|packed-refs");

    /// <summary>A path made from the git folder: <c>coai/</c> is the only one, in <c>BranchClaim</c> and once.</summary>
    private static readonly Regex GitDirPath = Re(@"\bPath\s*\.\s*Combine\s*\(\s*[^)]*?\b(?:commonGitDir|CommonGitDir|gitDir|GitDir)\b");

    private const string ClaimFile = "src_mcp/src/Server/Work/BranchClaim.cs";

    private static List<string> OneWriteOfARef(Corpus corpus)
    {
        var found = new List<string>();
        var literals = corpus.Wide.SelectMany(source => UpdateRefLiteral.Matches(source.Text).Select(match => (source, match.Index, match.Value))).ToList();
        var updates = literals.Where(site => !UpdateRefSentences.Any(sentence => sentence.File == site.source.Path && sentence.Literal == site.Value)).ToList();
        foreach (var sentence in UpdateRefSentences.Where(sentence => literals.Count(site => site.source.Path == sentence.File && site.Value == sentence.Literal) != 1))
        {
            found.Add($"{sentence.File}: the listed sentence {sentence.Literal} is found {literals.Count(site => site.source.Path == sentence.File && site.Value == sentence.Literal)} time(s), the list says 1");
        }

        if (updates.Count != 1)
        {
            found.Add($"update-ref is spelled in {updates.Count} string(s) in the work code ({string.Join(", ", updates.Select(site => site.source.Path))}); it is spelled once, as the whole literal, in CandidateGit.AdvanceAsync");
        }

        foreach (var (source, index, value) in updates)
        {
            var owner = Declaration.Matches(source.Text[..index]).LastOrDefault()?.Groups[1].Value ?? "(none)";
            if (value != "\"update-ref\"")
            {
                found.Add($"{source.Path}: update-ref is spelled inside a longer string ({Short(value)}), not as the whole literal");
            }

            if (source.Path != Door1 || owner != "AdvanceAsync")
            {
                found.Add($"{source.Path}: \"update-ref\" is spelled inside {owner}, not inside CandidateGit.AdvanceAsync");
            }
        }

        foreach (var source in corpus.Wide)
        {
            var sanctioned = NoRefWritten.Where(site => site.File == source.Path).ToList();
            var stripped = sanctioned.Aggregate(source.Text, (text, site) => text.Replace(site.Snippet, string.Empty, StringComparison.Ordinal));
            foreach (Match match in RefWriters.Matches(stripped))
            {
                found.Add($"{source.Path}: spells {match.Value}, a verb or flag of git that moves, makes or forces a ref; the only write is CandidateGit.AdvanceAsync, and a place that writes none is listed with its reason and its count");
            }

            foreach (Match match in RefCommandLine.Matches(stripped))
            {
                found.Add($"{source.Path}: spells {Short(match.Value)}, a command line of git that moves or makes a ref, in one string");
            }

            foreach (var site in sanctioned.Where(site => Occurrences(source.Text, site.Snippet) != site.Times))
            {
                found.Add($"{source.Path}: the listed site {site.Snippet} is found {Occurrences(source.Text, site.Snippet)} time(s), the list says {site.Times}");
            }

            Add(found, source, Force, "passes force: true to something; a ref is never written with a force");
            RefAsAFile(found, source);
        }

        foreach (var site in NoRefWritten.Where(site => corpus.Wide.All(source => source.Path != site.File)))
        {
            found.Add($"{site.File}: is in the list of places that write no ref and is not in the work code");
        }

        found.AddRange(CallersOfTheAdvance(corpus));

        return found;
    }

    /// <summary>E5-S49: a ref written as a file under the git folder is a write of a ref. The only path made from the git folder is <c>coai/</c> in <c>BranchClaim</c>, once.</summary>
    private static void RefAsAFile(List<string> found, Source source)
    {
        foreach (var statement in source.Text.Split(';').Where(statement => FileWrite.IsMatch(statement) && GitFileName.IsMatch(statement)))
        {
            found.Add($"{source.Path}: writes a file whose name is a ref or the git folder's own state ({Short(statement.Trim())}); a ref is written only by CandidateGit.AdvanceAsync");
        }

        var made = GitDirPath.Count(source.Code);
        var allowed = source.Path == ClaimFile ? 1 : 0;
        if (made != allowed)
        {
            found.Add($"{source.Path}: makes {made} path(s) from the repository's git folder, the list allows {allowed} (coai/ in BranchClaim)");
        }
    }

    private static int Occurrences(string text, string snippet) => ProductionSources.Occurrences(text, snippet);

    /// <summary>The callers of <c>AdvanceAsync</c>: the lane's two writes (each inside <c>fence.WriteAsync(</c>, so a run that was taken over writes nothing) and the branch the start makes (no run exists yet, so no fence).</summary>
    private static IEnumerable<string> CallersOfTheAdvance(Corpus corpus)
    {
        var calls = corpus.Wide.Concat(corpus.Callers).Select(source => (source, count: Occurrences(source.Code, ".AdvanceAsync("))).Where(call => call.count > 0).ToList();
        var expected = new Dictionary<string, int>
        {
            ["src_mcp/src/Server/Work/Integrator.cs"] = 2,
            ["src_mcp/src/Server/Work/WorkRunRequest.cs"] = 1,
        };

        foreach (var (source, count) in calls)
        {
            if (!expected.TryGetValue(source.Path, out var allowed) || allowed != count)
            {
                yield return $"{source.Path}: calls AdvanceAsync {count} time(s); only the lane (Integrator, twice) and the start's branch (WorkRunRequest, once) do";
            }
        }

        foreach (var missing in expected.Keys.Where(path => calls.All(call => call.source.Path != path)))
        {
            yield return $"{missing}: is listed as a caller of AdvanceAsync and does not call it";
        }

        if (calls.FirstOrDefault(call => call.source.Path.EndsWith("/Integrator.cs", StringComparison.Ordinal)).source is { } lane
            && Re(@"\bfence\s*\.\s*WriteAsync\s*\([^;]*?\.AdvanceAsync\(").Count(lane.Code) != 2)
        {
            yield return $"{lane.Path}: a call of AdvanceAsync is not inside fence.WriteAsync(...); a run that lost its lease must write no ref";
        }
    }

    // ---------- rule 3: the settings road, and the JSON context ----------

    /// <summary>A read of the environment: the variable by name, all of them, a path the environment decides, or a write to it.</summary>
    private static readonly Regex EnvironmentRead = Re(@"\bGetEnvironmentVariables?\b|\bExpandEnvironmentVariables\b|\bEnvironment\s*\.\s*GetFolderPath\b|\bSetEnvironmentVariable\b");

    /// <summary>The sites that read the environment on purpose, with the snippet, how often, and the reason.</summary>
    private static readonly (string File, string Snippet, int Times, string Reason)[] EnvironmentSites =
    [
        (Checks, "System.Environment.GetEnvironmentVariable(name)", 1,
            "the default of the seam `Environment` of the lane's checks, read for ONE name (COAI_TOOLCHAIN_DETECT: the seam is called once, with that name, and handed on twice), exactly as ChecksAtBase's own default is for a coder job's checks; the lane's settings (the run's, with the data folder's file under them) are the other argument of the class (S6-R3; E5-S54: the name is handed to a detached runner since E4, by RoleRunEnvironment)"),
        (Heavy, "Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)", 2, "the user's folder, where the slot folder is when no setting names one (SlotDirectory.Place)"),
        (Heavy, "Environment.GetEnvironmentVariable;", 1, "the process environment as the fallback of the slot settings of a process that is not a run (a seam a test replaces); the runner reads the settings of the run first"),
    ];

    /// <summary>Every member of <c>Environment</c> the work code spells, with how often in each file (the sites above spell some; <c>Environment.ProcessId</c> names a temp file).</summary>
    private static readonly (string File, int Times, string Reason)[] EnvironmentMembers =
    [
        (Checks, 1, "System.Environment.GetEnvironmentVariable in the site above"),
        (Heavy, 5, "the three sites above: GetFolderPath and SpecialFolder twice each, and GetEnvironmentVariable once"),
        ("src_mcp/src/Server/Work/PendingResolutions.cs", 1, "Environment.ProcessId makes the name of a temporary file; it reads no variable"),
    ];

    private static readonly Regex EnvironmentMember = Re(@"\bEnvironment\s*\.");

    private static readonly Regex SeamAccess = Re(@"\.\s*Environment\b");

    private static readonly Regex SeamCall = Re(@"\bEnvironment\s*\(");

    private static readonly Regex SeamCalledForTheOneName = Re(@"\bEnvironment\s*\(\s*ToolchainResolve\s*\.\s*DetectVariable\s*\)");

    private static readonly Regex SeamAssigned = Re(@"\bEnvironment\s*=\s*");

    private static readonly Regex SeamHandedOn = Re(@"\{\s*Environment\s*=\s*Environment\s*\}");

    private static readonly Regex SettingName = Re("\"(COAI_[A-Z0-9_]+)\"");

    private static readonly Regex TypeDeclaration = Re(@"\b(?:class|record|struct|enum|interface)\s+(?:class\s+|struct\s+)?([A-Z]\w*)");

    private static readonly Regex Serializable = Re(@"\[JsonSerializable\s*\(\s*typeof\s*\(\s*(?:[\w.]*\.)?(\w+)(?:<[^>]*>)?\s*\)");

    private static List<string> SettingsRoad(Corpus corpus)
    {
        var found = new List<string>();
        foreach (var source in corpus.Wide)
        {
            var sanctioned = EnvironmentSites.Where(site => site.File == source.Path).ToList();
            var stripped = sanctioned.Aggregate(source.Code, (text, site) => text.Replace(site.Snippet, string.Empty, StringComparison.Ordinal));
            Add(found, source with { Code = stripped }, EnvironmentRead, "reads (or writes) the process environment itself; the work code takes its settings as a Func<string, string?> (the run's settings)");
            foreach (var site in sanctioned.Where(site => Occurrences(source.Code, site.Snippet) != site.Times))
            {
                found.Add($"{source.Path}: the listed environment read {site.Snippet} is found {Occurrences(source.Code, site.Snippet)} time(s), the list says {site.Times}");
            }

            var members = EnvironmentMember.Count(source.Code);
            var memberAllowed = EnvironmentMembers.Where(entry => entry.File == source.Path).Sum(entry => entry.Times);
            if (members != memberAllowed)
            {
                found.Add($"{source.Path}: spells Environment.<member> {members} time(s), the list allows {memberAllowed}");
            }

            SeamOf(found, source);
        }

        foreach (var site in EnvironmentSites.Where(site => corpus.Wide.All(source => source.Path != site.File)))
        {
            found.Add($"{site.File}: is in the list of environment reads and is not in the work code");
        }

        foreach (var entry in EnvironmentMembers.Where(entry => corpus.Wide.All(source => source.Path != entry.File)))
        {
            found.Add($"{entry.File}: is in the list of Environment members and is not in the work code");
        }

        foreach (var source in corpus.Wide)
        {
            foreach (Match name in SettingName.Matches(source.Text))
            {
                if (!CoaiMcp.Server.RoleJobs.RoleRunEnvironment.Allowed(name.Groups[1].Value))
                {
                    found.Add($"{source.Path}: the setting {name.Groups[1].Value} is not one the detached runner is handed (RoleRunEnvironment.Allowed), so a setting a person made would not reach the run that reads it");
                }
            }
        }

        var workTypes = corpus.Wide.SelectMany(source => TypeDeclaration.Matches(source.Code).Select(match => (Type: match.Groups[1].Value, source.Path))).ToList();
        foreach (Match serialized in Serializable.Matches(corpus.Context.Code.Length > 0 ? corpus.Context.Text : string.Empty))
        {
            if (workTypes.FirstOrDefault(type => type.Type == serialized.Groups[1].Value) is { Type: not null } owner)
            {
                found.Add($"{corpus.Context.Path}: names the type {owner.Type} of {owner.Path}; the work code has a JSON context of its own for each story");
            }
        }

        return found;
    }

    /// <summary>
    /// E5-M16: the seam <c>Environment</c> of the lane's checks reads ONE name. In <c>CandidateChecks</c> it is called once, for <c>ToolchainResolve.DetectVariable</c>, is assigned twice (<c>{ Environment = Environment }</c>, handed to <c>ChecksAtBase</c>) and is reached by a dot once (the allowed
    /// default); in every other work file nothing reaches it by a dot, and a door calls none.
    /// </summary>
    private static void SeamOf(List<string> found, Source source)
    {
        if (source.Path == Checks)
        {
            Count(found, source, SeamCall, 1, "calls the seam Environment");
            Count(found, source, SeamCalledForTheOneName, 1, "calls the seam Environment for ToolchainResolve.DetectVariable (the one name it may read)");
            Count(found, source, SeamAssigned, 2, "assigns Environment");
            Count(found, source, SeamHandedOn, 2, "hands the seam on as { Environment = Environment }");
            Count(found, source, SeamAccess, 1, "reaches Environment by a dot");

            return;
        }

        if (Doors.Contains(source.Path))
        {
            Add(found, source, Re(@"\.\s*Environment\s*\("), "calls an Environment seam");

            return;
        }

        Add(found, source, SeamAccess, "reaches an Environment (the seam of the lane's checks, or the process environment) by a dot");
        Add(found, source, SeamCall, "calls an Environment function");
    }

    private static void Count(List<string> found, Source source, Regex shape, int allowed, string what)
    {
        var count = shape.Count(source.Code);
        if (count != allowed)
        {
            found.Add($"{source.Path}: {what} {count} time(s), the list allows {allowed}");
        }
    }

    // ---------- the scans, on the real code ----------

    [Fact]
    public void D1_TheWorkCodeStartsNoProcess_ButThroughRoleJobServiceStartAsync_CheckBoundary_AndTheHardenedGitDoors()
    {
        var found = ProcessRoad(Real());

        found.Should().BeEmpty("a coder starts only through RoleJobService.StartAsync, a check only through CheckBoundary, git only through CandidateGit, CandidateWorktree and CandidateTreeGit (SPEC section I, rule 1). Found: {0}", string.Join(" | ", found));
    }

    [Fact]
    public void D2_OneFunctionWritesARef_CandidateGitAdvanceAsync_AndNoPushNoForceAndNoOtherUpdateRefIsInTheWorkCode()
    {
        var found = OneWriteOfARef(Real());

        found.Should().BeEmpty("coai writes its own refs with ONE function, each write with the old value, never with a force and never a push (SPEC section I, rule 4). Found: {0}", string.Join(" | ", found));
    }

    [Fact]
    public void D3_TheWorkCodeReadsTheEnvironmentOnlyThroughTheSettingsRoad_EverySettingNameIsOneTheRunnerIsHanded_AndNoWorkTypeIsInTheServersJsonContext()
    {
        var found = SettingsRoad(Real());

        found.Should().BeEmpty("the work code takes its settings from the run, and its types have JSON contexts of their own (SPEC section I, rule 3). Found: {0}", string.Join(" | ", found));
    }

    [Fact]
    public void TheScansStillSeeTheirKnownInstances_SoAReformatCannotTurnThemIntoAPass()
    {
        var corpus = Real();
        var paths = corpus.Paths.ToList();

        paths.Should().Contain(Doors, "the three hardened git doors are read");
        paths.Should().Contain(["src_mcp/src/Server/Work/WorkRunWork.cs", "src_mcp/src/Server/Work/WorkTaskJobs.cs", "src_mcp/src/Server/Work/SelfResolution.cs", "src_mcp/src/Server/Work/Integrator.cs", "src_mcp/src/Server/Work/CandidateChecks.cs", "src_mcp/runners/Slots/SlotBroker.cs", "src_mcp/runners/Slots/SlotDirectory.cs", "src_mcp/core/Work/ResolutionClock.cs", ServerContext], "the work code, the slots and the pure files are read");
        paths.Should().Contain([Heavy, HistoryTree], "the two files of E5 that lie in other folders are read by name (E5-S50)");
        corpus.Work.Count.Should().BeGreaterThan(20, "the work code is more than a handful of files");
        corpus.Wide.Count.Should().BeGreaterThan(corpus.Work.Count + 20, "the pure files of core/Work are read by every scan (E5-M17)");
        foreach (var door in Doors)
        {
            GitRequest.Count(corpus.Work.Single(source => source.Path == door).Text).Should().Be(1, $"{door} makes its one ProcessRequest for git, and the scan sees it");
        }

        corpus.Work.Single(source => source.Path == "src_mcp/src/Server/Work/WorkTaskJobs.cs").Code.Should().Contain("service.StartWithIdAsync(", "a coder is started through the one RoleJobService (StartWithIdAsync is StartAsync with the id the run wrote down first)");
        corpus.Work.Single(source => source.Path == "src_mcp/src/Server/Work/SelfResolution.cs").Code.Should().Contain("service.StartAsync(", "a resolver is started through the one RoleJobService");
        corpus.Work.Single(source => source.Path == "src_mcp/src/Server/Work/WorkRunWork.cs").Code.Should().Contain("new CheckBoundary(", "the lane's checks run over a CheckBoundary");
        corpus.Work.Single(source => source.Path == Checks).Code.Should().Contain("new CandidateTreeGit(", "a command in a candidate's tree goes through CandidateTreeGit");
        corpus.Work.Single(source => source.Path == Door1).Text.Should().Contain("\"update-ref\"", "the one write of a ref is where the scan looks for it");
        corpus.Context.Code.Should().Contain("JsonSerializable", "the server's JSON context is read, and it has types");
        corpus.Callers.Should().BeEmpty("no production file outside the work code calls AdvanceAsync today (a caller there would be listed by the scan and fail it)");
        new[] { "WorkJsonContext", "ResolutionJsonContext", "IntegrationJsonContext", "SlotJsonContext" }.Should().OnlyContain(name => corpus.Work.Any(source => TypeDeclaration.Matches(source.Code).Any(match => match.Groups[1].Value == name)), "each story has its own JSON context file");
        StartTypes.Value.Should().Contain(["CheckBoundary", "CheckRunner", "KeyVault", "ClaudeConsultant", "UnitControl"], "the types that start a process are found in the production code, not listed here");
        GitHistoryMembers.Value.Should().Contain(["TreeOfAsync", "FileAtAsync", "RootAndHeadAsync", "InCoderTreeAsync", "PathStatusAsync", "FolderStatusAsync"], "the members of GitHistory are found in its two files");
    }

    // ---------- the companions: a planted violation in a temporary copy is found ----------

    /// <summary>A copy of the corpus's files in a temp folder, a change to it, and the scan run over the copy.</summary>
    private static List<string> OverACopy(Func<Corpus, List<string>> scan, Action<string> plant)
    {
        using var temp = TempDir.For("coai-work-scan-");
        var real = Real();
        foreach (var path in real.Paths)
        {
            var target = Path.Combine(temp.Path, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(ProductionSources.RepositoryRoot(), path.Replace('/', Path.DirectorySeparatorChar)), target);
        }

        scan(Load(temp.Path, real.Paths)).Should().BeEmpty("CONTROL: the copy is the real code, and the real code passes the scan");
        plant(temp.Path);

        return scan(Load(temp.Path, Directory.EnumerateFiles(temp.Path, "*.cs", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(temp.Path, file).Replace(Path.DirectorySeparatorChar, '/'))));
    }

    private static void Append(string root, string path, string text) =>
        File.AppendAllText(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)), text);

    private static void Plant(string root, string path, string text)
    {
        var target = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, text);
    }

    private static void ReplaceIn(string root, string path, string from, string to)
    {
        var target = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        var text = File.ReadAllText(target);
        text.Should().Contain(from, $"CONTROL: the text to change is in {path}");
        File.WriteAllText(target, text.Replace(from, to, StringComparison.Ordinal));
    }

    [Fact]
    public void D1_Companion_TheProcessScan_FindsAPlantedStart_AcrossLines_InANewFile_AndInAnOldOne()
    {
        OverACopy(ProcessRoad, root => Plant(root, "src_mcp/src/Server/Work/Planted.cs", "namespace X;\nclass P { void Go() { var p = System.Diagnostics.Process\n    .Start(\n        new System.Diagnostics.ProcessStartInfo(\"x\")); } }\n"))
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("starts a process by itself"));

        OverACopy(ProcessRoad, root => Plant(root, "src_mcp/src/Server/Work/Planted.cs", "namespace X;\nclass P { async Task Go(IProcessLauncher launcher) { await launcher\n   .RunAsync(\n new ProcessRequest(\n \"sh\",\n [\"-c\", \"x\"], \"/\"), default); } }\n"))
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("names ProcessRequest outside the three hardened git doors")).And.Contain(line => line.Contains("Planted.cs") && line.Contains("calls a launcher"));

        OverACopy(ProcessRoad, root => Plant(root, "src_mcp/runners/Slots/Planted.cs", "namespace X;\nclass P { string[] A = [\"systemd-run\", \"--user\"]; }\n"))
            .Should().Contain(line => line.Contains("Slots/Planted.cs") && line.Contains("names a program or a unit manager"));

        OverACopy(ProcessRoad, root => Append(root, "src_mcp/src/Server/Work/Integrator.cs", "\nclass Sneaky { object A = new CoderBoundary(null!, null!); }\n"))
            .Should().Contain(line => line.Contains("Integrator.cs") && line.Contains("names CoderBoundary"));

        OverACopy(ProcessRoad, root => Append(root, "src_mcp/src/Server/Work/Integrator.cs", "\nclass Sneaky { object A = new ProcessLauncher(); }\n"))
            .Should().Contain(line => line.Contains("Integrator.cs") && line.Contains("ProcessLauncher"));
    }

    [Fact]
    public void D1_Companion_TheDoorsScan_FindsADoorWithASecondRequest_ADoorThatIsNotGit_AndOneWithNoHardenedArgv()
    {
        OverACopy(ProcessRoad, root => Append(root, "src_mcp/runners/Worktrees/CandidateGit.cs", "\nclass Sneaky { void Go(IProcessLauncher launcher) { launcher.RunAsync(new ProcessRequest(\"git\", CoderGit.Argv([\"status\"]), \"/\"), default); } }\n"))
            .Should().Contain(line => line.Contains("CandidateGit.cs") && line.Contains("a door has exactly one"));

        OverACopy(ProcessRoad, root => ReplaceIn(root, "src_mcp/runners/Worktrees/CandidateTreeGit.cs", "new ProcessRequest(\"git\"", "new ProcessRequest(\"hg\""))
            .Should().Contain(line => line.Contains("CandidateTreeGit.cs") && line.Contains("a door has exactly one"));

        OverACopy(ProcessRoad, root => ReplaceIn(root, "src_mcp/runners/Worktrees/CandidateTreeGit.cs", "[.. Flags, .. CoderGit.Argv(full)]", "[.. Flags, .. full]"))
            .Should().Contain(line => line.Contains("CandidateTreeGit.cs") && line.Contains("without CoderGit.Argv"));
    }

    [Fact]
    public void D2_Companion_TheRefScan_FindsASecondUpdateRef_APush_AForceFlag_AForceTrue_AndACallerOfTheAdvance()
    {
        OverACopy(OneWriteOfARef, root => Plant(root, "src_mcp/src/Server/Work/Planted.cs", "namespace X;\nclass P { string[] A = [\"update-ref\", \"refs/heads/work/x\", \"abc\"]; }\n"))
            .Should().Contain(line => line.Contains("is spelled in 2 string(s)")).And.Contain(line => line.Contains("Planted.cs") && line.Contains("not inside CandidateGit.AdvanceAsync"));

        OverACopy(OneWriteOfARef, root => Append(root, "src_mcp/runners/Worktrees/CandidateGit.cs", "\npublic sealed class Sneaky\n{\n    public async Task<int> OtherAsync()\n    {\n        var x = new[] { \"update-ref\", \"refs/heads/work/x\" };\n        return x.Length;\n    }\n}\n"))
            .Should().Contain(line => line.Contains("CandidateGit.cs") && line.Contains("inside OtherAsync"));

        OverACopy(OneWriteOfARef, root => Plant(root, "src_mcp/src/Server/Work/Planted.cs", "namespace X;\nclass P { string[] A = [\"push\", \"origin\", \"x\"]; string[] B = [\"push\",\n \"--force\"]; }\n"))
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("spells \"push\"")).And.Contain(line => line.Contains("Planted.cs") && line.Contains("spells \"--force\""));

        OverACopy(OneWriteOfARef, root => Plant(root, "src_mcp/src/Server/Work/Planted.cs", "namespace X;\nclass P { async Task Go(CandidateGit git) { await git\n  .AdvanceAsync(\"/r\", \"refs/heads/work/x\", \"a\", \"b\",\n force: true); } }\n"))
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("force: true")).And.Contain(line => line.Contains("Planted.cs") && line.Contains("calls AdvanceAsync"));

        OverACopy(OneWriteOfARef, root => Plant(root, "src_mcp/src/Server/RoleJobs/PlantedCaller.cs", "namespace X;\nclass P { async Task Go(CandidateGit git) { await git.AdvanceAsync(\"/r\", \"refs/heads/work/x\", \"a\", \"b\"); } }\n"))
            .Should().Contain(line => line.Contains("PlantedCaller.cs") && line.Contains("calls AdvanceAsync"));
    }

    [Fact]
    public void D3_Companion_TheSettingsScan_FindsAnEnvironmentRead_ASettingTheRunnerIsNotHanded_AndAWorkTypeInTheServersContext()
    {
        OverACopy(SettingsRoad, root => Plant(root, "src_mcp/core/Work/Planted.cs", "namespace X;\nclass P { string A() => System.Environment\n   .GetEnvironmentVariable(\"HOME\") ?? string.Empty; }\n"))
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("reads (or writes) the process environment"));

        OverACopy(SettingsRoad, root => Plant(root, "src_mcp/runners/Slots/Planted.cs", "namespace X;\nclass P { string A = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile); }\n"))
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("reads (or writes) the process environment"));

        OverACopy(SettingsRoad, root => Plant(root, "src_mcp/src/Server/Work/Planted.cs", "namespace X;\nclass P { const string Key = \"COAI_SOMETHING_NEW\"; }\n"))
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("COAI_SOMETHING_NEW") && line.Contains("not one the detached runner is handed"));

        OverACopy(SettingsRoad, root => ReplaceIn(root, ServerContext, "[JsonSerializable(typeof(PersistedSession))]", "[JsonSerializable(typeof(PersistedSession))]\n[JsonSerializable(typeof(CoaiMcp.Server.Work.WorkRunRecord))]"))
            .Should().Contain(line => line.Contains("ServerJsonContext.cs") && line.Contains("WorkRunRecord"));

        OverACopy(SettingsRoad, root => ReplaceIn(root, "src_mcp/src/Server/Work/CandidateChecks.cs", "System.Environment.GetEnvironmentVariable(name)", "null"))
            .Should().Contain(line => line.Contains("CandidateChecks.cs") && line.Contains("is found 0 time(s)"));
    }
}
