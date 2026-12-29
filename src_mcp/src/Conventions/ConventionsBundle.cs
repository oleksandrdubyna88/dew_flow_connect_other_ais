using System.Security.Cryptography;
using System.Text;

namespace CoaiMcp.Conventions;

/// <summary>One file of the shared conventions, as the bundle holds it: its path in the source and its text.</summary>
internal sealed record SharedFile(string Path, string Text);

/// <summary>
/// The shared conventions as ONE file: a header line (source and revision), then every rule file verbatim under a heading
/// with its path, in the source's path order (plan §2.2).
/// </summary>
/// <remarks>
/// <para><b>The revision is the content's, not a commit's.</b> The first 12 hex of the SHA-256 over every path and text:
/// a new commit that changes only excluded files leaves the revision — and the file's bytes and mtime — as they were.
/// Neither the commit nor the fetch time is in the file; they live in <c>state.json</c>.</para>
/// <para><b>Read back by its markers.</b> A round that hands the text inline drops whole files from the end to fit a
/// row's cap, so the file keeps each rule's boundary as a marker line it can be split on.</para>
/// </remarks>
internal static class ConventionsBundle
{
    /// <summary>The file a copy and a round's snapshot are both called.</summary>
    public const string FileName = "CONVENTIONS.md";

    private const string FileMarker = "<!-- coai-conventions-file: ";
    private const string MarkerEnd = " -->";

    /// <summary>The source's files a bundle never holds: its own instruction files at the root, its tooling, its CI.</summary>
    private static readonly string[] RootFilesLeftOut = ["AGENTS.md", "CLAUDE.md", "GEMINI.md"];

    private static readonly string[] FoldersLeftOut = ["tools", ".github", "node_modules"];

    /// <summary>
    /// Whether a source path (forward slashes, relative) belongs in the bundle: a <c>.md</c> file that is not a root
    /// instruction file, not under <c>tools/</c>, <c>.github/</c>, a <c>node_modules/</c> or any dot-folder.
    /// </summary>
    public static bool Keeps(string relative)
    {
        var segments = relative.Split('/');
        var folders = segments[..^1];

        return relative.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
            && !(segments.Length == 1 && RootFilesLeftOut.Contains(segments[0], StringComparer.OrdinalIgnoreCase))
            && !folders.Any(f => f.StartsWith('.') || FoldersLeftOut.Contains(f, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The revision a bundle's own header names (its first line); empty when there is none.</summary>
    public static string RevisionInHeader(string text)
    {
        var end = text.IndexOf('\n');
        var firstLine = end >= 0 ? text[..end] : text;
        var match = System.Text.RegularExpressions.Regex.Match(
            firstLine, "; revision ([0-9a-f]{12})\\. ", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    /// <summary>The revision named by the bundle file at <paramref name="path"/>; empty when it is missing or names none.</summary>
    public static string RevisionOnDisk(string path)
    {
        try
        {
            using var reader = new StreamReader(path);
            return RevisionInHeader(reader.ReadLine() ?? string.Empty);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    /// <summary>The revision of a set of files: 12 hex of the SHA-256 over each path, a NUL, its text and a NUL.</summary>
    public static string RevisionOf(IReadOnlyList<SharedFile> files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in files)
        {
            hash.AppendData(Encoding.UTF8.GetBytes($"{file.Path}\0{file.Text}\0"));
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()[..12];
    }

    /// <summary>The files in the order a bundle keeps them: ordinal by path, texts with <c>\n</c> line endings.</summary>
    public static IReadOnlyList<SharedFile> Ordered(IEnumerable<SharedFile> files) =>
        [.. files
            .Select(f => f with { Text = f.Text.Replace("\r\n", "\n").TrimEnd() + "\n" })
            .OrderBy(f => f.Path, StringComparer.Ordinal)];

    /// <summary>The bundle's text: the header line, then each file under its marker and a heading naming its path.</summary>
    public static string Render(string source, string revision, IReadOnlyList<SharedFile> files)
    {
        var text = new StringBuilder()
            .Append("<!-- coai shared conventions: source ").Append(source).Append("; revision ").Append(revision)
            .Append(". coai's local copy — do not edit it, the next refresh replaces it. -->\n");
        foreach (var file in files)
        {
            text.Append('\n').Append(FileMarker).Append(file.Path).Append(MarkerEnd).Append('\n')
                .Append("## ").Append(file.Path).Append("\n\n")
                .Append(file.Text);
        }

        return text.ToString();
    }

    /// <summary>The files of a bundle's text, in its order — what a round hands inline.</summary>
    public static IReadOnlyList<SharedFile> Files(string bundle)
    {
        var files = new List<SharedFile>();
        string? path = null;
        var body = new StringBuilder();
        foreach (var line in bundle.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.StartsWith(FileMarker, StringComparison.Ordinal) && line.EndsWith(MarkerEnd, StringComparison.Ordinal))
            {
                Flush();
                path = line[FileMarker.Length..^MarkerEnd.Length];
                continue;
            }

            if (path is not null)
            {
                body.Append(line).Append('\n');
            }
        }

        Flush();
        return files;

        void Flush()
        {
            if (path is not null)
            {
                files.Add(new SharedFile(path, body.ToString().Trim('\n') + "\n"));
            }

            body.Clear();
        }
    }
}
