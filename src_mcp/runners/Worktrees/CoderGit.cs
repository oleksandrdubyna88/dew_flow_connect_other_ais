namespace CoaiMcp.Runners.Worktrees;

/// <summary>
/// How coai's own git commands run on a coder worktree: the flags that keep the repository's config and the tree's files from running code, the one working folder, the environment that cannot move git, and the commands that are never made
/// (epoch 3 E2 s2 t4 d5; <c>v2/spikes/RESULTS_coder_write_boundary_judgement.md</c> must-change 3).
/// </summary>
/// <remarks>
/// <para><b>Why.</b> A coder's files are untrusted input to coai's git. Git runs code named in config (<c>core.hooksPath</c>, a filter, <c>core.fsmonitor</c>) and the tree can hold <c>.gitattributes</c>, <c>.gitmodules</c>, <c>.githooks/</c> and <c>.husky/</c>. This
/// repository's own config names none of those keys, so there is no path today; the rule is for every repository a coder job runs on.</para>
/// <para><b>The flags come FIRST, and no caller option can follow them into place.</b> Git lets a later <c>-c</c> override an earlier one, so a command whose first words are an option that sets config, moves git (<c>-C</c>, <c>--git-dir</c>, <c>--work-tree</c>,
/// <c>--exec-path</c>) or names a namespace is refused, and so is every <c>submodule</c> command — <c>git submodule update</c> in a coder tree would clone, check out and run a checkout hook for whatever the coder wrote into <c>.gitmodules</c>.
/// Only the two read-only global options the existing readers use are allowed before the verb.</para>
/// <para><b>A repository below the root ends the command.</b> A <c>.git</c> entry under the root is read by coai's git with ITS OWN configuration (the status of a gitlink, the <c>add</c> that makes one): a lazy fetch over ssh with <c>core.sshCommand</c>, a clean filter — each a
/// program on the host, as the person, in no unit (<c>RESULTS_e5_s3_security_verify.md</c>, "Outside s3"). So the tree is looked at BEFORE every command that reads it; the environment and the status argv are the second wall (<see cref="Environment"/>, <see cref="Argv"/>).</para>
/// </remarks>
internal static class CoderGit
{
    private static readonly string[] Flags = ["-c", "core.hooksPath=/dev/null", "-c", "core.fsmonitor=false"];

    /// <summary>The only options the readers of this product put before a verb. Anything else that starts with a dash is refused.</summary>
    private static readonly string[] AllowedBeforeTheVerb = ["--no-optional-locks", "--literal-pathspecs", "--no-replace-objects"];

    private const string IgnoreAll = "--ignore-submodules=all";

    /// <summary>The verbs that read no file of the worktree — a commit, an object, a name — and so run nothing a nested repository could name. Every other verb is refused while the tree holds a <c>.git</c> below its root (<see cref="CoderTree.NestedGit"/>).</summary>
    private static readonly string[] ReadsNoWorktreeFile = ["rev-parse", "cat-file"];

    /// <summary>The names git reads to decide which repository, index and objects it works on. Taken out of the environment of every coder-tree command.</summary>
    internal static readonly string[] Moving =
        ["GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES"];

    /// <summary>
    /// The environment changes: each name in <see cref="Moving"/> removed, and two values set. <c>GIT_NO_LAZY_FETCH=1</c>: git never starts a fetch for an object a partial clone lacks — in the NESTED repository a coder wrote into its worktree, that fetch runs
    /// <c>core.sshCommand</c> of the repository's own configuration, a program on the host. <c>GIT_TERMINAL_PROMPT=0</c>: git never asks the terminal.
    /// </summary>
    internal static IReadOnlyDictionary<string, string?> Environment { get; } = new Dictionary<string, string?>(Moving.ToDictionary(name => name, string? (_) => null, StringComparer.Ordinal), StringComparer.Ordinal)
    {
        ["GIT_NO_LAZY_FETCH"] = "1",
        ["GIT_TERMINAL_PROMPT"] = "0",
    };

    /// <summary>
    /// The hardening flags, then the arguments (with the Windows long-path flag where it belongs). A <c>status</c> carries <c>--ignore-submodules=all</c>, whatever the caller said: the status of a gitlink starts a child git INSIDE the nested repository, with that
    /// repository's own configuration, and a clean filter of it would run.
    /// </summary>
    internal static IReadOnlyList<string> Argv(IReadOnlyList<string> args) => [.. Flags, .. TreeGit.Argv(IgnoringSubmodules(args))];

    private static IReadOnlyList<string> IgnoringSubmodules(IReadOnlyList<string> args)
    {
        var verb = VerbIndex(args);
        if (verb < 0 || !string.Equals(args[verb], "status", StringComparison.Ordinal))
        {
            return args;
        }

        var rest = args.Skip(verb + 1).ToList();
        var dashes = rest.IndexOf("--");
        List<string> options = dashes < 0 ? rest : [.. rest.Take(dashes)];
        List<string> paths = dashes < 0 ? [] : [.. rest.Skip(dashes)];

        // EVERY option of the caller that starts with --ignore- goes (E2G-S3): git takes a unique prefix of a long option and the LAST one wins, so a short spelling (--ignore-sub=none) would take the flag back. --ignored stays. What follows a lone -- is a path.
        return [.. args.Take(verb + 1), IgnoreAll, .. options.Where(argument => !argument.StartsWith("--ignore-", StringComparison.Ordinal)), .. paths];
    }

    private static int VerbIndex(IReadOnlyList<string> args)
    {
        var index = 0;
        while (index < args.Count && AllowedBeforeTheVerb.Contains(args[index], StringComparer.Ordinal))
        {
            index++;
        }

        return index < args.Count ? index : -1;
    }

    /// <summary>
    /// The sentence that says why this command is not made, or empty: the pointer is compared with what was written down, the verb is not <c>submodule</c>, no option moves git or sets config — and, for every verb that reads the worktree, the tree holds no <c>.git</c> entry
    /// below its root. That look is made BEFORE the command, every time: a repository a coder or a check step wrote into the worktree is read by coai's git with its OWN configuration, which can start a program on the host.
    /// </summary>
    internal static string Refusal(CoderTree tree, IReadOnlyList<string> args)
    {
        var pointer = tree.Verify();
        if (pointer.Length > 0)
        {
            return pointer;
        }

        var verb = Verb(args);
        if (verb.Length > 0)
        {
            return verb;
        }

        var at = VerbIndex(args);

        return at >= 0 && ReadsNoWorktreeFile.Contains(args[at], StringComparer.Ordinal) ? string.Empty : tree.NestedGit();
    }

    private static string Verb(IReadOnlyList<string> args)
    {
        var verb = args.SkipWhile(argument => AllowedBeforeTheVerb.Contains(argument, StringComparer.Ordinal)).FirstOrDefault() ?? string.Empty;

        return verb.Length == 0 || verb.StartsWith('-')
            ? $"A git command in a coder worktree starts with its verb; '{verb}' would set config or move git, so it was not run."
            : string.Equals(verb, "submodule", StringComparison.Ordinal)
                ? "git submodule is never run in a coder worktree: it would clone and check out whatever the coder wrote into .gitmodules."
                : string.Empty;
    }
}
