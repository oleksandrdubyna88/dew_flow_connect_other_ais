using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s6 t2 (<c>v2/epoch-3/e5-work-scheduler/stories/s6-proof/tasks/t2-one-road-scans/task.yaml</c>; SPEC section I, rules 1, 3 and 4): the work code starts NOTHING by itself, writes a ref in ONE place, reads the environment
/// only through the settings road, and puts none of its types into the server's JSON context. Each rule is a scan over the source, and each scan has a companion that PLANTS a violation in a temporary copy of the files it read and sees
/// the scan go red — so a reformat of the code, or a scan that matches nothing, cannot turn a rule into a pass.
/// </summary>
/// <remarks>
/// <para><b>The work code</b> is <c>src_mcp/src/Server/Work</c>, <c>src_mcp/runners/Slots</c> and the candidate files of <c>src_mcp/runners/Worktrees</c> (<c>Candidate*.cs</c>); the settings and the types are judged over those and
/// <c>src_mcp/core/Work</c>. Comments and string contents are removed before a CODE shape is searched, the lines are joined on one (<see cref="ProductionSources"/>), so a wrapped call is found; a NAME that is a literal (<c>"update-ref"</c>)
/// is searched in the other view, the one that keeps strings. The style is that of <see cref="TheLinkResolverIsOneRoadTests"/>: a site that is allowed is listed with its reason, a stale entry fails too.</para>
/// <para><b>Rule 1, one road for a process.</b> A coder starts through <c>RoleJobService.StartAsync</c> or its twin <c>StartWithIdAsync</c> (the start of <c>start_role</c>, with the id a run wrote down first: its runner, its unit, its boundary), a round of checks through <c>CheckBoundary</c>, and git
/// through the hardened doors: <c>CandidateGit</c> (the object store of the main repository), <c>CandidateWorktree</c> (the tree is made and removed) and <c>CandidateTreeGit</c> (a command inside a candidate tree; the same flags and
/// environment as <c>GitHistory.InCoderTreeAsync</c> and the attribute source switched off). The scan finds no <c>Process.Start</c>, no <c>ProcessStartInfo</c>, no <c>new ProcessRequest(</c> outside those three files and none whose first
/// argument is not <c>"git"</c> or whose argument list lacks <c>CoderGit.Argv(</c>, no call of a launcher outside them, no name of a program that is not git, and none of the types that start a role's own child (the coder's unit, the
/// runner, the model launcher).</para>
/// <para><b>Rule 4, one function writes a ref.</b> <c>git update-ref</c> is spelled once, inside <c>CandidateGit.AdvanceAsync</c>; no other verb of git that moves or makes a ref, and no force flag, is spelled in the work code but where a
/// listed site says why it writes none (<c>worktree remove --force</c>, a read-only <c>symbolic-ref</c>, the attribute NAME <c>merge</c> of <c>check-attr</c>); no call passes <c>force: true</c>; and the callers of
/// <c>AdvanceAsync</c> are the lane's two writes, each inside the fence, and the branch the start makes.</para>
/// <para><b>Rule 3 and the settings road.</b> The work code asks for no variable of the environment itself: it takes a <c>Func&lt;string, string?&gt;</c> (the run's settings). One site is listed, and why. Every name of a setting that the work
/// code spells is one the detached runner is handed (<c>RoleRunEnvironment.Allowed</c>), so a setting a person made reaches the run that reads it. The server's JSON context names no type of the work code: each story has its own context file.</para>
/// </remarks>
public sealed class TheWorkCodeStartsNothingItselfTests
{
    private const string Door1 = "src_mcp/runners/Worktrees/CandidateGit.cs";
    private const string Door2 = "src_mcp/runners/Worktrees/CandidateWorktree.cs";
    private const string Door3 = "src_mcp/runners/Worktrees/CandidateTreeGit.cs";
    private const string ServerContext = "src_mcp/src/Server/ServerJsonContext.cs";

    private static readonly string[] Doors = [Door1, Door2, Door3];

    /// <summary>The files of the work code whose process starts and ref writes are judged: a folder (every file directly in it) or one pattern of a folder.</summary>
    private static readonly string[] WorkFolders = ["src_mcp/src/Server/Work/", "src_mcp/runners/Slots/"];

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
        WorkFolders.Any(folder => IsDirectlyIn(path, folder)) || (IsDirectlyIn(path, CandidateFolder) && path[CandidateFolder.Length..].StartsWith("Candidate", StringComparison.Ordinal));

