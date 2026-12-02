namespace CoaiMcp.Tests;

/// <summary>
/// Writes the <c>.git</c> pointer file of a linked worktree the way a test needs to. On Windows git marks that file hidden, and opening a hidden file for writing is refused with
/// "access denied" — so the attribute is cleared first. On Linux and macOS the call is a plain write.
/// </summary>
internal static class GitPointerFile
{
    internal static void Write(string path, string text)
    {
        Unhide(path);
        File.WriteAllText(path, text);
    }

    internal static Task WriteAsync(string path, string text, CancellationToken ct = default)
    {
        Unhide(path);

        return File.WriteAllTextAsync(path, text, ct);
    }

    private static void Unhide(string path)
    {
        if (OperatingSystem.IsWindows() && File.Exists(path))
        {
            File.SetAttributes(path, File.GetAttributes(path) & ~(FileAttributes.Hidden | FileAttributes.ReadOnly));
        }
    }
}
