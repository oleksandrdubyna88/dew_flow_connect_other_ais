using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Store;

namespace CoaiMcp.Server.Gates;

/// <summary>
/// Gate files and decisions as rows of the rounds database (schema step 28, issue #1228), for analysis. The folder of a gate file is the only input and stays the authority, so every write is a whole one, may be
/// repeated, and may fail: it goes through <see cref="Projection"/>, and the next start of a server writes what is missing (<see cref="CatchUp"/>).
/// </summary>
internal sealed class GateProjection(string dataDir, Serilog.ILogger log)
{
    private readonly Projection _projection = new(dataDir, log);

    /// <summary>A file that was shown, and whose meta says enough for a row.</summary>
    private static bool HasRow(GateMeta meta) => meta.FinalSha256 is { Length: > 0 } && meta.Cards is not null && GateFiles.GateOf(meta.Gate) is not null;

    /// <summary>Records the shown file in <paramref name="folder"/> as it stands on disk now. False when it is not in the database: that did not take it, or the folder could not be read.</summary>
    public bool Write(string folder)
    {
        if (GateFiles.ReadMeta(folder) is not { } meta || !HasRow(meta))
        {
            return false;
        }

        var written = false;
        _projection.Write(
            db =>
            {
                Record(db, meta, GateFiles.ReadChoice(folder));
                written = true;
            },
            $"gate file {meta.FileId}");
        return written;
    }

    /// <summary>
    /// Records every shown file whose row is missing or behind: the files from before the tables, a write that failed, a choice that an older server recorded. A row that says what the files say is left alone. No gate file, no database.
    /// </summary>
    public int CatchUp(CancellationToken ct = default)
    {
        var shown = GateFiles.All(dataDir).Where(file => HasRow(file.Meta)).ToList();
        var recorded = 0;
        if (shown.Count == 0)
        {
            return recorded;
        }

        _projection.Write(
            db =>
            {
                var standing = GateFilesTable.Standing(db);
                foreach (var (folder, meta) in shown)
                {
                    ct.ThrowIfCancellationRequested();
                    var choice = GateFiles.ReadChoice(folder);
                    if (standing.TryGetValue(meta.FileId, out var row) && row == (GateStates.Of(meta, choice), choice?.Choice ?? string.Empty))
                    {
                        continue;
                    }

                    try
                    {
                        Record(db, meta, choice);
                        recorded++;
                    }
                    catch (Exception e) when (e is not (OperationCanceledException or Microsoft.Data.Sqlite.SqliteException))
                    {
                        // A meta.json damaged by hand (a card that is null) costs its own row only; a database that fails ends the pass.
                        log.Warning(e, "the gate file {File} has no row: its meta.json is damaged", meta.FileId);
                    }
                }
            },
            "the gate files of this data folder");
        return recorded;
    }

    /// <summary>One <see cref="CatchUp"/> when a server starts: in the background and never fatal.</summary>
    public static Task CatchUpInBackground(string dataDir, Serilog.ILogger log, CancellationToken ct) => Task.Run(
        () =>
        {
            try
            {
                if (new GateProjection(dataDir, log).CatchUp(ct) is > 0 and var recorded)
                {
                    log.Information("{Count} gate file(s) were recorded in the database", recorded);
                }

                new ManualTests.ManualProjection(dataDir, log).CatchUp();
            }
            catch (Exception e)
            {
                // The detached edge: a data folder that cannot be listed is a line in the log and a retry at the next start.
                log.Warning(e, "the gate files could not be compared with the database");
            }
        },
        CancellationToken.None);

    private static void Record(RoundsDb db, GateMeta meta, GateChoiceRecord? choice) => GateFilesTable.Record(
        db,
        new GateFileRow(
            meta.FileId, meta.SessionId, meta.RepoPath, meta.Branch, meta.Gate, RoundMachine.StageOf(GateFiles.GateOf(meta.Gate)!.Value).ToString(), meta.FileNumber, meta.Title,
            meta.PlanSha256, meta.FinalSha256, meta.Picker, Stamp(meta.Created), Stamp(meta.Shown), meta.Recommended, GateStates.Of(meta, choice),
            choice?.Choice ?? string.Empty, meta.Cards.FirstOrDefault(card => card.Id == choice?.Choice)?.Name ?? string.Empty, choice?.By ?? string.Empty, Stamp(choice?.Time),
            choice is null ? string.Empty : GateImages.Words(choice), Listed(choice?.Reasons ?? [])),
        [.. meta.Cards.Select(card => new GateVariantRow(card.Id, card.Name, card.Summary, Listed(card.Good), Listed(card.Bad), card.Effort, card.Risk))]);

    private static string Listed(IReadOnlyList<string> texts) => JsonSerializer.Serialize(texts, ServerJsonContext.Default.IReadOnlyListString);

    private static string Stamp(DateTime? utc) =>
        utc is { } at ? ServerNotice.Iso(new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc))) : string.Empty;
}
