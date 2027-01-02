namespace CoaiMcp.Store;

/// <summary>One row of <c>manual_rounds</c> (schema step 29): a round of manual tests and where it stands.</summary>
internal sealed record ManualRoundRow(
    string FileId, string Record, string SessionId, string RepoPath, string Branch, int Round, string Kind, string Title, string Sha, string Target, string Version,
    string ShownUtc, string State, string SentUtc);

/// <summary>One row of <c>manual_answers</c>: what the person answered to one test. <see cref="Comment"/> is the address the agent recorded for a skip.</summary>
internal sealed record ManualAnswerRow(string Test, int Ordinal, string Title, string Answer, string Words, int Pictures, string Comment);

/// <summary>The writer of schema step 29: a round rewritten whole from its folder, which is the authority.</summary>
internal static class ManualTestsTable
{
    public static void Record(RoundsDb db, ManualRoundRow round, IReadOnlyList<ManualAnswerRow> answers)
    {
        using var transaction = db.Transaction();
        Run(db, transaction, """
            INSERT INTO manual_rounds (file_id, record, session_id, repo_path, branch, round, kind, title, sha, target, version, shown_utc, state, sent_utc)
            VALUES ($file, $record, $session, $repo, $branch, $round, $kind, $title, $sha, $target, $version, $shown, $state, $sent)
            ON CONFLICT(file_id) DO UPDATE SET state = excluded.state, sent_utc = excluded.sent_utc WHERE manual_rounds.sent_utc = ''
            """,
            ("$file", round.FileId), ("$record", round.Record), ("$session", round.SessionId), ("$repo", round.RepoPath), ("$branch", round.Branch), ("$round", round.Round),
            ("$kind", round.Kind), ("$title", round.Title), ("$sha", round.Sha), ("$target", round.Target), ("$version", round.Version), ("$shown", round.ShownUtc),
            ("$state", round.State), ("$sent", round.SentUtc));
        foreach (var answer in answers)
        {
            Run(db, transaction, """
                INSERT INTO manual_answers (file_id, test, ordinal, title, answer, words, pictures, comment)
                VALUES ($file, $test, $ordinal, $title, $answer, $words, $pictures, $comment)
                ON CONFLICT(file_id, test) DO UPDATE SET comment = excluded.comment WHERE excluded.comment <> ''
                """,
                ("$file", round.FileId), ("$test", answer.Test), ("$ordinal", answer.Ordinal), ("$title", answer.Title), ("$answer", answer.Answer), ("$words", answer.Words),
                ("$pictures", answer.Pictures), ("$comment", answer.Comment));
        }

        transaction.Commit();
    }

    private static void Run(RoundsDb db, Microsoft.Data.Sqlite.SqliteTransaction transaction, string sql, params (string Name, object Value)[] values)
    {
        using var write = db.Command();
        write.Transaction = transaction;
        write.CommandText = sql;
        foreach (var (name, value) in values)
        {
            write.Parameters.AddWithValue(name, value);
        }

        write.ExecuteNonQuery();
    }
}
