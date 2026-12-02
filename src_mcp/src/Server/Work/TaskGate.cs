using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>One finding of a round as the run names it: <c>f1</c>, <c>f2</c>… in the order <c>resolve</c> indexes them (the id is the position, counted from 1), and the fingerprint of the finding as the session holds it (<see cref="TaskGate.FingerprintOf"/>).</summary>
internal sealed record TaskGateFinding(string Id, string Severity, string Title, string Fingerprint = "");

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
    bool NoReviewerAnswered,
    int Rejections = 0);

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
        new(task, TaskGate.BranchOf(jobId), answer.Commit, answer.Session, answer.Round, answer.Verdict, [.. answer.Findings.Select(f => new PendingFinding(f.Id, f.Severity, f.Title, f.Fingerprint))], at.ToString("O", System.Globalization.CultureInfo.InvariantCulture), ResolverState.None, scope, answer.Rejections);
}

/// <summary>One rejection that the session kept for a round: the fingerprint of the finding it was made about, and the reason.</summary>
internal sealed record KeptRejection(string Fingerprint, string Reason);

/// <summary>What the session says about the round of a pending file (E5-M10): it awaits its resolve, it was resolved (and what the session kept), or the session is at another round.</summary>
internal abstract record TaskGateRoundState
{
    private TaskGateRoundState()
    {
    }

    /// <summary>The same session, the same round, the same commit and the same findings in the same order, and the round awaits its resolve.</summary>
    public sealed record Awaits : TaskGateRoundState;

    /// <summary>The same session at the same round and commit, resolved: <see cref="Kept"/> are the rejections the session holds for this round (an accept keeps nothing).</summary>
    public sealed record Resolved(IReadOnlyList<KeptRejection> Kept) : TaskGateRoundState
    {
        /// <summary>
        /// The decisions that the session shows for <paramref name="findings"/>: a finding with a kept rejection of its fingerprint is a reject, with the session's reason (through the redaction pass); every other finding is an accept. A fingerprint is used once for each kept rejection, so two
        /// findings that are alike and one rejection name one reject and one accept.
        /// </summary>
        public IReadOnlyList<ResolvedDecision> DecisionsFor(IReadOnlyList<PendingFinding> findings)
        {
            var left = Kept.ToList();
            var decisions = new List<ResolvedDecision>();
            foreach (var finding in findings)
            {
                var at = finding.Fingerprint.Length == 0 ? -1 : left.FindIndex(k => k.Fingerprint == finding.Fingerprint);
                if (at < 0)
                {
                    decisions.Add(new ResolvedDecision(finding.Id, "accept", string.Empty));

                    continue;
                }

                decisions.Add(new ResolvedDecision(finding.Id, "reject", Redaction.SafeText(left[at].Reason, 2000)));
                left.RemoveAt(at);
            }

            return decisions;
        }
    }

