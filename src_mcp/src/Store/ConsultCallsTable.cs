using CoaiMcp.Core.Notices;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Store;

/// <summary>What one consultant came to in one call.</summary>
/// <param name="Outcome">One of <see cref="CallOutcomes"/>.</param>
/// <param name="Reason">A word of <c>ConsultReasons</c>; empty for an answer.</param>
/// <param name="SinceUtc">Since when it does not answer, where a hello had already said so.</param>
/// <param name="RecordId">The conversation's row in <c>consultations</c>; empty where there is none.</param>
public sealed record ConsultCallModelRow(
    string Consultant,
    string Model,
    string Outcome,
    string Reason = "",
    string SinceUtc = "",
    string ResetUtc = "",
    long TokensIn = 0,
    long TokensOut = 0,
    double? CostUsd = null,
    string Advice = "",
    string RecordId = "");

/// <summary>One call of <c>cons</c> or <c>consask</c>.</summary>
public sealed record ConsultCallRow(
    string Id,
    string Tool,
    string Step,
    bool Mandatory,
    string SessionId,
    string RepoPath,
    string Branch,
    string CallerKind,
    string CallerModel,
    string StartedUtc,
    string EndedUtc,
    string Problem)
{
    public const string Cons = "cons";
    public const string ConsAsk = "consask";

    public string ConsultationId { get; init; } = string.Empty;

    public int Turn { get; init; }

    public string Kind { get; init; } = string.Empty;

    public string Plan { get; init; } = string.Empty;

    public string Epics { get; init; } = string.Empty;

    public IReadOnlyList<ConsultCallModelRow> Models { get; init; } = [];
}

/// <summary>What a consultant came to in a call, as the log says it.</summary>
public static class CallOutcomes
{
    public const string Answered = "answered";
    public const string Refused = "refused";
    public const string Failed = "failed";
    public const string TimedOut = "timed_out";
    public const string Cancelled = "cancelled";
    public const string Withheld = "withheld";

    /// <summary>A hello had said it does not answer, so the call was not made.</summary>
    public const string NotCalled = "not_called";
}

/// <summary>The writes of schema step 30. What a person or a model wrote goes in with its secrets taken out: the page shows it, and a log is copied and sent.</summary>
public static class ConsultCallsTable
{
    /// <summary>A call and its consultants, in one transaction: a call without them would read as one nobody was asked in.</summary>
    public static void Record(RoundsDb db, ConsultCallRow call)
    {
        using var whole = db.Transaction();
        Insert(db, call);
        for (var at = 0; at < call.Models.Count; at++)
        {
            Insert(db, call.Id, at, call.Models[at]);
        }

        whole.Commit();
    }

    /// <summary>One background hello, added to its day.</summary>
    public static void CountHello(RoundsDb db, DateTime nowUtc, string consultant, string model, bool answers)
    {
        using var write = db.Command();
        write.CommandText = """
            INSERT INTO consult_hellos (day, consultant, model, checks, failed) VALUES ($day, $consultant, $model, 1, $failed)
            ON CONFLICT(day, consultant, model) DO UPDATE SET checks = checks + 1, failed = failed + excluded.failed
            """;
        Bind(write, "$day", nowUtc.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        Bind(write, "$consultant", consultant);
        Bind(write, "$model", model);
        Bind(write, "$failed", answers ? 0 : 1);
        write.ExecuteNonQuery();
    }

    private static void Insert(RoundsDb db, ConsultCallRow call)
    {
        using var write = db.Command();
        write.CommandText = """
            INSERT INTO consult_calls (
                id, tool, step, mandatory, session_id, repo_path, branch, caller_kind, caller_model, started_utc, ended_utc, problem,
                consultation_id, turn, kind, plan, epics)
            VALUES (
                $id, $tool, $step, $mandatory, $session, $repo, $branch, $callerKind, $callerModel, $started, $ended, $problem,
                $consultation, $turn, $kind, $plan, $epics)
            """;
        Bind(write, "$id", call.Id);
        Bind(write, "$tool", call.Tool);
        Bind(write, "$step", call.Step);
        Bind(write, "$mandatory", call.Mandatory ? 1 : 0);
        Bind(write, "$session", call.SessionId);
        Bind(write, "$repo", call.RepoPath);
        Bind(write, "$branch", call.Branch);
        Bind(write, "$callerKind", call.CallerKind);
        Bind(write, "$callerModel", call.CallerModel);
        Bind(write, "$started", call.StartedUtc);
        Bind(write, "$ended", call.EndedUtc);
        Bind(write, "$problem", Redaction.SafeSource(call.Problem));
        Bind(write, "$consultation", call.ConsultationId);
        Bind(write, "$turn", call.Turn);
        Bind(write, "$kind", call.Kind);
        Bind(write, "$plan", call.Plan);
        Bind(write, "$epics", call.Epics);
        write.ExecuteNonQuery();
    }

    private static void Insert(RoundsDb db, string callId, int ordinal, ConsultCallModelRow model)
    {
        using var write = db.Command();
        write.CommandText = """
            INSERT INTO consult_call_models (
                call_id, ordinal, consultant, model, outcome, reason, since_utc, reset_utc, tokens_in, tokens_out, cost_usd, advice, record_id)
            VALUES ($call, $ordinal, $consultant, $model, $outcome, $reason, $since, $reset, $in, $out, $cost, $advice, $record)
            """;
        Bind(write, "$call", callId);
        Bind(write, "$ordinal", ordinal);
        Bind(write, "$consultant", model.Consultant);
        Bind(write, "$model", model.Model);
        Bind(write, "$outcome", model.Outcome);
        Bind(write, "$reason", model.Reason);
        Bind(write, "$since", model.SinceUtc);
        Bind(write, "$reset", model.ResetUtc);
        Bind(write, "$in", model.TokensIn);
        Bind(write, "$out", model.TokensOut);
        Bind(write, "$cost", model.CostUsd is { } usd ? usd : DBNull.Value);
        Bind(write, "$advice", QuestionConsultRowEntry.Bounded(Redaction.SafeSource(model.Advice)));
        Bind(write, "$record", model.RecordId);
        write.ExecuteNonQuery();
    }

    private static void Bind(SqliteCommand command, string name, object value) => command.Parameters.AddWithValue(name, value);
}
