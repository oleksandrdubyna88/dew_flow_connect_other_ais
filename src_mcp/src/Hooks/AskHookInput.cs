using System.Text.Json;

namespace CoaiMcp.Hooks;

/// <summary>One option of a question: the label Claude Code takes back as the answer, and its description.</summary>
internal sealed record AskHookOption(string Label, string Description);

/// <summary>One question of the call. <see cref="Text"/> is also the KEY of the answers map.</summary>
internal sealed record AskHookQuestionItem(string Text, IReadOnlyList<AskHookOption> Options, bool MultiSelect);

/// <summary>
/// A call that passed every check. <see cref="ToolInputJson"/> is the tool input exactly as received: the output returns it with
/// the answers added, so the questions are never rebuilt from the parsed form.
/// </summary>
internal sealed record AskHookCall(
    string SessionId,
    string PermissionMode,
    string TranscriptPath,
    IReadOnlyList<AskHookQuestionItem> Questions,
    string ToolInputJson);

/// <summary>What the strict parse decided: a call, or a refusal named by a CODE WORD — never by any text of the input.</summary>
internal abstract record AskHookInputResult
{
    public sealed record Accepted(AskHookCall Call) : AskHookInputResult;

    public sealed record Refused(string Why) : AskHookInputResult;

    private AskHookInputResult() { }
}

/// <summary>The limits of the input, named once (SPEC B). A value past one is a refusal, never a cut.</summary>
internal static class AskHookLimits
{
    /// <summary>The most stdin the mode reads.</summary>
    public const int MaxStdinBytes = 256 * 1024;

    public const int MaxSessionIdChars = 128;

    public const int MinQuestions = 1;

    public const int MaxQuestions = 4;

    public const int MinOptions = 2;

    public const int MaxOptions = 4;

    /// <summary>Not measured: a limit that no real call came near in the spike. A question past it is a refusal, and the person gets the widget.</summary>
    public const int MaxQuestionChars = 500;

    public const int MaxLabelChars = 100;

    public const int MaxDescriptionChars = 400;
}

/// <summary>
/// The strict reader of the hook's stdin (SPEC B). Pure: no file, no folder, no clock. The first thing that is wrong ends it, and
/// the answer is a closed code word, so a refusal logs nothing of the input.
/// </summary>
/// <remarks>
/// <para>Accepted only: <c>hook_event_name</c> <c>PreToolUse</c>, <c>tool_name</c> <c>AskUserQuestion</c>, a <c>session_id</c> of 1 to
/// 128 characters with no control character, a <c>permission_mode</c> from the list given, and <c>tool_input.questions</c>: 1 to 4
/// questions, each a text and 2 to 4 options with a label. Two questions with one text are refused (the answers map is keyed by
/// the text), and so are two options of one question with one label.</para>
/// <para>The value of <c>cwd</c> and of <c>transcript_path</c> is carried as text and is not opened here.</para>
/// </remarks>
internal static class AskHookInput
{
    public const string Event = "PreToolUse";

    public const string Tool = "AskUserQuestion";

    /// <summary>One member twice in one object is a different text for two readers (the last wins in one, the first in another): refused (security verify E1S-10).</summary>
    private static readonly JsonDocumentOptions Strictly = new() { AllowDuplicateProperties = false };

    public static AskHookInputResult Parse(ReadOnlyMemory<byte> utf8, IReadOnlyCollection<string> answerModes) =>
        Parse(utf8, answerModes, AskHookSpikeFacts.MultiSelectSeparator);

    /// <param name="multiSelectSeparator">The measured join text of a multiSelect answer; null (not measured) refuses every call that has a multiSelect question.</param>
    public static AskHookInputResult Parse(ReadOnlyMemory<byte> utf8, IReadOnlyCollection<string> answerModes, string? multiSelectSeparator)
    {
        try
        {
            using var document = JsonDocument.Parse(utf8, Strictly);

            return Complete(Read(document.RootElement, answerModes, multiSelectSeparator), multiSelectSeparator);
        }
        catch (JsonException)
        {
            return Refuse("not-json");
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or FormatException)
        {
            // A string with a broken escape (a lone surrogate) throws when it is read as text: refused like any other broken input (E1S-2).
            return Refuse("bad-text");
        }
    }

    /// <summary>
    /// An accepted call is proven to print: the output is built once here with the first label of each question, so a member of <c>tool_input</c> that cannot be
    /// written (a broken escape in a text the parser does not read) refuses the call BEFORE any row is paid for and any window is reserved (E1S-2).
    /// </summary>
    private static AskHookInputResult Complete(AskHookInputResult read, string? separator)
    {
        if (read is not AskHookInputResult.Accepted accepted)
        {
            return read;
        }

        var sample = accepted.Call.Questions.Select(q => new AskHookChoice(q.Text, [q.Options[0].Label], [], string.Empty)).ToList();
        _ = AskHookVerdict.Output(accepted.Call, sample, separator);

        return read;
    }

    private static AskHookInputResult Read(JsonElement root, IReadOnlyCollection<string> answerModes, string? separator)
    {
        var (header, why) = Envelope(root, answerModes);
        if (header is not { } found)
        {
            return Refuse(why);
        }

        return Questions(found.Input, separator) switch
        {
            (var questions, null) => Accept(root, found, questions),
            (_, var reason) => Refuse(reason),
        };
    }

