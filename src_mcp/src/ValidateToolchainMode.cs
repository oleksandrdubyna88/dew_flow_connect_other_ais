using System.Globalization;
using System.Text.Json;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Roles;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;

namespace CoaiMcp;

/// <summary>
/// <c>coai-mcp --validate-toolchain &lt;repo&gt; [--base &lt;sha&gt;] [--head &lt;sha&gt;]</c> — the checks a coder job would run in a repository, decided and printed as ONE JSON object (epoch 3 E4 s7 t1): where they come from (<c>file</c>, <c>file+defaults</c>, <c>detected</c>), each project with
/// the facts its detector read, every step with its argv, working folder and network state, and the notes — or the state <c>not_configured</c> / <c>toolchain_refused</c> with its sentences. It is the person's way to see, before a job, what E4's detection makes of a repository.
/// </summary>
/// <remarks>
/// <para><b>One resolver.</b> It runs the code a job's checks run: <see cref="ChecksAtBase.ResolveCommitsAsync"/> reads the toolchain file and the manifests of the two commits from the OBJECTS of the repository through the hardened git reads and decides with <see cref="ToolchainResolve"/>; <see cref="StepPlan"/> turns the answer
/// into steps. <b>It starts no step, reads no file of the working tree and writes nothing:</b> the only processes it starts are read-only <c>git</c> questions (<c>rev-parse</c>, <c>cat-file -e</c>, <c>ls-tree</c>, <c>show</c>, <c>diff-tree</c>), it never opens the data directory, and it takes no lock.</para>
/// <para><b>The commits.</b> <c>--head</c> is a commit id of forty hex characters, default the repository's <c>HEAD</c>; <c>--base</c> the same, default the head — the repository as it stands, with nothing a job could have changed. Two different commits give what a job that began at the base and ended at the head would run, with the
/// head's file deciding and the difference reported (SPEC section A1, A4).</para>
/// <para><b>Exit codes — never 64</b> (this binary KNOWS the mode): <b>0</b> a resolved toolchain; <b>1</b> <c>not_configured</c> or <c>toolchain_refused</c> (the answer says which, and why); <b>65</b> the arguments are wrong, the folder is not a repository, or a commit is not in it; <b>74</b> git could not be started or did not answer.
/// stdout holds the JSON and nothing else; a sentence about a refused request goes to stderr.</para>
/// </remarks>
internal static class ValidateToolchainMode
{
    internal const string Usage = "--validate-toolchain takes a repository folder and, optionally, --base <sha> and --head <sha> (forty hex characters each): coai-mcp --validate-toolchain <repo> [--base <sha>] [--head <sha>]";

    /// <summary>What <see cref="EvaluateAsync"/> decided: the exit code, the answer when there is one, and the sentence when the request was refused.</summary>
    internal readonly record struct Outcome(int Code, string Json, string Refusal);

    /// <summary>The number <c>{jobs}</c> becomes in a shown argv: a heavy job alone (server.md section 9).</summary>
    private const int ShownJobs = 4;

    internal static async Task<int> RunAsync(string[] args, Func<string, string?> env, string workingDirectory, TextWriter output, Action<string> note, CancellationToken ct = default) =>
        await RunAsync(args, env, workingDirectory, new ProcessLauncher(), output, note, ct);

    internal static async Task<int> RunAsync(string[] args, Func<string, string?> env, string workingDirectory, IProcessLauncher launcher, TextWriter output, Action<string> note, CancellationToken ct = default)
    {
        if (!TryParse(args, out var repository, out var baseSha, out var headSha))
        {
            note(Usage);

            return 65; // EX_DATAERR — this binary HAS the mode and is refusing the request
        }

        var shown = Spelled(repository);
        var outcome = await EvaluateAsync(launcher, env, Path.GetFullPath(shown, workingDirectory), shown, baseSha, headSha, ct);
        if (outcome.Refusal.Length > 0)
        {
            note($"--validate-toolchain: {outcome.Refusal}");

            return outcome.Code;
        }

        output.WriteLine(outcome.Json);

        return outcome.Code;
    }

    /// <summary>The folder as the answer names it: one spelling, <c>/</c> for <c>\</c>, no trailing separator.</summary>
    internal static string Spelled(string folder) => folder.Trim().Replace('\\', '/').TrimEnd('/') is { Length: > 0 } text ? text : "/";

