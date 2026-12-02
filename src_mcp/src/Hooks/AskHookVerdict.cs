using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;

namespace CoaiMcp.Hooks;

/// <summary>What one LAUNCHED row gave back: its id, its model, and the text it answered (empty when it failed, timed out or was refused).</summary>
internal sealed record AskHookRowAnswer(string RowId, string Model, string Text);

/// <summary>The labels chosen for one question, and the rows whose answer agreed with them.</summary>
internal sealed record AskHookChoice(string Question, IReadOnlyList<string> Labels, IReadOnlyList<string> AgreeingRows, string Why);

/// <summary>What the verdict is: every question settled, or nothing.</summary>
internal abstract record AskHookVerdictResult
{
    /// <summary><see cref="Choices"/> holds one entry for each question, in question order.</summary>
    public sealed record Settled(IReadOnlyList<AskHookChoice> Choices) : AskHookVerdictResult;

    /// <summary>At least one question has no strict majority. <see cref="Question"/> is its number from 1.</summary>
    public sealed record NotSettled(int Question, int Launched, int Valid) : AskHookVerdictResult;

    private AskHookVerdictResult() { }
}

/// <summary>
/// The verdict of the rows (epoch 4 E1 SPEC D4 and D5). Pure.
/// </summary>
/// <remarks>
/// <para>A row answer is valid only when it is ONE JSON object <c>{"answers":[{"index","labels","why"}]}</c> with one entry for each question
/// (index from 1, none twice, none missing) and every label exactly one of the labels OFFERED for that question: one label for a single-choice
/// question, one or more for <c>multiSelect</c>. One fault makes the whole row invalid. A single code fence around the object is allowed, because
/// models add one; any other text before or after the object makes the row invalid.</para>
/// <para>A question is settled when MORE THAN HALF of the LAUNCHED rows gave the same label set. A row that failed or answered badly is counted as
/// launched (SPEC section 1, decision 2): with one row, that row decides; with two, both must agree; one valid answer of three is no answer.</para>
/// <para><b>All questions or none.</b> One question without a majority makes the result <see cref="AskHookVerdictResult.NotSettled"/>: no partial
/// answers map is ever printed, because Claude Code would treat the missing answers as left unanswered and never show the widget for them.</para>
/// <para>The output holds only labels that were offered. The <c>why</c> of a row never reaches it.</para>
/// </remarks>
internal static class AskHookVerdict
{
    private const int MaxWhyChars = 300;

    public static AskHookVerdictResult Decide(AskHookCall call, IReadOnlyList<AskHookRowAnswer> launched)
    {
        var votes = launched.Select(row => (Row: row, Labels: Read(call, row.Text))).ToList();
        var valid = votes.Count(vote => vote.Labels is not null);
        var choices = new List<AskHookChoice>();
        for (var q = 0; q < call.Questions.Count; q++)
        {
            if (Majority(call.Questions[q], q, votes, launched.Count) is not { } choice)
            {
                return new AskHookVerdictResult.NotSettled(q + 1, launched.Count, valid);
            }

            choices.Add(choice);
        }

        return new AskHookVerdictResult.Settled(choices);
    }

    private static AskHookChoice? Majority(AskHookQuestionItem question, int at, List<(AskHookRowAnswer Row, RowLabels? Labels)> votes, int launched)
    {
        var groups = votes.Where(vote => vote.Labels is not null)
            .GroupBy(vote => string.Join('\u0001', vote.Labels!.For(at)))
            .OrderByDescending(group => group.Count())
            .ToList();
        if (groups.Count == 0 || groups[0].Count() * 2 <= launched)
        {
            return null;
        }

        var first = groups[0].First();

        return new AskHookChoice(question.Text, first.Labels!.For(at), [.. groups[0].Select(vote => vote.Row.RowId)], first.Labels.WhyOf(at));
    }

    /// <summary>One valid row: for each question, its labels in the order the options were offered, and its reason.</summary>
    private sealed record RowLabels(IReadOnlyList<IReadOnlyList<string>> Labels, IReadOnlyList<string> Whys)
    {
        public IReadOnlyList<string> For(int question) => Labels[question];

        public string WhyOf(int question) => Whys[question];
    }

    private static RowLabels? Read(AskHookCall call, string text)
    {
        try
        {
            using var document = JsonDocument.Parse(Unfenced(text));

            return Strict(call, document.RootElement);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException)
        {
            // A broken text escape (a lone surrogate) throws when the text is read: the row is invalid, nothing more — one row never stops the others (E1S-2).
            return null;
        }
    }

