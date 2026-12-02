using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;

namespace CoaiMcp.Hooks;

/// <summary>What the rows came to: a reason (empty when they ran), the record and every LAUNCHED row's answer.</summary>
internal sealed record AskHookConsulted(string Reason, QuestionConsultRecord? Record, IReadOnlyList<AskHookRowAnswer> Launched)
{
    public static AskHookConsulted Without(string reason) => new(reason, null, []);

    /// <summary>The model of each launched row, by row id — for the notice.</summary>
    public IReadOnlyDictionary<string, string> ModelOfRow => Launched.GroupBy(row => row.RowId).ToDictionary(group => group.Key, group => group.First().Model);
}

/// <summary>The road to the rows. A seam: a test stands a scripted launcher behind the real service; nothing here is a second launcher.</summary>
internal interface IAskHookConsultants
{
    Task<AskHookConsulted> AskAsync(string repoPath, string question, string context, string sessionId, TimeSpan remaining, CancellationToken ct);

    /// <summary>Writes how the question ended onto its record.</summary>
    void Ended(AskHookConsulted consulted, string outcome);
}

/// <summary>
/// The consask rows run from the one-shot process (epoch 4 E1 SPEC D3): the same <see cref="QuestionConsultService"/> and <see cref="QuestionFanOut"/> as
/// the <c>ask_consultants</c> tool — the enabled rows of <c>COAI_CONSASK_ROWS</c>, in parallel, the record written like a consask call — and no other launcher.
/// </summary>
/// <remarks>
/// <para><b>The time.</b> Each row gets what is left of the internal deadline minus <see cref="Margin"/> for the verdict and the output, never more than its own
/// <c>RowBudget</c>. With less than <see cref="LeastUseful"/> left no row is started. The caller's token is the deadline: when it fires the launcher kills
/// every row's process tree before this returns (<c>security.md</c>, External processes).</para>
/// <para><b>The secrets</b> of the rows reach the child processes the way they do for the tool: <see cref="VaultKeys"/> through the one launch road, read AFTER the window was reserved and inside the deadline. No secret is
/// in argv or in a log line here.</para>
/// <para>What a refused row is: a failed row. <see cref="QuestionAdmission"/> decides what an internet row gets, and a row it refuses is launched by nobody but
/// IS counted among the launched rows of the verdict, with no text (it can never vote, and it is in the count).</para>
/// </remarks>
internal sealed class AskHookConsultants(
    PanelSettings settings, IProcessLauncher launcher, Func<CancellationToken, Task<VaultKeys>> readKeys, Serilog.ILogger log, Func<string, string?> env) : IAskHookConsultants
{
    /// <summary>Kept for the verdict and the output after the rows end.</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(5);

    /// <summary>Less than this and a row cannot answer: nothing is started.</summary>
    public static readonly TimeSpan LeastUseful = TimeSpan.FromSeconds(10);

    private QuestionConsultService? _service;

    public async Task<AskHookConsulted> AskAsync(string repoPath, string question, string context, string sessionId, TimeSpan remaining, CancellationToken ct)
    {
        var budget = remaining - Margin;
        if (budget < LeastUseful)
        {
            return AskHookConsulted.Without(AskHookFailures.Deadline);
        }

        if (QuestionConsultService.HookPrecheck(settings.QuestionConsult) is { Length: > 0 } unready)
        {
            // Before the vault: with the switch off or no row on, no key is read for nothing (security verify E1S-5).
            return AskHookConsulted.Without(unready);
        }

        var narrowed = settings with { QuestionConsult = settings.QuestionConsult with { RowBudget = TimeSpan.FromTicks(Math.Min(settings.QuestionConsult.RowBudget.Ticks, budget.Ticks)) } };
        var service = _service = Service(narrowed, await readKeys(ct));
        var consulted = await service.ConsultForHookAsync(repoPath, question, context, RecordSession(sessionId), ct);
        if (consulted.Record is not { } record)
        {
            return AskHookConsulted.Without(consulted.Reason);
        }

        // A refused row is a failed row and COUNTS as launched (SPEC section 1 decision 2 and D3): it has no text, so it can never vote, but it is in the majority count.
        var launched = record.Rows.Where(row => row.Status is not (RowOutcomes.Blocked or RowOutcomes.Disabled))
            .Select(row => new AskHookRowAnswer(row.RowId, row.Model, row.Answered ? row.Advice : string.Empty))
            .ToList();

        return new AskHookConsulted(consulted.Reason, record, launched);
    }

    public void Ended(AskHookConsulted consulted, string outcome)
    {
        if (_service is { } service && consulted.Record is { } record)
        {
            service.Ended(record, outcome);
        }
    }

    /// <summary>What marks the record as asked by the hook, before any row runs: the session of the record is <c>ask-hook:</c> and a short hash of the Claude session — never the id itself.</summary>
    internal static string RecordSession(string claudeSessionId) =>
        "ask-hook:" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(claudeSessionId)))[..12];

    private QuestionConsultService Service(PanelSettings narrowed, VaultKeys keys) => new(
        narrowed, launcher,
        new ReviewerExecutor(launcher, Path.Combine(narrowed.DataDir, "unparseable"), Path.Combine(narrowed.DataDir, "empty"), problem => log.Warning("evidence: {Problem}", problem)),
        new ContextAssembler(launcher), new RolePrompts(narrowed.DataDir), new UsageLedger(narrowed.DataDir), keys, log, env, Noticing.None);
}