    /// <summary>The fields every accepted call has before its questions are read.</summary>
    private readonly record struct Header(string Session, string Mode, JsonElement Input);

    private static (Header? Header, string Why) Envelope(JsonElement root, IReadOnlyCollection<string> answerModes) =>
        Kind(root) is { } wrong ? (null, wrong) : Fields(root, answerModes);

    /// <summary>The code word for a root that is not an object, or is another event or another tool; null when the root is right.</summary>
    private static string? Kind(JsonElement root) =>
        root.ValueKind != JsonValueKind.Object ? "not-an-object"
        : Text(root, "hook_event_name") != Event ? "another-event"
        : Text(root, "tool_name") != Tool ? "another-tool"
        : null;

    private static (Header? Header, string Why) Fields(JsonElement root, IReadOnlyCollection<string> answerModes)
    {
        if (Session(root) is not { } session)
        {
            return (null, "bad-session-id");
        }

        if (Text(root, "permission_mode") is not { } mode || !answerModes.Contains(mode, StringComparer.Ordinal))
        {
            return (null, "mode-not-listed");
        }

        return root.TryGetProperty("tool_input", out var input) && input.ValueKind == JsonValueKind.Object
            ? (new Header(session, mode, input), string.Empty)
            : (null, "no-tool-input");
    }

    private static string? Session(JsonElement root) =>
        Text(root, "session_id") is { Length: > 0 and <= AskHookLimits.MaxSessionIdChars } session && !HasControl(session) ? session : null;

    private static AskHookInputResult Accept(JsonElement root, Header header, IReadOnlyList<AskHookQuestionItem> questions) =>
        new AskHookInputResult.Accepted(
            new AskHookCall(header.Session, header.Mode, Text(root, "transcript_path") ?? string.Empty, questions, header.Input.GetRawText()));

    private static (IReadOnlyList<AskHookQuestionItem> Questions, string? Why) Questions(JsonElement input, string? separator)
    {
        if (!input.TryGetProperty("questions", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return ([], "no-questions");
        }

        var count = list.GetArrayLength();
        if (count < AskHookLimits.MinQuestions || count > AskHookLimits.MaxQuestions)
        {
            return ([], "question-count");
        }

        var questions = new List<AskHookQuestionItem>(count);
        foreach (var element in list.EnumerateArray())
        {
            var (question, why) = Question(element, separator);
            if (question is null)
            {
                return ([], why);
            }

            questions.Add(question);
        }

        return questions.Select(q => q.Text).Distinct(StringComparer.Ordinal).Count() == questions.Count
            ? (questions, null)
            : ([], "same-question-text");
    }

    private static (AskHookQuestionItem? Question, string Why) Question(JsonElement element, string? separator)
    {
        if (element.ValueKind != JsonValueKind.Object || Text(element, "question") is not { Length: > 0 and <= AskHookLimits.MaxQuestionChars } text
            || HasControl(text) || string.IsNullOrWhiteSpace(text))
        {
            return (null, "bad-question-text");
        }

        if (!OptionalFlag(element, "multiSelect", out var multi))
        {
            return (null, "bad-multi-select");
        }

        if (multi && separator is null)
        {
            return (null, "multi-select-not-measured");
        }

        if (!element.TryGetProperty("options", out var list) || list.ValueKind != JsonValueKind.Array
            || list.GetArrayLength() is < AskHookLimits.MinOptions or > AskHookLimits.MaxOptions)
        {
            return (null, "option-count");
        }

        var options = new List<AskHookOption>();
        foreach (var one in list.EnumerateArray())
        {
            if (Option(one, multi ? separator : null) is not { } option)
            {
                return (null, "bad-option");
            }

            options.Add(option);
        }

        return options.Select(o => o.Label).Distinct(StringComparer.Ordinal).Count() == options.Count
            ? (new AskHookQuestionItem(text, options, multi), string.Empty)
            : (null, "same-label");
    }

    private static AskHookOption? Option(JsonElement element, string? multiSeparator)
    {
        if (element.ValueKind != JsonValueKind.Object
            || Text(element, "label") is not { Length: > 0 and <= AskHookLimits.MaxLabelChars } label
            || HasControl(label) || string.IsNullOrWhiteSpace(label)
            || (multiSeparator is not null && label.Contains(multiSeparator, StringComparison.Ordinal)))
        {
            return null;
        }

        return DescriptionOf(element) is { } description ? new AskHookOption(label, description) : null;
    }

    /// <summary>The description text: absent is empty; present and not a string, too long or holding a control character (a line break and a tab are allowed here) is a fault, which is null.</summary>
    private static string? DescriptionOf(JsonElement element)
    {
        if (!element.TryGetProperty("description", out var written))
        {
            return string.Empty;
        }

        var text = written.ValueKind == JsonValueKind.String ? written.GetString() : null;

        return text is { Length: <= AskHookLimits.MaxDescriptionChars } && !text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) ? text : null;
    }

    /// <summary>A string property, or null when the property is absent or not a string.</summary>
    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>A boolean property that may be absent (false); present and not a boolean is a fault.</summary>
    private static bool OptionalFlag(JsonElement element, string name, out bool value)
    {
        value = false;
        if (!element.TryGetProperty(name, out var found))
        {
            return true;
        }

        value = found.ValueKind == JsonValueKind.True;

        return found.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }

    private static bool HasControl(string text) => text.Any(char.IsControl);

    private static AskHookInputResult.Refused Refuse(string why) => new(why);
}
