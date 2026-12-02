using System.Text;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using CoaiMcp.Store;

namespace CoaiMcp.Hooks;

/// <summary>The question for the rows, or why there is none. <see cref="Why"/> is a code word, never a text of the input.</summary>
internal abstract record AskHookAsk
{
    public sealed record Question(string Text) : AskHookAsk;

    public sealed record Refused(string Why) : AskHookAsk;

    private AskHookAsk() { }
}

/// <summary>
/// The consask question and context made from the tool input (epoch 4 E1 SPEC D1 and D2). Pure except for the one transcript read.
/// </summary>
/// <remarks>
/// <para><b>The question</b> is the prompt <c>ask-hook</c> (<see cref="PromptId"/>, embedded; a person may override it like every prompt) and then each
/// question with its number from 1, its option labels and descriptions and its multiSelect flag. It asks for one JSON object
/// <c>{answers:[{index,labels,why}]}</c>. A question that does not fit <see cref="QuestionConsultService.MaxQuestionBytes"/>, or that holds the
/// shape of a secret (<see cref="Redaction.FirstSecretClass"/>), is REFUSED and never cut or redacted: a cut label could no longer be a label that was
/// offered, and the call then prints nothing.</para>
/// <para><b>The context</b> is the options again and the last assistant text of the session transcript, cut to
/// <see cref="QuestionConsultService.MaxContextBytes"/> and passed through <see cref="Redaction.SafeSource"/>. The transcript is opened only when its
/// real path is inside the Claude projects folder of this user (<see cref="ClaudeHome"/>); a transcript that cannot be read gives the options only.</para>
/// </remarks>
internal static class AskHookQuestion
{
    /// <summary>The id of the prompt in <see cref="RolePrompts"/>; the text is <c>Hooks/ask-hook.md</c>.</summary>
    public const string PromptId = "ask-hook";

    /// <summary>The most transcript this reads: a session file past it gives the options only.</summary>
    public const long MaxTranscriptBytes = 128L * 1024 * 1024;

    private const string AssistantCut = "[…cut]";

    public static AskHookAsk Ask(AskHookCall call, string instruction)
    {
        var text = new StringBuilder(instruction.Trim()).AppendLine().AppendLine();
        for (var q = 0; q < call.Questions.Count; q++)
        {
            Append(text, q + 1, call.Questions[q], withDescriptions: true);
        }

        var question = text.ToString().TrimEnd();
        if (Encoding.UTF8.GetByteCount(question) > QuestionConsultService.MaxQuestionBytes)
        {
            return new AskHookAsk.Refused("question-too-long");
        }

        return Redaction.FirstSecretClass(question).Length > 0 ? new AskHookAsk.Refused("secret-shape") : new AskHookAsk.Question(question);
    }

    /// <summary>The context: the options again, then the last words of the assistant — never more than <see cref="QuestionConsultService.MaxContextBytes"/>.</summary>
    public static string Context(AskHookCall call, string lastAssistantText)
    {
        var text = new StringBuilder("The options again, one question after the other:").AppendLine();
        for (var q = 0; q < call.Questions.Count; q++)
        {
            Append(text, q + 1, call.Questions[q], withDescriptions: false);
        }

        if (lastAssistantText.Length > 0)
        {
            text.AppendLine("The last thing the AI wrote to the person before it asked:").Append(Redaction.SafeSource(lastAssistantText));
        }

        return FeatureContext.Within(text.ToString().TrimEnd(), QuestionConsultService.MaxContextBytes, AssistantCut).Text;
    }

    private static void Append(StringBuilder text, int number, AskHookQuestionItem question, bool withDescriptions)
    {
        text.Append("Question ").Append(number).Append(question.MultiSelect ? " (several labels may be chosen): " : " (exactly one label): ").AppendLine(question.Text);
        foreach (var option in question.Options)
        {
            text.Append("- \"").Append(option.Label).Append('"');
            if (withDescriptions && option.Description.Length > 0)
            {
                text.Append(": ").Append(option.Description);
            }

            text.AppendLine();
        }

        text.AppendLine();
    }