    private static RowLabels? Strict(AskHookCall call, JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("answers", out var answers)
            || answers.ValueKind != JsonValueKind.Array || answers.GetArrayLength() != call.Questions.Count)
        {
            return null;
        }

        var labels = new IReadOnlyList<string>?[call.Questions.Count];
        var whys = new string[call.Questions.Count];
        foreach (var entry in answers.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("index", out var index) || index.ValueKind != JsonValueKind.Number || !index.TryGetInt32(out var number)
                || number < 1 || number > call.Questions.Count || labels[number - 1] is not null
                || Chosen(call.Questions[number - 1], entry) is not { } chosen)
            {
                return null;
            }

            labels[number - 1] = chosen;
            whys[number - 1] = WhyOf(entry);
        }

        return labels.All(one => one is not null) ? new RowLabels([.. labels!], whys) : null;
    }

    /// <summary>The labels of one entry in the order the options were offered, or null when any is not an offered label, one repeats, or the count does not fit the kind of question.</summary>
    private static IReadOnlyList<string>? Chosen(AskHookQuestionItem question, JsonElement entry)
    {
        if (!entry.TryGetProperty("labels", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var given = new List<string>();
        foreach (var one in list.EnumerateArray())
        {
            if (one.ValueKind != JsonValueKind.String || question.Options.All(option => option.Label != one.GetString()) || given.Contains(one.GetString()!))
            {
                return null;
            }

            given.Add(one.GetString()!);
        }

        return given.Count == 0 || (!question.MultiSelect && given.Count != 1)
            ? null
            : [.. question.Options.Select(option => option.Label).Where(given.Contains)];
    }

    private static string WhyOf(JsonElement entry) =>
        entry.TryGetProperty("why", out var why) && why.ValueKind == JsonValueKind.String ? Redaction.SafeText(why.GetString() ?? string.Empty, MaxWhyChars) : string.Empty;

    /// <summary>The text without ONE surrounding code fence, when it has one; any other text is left as it is and fails the parse.</summary>
    private static string Unfenced(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal) || !trimmed.EndsWith("```", StringComparison.Ordinal) || trimmed.Length < 6)
        {
            return trimmed;
        }

        var inner = trimmed[3..^3];
        var newline = inner.IndexOf('\n');

        return newline >= 0 && inner[..newline].Trim().All(char.IsAsciiLetter) ? inner[(newline + 1)..].Trim() : trimmed;
    }

    /// <summary>
    /// The one JSON object the hook prints: <c>hookSpecificOutput</c> with <c>permissionDecision allow</c> and <c>updatedInput</c> — the tool input as
    /// received, plus <c>answers</c> keyed by the question text. A single choice is the label; <c>multiSelect</c> joins the labels with
    /// <see cref="AskHookSpikeFacts.MultiSelectSeparator"/> (not measured yet: such a call is refused at the input).
    /// </summary>
    public static string Output(AskHookCall call, IReadOnlyList<AskHookChoice> choices) => Output(call, choices, AskHookSpikeFacts.MultiSelectSeparator);

    /// <param name="separator">The join text of a multiSelect answer; null (not measured) throws for a multiSelect question — the input check refuses such a call first.</param>
    public static string Output(AskHookCall call, IReadOnlyList<AskHookChoice> choices, string? separator)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("hookSpecificOutput");
            json.WriteString("hookEventName", AskHookInput.Event);
            json.WriteString("permissionDecision", "allow");
            json.WriteStartObject("updatedInput");
            using (var input = JsonDocument.Parse(call.ToolInputJson))
            {
                foreach (var property in input.RootElement.EnumerateObject().Where(p => p.Name != "answers"))
                {
                    property.WriteTo(json);
                }
            }

            json.WriteStartObject("answers");
            for (var q = 0; q < call.Questions.Count; q++)
            {
                json.WriteString(call.Questions[q].Text, AnswerText(call.Questions[q], choices[q], separator));
            }

            json.WriteEndObject();
            json.WriteEndObject();
            json.WriteEndObject();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static string AnswerText(AskHookQuestionItem question, AskHookChoice choice, string? separator) =>
        !question.MultiSelect ? choice.Labels.Single()
        : separator is null ? throw new InvalidOperationException("the multiSelect format is not measured")
        : string.Join(separator, choice.Labels);
}
