using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>The gates' model pick (issue #1174): the gate's reviewers asked once, outside any round record.</summary>
internal sealed partial class RoundEngine
{
    /// <summary>
    /// Runs <paramref name="work"/> under the stage's round deadline and answers what each reviewer returned. Nothing is written to
    /// the session's round trail; every finished reviewer still goes to the usage ledger, as it costs the same.
    /// </summary>
    internal async Task<IReadOnlyList<(ReviewerInvocation Invocation, ReviewerOutcome Outcome)>> AskUnrecordedAsync(
        Stage stage, IReadOnlyList<ReviewerWork> work, CancellationToken ct)
    {
        var budget = RoundDeadline.For(_settings, stage, 1, 0, _log);
        using var cancellation = new RoundCancellation(_hostStopping, ct, budget);
        return await _scheduler.RunAllAsync(work, _executor, cancellation.Token, progress =>
        {
            if (progress.Outcome is { } finished)
            {
                _ledger.Record(
                    work.First(w => w.Invocation.Provider == progress.Provider && w.Invocation.Role == progress.Role).Invocation,
                    finished,
                    ModelOf(progress.Provider),
                    stage.ToString(),
                    progress.Elapsed,
                    EndCauseOf(finished, cancellation, progress.LandedAt));
            }
        });
    }

    /// <summary>The deadline a gate's pick may take — what a stale <c>picking</c> file is measured against.</summary>
    internal TimeSpan PickDeadline(Stage stage) => RoundDeadline.For(_settings, stage, 1, 0, _log);
}
