using System.Runtime.CompilerServices;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Outlining;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Feature;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>What <c>review_feature</c> was called with, before any of it is believed.</summary>
/// <param name="Epics">The <c>epics</c> argument, JSON as the caller wrote it.</param>
/// <param name="Lessons">The <c>lessons</c> argument, JSON as the caller wrote it.</param>
/// <param name="Caller">Who is asking — the MCP handshake plus the model the caller declared.</param>
internal sealed record FeatureRequest(
    string RepoPath, string PlanPath, string BaseRef, string Epics, string Lessons, bool Again, CallerDeclaration Caller)
{
    /// <summary>
    /// The <c>head</c> the caller named, or empty when it named none. Never what is reviewed — that is the
    /// checkout's HEAD — only what the caller BELIEVES it is, held to it (§9.30).
    /// </summary>
    public string Head { get; init; } = string.Empty;

    /// <summary>The issue of the feature (issue #1295), or empty for a call that names a plan file.</summary>
    public string Issue { get; init; } = string.Empty;

    /// <summary>The plan as it stands in that issue.</summary>
    public string PlanText { get; init; } = string.Empty;

    /// <summary>Whether the call names its feature by an issue. Either of the two arguments says so; the other is then asked for.</summary>
    public bool ByIssue => Issue.Trim().Length > 0 || PlanText.Trim().Length > 0;

    /// <summary>The plan item the call named in <c>workItem</c> — already checked and tidied by <see cref="WorkItems"/> — or empty when it named none.</summary>
    public string WorkItem { get; init; } = string.Empty;
}

/// <summary>The two JSON arguments the caller wrote by hand, parsed and accepted — no I/O yet.</summary>
internal sealed record FeatureWritten(FeatureEpics Epics, FeatureLessons Lessons);

/// <summary>Everything the caller sent, accepted — the plan read, nothing asked of git's history or the database yet.</summary>
internal sealed record FeatureCall(FeaturePlanText Plan, FeatureEpics Epics, FeatureLessons Lessons);

