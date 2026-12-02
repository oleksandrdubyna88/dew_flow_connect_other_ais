using CoaiMcp.Runners.Files;

namespace CoaiMcp.Runners.Worktrees;

/// <summary>What <see cref="CoderTree.Open"/> answers: the tree, or the sentence that says why it is not one coai can trust.</summary>
public abstract record CoderTreeOpening
{
    /// <summary>The tree, with its two paths resolved and its <c>.git</c> pointer written down.</summary>
    public sealed record Opened(CoderTree Tree) : CoderTreeOpening;

    /// <summary>The folder is not a linked worktree of that checkout; nothing was started.</summary>
    public sealed record Refused(string Sentence) : CoderTreeOpening;

    private CoderTreeOpening() { }
}

/// <summary>
/// A coder worktree as coai holds it while a job runs: where it is, the main checkout it was made from, and the text of its <c>.git</c> pointer as it was when coai looked — so a later change of that file is a fact coai can see
/// before it lets git read through it (epoch 3 E2 s2 t4 d5; <c>v2/spikes/RESULTS_coder_write_boundary_judgement.md</c> must-change 3).
/// </summary>
/// <remarks>
/// <para><b>Why the pointer matters.</b> A linked worktree's <c>.git</c> is a FILE: <c>gitdir: &lt;main&gt;/.git/worktrees/&lt;name&gt;</c>. Git trusts it. A check or a coder that replaced it could point coai's next git command at any repository —
/// or at a folder holding hooks and config of its own. Two measures: during the checks the file is bound read-only (<see cref="Toolchain.CheckBoundary"/>), and before each coai git command in the tree the file is compared with what was
/// written down here (<see cref="Verify"/>).</para>
/// <para>Both paths are real paths (links resolved): a bind mount and a comparison need one spelling.</para>
/// </remarks>
/// <param name="Root">The worktree's root folder. Every coai git command on the tree runs with this as its working folder, never a folder below it.</param>
/// <param name="MainCheckout">The main repository's work folder. The base toolchain is read from here.</param>
/// <param name="ExpectedPointer">The text of <c>Root/.git</c> when the tree was opened.</param>
public sealed record CoderTree(string Root, string MainCheckout, string ExpectedPointer)
{
    private const string Prefix = "gitdir: ";

    private const string GitName = ".git";

    /// <summary>
    /// The names of the worktree a coder's diff may not touch (<see cref="CoderMounts.Protected"/>): <c>.gitmodules</c> and every submodule's path. Empty for a tree that protects nothing — the tree of before the recorded change of epoch 3 E2 s6 — and then no diff is refused for them.
    /// </summary>
    public IReadOnlyList<string> Protected { get; init; } = [];

    /// <summary>The <c>.git</c> entry of a tree.</summary>
    public string GitEntry => Path.Combine(Root, ".git");

    /// <summary>Looks at <paramref name="root"/> and writes its pointer down, or refuses with a sentence. Reads files only; no process.</summary>
    public static CoderTreeOpening Open(string root, string mainCheckout)
    {
        var tree = RealPath.Resolve(root);
        var main = RealPath.Resolve(mainCheckout);
        if (!Path.IsPathFullyQualified(root) || !Path.IsPathFullyQualified(mainCheckout) || !tree.Ok || !main.Ok)
        {
            return Refuse($"The worktree '{root}' and the main checkout '{mainCheckout}' must be absolute paths that can be resolved.");
        }

        var pointer = ReadPointer(Path.Combine(tree.Path, ".git"));
        if (pointer.Sentence.Length > 0)
        {
            return Refuse(pointer.Sentence);
        }

        var worktrees = Path.Combine(main.Path, ".git", "worktrees");

        // git writes the pointer with forward slashes on Windows too (`gitdir: C:/Users/...`); the folder it names is compared in the host's own spelling.
        var gitDir = Path.DirectorySeparatorChar == '\\' ? pointer.GitDir.Replace('/', Path.DirectorySeparatorChar) : pointer.GitDir;

        return RealPath.IsInside(worktrees, gitDir, StringComparison.Ordinal) && !string.Equals(Path.TrimEndingDirectorySeparator(worktrees), Path.TrimEndingDirectorySeparator(gitDir), StringComparison.Ordinal)
            ? new CoderTreeOpening.Opened(new CoderTree(tree.Path, main.Path, pointer.Text))
            : Refuse($"The .git file of {tree.Path} points at '{pointer.GitDir}', which is not a worktree folder of {main.Path}; it was not trusted.");
    }

