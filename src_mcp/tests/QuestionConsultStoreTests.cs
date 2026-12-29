using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The question record (PLAN_question_consultant.md, S2 acceptance 3 and D14 d): written whole, read back
/// null-normalised, ended by the sweep only when its heartbeat is stale AND its server is dead, gone seven
/// days after it ended, and the directory held under 500 files.
/// </summary>
public sealed class QuestionConsultStoreTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-qstore-").Path;
    private readonly List<QuestionConsultRecord> _projected = [];
    private readonly QuestionConsultStore _store;

    public QuestionConsultStoreTests() => _store = new QuestionConsultStore(_data, projected: _projected.Add);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    private static readonly DateTime Now = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>A row's budget — the deadline the sweep is told, as the service tells it the settings' <c>RowBudget</c>.</summary>
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(5);

    private static QuestionConsultRecord Consulting(DateTime heartbeat, int pid = 4242) =>
        new(QuestionConsultStore.NewId(), "caller-1", "claude", "no-session", "D:/repo", "main", "0123abc", "Which shape?", QuestionConsultStore.Stamp(Now.AddMinutes(-10)))
        {
            Context = "I tried both.",
            RunnerPid = pid,
            HeartbeatUtc = QuestionConsultStore.Stamp(heartbeat),
            UpdatedUtc = QuestionConsultStore.Stamp(heartbeat),
            Rows = [new QuestionRowRecord("r1", "codex", "gpt-6-astra", "codex", "question-web", "The internet", "web", "unconfined")],
        };

    private static QuestionConsultRecord Ended(DateTime endedUtc, string status = QuestionConsultStatuses.Answered) =>
        Consulting(endedUtc) with { Status = status, EndedUtc = QuestionConsultStore.Stamp(endedUtc), Outcome = QuestionOutcomes.AnsweredByConsultants };

    [Fact]
    public void AnIdThatIsNotOneOfOurs_IsNeverTurnedIntoAPath()
    {
        foreach (var hostile in (string[])["../../settings", "a/b", "nope", "", new string('f', 40)])
        {
            _store.Read(hostile).Should().BeNull($"'{hostile}' is not a question id");
        }
    }
}
