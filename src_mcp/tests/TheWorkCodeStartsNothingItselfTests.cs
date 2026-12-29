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

    /// <summary>The word <c>Process</c> (an alias, a <c>using static</c> and a target-typed <c>new()</c> all need it or <c>StartInfo</c>) and the types around it. None is in the work code: 0 today.</summary>
    private static readonly Regex Starts = Re(@"\bProcessStartInfo\b|\bStartInfo\b|\bProcess\b");

    private static readonly Regex EntryPoint = Re(@"EntryPoint\s*=\s*""(\w+)""");

    private static int Calls(string code, string method) => Re($@"\.\s*{method}\s*\(").Count(code);

    private static void Add(List<string> found, Source source, Regex shape, string why)
    {
        foreach (Match match in shape.Matches(source.Code))
        {
            found.Add($"{source.Path}: {why} (`{Short(match.Value)}`)");
        }
    }

    private static string Short(string text) => text.Length > 60 ? text[..60] + "…" : text;

    // ---------- rule 4: one function writes a ref ----------

    /// <summary>The verbs and flags of git that move or make a ref, or force one — and a few more (E5-S51). A string literal that is exactly one of them is a find wherever it stands: a list element, a constant, a call argument.</summary>
    internal const string RefWords = "push|fetch|pull|branch|tag|reset|checkout|switch|commit|merge|rebase|cherry-pick|revert|stash|am|replace|fast-import|pack-refs|symbolic-ref|--force|--force-with-lease|--force-if-includes|-f|--mirror|-B|-b|-D|-d|--delete|--prune|--orphan|send-pack|notes|remote|reflog|bisect|filter-branch";

    private const string ClaimFile = "src_mcp/src/Server/Work/BranchClaim.cs";

    private static int Occurrences(string text, string snippet) => ProductionSources.Occurrences(text, snippet);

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

    [Fact]
    public void D3_TheWorkCodeReadsTheEnvironmentOnlyThroughTheSettingsRoad_EverySettingNameIsOneTheRunnerIsHanded_AndNoWorkTypeIsInTheServersJsonContext()
    {
        var found = SettingsRoad(Real());

        found.Should().BeEmpty("the work code takes its settings from the run, and its types have JSON contexts of their own (SPEC section I, rule 3). Found: {0}", string.Join(" | ", found));
    }

    private static void Append(string root, string path, string text) =>
        File.AppendAllText(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)), text);

    private static void Plant(string root, string path, string text)
    {
        var target = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, text);
    }
}
