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

    public void Failed(string reason, string detail)
    {
        try
        {
            notices.Failed(reason, detail);
        }
        catch (Exception e)
        {
            note($"ask-hook: the failure notice could not be written, {e.GetType().Name}");
        }
    }

    public async Task<AskHookAnswer?> AnswerAsync(AskHookCall call, AskHookAsk.Question ask, TimeSpan remaining, CancellationToken ct)
    {
        var context = AskHookQuestion.Context(call, AskHookQuestion.LastAssistantText(call.TranscriptPath, home, call.SessionId));
        var consulted = await consultants.AskAsync(repoPath, ask.Text, context, call.SessionId, remaining, ct);
        if (consulted.Reason.Length > 0)
        {
            return Unavailable(consulted.Reason);
        }

        if (ct.IsCancellationRequested)
        {
            // The deadline token is already cancelled here, and this notice must still be written: no token.
            notices.Failed(AskHookFailures.Deadline, "The deadline came while the rows ran; every row was stopped and the person got the widget.", CancellationToken.None);

            return null;
        }

        return Decided(call, consulted, AskHookVerdict.Decide(call, consulted.Launched));
    }

    /// <summary>
    /// After the answer left the process: the NOTICE first (the person must see every answer given in their place), then the mark on the record; each in its own guard, so one
    /// that fails never stops the other (security verify E1S-4).
    /// </summary>
    private void Delivered(AskHookCall call, AskHookConsulted consulted, AskHookVerdictResult.Settled settled)
    {
        Guarded("the answered notice", () =>
        {
            if (!notices.Answered(call.SessionId, settled.Choices, consulted.ModelOfRow))
            {
                note("ask-hook: the answered notice was not written");
            }
        });
        Guarded("the mark on the record", () => consultants.Ended(consulted, QuestionOutcomes.AnsweredByHook));
    }

    private void Guarded(string what, Action step)
    {
        try
        {
            step();
        }
        catch (Exception e)
        {
            note($"ask-hook: {what} failed, {e.GetType().Name}");
        }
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
                return new AskHookAnswer(AskHookVerdict.Output(call, settled.Choices), () => Delivered(call, consulted, settled));
            case AskHookVerdictResult.NotSettled unsettled:
                Guarded("the not-settled notice", () => notices.NotSettled(call.SessionId, unsettled.Question, unsettled.Launched, unsettled.Valid));
                Guarded("the mark on the record", () => consultants.Ended(consulted, QuestionOutcomes.HookNotSettled));

                return null;
            default:
                return null;
        }
    }
}
