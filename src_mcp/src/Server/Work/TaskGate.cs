using System.Globalization;
using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>One finding of a round as the run names it: <c>f1</c>, <c>f2</c>… in the order <c>resolve</c> indexes them (the id is the position, counted from 1).</summary>
internal sealed record TaskGateFinding(string Id, string Severity, string Title);

/// <summary>What the run asks the gate for: the code round of <c>coder/&lt;jobId&gt;</c> against the job's base, with the scope text.</summary>
internal sealed record TaskGateRequest(string RepoPath, string JobId, string BaseSha, string ScopeText, string WorkItem = "", bool Again = false);

/// <summary>The answer of the gate to a code round, as ONE record. A refusal of the gate is an answer (<see cref="Refused"/>) and never an exception.</summary>
internal sealed record TaskGateAnswer(
    bool Refused,
    string Sentence,
    string Session,
    int Round,
    string Commit,
    string Tree,
    string Verdict,
    IReadOnlyList<TaskGateFinding> Findings,
    bool ResolveAwaited,
    bool NoReviewerAnswered);

/// <summary>What follows a resolve, read from the gate's own answer.</summary>
internal abstract record TaskGateNext
{
    private TaskGateNext()
    {
    }

    /// <summary>The stage advanced: the task goes on.</summary>
    public sealed record Advanced(string Stage) : TaskGateNext;

    /// <summary>The stage did not advance and no finding was accepted: the next round was asked for, and this is its answer.</summary>
    public sealed record NextRound(TaskGateAnswer Answer) : TaskGateNext;

    /// <summary>The stage did not advance and the next round was refused (the gate's sentence): the task ends <c>gate-refused</c>.</summary>
    public sealed record GateRefused(string Sentence) : TaskGateNext;

    /// <summary>The stage did not advance and a finding was accepted: the task ends <c>findings-accepted</c>; the findings are named.</summary>
    public sealed record FindingsAccepted(IReadOnlyList<TaskGateFinding> Accepted) : TaskGateNext;

    /// <summary>The resolve was not applied (nothing awaited a decision, or the gate refused it): the sentence is the gate's.</summary>
    public sealed record NotApplied(string Sentence) : TaskGateNext;
}

/// <summary>The pending resolution of a round as the run makes it from the gate's answer.</summary>
internal static class PendingResolutionOf
{
    /// <summary>The pending resolution of <paramref name="answer"/> (the round of <paramref name="jobId"/>'s branch) for <paramref name="task"/>, with the scope text the round was judged against and the moment it was written.</summary>
    public static PendingResolution From(TaskGateAnswer answer, string task, string jobId, string scope, DateTimeOffset at) =>
        new(task, TaskGate.BranchOf(jobId), answer.Commit, answer.Session, answer.Round, answer.Verdict, [.. answer.Findings.Select(f => new PendingFinding(f.Id, f.Severity, f.Title))], at.ToString("O", System.Globalization.CultureInfo.InvariantCulture), ResolverState.None, scope);
}

/// <summary>What the gate did with a resolve that the run made (and nothing after it): the stage it is at now, or the gate's sentence.</summary>
internal abstract record TaskGateResolve
{
    private TaskGateResolve()
    {
    }

    public sealed record Applied(string Stage) : TaskGateResolve;

    public sealed record NotApplied(string Sentence) : TaskGateResolve;
}

/// <summary>
/// The code round of a coder job, started by coai (epoch 3 E5 s4 t1; spec F): the SAME service method as the <c>review_code</c> tool (<see cref="PanelService.ReviewCodeAsync(string, string, string, string, bool, string, CancellationToken)"/>), on <c>coder/&lt;jobId&gt;</c>
/// against the job's base, with the scope text of <see cref="TaskScope"/> — never a second implementation of the gate. What it adds is the answer as ONE record, and the reading of what follows a resolve.
/// </summary>
/// <remarks>
/// <para><b>A refusal is an answer.</b> The gate's sentence comes back in <see cref="TaskGateAnswer.Sentence"/> with <see cref="TaskGateAnswer.Refused"/> set; a fault of the call itself (a repository that is not one, a git that does not answer) is a refusal too, and nothing here throws for the gate's
/// sake. Only a cancellation is rethrown.</para>
/// <para><b>The finding ids.</b> A finding has no id of its own; <c>resolve</c> addresses it by its position in the round's pending list. The run names it <c>f1</c>, <c>f2</c>… by that position, and maps the ids back when it resolves.</para>
/// </remarks>
internal sealed class TaskGate(PanelService service, string dataDir, GitHistory git)
{
    private readonly SessionStore _sessions = new(dataDir);

    public string DataDir => dataDir;

    public static string BranchOf(string jobId) => "coder/" + jobId;

