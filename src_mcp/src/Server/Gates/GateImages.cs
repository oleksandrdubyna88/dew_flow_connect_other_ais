using System.Globalization;
using System.Text.RegularExpressions;

namespace CoaiMcp.Server.Gates;

/// <summary>A picture of a note as the panel sends it: its number, its type, its bytes and the words that stand under it.</summary>
public sealed record GateNoteImage(int N, string? Type, string? Base64, string? Text = null);

/// <summary>What <c>--gate-choose-images</c> reads from stdin: the note and its pictures.</summary>
public sealed record GateNoteWithImages(string? Note, IReadOnlyList<GateNoteImage>? Images);

/// <summary>A stored picture as <c>choice.json</c> names it: its number, its file name inside <c>note-images</c> and the person's words under it.</summary>
public sealed record GateStoredImage(int N, string File, string Text);

/// <summary>A stored picture as the panel and the agent get it. <c>Path</c> is absolute, and absent when the file is no longer there.</summary>
public sealed record GateImagePath(int N, string? Path, string Text);

/// <summary>A picture that passed every check: its number, the end of its file name, its bytes and the words under it.</summary>
public sealed record CheckedImage(int N, string Extension, byte[] Bytes, string Text);

/// <summary>
/// The screenshots of a person's note at a gate (issue #1255): checked, kept in <c>note-images</c> beside <c>choice.json</c>, and found
/// again by one reader for the panel and for the agent. Nothing of a picture is logged, and no reviewer gets one.
/// </summary>
internal static partial class GateImages
{
    /// <summary>The most pictures of one note.</summary>
    public const int MostImages = 5;

    /// <summary>The most bytes of one picture.</summary>
    public const int MostBytes = 5 * 1024 * 1024;

    /// <summary>The most bytes of all pictures of a note.</summary>
    public const int MostBytesTogether = 12 * 1024 * 1024;

    /// <summary>The most bytes of stdin: the pictures as base64, and the note with its JSON.</summary>
    public const int MostInput = (MostBytesTogether / 3 * 4) + (1024 * 1024);

    private const string Folder = "note-images";

