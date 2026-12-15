using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>The one JSON object a <c>--backup</c> invocation prints on stdout (D13). Fields that mean nothing for an answer are left out.</summary>
/// <param name="Result"><c>done</c>, <c>failed</c>, <c>held</c>, <c>refused</c>, <c>nothingDue</c>, <c>started</c>, <c>sameVolume</c>, <c>series</c>.</param>
internal sealed record BackupModeAnswer(
    string Result,
    string? Reason = null,
    string? Sentence = null,
    string? RunId = null,
    string? SeriesId = null,
    string? Home = null,
    int? Files = null,
    long? Bytes = null,
    int? CopiedFiles = null,
    long? CopiedBytes = null,
    string? DatabaseEncoding = null)
{
    public const string NothingDue = "nothingDue";

    public const string Started = "started";

    public const string SameVolume = "sameVolume";

    public const string Series = "series";

    public string ToJson() => JsonSerializer.Serialize(this, ServerJsonContext.Default.BackupModeAnswer);

    public static BackupModeAnswer Of(BackupRunOutcome outcome) =>
        WithCounts(new BackupModeAnswer(outcome.Result, NullIfEmpty(outcome.Reason), NullIfEmpty(outcome.Sentence), NullIfEmpty(outcome.RunId)), outcome.Success);

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;

    private static BackupModeAnswer WithCounts(BackupModeAnswer answer, BackupSuccess? success) =>
        success is null
            ? answer
            : answer with { Files = success.Files, Bytes = success.Bytes, CopiedFiles = success.CopiedFiles, CopiedBytes = success.CopiedBytes, DatabaseEncoding = success.DatabaseEncoding };
}
