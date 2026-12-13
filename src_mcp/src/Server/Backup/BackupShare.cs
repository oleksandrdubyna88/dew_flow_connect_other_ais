using System.Text;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What reading a small text from the backup share came to: its text, the file not being there, or why what stands there is not the file.</summary>
internal abstract record ShareText
{
    private ShareText()
    {
    }

    public sealed record Text(string Value) : ShareText;

    public sealed record Missing : ShareText;

    /// <summary>A link, a folder or another thing that is not a regular file stood in the place of the file, the file was too big, or it could not be read.</summary>
    public sealed record Refused(string Why) : ShareText;
}

/// <summary>
/// The one road from the backup share to this process for a restore (D16, D19 of <c>research/PLAN_data_folder_backup.md</c>). The share is not trusted: other software can write
/// it, so a file there may be a link to something else. Every read opens the file by the no-follow road (<see cref="HandleRead.Open"/>: <c>O_NOFOLLOW</c> and a regular file on
/// Linux and macOS, the handle's final path on Windows) and shows the OPENED handle to be the entry under the home's real path, so a link in the file or in any folder above it
/// is refused — not found by a check that a swap could pass.
/// </summary>
internal static class BackupShare
{
    /// <summary>The most a manifest or a marker may be: a manifest of a million files is about 150 MB; past this a file is not one.</summary>
    public const long TextCap = 512L * 1024 * 1024;

    private const int Chunk = 80 * 1024;

    public static StringComparison Rule => BackupSettings.CaseInsensitivePlatform ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>The root a home is read from, fixed now: its real path at this moment.</summary>
    public static ReadRoot Trust(string home) => HandleRead.Trust(home);

    /// <summary>The text of <paramref name="relative"/> (<c>/</c> between parts) below <paramref name="root"/>, read from the verified handle.</summary>
    public static ShareText ReadText(ReadRoot root, string relative, long cap = TextCap)
    {
        try
        {
            return Texted(HandleRead.Open(root, relative, Rule, FileShare.Read), cap);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new ShareText.Refused($"it could not be read: {e.Message}");
        }
    }

    private static ShareText Texted(HandleOpen opened, long cap) => opened switch
    {
        HandleOpen.Opened file => Capped(file.Stream, cap),
        HandleOpen.Missing => new ShareText.Missing(),
        _ => new ShareText.Refused(((HandleOpen.Refused)opened).Reason),
    };

    private static ShareText Capped(FileStream stream, long cap)
    {
        using (stream)
        {
            return ReadUpTo(stream, cap) is { } bytes ? new ShareText.Text(Encoding.UTF8.GetString(bytes)) : new ShareText.Refused($"it is bigger than {cap} bytes");
        }
    }

    private static byte[]? ReadUpTo(Stream stream, long cap)
    {
        using var all = new MemoryStream();
        var chunk = new byte[Chunk];
        int got;
        while ((got = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            all.Write(chunk, 0, got);
            if (all.Length > cap)
            {
                return null;
            }
        }

        return all.ToArray();
    }
}