    /// <summary>The session is not at the round of the pending file (another session, another round or commit, other findings): nothing of the pending file is applied. <see cref="Why"/> says how.</summary>
    public sealed record AnotherRound(string Why) : TaskGateRoundState;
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
internal sealed class TaskGate(PanelService service, string dataDir, GitHistory git) : IRoundGate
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
            // The caller of the review_code tool opens the session of the branch first (that is where the coder's branch takes the plan round of its feature); a run is that caller. Idempotent, and only when there is no session yet.
            if (_sessions.Load(request.RepoPath, branch) is null && ErrorOf(await service.OpenAsync(request.RepoPath, branch, ct: ct)) is { } notOpened)
            {
                return Refused(notOpened);
            }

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
            NoReviewerAnswered: nobody,
            Rejections: session.State.Rejections.Length);
    }

    /// <summary>FOR TESTS ONLY (E5-S43): it asks the session whether ANY round awaits, with no check that it is the round of a pending file. The loop of a run uses <see cref="RoundOf"/>; a scan holds that no product caller uses this door.</summary>
    public bool IsAwaitingResolve(string repoPath, string jobId) =>
        RoleJobIds.IsValid(jobId) && _sessions.Load(repoPath, BranchOf(jobId)) is { State.AwaitingResolve: true };

    /// <summary>
    /// FOR TESTS ONLY (E5-S43): this door has NO round check — it resolves whatever round the session awaits. The product uses the overload that takes the pending file's round. A scan holds that no product caller uses this one.
    /// <para>Resolves the round with <paramref name="decisions"/> (finding ids of this class's naming), through the same method as the <c>resolve</c> tool, and nothing after it: the gate's own answer is the stage it is at now, or its sentence. Used where the run must not ask for a next round
    /// (the good_enough close).</para>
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
    /// <see cref="ResolveOnlyAsync(string, string, IReadOnlyList{ResolvedDecision}, CancellationToken)"/> for the round of <paramref name="round"/> (E5-M10): the decisions are made about the findings of THAT round, so they are taken only when the session is at that round and it awaits its resolve.
    /// A round that was resolved already (the first valid write wins) or a session at another round is <see cref="TaskGateResolve.NotApplied"/> with the reason, and nothing is sent to the gate.
    /// </summary>
    public async Task<TaskGateResolve> ResolveOnlyAsync(string repoPath, string jobId, IReadOnlyList<ResolvedDecision> decisions, PendingResolution round, CancellationToken ct = default) =>
        RoundOf(repoPath, jobId, round) switch
        {
            TaskGateRoundState.Awaits => await ResolveOnlyAsync(repoPath, jobId, decisions, ct),
            TaskGateRoundState.AnotherRound another => new TaskGateResolve.NotApplied(another.Why),
            _ => new TaskGateResolve.NotApplied("the round was resolved already: the first valid write wins, and this one is not applied"),
        };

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
    /// What follows a round that the main AI resolved with the tool: the same reading of the gate's answer, where the accepted findings are the ones the session did not keep as rejections FOR THIS ROUND (a rejection is kept with the finding; an accept keeps nothing). The rejections are read from
    /// the count that the pending file recorded at the end of the round, and a finding is matched by its fingerprint — never by its title, which the redaction pass may have changed and which a later round may raise again (E5-M11).
    /// </summary>
    public Task<TaskGateNext> AfterExternalResolveAsync(string repoPath, string jobId, PendingResolution pending, TaskGateRequest next, CancellationToken ct = default) =>
        RoundOf(repoPath, jobId, pending) switch
        {
            TaskGateRoundState.Resolved resolved => AfterResolveAsync(repoPath, jobId, FindingsOf(pending), AcceptedIds(resolved.DecisionsFor(pending.Findings)), next, ct),
            TaskGateRoundState.AnotherRound another => Task.FromResult<TaskGateNext>(new TaskGateNext.NotApplied(another.Why)),
            _ => Task.FromResult<TaskGateNext>(new TaskGateNext.NotApplied("the round still awaits its resolve: nothing was resolved")),
        };

    /// <summary>The ids of the findings that <paramref name="decisions"/> accept.</summary>
    public static IReadOnlySet<string> AcceptedIds(IEnumerable<ResolvedDecision> decisions) =>
        decisions.Where(d => d.Decision == "accept").Select(d => d.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>The findings of a pending file as the gate names them.</summary>
    public static IReadOnlyList<TaskGateFinding> FindingsOf(PendingResolution pending) =>
        [.. pending.Findings.Select(f => new TaskGateFinding(f.Id, f.Severity, f.Title, f.Fingerprint))];

    /// <summary>
    /// What the session says about the ROUND of <paramref name="pending"/> (E5-M10, E5-M11): <see cref="TaskGateRoundState.Awaits"/> when the same session is at the same round and commit with the same findings in the same order and the round awaits its resolve;
    /// <see cref="TaskGateRoundState.Resolved"/> when the round was resolved, with the rejections that the session kept FOR IT (those after the count the pending file recorded); and <see cref="TaskGateRoundState.AnotherRound"/> for everything else — never a guess.
    /// </summary>
    public TaskGateRoundState RoundOf(string repoPath, string jobId, PendingResolution pending)
    {
        if (!RoleJobIds.IsValid(jobId) || _sessions.Load(repoPath, BranchOf(jobId)) is not { } session)
        {
            return new TaskGateRoundState.AnotherRound("there is no session for this job: no round was run");
        }

        var round = session.Rounds.LastOrDefault(r => r.Stage == nameof(Stage.CodeReview) && r.Verdict != RoundRecord.Skipped);
        if (session.State.SessionId != pending.Session)
        {
            return new TaskGateRoundState.AnotherRound("the session of the job is not the session of the pending file");
        }

        if (round is null || round.Number != pending.Round || round.Sha != pending.Commit)
        {
            return new TaskGateRoundState.AnotherRound($"the session is at {(round is null ? "no code round" : $"round {round.Number}")}, and the pending file is of round {pending.Round}: the round of the pending file is over");
        }

        if (pending.Findings.Any(f => f.Fingerprint.Length == 0))
        {
            return new TaskGateRoundState.AnotherRound("the pending file holds no fingerprint of its findings: the round cannot be told from another");
        }

        if (session.State.AwaitingResolve)
        {
            return session.Pending.Select(f => FingerprintOf(f)).SequenceEqual(pending.Findings.Select(f => f.Fingerprint), StringComparer.Ordinal)
                ? new TaskGateRoundState.Awaits()
                : new TaskGateRoundState.AnotherRound("the findings of the session are not the findings of the pending file");
        }

        return session.State.Rejections.Length < pending.RejectionCount
            ? new TaskGateRoundState.AnotherRound("the session keeps fewer rejections than it did at the end of the round")
            : new TaskGateRoundState.Resolved([.. session.State.Rejections.Skip(pending.RejectionCount).Select(r => new KeptRejection(FingerprintOf(r.Finding), r.Reason))]);
    }

    /// <summary>
    /// The fingerprint of a finding as the SESSION holds it: SHA-256 of its severity, category, file, line, title, why and fix, each with its length — not the cleaned title of the pending file. It names the finding in the rejections that the session keeps.
    /// </summary>
    public static string FingerprintOf(Finding finding)
    {
        var text = new StringBuilder();
        foreach (var part in new[] { finding.Severity.ToString(), finding.Category.ToString(), finding.File ?? string.Empty, finding.Line.ToString(CultureInfo.InvariantCulture), finding.Title ?? string.Empty, finding.Why ?? string.Empty, finding.Fix ?? string.Empty })
        {
            text.Append(part.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(part).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>Reads what follows a resolved round from the gate's answer: <paramref name="acceptedIds"/> are the findings the resolve accepted.</summary>
    public async Task<TaskGateNext> AfterResolveAsync(string repoPath, string jobId, IReadOnlyList<TaskGateFinding> findings, IReadOnlySet<string> acceptedIds, TaskGateRequest next, CancellationToken ct)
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

        var accepted = findings.Where(f => acceptedIds.Contains(f.Id)).ToList();
        if (accepted.Count > 0)
        {
            return new TaskGateNext.FindingsAccepted(accepted);
        }

        var again = await RunRoundAsync(next, ct);

        return again.Refused ? new TaskGateNext.GateRefused(again.Sentence) : new TaskGateNext.NextRound(again);
    }

    private static IReadOnlyList<TaskGateFinding> Named(IReadOnlyList<Finding> pending) =>
        [.. pending.Select((finding, index) => new TaskGateFinding(IdOf(index), finding.Severity.ToString().ToLowerInvariant(), finding.Title, FingerprintOf(finding)))];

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
/// What the loop of a run asks of the gate (epoch 3 E5 s5 t3): a round, and what follows a resolved round. The one implementation is <see cref="TaskGate"/>; a test of the loop brings its own. Round-checked doors only: the doors with no round check (E5-S43) are not here.
/// </summary>
internal interface IRoundGate
{
    Task<TaskGateAnswer> RunRoundAsync(TaskGateRequest request, CancellationToken ct = default);

    Task<TaskGateNext> AfterResolveAsync(string repoPath, string jobId, IReadOnlyList<TaskGateFinding> findings, IReadOnlySet<string> acceptedIds, TaskGateRequest next, CancellationToken ct);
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
