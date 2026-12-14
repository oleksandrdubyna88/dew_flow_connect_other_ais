using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>The one JSON object a <c>--backup-restore</c> invocation prints on stdout. Fields that mean nothing for an answer are left out.</summary>
/// <param name="Result"><c>restored</c>, <c>verified</c>, <c>repaired</c>, <c>refused</c>, <c>failed</c> or <c>list</c>.</param>
/// <param name="Rounds">For <c>repaired</c>: the rounds the pass wrote into the database.</param>
/// <param name="RunId">For <c>started</c> (a detached restore) and for the answer read from its status file: the run.</param>
internal sealed record BackupRestoreAnswer(
    string Result,
    string? Reason = null,
    string? Sentence = null,
    string? Id = null,
    int? Files = null,
    long? Bytes = null,
    string? SeriesId = null,
    bool? Pinned = null,
    string? Target = null,
    IReadOnlyList<BackupListedPoint>? Points = null,
    IReadOnlyList<BackupListedSkip>? Skipped = null,
    int? Rounds = null,
    string? RunId = null)
{
    public const string StartedResult = "started";

    public const string ListResult = "list";

    public string ToJson() => JsonSerializer.Serialize(this, ServerJsonContext.Default.BackupRestoreAnswer);

    public static BackupRestoreAnswer Of(BackupRestoreResult result) => result.Ok ? Done(result) : new BackupRestoreAnswer(result.Result, result.Reason, result.Sentence);

    private static BackupRestoreAnswer Done(BackupRestoreResult result) =>
        new(result.Result, null, result.Sentence, result.Id, result.Files, result.Bytes, result.SeriesId, result.Pinned, result.Target.Length == 0 ? null : result.Target);

    public static BackupRestoreAnswer Of(BackupRestoreListing listing) => new(ListResult, Points: listing.Points, Skipped: listing.Skipped);
}
