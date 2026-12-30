using Microsoft.Data.Sqlite;

namespace CoaiMcp.Store;

/// <summary>One row of <c>gate_files</c> (schema step 28): a shown gate file and, once there is one, the decision. A field that is empty means "not yet" or "not known".</summary>
internal sealed record GateFileRow(
    string FileId, string SessionId, string RepoPath, string Branch, string Gate, string Stage, int FileNumber, string Title,
    string PlanSha256, string FinalSha256, string Picker, string DrawnUtc, string ShownUtc, string Recommended, string State,
    string Chosen, string ChosenName, string DecidedBy, string DecidedUtc, string Note, string Reasons);

/// <summary>One row of <c>gate_variants</c>: a variant as it was offered. <see cref="Good"/> and <see cref="Bad"/> are JSON lists.</summary>
internal sealed record GateVariantRow(string Id, string Name, string Summary, string Good, string Bad, string Effort, string Risk);

/// <summary>
/// The writer of schema step 28: a gate file rewritten whole from its folder, which is the authority; every call is best-effort by the caller's <see cref="Projection"/>. It reaches the connection through
/// <see cref="RoundsDb.Command"/>, as <see cref="RoleJobsTable"/> does.
/// </summary>
internal static class GateFilesTable
{
    /// <summary>Where every recorded file stands: its state and its choice, by file id.</summary>
    public static IReadOnlyDictionary<string, (string State, string Chosen)> Standing(RoundsDb db)
    {
        using var read = db.Command();
        read.CommandText = "SELECT file_id, state, chosen FROM gate_files";
        using var rows = read.ExecuteReader();
        var standing = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        while (rows.Read())
        {
            standing[rows.GetString(0)] = (rows.GetString(1), rows.GetString(2));
        }

        return standing;
    }

    /// <summary>Adds the file and its variants, or completes the row with what the folder says now, in one transaction.</summary>
    /// <remarks>
    /// A decision is made once and never changes. So a row that has one takes only a write that has it too: the write of <c>show_variants</c> may land after the one of the person's click, and it read the folder before.
    /// </remarks>
    public static void Record(RoundsDb db, GateFileRow file, IReadOnlyList<GateVariantRow> variants)
    {
        using var transaction = db.Transaction();
        Upsert(db, transaction, file);
        for (var i = 0; i < variants.Count; i++)
        {
            Insert(db, transaction, file.FileId, i + 1, variants[i]);
        }

        transaction.Commit();
    }

    private static void Upsert(RoundsDb db, SqliteTransaction transaction, GateFileRow f)
    {
        using var write = db.Command();
        write.Transaction = transaction;
        write.CommandText = """
            INSERT INTO gate_files (
                file_id, session_id, repo_path, branch, gate, stage, file_number, title, plan_sha256, final_sha256, picker, drawn_utc, shown_utc, recommended, state,
                chosen, chosen_name, decided_by, decided_utc, note, reasons)
            VALUES (
                $id, $session, $repo, $branch, $gate, $stage, $number, $title, $plan, $sha, $picker, $drawn, $shown, $recommended, $state,
                $chosen, $chosenName, $by, $decided, $note, $reasons)
            ON CONFLICT(file_id) DO UPDATE SET
                state = excluded.state, chosen = excluded.chosen, chosen_name = excluded.chosen_name, decided_by = excluded.decided_by,
                decided_utc = excluded.decided_utc, note = excluded.note, reasons = excluded.reasons
            WHERE gate_files.chosen = '' OR excluded.chosen <> ''
            """;
        write.Parameters.AddWithValue("$id", f.FileId);
        write.Parameters.AddWithValue("$session", f.SessionId);
        write.Parameters.AddWithValue("$repo", f.RepoPath);
        write.Parameters.AddWithValue("$branch", f.Branch);
        write.Parameters.AddWithValue("$gate", f.Gate);
        write.Parameters.AddWithValue("$stage", f.Stage);
        write.Parameters.AddWithValue("$number", f.FileNumber);
        write.Parameters.AddWithValue("$title", f.Title);
        write.Parameters.AddWithValue("$plan", f.PlanSha256);
        write.Parameters.AddWithValue("$sha", f.FinalSha256);
        write.Parameters.AddWithValue("$picker", f.Picker);
        write.Parameters.AddWithValue("$drawn", f.DrawnUtc);
        write.Parameters.AddWithValue("$shown", f.ShownUtc);
        write.Parameters.AddWithValue("$recommended", f.Recommended);
        write.Parameters.AddWithValue("$state", f.State);
        write.Parameters.AddWithValue("$chosen", f.Chosen);
        write.Parameters.AddWithValue("$chosenName", f.ChosenName);
        write.Parameters.AddWithValue("$by", f.DecidedBy);
        write.Parameters.AddWithValue("$decided", f.DecidedUtc);
        write.Parameters.AddWithValue("$note", f.Note);
        write.Parameters.AddWithValue("$reasons", f.Reasons);
        write.ExecuteNonQuery();
    }

    /// <summary>A shown file never changes, so a variant that is there stays as it is.</summary>
    private static void Insert(RoundsDb db, SqliteTransaction transaction, string fileId, int ordinal, GateVariantRow v)
    {
        using var write = db.Command();
        write.Transaction = transaction;
        write.CommandText = """
            INSERT INTO gate_variants (file_id, ordinal, variant_id, name, summary, good, bad, effort, risk)
            VALUES ($file, $ordinal, $id, $name, $summary, $good, $bad, $effort, $risk)
            ON CONFLICT(file_id, variant_id) DO NOTHING
            """;
        write.Parameters.AddWithValue("$file", fileId);
        write.Parameters.AddWithValue("$ordinal", ordinal);
        write.Parameters.AddWithValue("$id", v.Id);
        write.Parameters.AddWithValue("$name", v.Name);
        write.Parameters.AddWithValue("$summary", v.Summary);
        write.Parameters.AddWithValue("$good", v.Good);
        write.Parameters.AddWithValue("$bad", v.Bad);
        write.Parameters.AddWithValue("$effort", v.Effort);
        write.Parameters.AddWithValue("$risk", v.Risk);
        write.ExecuteNonQuery();
    }
}