    /// <summary>The id the run gives the finding at <paramref name="index"/> of the round's pending list.</summary>
    public static string IdOf(int index) => "f" + (index + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Starts the round. Always an answer: the round's, or the gate's refusal.</summary>
    public async Task<TaskGateAnswer> RunRoundAsync(TaskGateRequest request, CancellationToken ct = default)
    {
        if (!RoleJobIds.IsValid(request.JobId))
        {
            return Refused("the job id is not of the strict shape (r, fourteen digits, a dash, eight hex digits): no branch is named for it");
        }

        if (!GitHistory.IsCommitish(request.BaseSha))
        {
            return Refused("the base of the job is not a full 40-character commit id");
        }

        var branch = BranchOf(request.JobId);
        string reply;
        try
        {
            reply = await service.ReviewCodeAsync(request.RepoPath, branch, request.BaseSha, request.ScopeText, request.Again, request.WorkItem, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Refused($"the gate could not run the round: {Redaction.SafeText(e.Message, 300)}");
        }

        if (ErrorOf(reply) is { } sentence)
        {
            return Refused(sentence);
        }

        var answer = Deserialized(reply);
        var session = _sessions.Load(request.RepoPath, branch);
        var round = session?.Rounds.LastOrDefault(r => r.Stage == nameof(Stage.CodeReview) && r.Verdict != RoundRecord.Skipped);
        if (answer is null || session is null || round is null)
        {
            return Refused("the gate answered, and its answer or its session cannot be read: the round is not used");
        }

        var tree = await git.TreeOfAsync(request.RepoPath, round.Sha, ct);
        var nobody = answer.Verdict == "not_reviewed";

        return new TaskGateAnswer(
            Refused: false,
            Sentence: nobody ? "no reviewer answered this round (not_reviewed): the task goes on, and its record says that it was not reviewed" : string.Empty,
            Session: session.State.SessionId,
            Round: round.Number,
            Commit: round.Sha,
            Tree: tree is { Ran: true, Ok: true } ? tree.Out.Trim() : string.Empty,
            Verdict: answer.Verdict,
            Findings: Named(session.Pending),
            ResolveAwaited: session.State.AwaitingResolve,
            NoReviewerAnswered: nobody);
    }

    /// <summary>True while the session of the job's branch has a round that awaits its resolve.</summary>
    public bool IsAwaitingResolve(string repoPath, string jobId) =>
        RoleJobIds.IsValid(jobId) && _sessions.Load(repoPath, BranchOf(jobId)) is { State.AwaitingResolve: true };

    /// <summary>
    /// Resolves the round with <paramref name="decisions"/> (finding ids of this class's naming), through the same method as the <c>resolve</c> tool, and nothing after it: the gate's own answer is the stage it is at now, or its sentence. Used where the run must not ask for a next round
    /// (the good_enough close).
    /// </summary>
    public async Task<TaskGateResolve> ResolveOnlyAsync(string repoPath, string jobId, IReadOnlyList<ResolvedDecision> decisions, CancellationToken ct = default)
    {
        if (!RoleJobIds.IsValid(jobId))
        {
            return new TaskGateResolve.NotApplied("the job id is not of the strict shape");
        }

        var branch = BranchOf(jobId);
        var before = _sessions.Load(repoPath, branch);
        if (before is null)
        {
            return new TaskGateResolve.NotApplied($"there is no session for {branch}: no round was run");
        }

        var findings = Named(before.Pending);
        var dtos = new List<DecisionDto>();
        foreach (var decision in decisions)
        {
            var at = findings.ToList().FindIndex(f => f.Id == decision.Id);
            if (at < 0)
            {
                return new TaskGateResolve.NotApplied($"the decision names '{PrintableId(decision.Id)}', which is no finding of the round ({findings.Count} finding{(findings.Count == 1 ? string.Empty : "s")})");
            }

            dtos.Add(new DecisionDto(at, decision.Decision, decision.Reason));
        }

        var reply = await service.ResolveAsync(repoPath, branch, JsonSerializer.Serialize(dtos, ServerJsonContext.Default.ListDecisionDto));
        if (ErrorOf(reply) is { } sentence)
        {
            return new TaskGateResolve.NotApplied(sentence);
        }

        return JsonSerializer.Deserialize(reply, ServerJsonContext.Default.ResolveAnswer) is { } resolved
            ? new TaskGateResolve.Applied(resolved.Stage)
            : new TaskGateResolve.NotApplied("the gate answered the resolve, and its answer cannot be read");
    }

    /// <summary>
    /// Resolves the round and reads what follows from the gate's own answer (<see cref="AfterResolveAsync"/>): the stage advanced; or it did not and no finding was accepted, and the next round (<paramref name="next"/>) is asked for; or it did not and a finding was accepted. A resolve the gate did
    /// not take is <see cref="TaskGateNext.NotApplied"/> with the gate's sentence, and nothing else is done.
    /// </summary>
    public async Task<TaskGateNext> ResolveAsync(string repoPath, string jobId, IReadOnlyList<ResolvedDecision> decisions, TaskGateRequest next, CancellationToken ct = default)
    {
        var findings = RoleJobIds.IsValid(jobId) && _sessions.Load(repoPath, BranchOf(jobId)) is { } before ? Named(before.Pending) : [];
        if (await ResolveOnlyAsync(repoPath, jobId, decisions, ct) is TaskGateResolve.NotApplied refused)
        {
            return new TaskGateNext.NotApplied(refused.Sentence);
        }

        return await AfterResolveAsync(repoPath, jobId, findings, decisions.Where(d => d.Decision == "accept").Select(d => d.Id).ToHashSet(StringComparer.Ordinal), next, ct);
    }

    /// <summary>
    /// What follows a round that the main AI resolved with the tool: the same reading of the gate's answer, where the accepted findings are the ones the session did not keep as rejections (a rejection is kept with the finding; an accept keeps nothing).
    /// </summary>
    public Task<TaskGateNext> AfterExternalResolveAsync(string repoPath, string jobId, IReadOnlyList<TaskGateFinding> findings, TaskGateRequest next, CancellationToken ct = default) =>
        AfterResolveAsync(repoPath, jobId, findings, null, next, ct);

    /// <summary>Reads what follows a resolved round from the gate's answer: <paramref name="acceptedIds"/> are the findings the resolve accepted, or null to read them from what the session kept.</summary>
    public async Task<TaskGateNext> AfterResolveAsync(string repoPath, string jobId, IReadOnlyList<TaskGateFinding> findings, IReadOnlySet<string>? acceptedIds, TaskGateRequest next, CancellationToken ct)
    {
        if (!RoleJobIds.IsValid(jobId) || _sessions.Load(repoPath, BranchOf(jobId)) is not { } session)
        {
            return new TaskGateNext.NotApplied("there is no session for this job: no round was run");
        }

        if (session.State.AwaitingResolve)
        {
            return new TaskGateNext.NotApplied("the round still awaits its resolve: nothing was resolved");
        }

        if (session.State.Stage != Stage.CodeReview)
        {
            return new TaskGateNext.Advanced(session.State.Stage.ToString());
        }

        var accepted = acceptedIds is null
            ? findings.Where(f => !session.State.Rejections.Any(r => r.Finding.Title == f.Title)).ToList()
            : findings.Where(f => acceptedIds.Contains(f.Id)).ToList();
        if (accepted.Count > 0)
        {
            return new TaskGateNext.FindingsAccepted(accepted);
        }

        var again = await RunRoundAsync(next, ct);

        return again.Refused ? new TaskGateNext.GateRefused(again.Sentence) : new TaskGateNext.NextRound(again);
    }

    private static IReadOnlyList<TaskGateFinding> Named(IReadOnlyList<Finding> pending) =>
        [.. pending.Select((finding, index) => new TaskGateFinding(IdOf(index), finding.Severity.ToString().ToLowerInvariant(), finding.Title))];

    private static TaskGateAnswer Refused(string sentence) =>
        new(Refused: true, sentence, string.Empty, 0, string.Empty, string.Empty, string.Empty, [], ResolveAwaited: false, NoReviewerAnswered: false);

    private static string PrintableId(string id) => new([.. id.Take(40).Select(c => c < ' ' ? '?' : c)]);

    /// <summary>The sentence of a refusal reply (the one member <c>error</c>, a string), or null when the reply is not one.</summary>
    private static string? ErrorOf(string reply)
    {
        try
        {
            using var document = JsonDocument.Parse(reply);

            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String && error.GetString() is { Length: > 0 } sentence
                ? sentence
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ReviewAnswer? Deserialized(string reply)
    {
        try
        {
            return JsonSerializer.Deserialize(reply, ServerJsonContext.Default.ReviewAnswer);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// Builds a <see cref="TaskGate"/> in a process that is NOT the MCP server — a role runner — by the factory the server uses (<see cref="PanelServiceHost"/>, which makes every <see cref="PanelService"/>), from the settings of the data folder
/// (the settings file under the environment) and the keys the vault gives to this process (epoch 3 E5 s4 t1 d4).
/// </summary>
/// <remarks>
/// <para><b>What a detached process does not have</b> is whatever the server's process was given outside the data folder: the vault key a client's config sets (a runner is handed a short list of names, never a key), a client's own variables. A reviewer row that needs it is not
/// given it, and is that row's own failure in the round — an api row with no key is left out of the round by the service itself, a CLI that is not there fails as a launch — never the round's and never an exception here.</para>
/// <para>The notices of the service go where the server's go: the data folder's notices file.</para>
/// </remarks>
internal static class TaskGateFactory
{
    public static async Task<TaskGate> CreateAsync(Func<string, string?> environment, Serilog.ILogger log, CancellationToken ct = default)
    {
        var dataDir = SettingsFile.DataDirFrom(environment).Path;
        var tracking = new ProcessTracking(dataDir, message => log.Warning("process tracking: {Detail}", message));
        var launcher = new ProcessLauncher(tracking);
        var configuration = SettingsFile.Layer(dataDir, environment, note => log.Information("{Note}", note));
        var keys = await KeyVault.ForThisMachine(launcher, environment).ReadFromConfigurationAsync(configuration, ct);
        var noticing = new Noticing(notice => ServerNotices.Append(PanelSettings.DataDirectoryFor(environment), notice), log);
        var host = new PanelServiceHost(environment, keys, keys.Available ? DateTime.UtcNow : default, launcher, log, noticing, ct);

        return new TaskGate(host.Current, dataDir, new GitHistory(launcher));
    }
}
