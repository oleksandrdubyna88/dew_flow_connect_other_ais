using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Core.Notices;

namespace CoaiMcp.Hooks;

/// <summary>The reasons the hook could not try at all. Each is a closed code word, and the word is the subject of its notice.</summary>
internal static class AskHookFailures
{
    /// <summary>consask is switched off, its rows cannot be read, none is on, or the quota is spent.</summary>
    public const string ConsaskUnavailable = "consask-unavailable";

    /// <summary>The internal deadline came before the rows ended.</summary>
    public const string Deadline = "deadline";

    /// <summary>The one JSON object could not be written to stdout.</summary>
    public const string OutputNotWritten = "output-not-written";

    /// <summary>The road stopped on a fault nobody expected (a broken text, a store that failed): the person got the widget.</summary>
    public const string Unexpected = "unexpected";

    public static readonly IReadOnlyList<string> All = [ConsaskUnavailable, Deadline, OutputNotWritten, Unexpected];
}

/// <summary>
/// The notices of the hook (epoch 4 E1 SPEC E): <c>ask-hook-answered</c> and <c>ask-hook-not-settled</c> are outcomes, one for a call;
/// <c>ask-hook-failed</c> is a failure, at most one a day for each reason.
/// </summary>
/// <remarks>
/// <para><b>No toast, by the owner's answer 4 of 2026-12-02.</b> The server writes the line to <c>server-notices.jsonl</c> through
/// <see cref="ServerNotices.Append"/> and to no other place; the notifications page reads that file. Whether the page shows a line as a
/// toast is the extension's rule for its class, and this class is <c>outcome</c>.</para>
/// <para>Every string field passes <see cref="Redaction"/> where the line is written. The question texts are also cut here with the shared
/// <see cref="ServerNotice.Shortened"/>.</para>
/// <para>The once-a-day mark of a failure is a file of the hook's own folder, <c>failed-&lt;reason&gt;.day</c>, read and written under the lock of the
/// window store, so two calls of one second do not both write the notice.</para>
/// </remarks>
internal sealed class AskHookNotices(Func<ServerNotice, bool> write, QuestionWindowStore store, TimeProvider clock)
{
    private const string Source = "ask-hook";

    private const int QuestionShown = 120;

    /// <summary>One notice for an answered call: each question, the labels chosen and the rows that agreed.</summary>
    public bool Answered(string sessionId, IReadOnlyList<AskHookChoice> choices, IReadOnlyDictionary<string, string> modelOfRow) => write(new ServerNotice
    {
        Utc = ServerNotice.Iso(clock.GetUtcNow()),
        Class = "outcome",
        Source = Source,
        Code = ServerNoticeCodes.AskHookAnswered,
        Subject = SubjectOf(sessionId),
        Title = $"The consultants answered {choices.Count} question{(choices.Count == 1 ? string.Empty : "s")} of an AI session in your place",
        Detail = ServerNotice.Shortened(string.Join(" ", choices.Select((choice, at) => Line(at + 1, choice, modelOfRow))), Redaction.DetailLimit),
        Cure = "Nothing is needed. To stop this, set COAI_ASK_HOOK to 0. The AI got these answers as if you gave them.",
    });

    /// <summary>One notice for a call whose rows did not agree: the person got the widget.</summary>
    public bool NotSettled(string sessionId, int question, int launched, int valid) => write(new ServerNotice
    {
        Utc = ServerNotice.Iso(clock.GetUtcNow()),
        Class = "outcome",
        Source = Source,
        Code = ServerNoticeCodes.AskHookNotSettled,
        Subject = SubjectOf(sessionId),
        Title = valid == 0
            ? "No consultant could answer an AI question, so you were asked"
            : "The consultants did not agree on an AI question, so you were asked",
        Detail = valid == 0
            ? $"None of the {launched} launched row(s) gave a valid answer to question {question}: each failed, timed out or gave labels that were not offered. Claude Code showed its own question to you."
            : $"Question {question} had no answer that more than half of the {launched} launched row(s) gave; {valid} row(s) gave a valid answer. Claude Code showed its own question to you.",
        Cure = "Nothing is needed. You can answer the question that is on your screen.",
    });

    /// <summary>
    /// One notice for a failure, at most one a day for each reason. Answers whether a line was offered; a reason outside <see cref="AskHookFailures.All"/>
    /// is never written (it would become a file name).
    /// </summary>
    public bool Failed(string reason, string detail, CancellationToken ct = default)
    {
        if (!AskHookFailures.All.Contains(reason, StringComparer.Ordinal))
        {
            return false;
        }

        var today = clock.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var first = store.Locked(ct, () => FirstToday(reason, today));
        if (first is not true)
        {
            return false;
        }

        return write(new ServerNotice
        {
            Utc = ServerNotice.Iso(clock.GetUtcNow()),
            Class = "failure",
            Source = Source,
            Code = ServerNoticeCodes.AskHookFailed,
            Subject = reason,
            Title = TitleOf(reason),
            Detail = ServerNotice.Shortened(detail, Redaction.DetailLimit),
            Cure = "Claude Code showed its own question to you, so nothing is lost. Look at the consask settings, or set COAI_ASK_HOOK to 0 to stop the hook.",
        });
    }

    private bool FirstToday(string reason, string today)
    {
        var mark = Path.Combine(store.Folder, $"failed-{reason}.day");
        if (File.Exists(mark) && File.ReadAllText(mark).Trim() == today)
        {
            return false;
        }

        Runners.Files.AtomicFile.Write(mark, today);

        return true;
    }

    private static string TitleOf(string reason) => reason switch
    {
        AskHookFailures.ConsaskUnavailable => "The question hook could not ask the consultants: consask is off, has no row, or its quota is spent",
        AskHookFailures.Deadline => "The question hook ran out of time before the consultants answered",
        AskHookFailures.OutputNotWritten => "The question hook could not write its answer",
        _ => "The question hook stopped on a fault, so the person was asked",
    };

    private static string Line(int number, AskHookChoice choice, IReadOnlyDictionary<string, string> modelOfRow) =>
        $"Q{number} \"{ServerNotice.Shortened(choice.Question, QuestionShown)}\": {string.Join(" + ", choice.Labels)}; agreed: {string.Join(", ", choice.AgreeingRows.Select(row => modelOfRow.TryGetValue(row, out var model) && model.Length > 0 ? $"{row} ({model})" : row))}.{(choice.Why.Length > 0 ? $" Reason given: {choice.Why}" : string.Empty)}";

    /// <summary>The session as a short hash and the minute of the call: one line for each call, and never the session id itself.</summary>
    private string SubjectOf(string sessionId) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sessionId)))[..12] + "/" + clock.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
}