    private static bool TryParse(string[] args, out string repository, out string? baseSha, out string? headSha)
    {
        repository = string.Empty;
        baseSha = null;
        headSha = null;
        var rest = args.Skip(1).ToList();
        if (rest.Count == 0 || rest[0].StartsWith("--", StringComparison.Ordinal) || rest[0].Trim().Length == 0)
        {
            return false;
        }

        repository = rest[0];
        for (var at = 1; at < rest.Count; at += 2)
        {
            if (at + 1 >= rest.Count || rest[at + 1].StartsWith("--", StringComparison.Ordinal))
            {
                return false;
            }

            switch (rest[at])
            {
                case "--base" when baseSha is null:
                    baseSha = rest[at + 1];
                    break;
                case "--head" when headSha is null:
                    headSha = rest[at + 1];
                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    /// <summary>Resolves the checks of <paramref name="folder"/> (an absolute path) between the two commits and builds the answer. Never throws for a repository that is wrong or a commit that is missing.</summary>
    internal static async Task<Outcome> EvaluateAsync(IProcessLauncher launcher, Func<string, string?> env, string folder, string shown, string? baseSha, string? headSha, CancellationToken ct = default)
    {
        if (!Directory.Exists(folder))
        {
            return new Outcome(65, string.Empty, $"{PathSpelling.Bare(shown)} is not a folder");
        }

        var git = new GitHistory(launcher).ForChecks();
        var isRepository = await git.IsRepositoryAsync(folder, ct);
        if (!isRepository.Ran)
        {
            return new Outcome(74, string.Empty, "git did not answer, so nothing was resolved");
        }

        if (!isRepository.Ok)
        {
            return new Outcome(65, string.Empty, $"{PathSpelling.Bare(shown)} is not a git repository");
        }

        var head = headSha;
        if (head is null)
        {
            var rooted = await git.RootAndHeadAsync(folder, ct);
            if (!rooted.Ran)
            {
                return new Outcome(74, string.Empty, "git did not answer, so nothing was resolved");
            }

            head = rooted.Ok && rooted.Lines.Count >= 2 ? rooted.Lines[1].Trim() : string.Empty;
            if (!GitHistory.IsCommitish(head))
            {
                return new Outcome(65, string.Empty, $"{PathSpelling.Bare(shown)} has no commit at HEAD; name one with --head");
            }
        }

        var baseCommit = baseSha ?? head;
        foreach (var (name, sha) in new[] { ("--base", baseCommit), ("--head", head) })
        {
            if (!GitHistory.IsCommitish(sha))
            {
                return new Outcome(65, string.Empty, $"{name} is not a commit id: it takes forty hex characters");
            }

            var has = await git.HasCommitAsync(folder, sha, ct);
            if (!has.Ran)
            {
                return new Outcome(74, string.Empty, "git did not answer, so nothing was resolved");
            }

            if (!has.Ok)
            {
                return new Outcome(65, string.Empty, $"{name} {sha} is not a commit of {PathSpelling.Bare(shown)}");
            }
        }

        var read = await new ChecksAtBase(git, new CheckRunner(launcher)) { Environment = env }.ResolveCommitsAsync(folder, baseCommit, head, ct);

        return read.Resolution switch
        {
            ToolchainResolution.Resolved resolved => new Outcome(0, Json(shown, baseCommit, head, read, "resolved", resolved.Toolchain, [], env), string.Empty),
            ToolchainResolution.NotConfigured nothing => new Outcome(1, Json(shown, baseCommit, head, read, "not_configured", null, [nothing.Note], env), string.Empty),
            ToolchainResolution.Refused refused => new Outcome(1, Json(shown, baseCommit, head, read, "toolchain_refused", null, [refused.Sentence], env), string.Empty),
            _ => new Outcome(74, string.Empty, "the toolchain was not resolved"),
        };
    }

    private static string Json(string shown, string baseSha, string headSha, ChecksAtBase.AtCommits read, string state, ResolvedToolchain? toolchain, IReadOnlyList<string> sentences, Func<string, string?> env)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, RolesJson.Options))
        {
            json.WriteStartObject();
            json.WriteString("mode", "validate-toolchain");
            json.WriteString("repository", shown);
            json.WriteString("base", baseSha);
            json.WriteString("head", headSha);
            json.WriteString("state", state);
            json.WriteString("detection", ToolchainResolve.DetectOn(env(ToolchainResolve.DetectVariable), []) ? "on" : "off");
            json.WriteString("toolchainFile", read.Change switch { ToolchainChange.Added => "added", ToolchainChange.Changed => "changed", ToolchainChange.Removed => "removed", _ => "unchanged" });
            if (toolchain is null)
            {
                json.WriteNull("source");
                json.WriteStartArray("projects");
                json.WriteEndArray();
            }
            else
            {
                json.WriteString("source", toolchain.Source switch { ToolchainSource.File => "file", ToolchainSource.FileAndDefaults => "file+defaults", _ => "detected" });
                WriteProjects(json, toolchain);
            }

            WriteLines(json, "sentences", sentences);
            WriteLines(json, "notes", toolchain?.Notes ?? []);
            json.WriteStartObject("changes");
            WriteLines(json, "lostSteps", toolchain?.Changes.LostSteps ?? []);
            WriteLines(json, "changedDefinitions", toolchain?.Changes.ChangedDefinitions ?? []);
            WriteLines(json, "changedTestCommands", toolchain?.Changes.ChangedTestCommands ?? []);
            WriteLines(json, "changedBetweenBaseAndHead", toolchain?.Differences ?? []);
            json.WriteEndObject();
            json.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteProjects(Utf8JsonWriter json, ResolvedToolchain toolchain)
    {
        var plan = StepPlan.Of(toolchain, ToolchainDefaults.Current, ShownJobs);
        json.WriteStartArray("projects");
        foreach (var project in toolchain.Projects)
        {
            json.WriteStartObject();
            json.WriteString("path", Text(project.Id));
            json.WriteString("adapter", project.FileProject?.Adapter ?? project.Detected?.Stack ?? string.Empty);
            json.WriteString("origin", project.Origin);
            json.WriteBoolean("definedByHead", project.DefinedByHead);
            json.WriteStartObject("facts");
            foreach (var (name, value) in project.Detected?.Facts ?? [])
            {
                json.WriteString(name, name is "projects" or "testProjects" ? PathSpelling.SpellFact(value) : value);
            }

            json.WriteEndObject();
            json.WriteBoolean("testsNone", project.Detected?.TestsNone ?? false);
            json.WriteStartArray("steps");
            var steps = plan.Where(step => step.Project == project.Id || (project.Detected is not null && step.Project == project.Detected.Id)).ToList();
            var formatted = false;
            foreach (var step in steps)
            {
                if (!formatted && step.Step is not CheckStep.Restore)
                {
                    formatted = true;
                    WriteFormat(json, project);
                }

                WriteStep(json, step);
            }

            if (!formatted)
            {
                WriteFormat(json, project);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    /// <summary>The formatter turn's step (after the restore, before the build): the file's <c>format</c>, or the detector's. It runs in a unit of its own with only a loopback device (SPEC section D3), on the files a turn changed, never as part of a round's verdict.</summary>
    private static void WriteFormat(Utf8JsonWriter json, ResolvedProject project)
    {
        IReadOnlyList<string>? argv = project.FileProject is { Format.Runs: true } file
            ? file.Format.Argv
            : project.Detected?.Steps.FirstOrDefault(step => step.Name == "format")?.Argv;
        if (argv is null or { Count: 0 })
        {
            return;
        }

        var folder = project.Detected?.Steps.FirstOrDefault(step => step.Name == "format")?.WorkingFolder ?? ".";
        json.WriteStartObject();
        json.WriteString("name", "format");
        WriteArgv(json, argv);
        json.WriteString("workingFolder", folder);
        json.WriteString("network", "none");
        json.WriteString("networkReason", "the formatter turn runs in a unit of its own with only a loopback device (SPEC section D)");
        json.WriteEndObject();
    }

    private static void WriteStep(Utf8JsonWriter json, PlannedStep step)
    {
        json.WriteStartObject();
        json.WriteString("name", step.Step.Wire());
        WriteArgv(json, step.Argv);
        json.WriteString("workingFolder", Text(step.WorkingFolder));
        json.WriteString("network", step.Network is { } network ? (network.Mode == DefaultNetwork.Host ? "host" : "none") : "job");
        json.WriteString("networkReason", step.Network?.Reason ?? "a step of the toolchain file takes the network state of the job (build: host, test: loopback only)");
        json.WriteNumber("timeoutSeconds", (long)step.Timeout.TotalSeconds);
        if (step.TestFor is { Count: > 0 } testFor)
        {
            json.WriteStartObject("selectedRun");
            WriteArgv(json, testFor, "testFor");
            WriteLines(json, "testFiles", step.TestFiles.Select(Text).ToList());
            json.WriteEndObject();
        }

        json.WriteEndObject();
    }

    private static void WriteArgv(Utf8JsonWriter json, IReadOnlyList<string> argv, string name = "argv")
    {
        json.WriteStartArray(name);
        foreach (var item in argv)
        {
            json.WriteStringValue(Text(item));
        }

        json.WriteEndArray();
    }

    private static void WriteLines(Utf8JsonWriter json, string name, IReadOnlyList<string> lines)
    {
        json.WriteStartArray(name);
        foreach (var line in lines)
        {
            json.WriteStringValue(line);
        }

        json.WriteEndArray();
    }

    /// <summary>A name or argument of the repository as the answer shows it: itself when it holds no control, format or separator character and is not long, else a fixed phrase — a path is the coder's text.</summary>
    private static string Text(string value)
    {
        if (value.Length > 400 || value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
        {
            return $"a text with unusual characters ({value.Length.ToString(CultureInfo.InvariantCulture)} characters)";
        }

        return value;
    }
}