    /// <summary>
    /// The last assistant text of the session transcript, or empty: when the path is not inside the projects folder, is no regular file, is too big
    /// or cannot be read. The path is judged by its REAL path (every link followed), and a link as the last name is refused.
    /// </summary>
    public static string LastAssistantText(string transcriptPath, ClaudeHome home, string sessionId)
    {
        if (!LooksLikeThisSessionsTranscript(transcriptPath, home, sessionId))
        {
            return string.Empty;
        }

        var root = RealPath.Resolve(home.ProjectsDir);
        var file = RealPath.Resolve(transcriptPath);
        if (!root.Ok || !file.Ok || !RealPath.IsInside(root.Path, file.Path, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            return string.Empty;
        }

        try
        {
            var info = new FileInfo(file.Path);

            return info.Exists && info.Length <= MaxTranscriptBytes ? Last(file.Path) : string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.Text.Json.JsonException)
        {
            // Also a broken text escape in a line (E1S-2): a transcript that cannot be read gives the options only.
            return string.Empty;
        }
    }

    /// <summary>
    /// The judgement of the TEXT of the path, before any disk access (security verify E1S-6): rooted, no <c>..</c> part, no UNC or device prefix on Windows (it would make this
    /// machine connect to another host while the real path is walked), STARTING with the projects folder, and named <c>&lt;session_id&gt;.jsonl</c> — the transcript of this
    /// session, not of another project or another session.
    /// </summary>
    internal static bool LooksLikeThisSessionsTranscript(string transcriptPath, ClaudeHome home, string sessionId)
    {
        if (transcriptPath.Length == 0 || sessionId.Length == 0 || !Path.IsPathRooted(transcriptPath))
        {
            return false;
        }

        char[] separators = ['/', '\\'];
        if (OperatingSystem.IsWindows() && (transcriptPath.StartsWith(@"\\", StringComparison.Ordinal) || transcriptPath.StartsWith("//", StringComparison.Ordinal)))
        {
            return false;
        }

        if (transcriptPath.Split(separators).Contains(".."))
        {
            return false;
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var folder = home.ProjectsDir.TrimEnd(separators);

        return folder.Length > 0
            && transcriptPath.StartsWith(folder, comparison)
            && transcriptPath.Length > folder.Length && separators.Contains(transcriptPath[folder.Length])
            && string.Equals(Path.GetFileName(transcriptPath), sessionId + ".jsonl", StringComparison.Ordinal);
    }

    /// <summary>One pass over the lines of the transcript through the shared reader; the last assistant entry that carries text wins.</summary>
    private static string Last(string file)
    {
        var last = string.Empty;
        foreach (var line in TranscriptLines.ReadShared(file))
        {
            if (!line.Contains("\"assistant\"", StringComparison.Ordinal) || !TranscriptLines.TryParse(line, out var document))
            {
                continue;
            }

            using (document)
            {
                if (JsonText.StringProperty(document.RootElement, "type") == "assistant" && TextOf(document.RootElement) is { Length: > 0 } said)
                {
                    last = said;
                }
            }
        }

        return last;
    }

    private static string TextOf(System.Text.Json.JsonElement root)
    {
        var content = JsonText.Child(JsonText.Child(root, "message"), "content");
        if (content.ValueKind == System.Text.Json.JsonValueKind.String)
        {
            return content.GetString() ?? string.Empty;
        }

        return content.ValueKind == System.Text.Json.JsonValueKind.Array
            ? string.Join('\n', content.EnumerateArray().Where(block => JsonText.StringProperty(block, "type") == "text").Select(block => JsonText.StringProperty(block, "text")).Where(piece => piece.Length > 0))
            : string.Empty;
    }
}