    private static readonly IReadOnlyDictionary<string, (string Extension, Func<byte[], bool> Starts)> Types =
        new Dictionary<string, (string, Func<byte[], bool>)>(StringComparer.Ordinal)
        {
            ["image/png"] = ("png", bytes => bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])),
            ["image/jpeg"] = ("jpg", bytes => bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])),
            ["image/gif"] = ("gif", bytes => bytes.AsSpan().StartsWith("GIF87a"u8) || bytes.AsSpan().StartsWith("GIF89a"u8)),
            ["image/webp"] = ("webp", bytes => bytes.Length >= 12 && bytes.AsSpan().StartsWith("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8)),
        };

    /// <summary>The pictures of a note, each one checked; or the sentence that says what is wrong with them.</summary>
    public static (IReadOnlyList<CheckedImage> Images, string Problem) Check(IReadOnlyList<GateNoteImage> sent, int most = MostImages)
    {
        if (sent.Count > most)
        {
            return ([], $"a note takes at most {most} pictures");
        }

        var images = new List<CheckedImage>();
        foreach (var one in sent)
        {
            var (image, problem) = CheckOne(one);
            if (image is null)
            {
                return ([], problem);
            }

            images.Add(image);
        }

        return Together(images) is { Length: > 0 } wrong ? ([], wrong) : (images, string.Empty);
    }

    private static string Together(IReadOnlyList<CheckedImage> images)
    {
        if (images.Select(i => i.N).Distinct().Count() != images.Count)
        {
            return "two pictures have the same number";
        }

        return images.Sum(i => (long)i.Bytes.Length) > MostBytesTogether ? $"the pictures together are larger than {MostBytesTogether / (1024 * 1024)} MB" : string.Empty;
    }

    private static (CheckedImage? Image, string Problem) CheckOne(GateNoteImage? one)
    {
        // JSON may say null where a picture must stand.
        if (one is null or { N: < 1 or > 99 })
        {
            return (null, "a picture has a number from 1 to 99");
        }

        if (!Types.TryGetValue(one.Type ?? string.Empty, out var type))
        {
            return (null, $"picture {Say(one.N)} is not a PNG, JPEG, GIF or WebP");
        }

        return BytesOf(one) is not { } bytes || !type.Starts(bytes)
            ? (null, $"picture {Say(one.N)} is empty, too large or not what its type says")
            : (new CheckedImage(one.N, type.Extension, bytes, (one.Text ?? string.Empty).Trim()), string.Empty);
    }

    /// <summary>The bytes of a picture, or null when they are not base64, are none or are more than one picture may have.</summary>
    private static byte[]? BytesOf(GateNoteImage one)
    {
        var text = one.Base64 ?? string.Empty;
        if (text.Length > (MostBytes / 3 * 4) + 8)
        {
            return null;
        }

        var bytes = new byte[text.Length / 4 * 3];
        return Convert.TryFromBase64String(text, bytes, out var written) && written is > 0 and <= MostBytes ? bytes[..written] : null;
    }

    /// <summary>The name of a picture's file in its folder.</summary>
    public static string NameOf(CheckedImage image) => $"{Say(image.N)}.{image.Extension}";

    /// <summary>The type of a stored picture, which its own name says.</summary>
    public static string TypeOf(string path) => Types.First(type => path.EndsWith("." + type.Value.Extension, StringComparison.Ordinal)).Key;

    private static string Say(int number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Everything the person wrote, as one text: the note, then a line for every picture with the words under it. The session, the database and the reviewers
    /// take this one, so words that stand only under a picture reach them too.
    /// </summary>
    public static string Words(GateChoiceRecord choice) => Words(choice.Note, choice.Images ?? []);

    private static string Words(string note, IReadOnlyList<GateStoredImage> images) =>
        string.Join('\n', new[] { note }.Where(text => text.Length > 0).Concat(images.Select(i => $"image {Say(i.N)}: {(i.Text is { Length: > 0 } ? i.Text : "(no words)")}")));

    /// <summary>How many pictures a choice has, as the one line a reviewer gets of them; empty when it has none.</summary>
    public static string CountLine(GateChoiceRecord? choice) => choice?.Images is { Count: > 0 } images
        ? $"The person added {Say(images.Count)} picture(s) to this note. You do not get them; only the agent that draws does."
        : string.Empty;

    /// <summary>
    /// Keeps the pictures in the folder of a gate file and answers how <c>choice.json</c> names them; null for none. The caller holds the session's claim and has
    /// seen that no choice exists, so what stands there under these names is the rest of an attempt that died: it goes first. All of them are there, or none is.
    /// </summary>
    /// <exception cref="IOException">The pictures could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be written.</exception>
    public static IReadOnlyList<GateStoredImage>? Store(string folder, IReadOnlyList<CheckedImage> images)
    {
        foreach (var rest in Directory.GetDirectories(folder, Folder + "*").Where(rest => OwnFolder().IsMatch(Path.GetFileName(rest))))
        {
            Directory.Delete(rest, recursive: true);
        }

        if (images.Count == 0)
        {
            return null;
        }

        var scratch = Path.Combine(folder, $"{Folder}.{Guid.NewGuid():N}.tmp");
        var stored = images.Select(i => (Image: i, Name: NameOf(i))).ToList();
        try
        {
            Directory.CreateDirectory(scratch);
            foreach (var (image, name) in stored)
            {
                File.WriteAllBytes(Path.Combine(scratch, name), image.Bytes);
            }

            Directory.Move(scratch, Path.Combine(folder, Folder));
        }
        finally
        {
            Discard(scratch);
        }

        return [.. stored.Select(s => new GateStoredImage(s.Image.N, s.Name, s.Image.Text))];
    }

    /// <summary>Takes away what a failed write left: no screenshot stays that no choice names. What cannot be deleted now goes with the next attempt.</summary>
    private static void Discard(string scratch)
    {
        try
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The failure of the write is the one to say.
        }
    }

    /// <summary>
    /// The pictures of a recorded choice, in the order of the note; null when it has none. The one reader: a name that is not one this class writes names no
    /// file, so a changed <c>choice.json</c> leads to no other file of the machine.
    /// </summary>
    public static IReadOnlyList<GateImagePath>? Of(string folder, GateChoiceRecord? choice) => Of(folder, choice?.Images);

    /// <summary>The same for the pictures of one answer of a manual test.</summary>
    public static IReadOnlyList<GateImagePath>? Of(string folder, IReadOnlyList<GateStoredImage>? stored) => stored is { Count: > 0 } images
        ? [.. images.Take(MostImages).Select(i => new GateImagePath(i.N, PathOf(folder, i.File ?? string.Empty), i.Text ?? string.Empty))]
        : null;

    private static string? PathOf(string folder, string name)
    {
        if (!FileName().IsMatch(name))
        {
            return null;
        }

        var root = new DirectoryInfo(Path.GetFullPath(Path.Combine(folder, Folder)));
        var file = new FileInfo(Path.Combine(root.FullName, name));

        return root.LinkTarget is null && file is { Exists: true, LinkTarget: null } ? file.FullName : null;
    }

    [GeneratedRegex(@"\A[1-9][0-9]?\.(png|jpg|gif|webp)\z", RegexOptions.CultureInvariant)]
    private static partial Regex FileName();

    /// <summary>The names of the folders that <see cref="Store"/> makes; any other folder beside the gate file is not its own.</summary>
    [GeneratedRegex(@"\Anote-images(\.[0-9a-f]{32}\.tmp)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex OwnFolder();
}
