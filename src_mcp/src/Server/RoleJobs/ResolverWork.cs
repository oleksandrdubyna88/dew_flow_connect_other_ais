using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Roles;
using CoaiMcp.Core.Work;
using CoaiMcp.Server.Work;

namespace CoaiMcp.Server.RoleJobs;

/// <summary>
/// The brief of a resolver job (epoch 3 E5 s4 t4): <c>&lt;run job id&gt; &lt;task&gt;</c>, two words — the id of the run whose folder holds the pending file, and the task node it is for — each of its own strict shape. It names a pending file and nothing else, so a brief that names
/// another thing (a path, an instruction, a second line) is refused BEFORE any folder is made, and what the job reads is one file of a run's own folder.
/// </summary>
internal static class ResolverBrief
{
    /// <summary>The brief that names the pending resolution of <paramref name="task"/> in the run <paramref name="runJobId"/>.</summary>
    public static string For(string runJobId, string task) => $"{runJobId} {task}";

    /// <summary>The run and the task a brief names, or null for any other text.</summary>
    public static (string RunJobId, string Task)? Parse(string brief)
    {
        var parts = brief.Split(' ');

        return parts.Length == 2 && RoleJobIds.IsValid(parts[0]) && PendingResolutions.IsStoryNode(parts[1]) ? (parts[0], parts[1]) : null;
    }

    /// <summary>The descriptor's check, made at the start before the router and before any folder: empty when the request names a pending file, else the sentence that refuses it.</summary>
    public static string Refusal(RoleJobRequest request) =>
        request.TaskFile.Length > 0
            ? "the resolver takes no taskFile: its brief names the pending resolution, as '<the run's job id> <the story>'"
            : Parse(request.Brief) is null
                ? "the resolver's brief must be exactly '<the run's job id> <the story>': the id of the run (r, fourteen digits, a dash, eight hex digits), one space, and the story node (epoch-N/eN-x/sN-x); it names the pending resolution of that story and nothing else"
                : string.Empty;
}

/// <summary>
/// The role resolver's work (epoch 3 E5 s4 t4; spec G): reads the pending resolution its brief names, asks the orchestrator models to decide each finding, and answers with the decisions — strict JSON, read by <see cref="ResolverOutput"/>, and nothing else.
/// </summary>
/// <remarks>
/// <para><b>The launch is the judge's, not changed.</b> The same <see cref="RoleFailover"/> with no coder set — the read-only launch of <see cref="ReadOnlyRoleWork"/>: the consultant adapters, <c>LaunchConfinement.AsShipped</c>, the tree compared around every attempt (a change ends the job as <c>tree-changed</c>), a
/// claude model on the key pool. No write flag, no new bind and no new program: only the prompt differs, and a compare test holds argv, environment names and key to the judge's. It is not a <see cref="ReadOnlyRoleWork"/> itself because the judge's reader takes a code fence off and repairs a wrong answer in the
/// same session; the resolver's output rule has no repair — an answer that is not valid is a failed attempt (spec G) — and its reader sees the text as the model wrote it.</para>
/// <para><b>An invalid output ends the job</b> as <c>output-invalid</c> with the name of the fault (<see cref="ResolverFaults"/>) as the first word of the reason; no other model is asked. The result of a valid one is the decisions, each reason through the redaction pass.</para>
/// </remarks>
internal sealed class ResolverWork : IRoleWork
{
    /// <summary>The most one model may take for the whole of its turn; a test shortens it.</summary>
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromMinutes(20);

    /// <summary>The waits of the last model's ladder; a test shortens them.</summary>
    public IReadOnlyList<TimeSpan> Ladder { get; init; } = Runners.Reviewers.RetryLadder.Default;

    public async Task<RoleWorkOutcome> RunAsync(IRoleRun run, CancellationToken ct)
    {
        run.Phase("resolver-prepare", 0);
        if (ResolverBrief.Parse(run.Request.Brief) is not var (runJobId, task))
        {
            return new RoleWorkOutcome.Failed("resolver-input", ResolverBrief.Refusal(run.Request));
        }

        var folder = new RoleJobStore(run.DataDir, run.Clock, run.Log).FolderOf(runJobId);
        if (folder is not { Exists: true })
        {
            return new RoleWorkOutcome.Failed("resolver-input", $"the run {runJobId} has no job folder in this data folder");
        }

        if (new PendingResolutions(folder.Location, run.Clock).Read(task) is not { } pending)
        {
            return new RoleWorkOutcome.Failed("resolver-input", $"the pending resolution of {task} is not there, or cannot be read: the round may be resolved already");
        }

        var ids = pending.Findings.Select(f => f.Id).ToList();
        var failover = new RoleFailover(run, text => Judged(text, ids)) { MaxRepairTurns = 0, AttemptTimeout = AttemptTimeout, Ladder = Ladder };

        return await failover.RunAsync(ResolverPrompt.Build(pending.Findings, pending.Scope), ct);
    }

    /// <summary>The verdict on one answer, as the model wrote it: the decisions as the result, or the fault that ends the job.</summary>
    private static RoleAnswerVerdict Judged(string text, IReadOnlyList<string> ids) => ResolverOutput.Read(text, ids) switch
    {
        ResolverRead.Valid valid => new RoleAnswerVerdict.Valid(ResultOf(valid.Decisions)),
        ResolverRead.Invalid invalid => new RoleAnswerVerdict.Invalid($"{invalid.Fault}: {invalid.Detail}"),
        _ => new RoleAnswerVerdict.Invalid($"{ResolverFaults.NotJson}: the output could not be read"),
    };

    private static string ResultOf(IReadOnlyList<ResolverDecision> decisions)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartArray("decisions");
            foreach (var decision in decisions)
            {
                json.WriteStartObject();
                json.WriteString("id", decision.Id);
                json.WriteString("decision", decision.Decision);
                json.WriteString("reason", Redaction.SafeText(decision.Reason, ResolverOutput.MaxReason));
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