/// <summary>
/// The fourth gate's entry point (S2.2b of the feature-review plan): the inputs refused before any I/O,
/// the git refs refused before anything is built, and then ONE round through the engine every stage
/// runs through — the feature's pack as its context, the feature role and the feature schema.
/// </summary>
/// <remarks>
/// <para><b>The order is the plan's</b> (§4.4, §4.5): <c>lessons</c> and <c>epics</c> (pure), the
/// repository's top level (every path below is read from it), the plan (a file inside it), then the D17
/// threshold — a plan of fewer epics than
/// <c>COAI_FEATURE_MIN_EPICS</c> is a recorded <c>skipped</c> round, not a refusal, and needs no base —
/// then the refs, then the engine. The engine owns everything after: the claim, the session made under
/// it (no <c>open</c> needed), <c>stage.Begin</c> BEFORE any skip so a standing call_human stands, the
/// D1 skip when nobody can review — decided from the settings BEFORE the pack is built — the base held
/// to and saved with the round that runs, <c>call_human</c> when every reviewer failed.</para>
/// <para><b>What is built, and in what order</b> (§4.6): the outline with the changed hunks
/// (<see cref="FeatureOutlineBuilder"/>, credential files withheld and content redacted there), the
/// gate's history of this work (<see cref="GateHistoryQuery"/>, one sentence when it cannot be read),
/// the repository's own rules at the full budget (D18; read as the code stage reads them — coai names no rule of its own since v2 E3.S5), all rendered by
/// <see cref="FeatureContext"/>.</para>
/// <para>Source requests are recorded, not served: the loop that answers them is S3.2, so this round is
/// "follow-ups = 0" by construction, and the reviewer is told so (<see cref="ReviewerPrompt"/>).</para>
/// </remarks>
internal sealed class FeatureStage(
    PanelSettings settings,
    IProcessLauncher launcher,
    RoundEngine engine,
    RosterBuilder roster,
    ISourceOutliner outliner,
    Serilog.ILogger log,
    Noticing noticing)
{
    public async Task<string> ReviewAsync(FeatureRequest request, CancellationToken ct)
    {
        try
        {
            return await ReadAsync(request, ct) switch
            {
                FeatureInput<FeatureCall>.Accepted accepted => await RunAsync(request, accepted.Value, ct),
                FeatureInput<FeatureCall>.Refused refused => Refused(refused.Sentence),
                _ => throw new InvalidOperationException("the union is closed"),
            };
        }
        catch (ContextException e)
        {
            // The one git failure the checks before the engine can meet that is not a refusal of their
            // own — the reviewable-range numstat — said as a sentence rather than an SDK-level error. The
            // engine catches its own the same way.
            return Refused(e.Message);
        }
    }

    /// <summary>
    /// What the caller sent, accepted or refused: the two JSON arguments first (pure), then the
    /// repository's top level (every path is read from it), then the plan (a file inside it).
    /// </summary>
    private async Task<FeatureInput<FeatureCall>> ReadAsync(FeatureRequest request, CancellationToken ct) =>
        request.ByIssue && (request.PlanPath.Trim().Length > 0 || request.BaseRef.Trim().Length > 0)
            ? new FeatureInput<FeatureCall>.Refused("pass `issue` with `planText`, OR `planPath` with `baseRef`, not both — a feature named by its issue is known by its pull requests and needs no base")
            : await AcceptedAsync(request, ct);

    private async Task<FeatureInput<FeatureCall>> AcceptedAsync(FeatureRequest request, CancellationToken ct) =>
        Written(request) switch
        {
            FeatureInput<FeatureWritten>.Accepted written =>
                await new FeatureRefs(launcher).TopLevelProblemAsync(request.RepoPath, ct) is { Length: > 0 } notTheTop
                    ? new FeatureInput<FeatureCall>.Refused(notTheTop)
                    : WithPlan(request, written.Value),
            FeatureInput<FeatureWritten>.Refused no => new FeatureInput<FeatureCall>.Refused(no.Sentence),
            _ => throw new InvalidOperationException("the union is closed"),
        };

    /// <summary>The threshold, the refs, then the engine — the inputs already accepted.</summary>
    private async Task<string> RunAsync(FeatureRequest request, FeatureCall call, CancellationToken ct)
    {
        var skip = request.ByIssue ? WhySmallFeature(call.Epics) : WhySmallPlan(call.Epics);

        return await RangeAsync(request, call.Epics, skip.Length > 0, ct) switch
        {
            FeatureInput<FeatureRange>.Accepted { Value: var range } =>
                await engine.RunStageAsync(request.RepoPath, SessionKey.FeatureBranch, call.Plan.Text, Run(request, call, range, skip), ct),
            FeatureInput<FeatureRange>.Refused refused => Refused(refused.Sentence),
            _ => throw new InvalidOperationException("the union is closed"),
        };
    }

    /// <summary>A plan file is measured by its epics, and "off" and "every feature" hold for it as for an issue.</summary>
    private string WhySmallPlan(FeatureEpics epics) =>
        settings.FeatureMinSize.IsOff ? SkipReasons.FeatureReviewIsOff
        : !settings.FeatureMinSize.IsEvery && epics.Count < settings.FeatureMinEpics ? SkipReasons.TooFewEpics(epics.Count, settings.FeatureMinEpics) : string.Empty;

    private string WhySmallFeature(FeatureEpics pulls) =>
        settings.FeatureMinSize.IsReached(pulls.Count, pulls.Stories) ? string.Empty : SkipReasons.SmallFeature(pulls, settings.FeatureMinSize);

    /// <summary>What is compared: the base and HEAD, or HEAD and the feature's own commits. A skip needs the head only.</summary>
    private async Task<FeatureInput<FeatureRange>> RangeAsync(FeatureRequest request, FeatureEpics epics, bool skipping, CancellationToken ct)
    {
        var range = await new FeatureRefs(launcher).ResolveAsync(request.RepoPath, request.BaseRef, request.Head, skipping || request.ByIssue, ct);

        return range switch
        {
            FeatureInput<FeatureRange>.Accepted { Value.Head: var head } when request.ByIssue && !skipping => await CommitsOfAsync(request.RepoPath, head, epics, ct),
            _ => range,
        };
    }

    /// <summary>The feature's own commits on the main line of this head.</summary>
    private async Task<FeatureInput<FeatureRange>> CommitsOfAsync(string repoPath, string head, FeatureEpics pulls, CancellationToken ct) =>
        await FeatureMainLine.FindAsync(launcher, repoPath, head, pulls.Items, ct) switch
        {
            FeatureInput<FeatureCommits>.Accepted { Value: var commits } => new FeatureInput<FeatureRange>.Accepted(new FeatureRange(commits.Before, head) { Commits = commits }),
            FeatureInput<FeatureCommits>.Refused no => new FeatureInput<FeatureRange>.Refused(no.Sentence),
            _ => throw new InvalidOperationException("the union is closed"),
        };

    /// <summary>The caller's two JSON inputs, in the plan's order — pure; the first refusal is the answer.</summary>
    internal static FeatureInput<FeatureWritten> Written(FeatureRequest request) =>
        (FeatureInputs.ParseLessons(request.Lessons), request.ByIssue ? FeatureInputs.ParsePulls(request.Epics) : FeatureInputs.ParseEpics(request.Epics)) switch
        {
            (FeatureInput<FeatureLessons>.Refused no, _) => new FeatureInput<FeatureWritten>.Refused(no.Sentence),
            (_, FeatureInput<FeatureEpics>.Refused no) => new FeatureInput<FeatureWritten>.Refused(no.Sentence),
            (FeatureInput<FeatureLessons>.Accepted lessons, FeatureInput<FeatureEpics>.Accepted epics) =>
                new FeatureInput<FeatureWritten>.Accepted(new FeatureWritten(epics.Value, lessons.Value)),
            _ => throw new InvalidOperationException("the unions are closed"),
        };

    private static FeatureInput<FeatureCall> WithPlan(FeatureRequest request, FeatureWritten written) =>
        (request.ByIssue ? FeaturePlan.OfIssue(request.Issue, request.PlanText) : FeaturePlan.Read(request.RepoPath, request.PlanPath)) switch
        {
            FeatureInput<FeaturePlanText>.Accepted plan =>
                new FeatureInput<FeatureCall>.Accepted(new FeatureCall(plan.Value, written.Epics, written.Lessons)),
            FeatureInput<FeaturePlanText>.Refused no => new FeatureInput<FeatureCall>.Refused(no.Sentence),
            _ => throw new InvalidOperationException("the union is closed"),
        };

    /// <summary>The run the engine is handed: this stage's begin, session, head, skip policy and work.</summary>
    private StageRun Run(FeatureRequest request, FeatureCall call, FeatureRange range, string skip) =>
        new(request.Again ? RoundMachine.BeginFeatureRoundAgain : RoundMachine.BeginFeatureRound,
            NeedsWorktree: false, Stage: Stage.FeatureReview, ReadsCheckout: false,
            (session, workingDir, sha, roundToken) => WorkAsync(request.RepoPath, call, range, session, workingDir, sha, roundToken))
        {
            Feature = call.Plan.Identity,
            WorkItem = request.WorkItem,
            // A full id, resolved once by the ref checks: the commit they passed is the commit read.
            Head = range.Head,
            WhenNobody = NobodyPolicy.RecordSkip,
            Session = new SessionRule.CreateIfAbsent(() => NewSession(request, call)),
            RolesPerVendor = Math.Max(1, settings.Rounds.EnabledRolesOf(Stage.FeatureReview).Count),
            SkipBecause = skip,
            FeatureBase = range.Hold,
            IssueComment = verdict => Comment(call, range.Head, Said(verdict, skip)),
            // The source turns (S3.2): what the round's deadline is scaled by, and what `WorkAsync` gives
            // each reviewer's conversation.
            FollowUps = settings.FeatureSourceFollowUps,
            RefuseBeforeBuilding = (loaded, sha) => Task.FromResult(
                skip.Length > 0 ? string.Empty : WhyNotThisRound(loaded, sha, range.Hold, request.Again)),
        };

    /// <summary>
    /// What the line says for a feature that the person's own numbers leave out. The release road cannot read those numbers, and takes this for an answer;
    /// a plain `skipped` means that nobody could review, and it still warns.
    /// </summary>
    private const string SkippedByTheSettings = "skipped by the settings";

    private static string Said(string verdict, string skip) => verdict == RoundRecord.Skipped && skip.Length > 0 ? SkippedByTheSettings : verdict;

    /// <summary>
    /// The line for the feature's issue: what was read and how it ended, and nothing of the plan, because an issue may be public. The release road of a
    /// repository looks for it there (<c>.github/scripts/feature-reviews.mjs</c> is this product's own).
    /// </summary>
    private static string Comment(FeatureCall call, string head, string verdict) =>
        call.Plan.Issue.Length == 0 ? string.Empty
        : $"coai feature review · {call.Plan.Issue} · {verdict} · PRs {string.Join(' ', call.Epics.Items.Select(pull => pull.Pr))} · head {head[..12]}";

    /// <summary>
    /// Why this call may not run a round against the session as read under the claim — a different base
    /// without <c>again</c>, or the SAME base over the head the last review already read (D14) — or empty.
    /// </summary>
    /// <remarks>
    /// <para>D14 holds in EVERY state, not only after <c>Done</c>: an open review whose last round read this
    /// head has nothing new to read either, and reopening it would run the same round again. <c>again</c>
    /// with a DIFFERENT base is a fresh review (§4.3), so the head it last read does not bind it; what that
    /// review starts over is the engine's to apply with the round that runs.</para>
    /// <para><b>Except for a retry and the person's request</b> (D23): a reviewer that failed is asked the
    /// question it never answered, over the same head by design, and a person who wants a second look
    /// wants it at what is there. A blocking finding's second round is the one that reads a FIX, so the
    /// head must have moved for it — <b>whether or not <c>again</c> was passed</b>: the ground admits
    /// round 2 to a plain call too, and until 2026-09-26 only <c>again: true</c> was held to this, so a
    /// plain call after a blocking round 1 ran round 2 over the very head round 1 had read (found by
    /// epic 3's code round).</para>
    /// </remarks>
    internal static string WhyNotThisRound(PersistedSession loaded, string head, string baseSha, bool again) =>
        FeatureSecondRound.Means(loaded, baseSha) switch
        {
            FeatureMeaning.Another => FeatureBases.WhyNot(loaded.FeatureBase, baseSha, again),
            FeatureMeaning.TheSame when MustReadANewHead(loaded.State, again) =>
                Unmoved(FeatureSecondRound.LastReviewed(loaded), head) is { Length: > 0 } unmoved ? unmoved : NoFixNamed(loaded.State, baseSha, again),
            // A pull request that was merged before round 1 and forgotten there is no fix: round 2 reads a head that round 1 did not.
            FeatureMeaning.TheFix => Unmoved(FeatureSecondRound.LastReviewed(loaded), head),
            _ => string.Empty,
        };

    /// <summary>A blocking finding's round 2 reads a fix, and <c>again</c> reopens nothing but a retry or the person's second look.</summary>
    private static bool MustReadANewHead(SessionState state, bool again) =>
        state.SecondRound == SecondRoundGround.BlockingFinding || (again && !ReadsTheSameHeadByDesign(state));

    /// <summary>
    /// A feature known by its pull requests is not fixed because the head moved: other work moves it too, and would use up the one round that is owed.
    /// <c>again</c> still opens it, for a person who wants the same pull requests read once more.
    /// </summary>
    private static string NoFixNamed(SessionState state, string asked, bool again) =>
        !again && state.SecondRound == SecondRoundGround.BlockingFinding && FeatureCommitSet.IsOne(asked)
            ? "this call names the same pull requests as the round that found something blocking: the head moved by other work, not by a fix of this feature — "
              + "merge the fix, name its pull request too, and call again; or pass again: true to have the same pull requests read once more"
            : string.Empty;

    private static bool ReadsTheSameHeadByDesign(SessionState state) =>
        state.SecondRound is SecondRoundGround.ReviewerFailure or SecondRoundGround.PersonAsked;

    private static string Unmoved(RoundRecord? last, string head) =>
        last is { Sha.Length: > 0 } reviewed && string.Equals(reviewed.Sha, head, StringComparison.OrdinalIgnoreCase)
            ? $"the head has not moved since feature round {reviewed.Number} reviewed {head} — land the fix pull requests, then call review_feature over the new head (with again: true once the review is finished)"
            : string.Empty;

    /// <summary>
    /// The session a first call makes for itself — with NO base yet. The base is saved with the round that
    /// runs (§4.3, <c>StageRun.FeatureBase</c>): a first call that was skipped, or whose pack could not be
    /// built, has reviewed nothing, and a later call naming another base must not be refused against a
    /// review that never happened.
    /// </summary>
    private PersistedSession NewSession(FeatureRequest request, FeatureCall call) =>
        new(new SessionState(Guid.NewGuid().ToString("N")[..8], request.RepoPath, SessionKey.FeatureBranch, settings.Rounds)
        {
            Feature = call.Plan.Identity,
            // Its own stage from the first moment: a feature session never passes through a plan stage.
            Stage = Stage.FeatureReview,
        },
        [])
        {
            OpenedUtc = DateTime.UtcNow,
            PlanText = call.Plan.Text,
            Caller = request.Caller,
        };

    /// <summary>The round's work: the pack as context, the feature roles, no checkout.</summary>
    private async Task<RoundWork> WorkAsync(
        string repoPath, FeatureCall call, FeatureRange range, PersistedSession session, string workingDir, string sha, CancellationToken ct)
    {
        var outline = await OutlineAsync(repoPath, call, range, sha, ct);
        var history = await GateHistoryQuery.RenderAsync(
            new GateHistoryAsk(settings.DataDir, repoPath, range.Base, sha, [.. call.Epics.Items.Select(e => e.Branch).Where(b => b.Length > 0)],
                call.Plan.Text, session.State.SessionId)
            { Commits = range.Commits.All, Landed = range.Commits.Landed },
            launcher, ct);
        var rules = RuleFiles.Collect(repoPath, RuleOrder.ForBranch(session.State.Branch));
        var shared = await RoundConventions.ReadAsync(settings.DataDir, Environment.GetEnvironmentVariable, launcher, log, ct);
        var context = FeatureContext.Render(new FeatureContextInput(
            call.Plan.Issue.Length > 0 ? $"issue {call.Plan.Issue}" : call.Plan.Identity, call.Plan.Text, call.Epics, call.Lessons, history,
            RulesText.Section(rules, shared.Usable), outline, Guid.NewGuid().ToString("N")[..8])
        { PlanIsAFile = call.Plan.Issue.Length == 0 });
        LogPack(outline, rules, context);

        var round = session.State.RoundsRunThisStage + 1;

        // ONE resolver per round, for the pinned head, shared by every reviewer of it (S3.1): a file is
        // read out of git once however many ask. The spend is each reviewer's own and rides on its
        // conversation; a D23 round 2 builds a new resolver and so starts every allowance afresh. With
        // the follow-ups switched off there is no conversation: the requests are recorded, not served.
        var source = settings.FeatureSourceFollowUps > 0
            ? new SourceTurns.On(new SourceResolver(new GitHistory(launcher), outliner, repoPath, sha), settings.FeatureSourceFollowUps)
            : SourceTurns.None;
        // As every review stage does before it builds: an Off codex row on 0.110–0.130 is sent no tier.
        var tiers = await roster.CodexTiersAsync(launcher, ct);
        var work = roster.BuildWork(
            settings.Rounds.RolesForRound(Stage.FeatureReview, round), workingDir, context, round,
            stage: Stage.FeatureReview, readsCheckout: false, seed: PanelService.StableSeed(session.State.SessionId, round),
            source: source, codexTiers: tiers,
            // The round's own scratch: no checkout here, so no snapshot — the folder its Vibe homes live in (D17).
            scratch: await roster.ScratchAsync(launcher, Stage.FeatureReview, workingDir, readsCheckout: false, commit: string.Empty, ct),
            shared: shared);
        work = RoundConventions.Stamped(work, shared, session.Rounds);

        // A retry asks ONLY the reviewers that failed in round 1 (D23); every other round is the work as built.
        // The RESOLVED base, as the code stage records it: what the outline was actually compared against.
        return FeatureSecondRound.OnlyTheFailed(work, session) with { BaseRef = outline.BaseSha };
    }

    /// <summary>The code the reviewers see: one range for a plan file, this feature's own changes for an issue.</summary>
    private async Task<FeatureOutline> OutlineAsync(string repoPath, FeatureCall call, FeatureRange range, string sha, CancellationToken ct)
    {
        var builder = new FeatureOutlineBuilder(launcher, outliner);
        if (!range.Commits.Any)
        {
            return await builder.BuildAsync(repoPath, range.Base, sha, ct: ct);
        }

        var outline = await builder.BuildForFeatureAsync(repoPath, range.Commits, ct: ct);

        return outline.Files.Count > 0
            ? outline
            : throw new ContextException("diff", $"nothing of feature {call.Plan.Issue} is left at HEAD to review — every file its pull requests changed was reverted, replaced or removed since, or is one a reviewer is never shown");
    }

    /// <summary>What the reviewers were sent, in the same sentence shape the other stages log.</summary>
    private void LogPack(FeatureOutline outline, RuleBundle rules, string context) =>
        log.Information(
            "context for review: feature pack {PackBytes} bytes; {Files} file(s) changed, {Outlined} outlined, "
            + "{NotOutlined} not outlined, {Dropped} elided, {Cut} member hunk(s) cut; rules {RulesBytes} bytes, "
            + "{Omitted} omitted",
            System.Text.Encoding.UTF8.GetByteCount(context),
            outline.Files.Count,
            outline.Outlined,
            outline.Omissions.NotOutlined.Count,
            outline.Omissions.Dropped.Count,
            outline.Omissions.CutHunks.Count,
            rules.Bytes,
            rules.Omitted.Count);

    /// <summary>A refusal, through the one boundary every refusal leaves by, and a line in the log.</summary>
    private string Refused(string sentence, [CallerMemberName] string from = "")
    {
        log.Warning("review_feature refused: {Why}", sentence);

        return Refusal.Answer(sentence, noticing, from);
    }
}