    private static bool IsDirectlyIn(string path, string folder) =>
        path.StartsWith(folder, StringComparison.Ordinal) && path.EndsWith(".cs", StringComparison.Ordinal) && !path[folder.Length..].Contains('/', StringComparison.Ordinal);

    private static bool IsWide(string path) => IsWork(path) || IsDirectlyIn(path, PureFolder);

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
        var callers = ProductionSources.FilesMentioning(".AdvanceAsync(").Keys.Where(path => !IsWork(path));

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
    };

    /// <summary>The types that start a role's own child; the work code names none of them, because a coder or a resolver starts only through <c>RoleJobService.StartAsync</c>.</summary>
    private static readonly string[] OtherRoads = ["CoderWork", "CoderBoundary", "CoderUnit", "CoderTurns", "RoleRunner", "RoleModelLauncher", "RoleFailover", "DetachedLauncher", "BoundaryUnit"];

    /// <summary>Names of a program or a unit manager that a string literal of the work code never is.</summary>
    private static readonly Regex ProgramLiteral = Re("\"(?:systemd-run|systemctl|bwrap|setsid|sh|bash|dash|zsh|dotnet|claude|codex|agy|gemini)\"");

    private static readonly Regex Starts = Re(@"\bProcessStartInfo\b|\bProcess\s*\.\s*Start\s*\(|\bnew\s+Process\s*\(|\bProcess\s*\.\s*Start\b");

    private static readonly Regex LauncherCall = Re(@"\b(?:launcher|Launcher|_launcher)\s*\.\s*(?:RunAsync|StartAsync|Start|Run)\s*\(");

    private static readonly Regex AnyRequest = Re(@"\bnew\s+ProcessRequest\s*\(");

    private static readonly Regex GitRequest = Re(@"\bnew\s+ProcessRequest\s*\(\s*""git""\s*,");

    private static List<string> ProcessRoad(Corpus corpus)
    {
        var found = new List<string>();
        foreach (var source in corpus.Work)
        {
            Add(found, source, Starts, "starts a process by itself (Process.Start or ProcessStartInfo): a role starts only through RoleJobService.StartAsync, a check through CheckBoundary, git through the hardened doors");
            Add(found, source with { Code = source.Text }, ProgramLiteral, "names a program or a unit manager as a string: the work code starts no program itself");
            foreach (var name in OtherRoads.Where(name => Re($@"(?<!RoleStopWords\s*\.\s*)\b{name}\b").IsMatch(source.Code)))
            {
                found.Add($"{source.Path}: names {name}, a road below RoleJobService.StartAsync");
            }

            if (Doors.Contains(source.Path))
            {
                RequestsOfADoor(found, source);
            }
            else
            {
                Add(found, source, AnyRequest, "makes a ProcessRequest outside the three hardened git doors");
                Add(found, source, LauncherCall, "calls a launcher outside the three hardened git doors");
            }

            var made = Re(@"\bnew\s+ProcessLauncher\s*\(").Count(source.Code);
            var allowed = LaunchersMade.TryGetValue(source.Path, out var entry) ? entry.Count : 0;
            if (made != allowed)
            {
                found.Add($"{source.Path}: makes {made} ProcessLauncher(s), the list allows {allowed}");
            }

            if (Re(@"\bCheckRunner\b").IsMatch(source.Code) && source.Path != "src_mcp/src/Server/Work/CandidateChecks.cs")
            {
                found.Add($"{source.Path}: names CheckRunner, which only the lane's checks (CandidateChecks, over a CheckBoundary) may");
            }
        }

        foreach (var stale in LaunchersMade.Keys.Where(path => corpus.Work.All(source => source.Path != path)))
        {
            found.Add($"{stale}: is in the list of launcher makers and is not in the work code any more");
        }

        return found;
    }

    /// <summary>A door: every ProcessRequest of it runs git, and its argument list holds the hardened argv (<c>CoderGit.Argv(</c>), which no hook, no pager and no prompt gets through.</summary>
    private static void RequestsOfADoor(List<string> found, Source door)
    {
        var all = AnyRequest.Count(door.Code);
        var git = GitRequest.Count(door.Text);
        if (all != 1 || git != 1)
        {
            found.Add($"{door.Path}: has {all} ProcessRequest(s), {git} of them for \"git\"; a door has exactly one, and it is git");
        }

        foreach (Match match in AnyRequest.Matches(door.Code))
        {
            var arguments = door.Code[match.Index..(ClosingParen(door.Code, match.Index + match.Length - 1) + 1)];
            if (!arguments.Contains("CoderGit.Argv(", StringComparison.Ordinal))
            {
                found.Add($"{door.Path}: a ProcessRequest of the door is made without CoderGit.Argv(...), the hardened argument list");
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

    /// <summary>The verbs and flags of git that move or make a ref, or force one, as a whole string literal that is an element of a list (an argument list), not a name written to a JSON answer (<c>WriteString("branch", ...)</c>).</summary>
    private static readonly Regex RefWriters = Re(@"(?<=[\[,]\s*)""(?:push|fetch|pull|branch|tag|reset|checkout|switch|commit|merge|rebase|cherry-pick|revert|stash|am|replace|fast-import|pack-refs|symbolic-ref|--force|--force-with-lease|-f|--mirror|-B|-b|-D|-d|--delete)""(?=\s*[,\]])");

    /// <summary>The places of the work code where one of those words is spelled and writes no ref, each with the snippet that shows it and how often.</summary>
    private static readonly (string File, string Snippet, int Times, string Reason)[] NoRefWritten =
    [
        (Door2, "[\"worktree\", \"remove\", \"--force\", path]", 1, "removes a candidate's tree and its record in .git/worktrees; no ref is written"),
        (Door1, "[\"symbolic-ref\", \"--quiet\", refName]", 1, "READS: with --quiet and no value it only asks whether the ref is symbolic (the exit code), which the advance refuses"),
        (Door1, "\"--stdin\", \"merge\"]", 2, "\"merge\" is the NAME of an attribute that check-attr is asked about, not a verb"),
    ];

    private static readonly Regex Force = Re(@"\bforce\s*:\s*true\b");

    private static readonly Regex Declaration = Re(@"\b(?:public|private|internal|protected)\s+(?:static\s+|async\s+|sealed\s+|override\s+|virtual\s+|partial\s+)*[\w<>\[\],.?\s()]+?\s(\w+)\s*\(");

    private static List<string> OneWriteOfARef(Corpus corpus)
    {
        var found = new List<string>();
        var updates = corpus.Work.SelectMany(source => Re("\"update-ref\"").Matches(source.Text).Select(match => (source, match.Index))).ToList();
        if (updates.Count != 1)
        {
            found.Add($"\"update-ref\" is spelled {updates.Count} time(s) in the work code ({string.Join(", ", updates.Select(site => site.source.Path))}); it is spelled once, in CandidateGit.AdvanceAsync");
        }

        foreach (var (source, index) in updates)
        {
            var owner = Declaration.Matches(source.Text[..index]).LastOrDefault()?.Groups[1].Value ?? "(none)";
            if (source.Path != Door1 || owner != "AdvanceAsync")
            {
                found.Add($"{source.Path}: \"update-ref\" is spelled inside {owner}, not inside CandidateGit.AdvanceAsync");
            }
        }

        foreach (var source in corpus.Work)
        {
            var sanctioned = NoRefWritten.Where(site => site.File == source.Path).ToList();
            var stripped = sanctioned.Aggregate(source.Text, (text, site) => text.Replace(site.Snippet, string.Empty, StringComparison.Ordinal));
            foreach (Match match in RefWriters.Matches(stripped))
            {
                found.Add($"{source.Path}: spells {match.Value}, a verb or flag of git that moves, makes or forces a ref; the only write is CandidateGit.AdvanceAsync, and a place that writes none is listed with its reason");
            }

            foreach (var site in sanctioned.Where(site => Occurrences(source.Text, site.Snippet) != site.Times))
            {
                found.Add($"{source.Path}: the listed site {site.Snippet} is found {Occurrences(source.Text, site.Snippet)} time(s), the list says {site.Times}");
            }

            Add(found, source, Force, "passes force: true to something; a ref is never written with a force");
        }

        foreach (var site in NoRefWritten.Where(site => corpus.Work.All(source => source.Path != site.File)))
        {
            found.Add($"{site.File}: is in the list of places that write no ref and is not in the work code");
        }

        found.AddRange(CallersOfTheAdvance(corpus));

        return found;
    }

    private static int Occurrences(string text, string snippet) => ProductionSources.Occurrences(text, snippet);

    /// <summary>The callers of <c>AdvanceAsync</c>: the lane's two writes (each inside <c>fence.WriteAsync(</c>, so a run that was taken over writes nothing) and the branch the start makes (no run exists yet, so no fence).</summary>
    private static IEnumerable<string> CallersOfTheAdvance(Corpus corpus)
    {
        var calls = corpus.Work.Concat(corpus.Callers).Select(source => (source, count: Occurrences(source.Code, ".AdvanceAsync("))).Where(call => call.count > 0).ToList();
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

    /// <summary>The sites that read the environment on purpose, with the snippet and the reason.</summary>
    private static readonly (string File, string Snippet, string Reason)[] EnvironmentSites =
    [
        ("src_mcp/src/Server/Work/CandidateChecks.cs", "System.Environment.GetEnvironmentVariable(name)",
            "the default of the seam `Environment` of the lane's checks, read for ONE name (COAI_TOOLCHAIN_DETECT), exactly as ChecksAtBase's own default is for a coder job's checks; the lane's settings (the run's, with the data folder's file under them) are the other argument of the class"),
    ];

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
            foreach (var site in sanctioned.Where(site => !source.Code.Contains(site.Snippet, StringComparison.Ordinal)))
            {
                found.Add($"{source.Path}: the listed environment read {site.Snippet} is not there any more");
            }
        }

        foreach (var site in EnvironmentSites.Where(site => corpus.Wide.All(source => source.Path != site.File)))
        {
            found.Add($"{site.File}: is in the list of environment reads and is not in the work code");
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
        paths.Should().Contain(["src_mcp/src/Server/Work/WorkRunWork.cs", "src_mcp/src/Server/Work/WorkTaskJobs.cs", "src_mcp/src/Server/Work/SelfResolution.cs", "src_mcp/src/Server/Work/Integrator.cs", "src_mcp/src/Server/Work/CandidateChecks.cs", "src_mcp/runners/Slots/SlotBroker.cs", "src_mcp/runners/Slots/SlotDirectory.cs", "src_mcp/core/Work/ResolutionClock.cs", ServerContext]);
        corpus.Work.Count.Should().BeGreaterThan(20, "the work code is more than a handful of files");
        foreach (var door in Doors)
        {
            GitRequest.Count(corpus.Work.Single(source => source.Path == door).Text).Should().Be(1, $"{door} makes its one ProcessRequest for git, and the scan sees it");
        }

        corpus.Work.Single(source => source.Path == "src_mcp/src/Server/Work/WorkTaskJobs.cs").Code.Should().Contain("service.StartWithIdAsync(", "a coder is started through the one RoleJobService (StartWithIdAsync is StartAsync with the id the run wrote down first)");
        corpus.Work.Single(source => source.Path == "src_mcp/src/Server/Work/SelfResolution.cs").Code.Should().Contain("service.StartAsync(", "a resolver is started through the one RoleJobService");
        corpus.Work.Single(source => source.Path == "src_mcp/src/Server/Work/WorkRunWork.cs").Code.Should().Contain("new CheckBoundary(", "the lane's checks run over a CheckBoundary");
        corpus.Work.Single(source => source.Path == "src_mcp/src/Server/Work/CandidateChecks.cs").Code.Should().Contain("new CandidateTreeGit(", "a command in a candidate's tree goes through CandidateTreeGit");
        corpus.Work.Single(source => source.Path == Door1).Text.Should().Contain("\"update-ref\"", "the one write of a ref is where the scan looks for it");
        corpus.Context.Code.Should().Contain("JsonSerializable", "the server's JSON context is read, and it has types");
        corpus.Callers.Should().BeEmpty("no production file outside the work code calls AdvanceAsync today (a caller there would be listed by the scan and fail it)");
        new[] { "WorkJsonContext", "ResolutionJsonContext", "IntegrationJsonContext", "SlotJsonContext" }.Should().OnlyContain(name => corpus.Work.Any(source => TypeDeclaration.Matches(source.Code).Any(match => match.Groups[1].Value == name)), "each story has its own JSON context file");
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
            .Should().Contain(line => line.Contains("Planted.cs") && line.Contains("ProcessRequest outside the three hardened git doors")).And.Contain(line => line.Contains("Planted.cs") && line.Contains("calls a launcher"));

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
            .Should().Contain(line => line.Contains("is spelled 2 time(s)")).And.Contain(line => line.Contains("Planted.cs") && line.Contains("not inside CandidateGit.AdvanceAsync"));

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
            .Should().Contain(line => line.Contains("CandidateChecks.cs") && line.Contains("is not there any more"));
    }
}
