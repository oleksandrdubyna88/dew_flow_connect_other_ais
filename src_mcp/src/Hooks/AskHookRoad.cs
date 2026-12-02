using CoaiMcp.Server;
using CoaiMcp.Store;

namespace CoaiMcp.Hooks;

/// <summary>An answer ready to print, and what to do ONCE it was printed: the notice and the mark on the record are written after the person-facing output left the process.</summary>
internal sealed record AskHookAnswer(string Json, Action Delivered);

/// <summary>The road from an accepted call to the one JSON object. A seam of the mode: the window and the exit code are tested without any row.</summary>
internal interface IAskHookRoad
{
    /// <summary>The consask question for the call, or why there is none. Runs BEFORE the window store is touched.</summary>
    AskHookAsk Ask(AskHookCall call);

    /// <summary>Asks the rows and decides. Null means print nothing. Never throws for a reason of a row.</summary>
    Task<AskHookAnswer?> AnswerAsync(AskHookCall call, AskHookAsk.Question ask, TimeSpan remaining, CancellationToken ct);

    /// <summary>The notice of a failure of the mode itself (the output could not be written, the deadline).</summary>
    void Failed(string reason, string detail);
}

/// <summary>
/// The whole answer road of the winner (epoch 4 E1 SPEC D): the question, the context, the rows, the verdict, the notices.
/// </summary>
/// <remarks>
/// The repository the rows are asked in is the working folder of the hook process — the project folder Claude Code started it in. The <c>cwd</c> of the
/// stdin payload is data and is never opened.
/// </remarks>
internal sealed class AskHookRoad(
    RolePrompts prompts, ClaudeHome home, IAskHookConsultants consultants, AskHookNotices notices, string repoPath, Action<string> note) : IAskHookRoad
{
    public AskHookAsk Ask(AskHookCall call) => AskHookQuestion.Ask(call, prompts.For(AskHookQuestion.PromptId));

    public void Failed(string reason, string detail) => notices.Failed(reason, detail);

    public async Task<AskHookAnswer?> AnswerAsync(AskHookCall call, AskHookAsk.Question ask, TimeSpan remaining, CancellationToken ct)
    {
        var context = AskHookQuestion.Context(call, AskHookQuestion.LastAssistantText(call.TranscriptPath, home));
        var consulted = await consultants.AskAsync(repoPath, ask.Text, context, call.SessionId, remaining, ct);
        if (consulted.Reason.Length > 0)
        {
            return Unavailable(consulted.Reason);
        }

        if (ct.IsCancellationRequested)
        {
            notices.Failed(AskHookFailures.Deadline, "The deadline came while the rows ran; every row was stopped and the person got the widget.");

            return null;
        }

        return Decided(call, consulted, AskHookVerdict.Decide(call, consulted.Launched));
    }

    private AskHookAnswer? Unavailable(string reason)
    {
        note($"ask-hook: no answer, {reason}");
        var failure = reason == AskHookFailures.Deadline ? AskHookFailures.Deadline : AskHookFailures.ConsaskUnavailable;
        notices.Failed(failure, $"The hook could not ask the consultants ({reason}); the person got the widget.");

        return null;
    }

    private AskHookAnswer? Decided(AskHookCall call, AskHookConsulted consulted, AskHookVerdictResult verdict)
    {
        switch (verdict)
        {
            case AskHookVerdictResult.Settled settled:
                return new AskHookAnswer(AskHookVerdict.Output(call, settled.Choices), () =>
                {
                    consultants.Ended(consulted, QuestionOutcomes.AnsweredByHook);
                    notices.Answered(call.SessionId, settled.Choices, consulted.ModelOfRow);
                });
            case AskHookVerdictResult.NotSettled unsettled:
                consultants.Ended(consulted, QuestionOutcomes.HookNotSettled);
                notices.NotSettled(call.SessionId, unsettled.Question, unsettled.Launched, unsettled.Valid);

                return null;
            default:
                return null;
        }
    }
}