    /// <summary>
    /// Whether the <c>.git</c> pointer is still the file coai wrote down: a regular file (never a link or a folder) with the same text. Empty answer = intact; else the sentence.
    /// Reads the file; the answer is for THIS moment, so it is asked again before every git command.
    /// </summary>
    public string Verify()
    {
        var pointer = ReadPointer(GitEntry);

        return pointer.Sentence.Length > 0
            ? $"The .git pointer of the coder worktree changed: {pointer.Sentence}"
            : string.Equals(pointer.Text, ExpectedPointer, StringComparison.Ordinal)
                ? string.Empty
                : $"The .git pointer of the coder worktree {Root} changed since coai wrote it down; no git command was run in the tree.";
    }

    /// <summary>
    /// The sentence that says the tree is not one a git command may run in, or empty: a <c>.git</c> entry BELOW the root — a file, a folder or a link, in any case — is a repository of the coder's own making, and the git of coai, run from the host, reads it with ITS configuration
    /// (a lazy fetch over <c>ssh://</c> with <c>core.sshCommand</c>, a clean filter) and starts the program it names, as the person, in no unit. The entry of the root itself is the worktree's pointer, which <see cref="Verify"/> compares. A folder that cannot be read ends the walk the same way:
    /// what cannot be looked at is not trusted. Reads folders only; no process. Links are not followed.
    /// </summary>
    public string NestedGit()
    {
        var pending = new Stack<(string Folder, string Relative)>();
        pending.Push((Root, string.Empty));
        while (pending.Count > 0)
        {
            var (folder, relative) = pending.Pop();
            List<(FileSystemInfo Entry, bool IsFolder)> entries;
            try
            {
                entries = Look(folder);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return $"The folder '{(relative.Length == 0 ? "." : relative)}' of the coder worktree could not be looked at ({e.Message}), so it is not trusted; no git command was run in the tree.";
            }

            foreach (var (entry, isFolder) in entries)
            {
                var name = relative.Length == 0 ? entry.Name : relative + "/" + entry.Name;
                if (relative.Length > 0 && string.Equals(entry.Name, GitName, StringComparison.OrdinalIgnoreCase))
                {
                    return $"The coder worktree holds a repository of its own at '{name}' (a .git entry below the root), which coai's git would read with its configuration and could start a program from; no git command was run in the tree.";
                }

                if (isFolder)
                {
                    pending.Push((entry.FullName, name));
                }
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// The entries of a folder, each with whether it is a real folder (not a link). The look at EACH entry (<see cref="RealPath.Lstat"/> catches only "not found") is made here too, inside the caller's <c>try</c> (E2G-S2): a child that cannot be looked at — a parent with no search
    /// right, a path too long — is the refusal sentence, not an exception out of the door.
    /// </summary>
    private static List<(FileSystemInfo Entry, bool IsFolder)> Look(string folder) =>
        [.. new DirectoryInfo(folder).EnumerateFileSystemInfos().Select(entry => (entry, entry is DirectoryInfo && RealPath.Lstat(entry.FullName).Kind == EntryKind.Directory))];

    private sealed record Pointer(string Text, string GitDir, string Sentence);

    private static Pointer ReadPointer(string entry)
    {
        var kind = RealPath.Lstat(entry).Kind;
        if (kind != EntryKind.File)
        {
            return new Pointer(string.Empty, string.Empty, $"{entry} is {(kind == EntryKind.Missing ? "not there" : "not a regular file")}; a linked worktree has a .git FILE.");
        }

        string text;
        try
        {
            text = File.ReadAllText(entry);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Pointer(string.Empty, string.Empty, $"{entry} could not be read ({e.Message}).");
        }

        var line = text.TrimEnd('\r', '\n');

        return line.StartsWith(Prefix, StringComparison.Ordinal) && !line.Contains('\n', StringComparison.Ordinal)
            ? new Pointer(text, line[Prefix.Length..].Trim(), string.Empty)
            : new Pointer(text, string.Empty, $"{entry} does not hold one line 'gitdir: <path>'.");
    }

    private static CoderTreeOpening.Refused Refuse(string sentence) => new(sentence);
}
