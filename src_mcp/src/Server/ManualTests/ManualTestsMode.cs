using System.Globalization;
using System.Text.Json;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Server.Gates;

namespace CoaiMcp.Server.ManualTests;

/// <summary>What <c>--manual-tests-json</c> prints: a round as the page needs it. <c>State</c> is <c>waiting</c>, <c>answered</c>, <c>replaced</c> or <c>closed</c>.</summary>
public sealed record ManualPage(
    ManualTestsFile File, string Sha256, string State, DateTime Shown, string RepoName, IReadOnlyList<ManualPageRound> Rounds, DateTime? Sent = null, IReadOnlyList<ManualAnswer>? Answers = null, string? ReplacedBy = null);

/// <summary>A round of the same work, for the tabs of the page.</summary>
public sealed record ManualPageRound(string FileId, int Round, string Kind, string State, string? Version = null);

/// <summary>What <c>--manual-tests-image</c> prints: one picture of a sent round.</summary>
public sealed record ManualPictureOut(string Type, string Base64);

/// <summary>
/// The one-shot modes of the manual tests (issue #1264): <c>--manual-tests-json</c>, <c>--manual-tests-answer</c> and <c>--manual-tests-image</c>. They are modes of their own, so a
/// server before them ends with 64 and records nothing. Like the gate modes they take <c>--claude-folder</c>, and the window on another side needs no path here.
/// </summary>
internal static class ManualTestsMode
{
    /// <summary><c>--manual-tests-json --file &lt;id&gt;</c>.</summary>
    public static int Json(IReadOnlyList<string> args, Func<string, string?> env, TextWriter output, Action<string> note)
    {
        if (args is not ["--file", var file] || ManualFiles.Parse(file) is not var (record, number))
        {
            note("--manual-tests-json needs --file <id of a round of manual tests>");
            return GatesMode.BadRequest;
        }

        if (Whole(DataDir(env), record, note) is not (var history, GatesMode.Done))
        {
            return GatesMode.NotRead;
        }

        if (history is null || history.Rounds.FirstOrDefault(round => round.Meta.Round == number) is not { } found)
        {
            note($"There are no manual tests '{file}' in this data folder.");
            return GatesMode.NoFile;
        }

        output.WriteLine(JsonSerializer.Serialize(PageOf(history, found), ServerJsonContext.Default.ManualPage));
        return GatesMode.Done;
    }

    /// <summary>The record, null when there is none, and the exit code of a folder that could not be read.</summary>
    private static (ManualHistory? History, int Code) Whole(string dataDir, string record, Action<string> note)
    {
        try
        {
            return (ManualFiles.Read(dataDir, record), GatesMode.Done);
        }
        catch (IOException e)
        {
            note(e.Message);
            return (null, GatesMode.NotRead);
        }
    }

    private static ManualPage PageOf(ManualHistory history, ManualRound round) => new(
        round.File, round.Meta.Sha256, ManualRows.StateOf(history, round), round.Meta.Created, ManualRows.RepoNameOf(history.Record),
        [.. history.Rounds.Select(one => new ManualPageRound(one.Meta.FileId, one.Meta.Round, one.Meta.Kind, ManualRows.StateOf(history, one), one.File.Release?.Version))], round.Result?.Time, round.Result?.Answers,
        history.ReplacedBy(round)?.Meta.FileId);

    /// <summary><c>--manual-tests-answer --file &lt;id&gt; --sha256 &lt;hex&gt; --in -</c>: the answers as JSON on stdin (<see cref="ManualSent"/>).</summary>
    public static int Answer(IReadOnlyList<string> args, Func<string, string?> env, Func<Stream> input, TextWriter output, Action<string> note, TimeProvider clock)
    {
        if (args is not ["--file", var file, "--sha256", var sha, "--in", "-"])
        {
            note("--manual-tests-answer needs --file <id>, --sha256 <hex> and --in -, in this order; the answers come through stdin");
            return GatesMode.BadRequest;
        }

        var (sent, bytes, problem) = Read(input);
        var dataDir = DataDir(env);
        var answer = sent is null ? new ChoiceAnswer(ChoiceOutcome.BadRequest, $"Nothing was recorded: {problem}.") : ManualSending.Record(dataDir, file, sha, sent, bytes, clock);
        var code = GatesMode.Said(answer, output, note);
        // After the answer: it is recorded and the agent goes on, whatever becomes of its rows in the database.
        if (answer.Outcome == ChoiceOutcome.Recorded && !new ManualProjection(dataDir, Serilog.Core.Logger.None).Write(ManualFiles.Parse(file)!.Value.Record))
        {
            note("The answers are recorded, but they are not in the database yet: the next start of coai-mcp writes them there.");
        }

        return code;
    }

    private static (ManualSent? Sent, byte[] Bytes, string Problem) Read(Func<Stream> input)
    {
        try
        {
            using var stdin = input();
            var bytes = new byte[GateImages.MostInput + 1];
            var read = stdin.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            if (read == bytes.Length)
            {
                return (null, [], "the pictures together are too large");
            }

            var sent = JsonSerializer.Deserialize(bytes.AsSpan(0, read), ServerJsonContext.Default.ManualSent);

            return sent is null ? (null, [], "the answers were empty") : (sent, bytes[..read], string.Empty);
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return (null, [], "the answers could not be read");
        }
    }

    /// <summary><c>--manual-tests-image --file &lt;id&gt; --image &lt;n&gt;</c>: one picture of a sent round as JSON, so that it travels every road as text.</summary>
    public static int Image(IReadOnlyList<string> args, Func<string, string?> env, TextWriter output, Action<string> note)
    {
        if (args is not ["--file", var file, "--image", var image] || ManualFiles.Parse(file) is not var (record, number)
            || !int.TryParse(image, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
        {
            note("--manual-tests-image needs --file <id of a round of manual tests> and --image <number>");
            return GatesMode.BadRequest;
        }

        var dataDir = DataDir(env);
        if (Whole(dataDir, record, note) is not (var history, GatesMode.Done))
        {
            return GatesMode.NotRead;
        }

        var round = history?.Rounds.FirstOrDefault(one => one.Meta.Round == number);
        var wanted = round?.Result?.Answers.SelectMany(answer => answer.Images).FirstOrDefault(one => one.N == n);
        if (wanted is null || ManualFiles.PicturesOf(dataDir, round!, [wanted])?[0].Path is not { } path)
        {
            note($"'{file}' has no picture {image}.");
            return GatesMode.NoFile;
        }

        return Printed(path, output, note);
    }

    private static int Printed(string path, TextWriter output, Action<string> note)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            output.WriteLine(JsonSerializer.Serialize(new ManualPictureOut(GateImages.TypeOf(path), Convert.ToBase64String(bytes)), ServerJsonContext.Default.ManualPictureOut));
            return GatesMode.Done;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note($"The picture could not be read: {e.Message}");
            return GatesMode.NotRead;
        }
    }

    private static string DataDir(Func<string, string?> env) => PanelSettings.FromEnvironment(Roles.RolesMode.Layered(env)).DataDir;
}
