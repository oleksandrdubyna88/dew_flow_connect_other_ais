using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;

namespace CoaiServer;

/// <summary>Submit a review, watch it, give up on it.</summary>
public static class ReviewEndpoints
{
    /// <summary>The longest a poll may hold the connection open.</summary>
    /// <remarks>
    /// Twenty-five seconds: long enough that a client watching a review makes roughly two requests a
    /// minute — which is why polling never reaches the rate limiter and the limiter's window can stay
    /// tight for everything else — and short enough to sit inside every proxy's idle timeout. The
    /// wait is a <see cref="TaskCompletionSource"/>, so an open poll occupies no thread.
    /// </remarks>
    public static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(25);

    /// <summary>The narrowest and widest vendor budget a caller may ask for.</summary>
    /// <remarks>
    /// Below thirty seconds a CLI has barely started; above half an hour one review can hold an
    /// account longer than most people will wait for the whole round. A request outside the range is
    /// REFUSED naming it rather than silently clamped — somebody who asked for five seconds and got
    /// thirty would draw the wrong conclusion from the result. (gemini, code round.)
    /// </remarks>
    public static readonly TimeSpan MinBudget = TimeSpan.FromSeconds(30);

    /// <inheritdoc cref="MinBudget"/>
    public static readonly TimeSpan MaxBudget = TimeSpan.FromMinutes(30);

    /// <summary>The largest prompt this server will review.</summary>
    /// <remarks>
    /// <para><b>Three MiB, derived rather than chosen.</b> It has to sit comfortably above a real
    /// code round's prompt — <c>deploy/nginx/coai</c> records that 1 MB truncated real reviews, which
    /// is why the edge allows 4 — and comfortably BELOW that 4 MB, so that everything in between
    /// meets this server's own sentence instead of nginx's HTML error page. A document prompt cannot
    /// approach it: a document is capped at 256 KB before it is ever composed.</para>
    /// <para><b>Why the server bounds this at all when the client already does.</b>
    /// <see cref="AcceptedRoles"/> states the rule for the role beside it — <i>the client applies the
    /// same rules so it never offers an id this server would refuse, but a client is not a boundary;
    /// anything reaching the endpoints is checked here</i>. The prompt was the field that had no such
    /// check: a caller could send whatever nginx let through, and on a box whose binding constraint
    /// is 1.5 GB of memory that is the field it matters most for.</para>
    /// </remarks>
    public const int MaxPromptBytes = 3 * 1024 * 1024;

    /// <summary>The largest REQUEST this server will read, prompt and envelope together.</summary>
    /// <remarks>
    /// <para>A different limit answering a different question, and both are needed. This one is
    /// enforced by the host before anything is deserialised, which is what protects the process from
    /// a body it was never going to accept; <see cref="MaxPromptBytes"/> is measured afterwards and
    /// produces a sentence somebody can act on. A single check after deserialisation would have
    /// buffered the whole payload first — a bound that protects nothing. (Two reviewers,
    /// independently, on plan 5's plan round.)</para>
    /// <para>The allowance over the prompt is for the JSON envelope: the vendor, the model, the role,
    /// the timeout, an idempotency key, and whatever escaping the prompt's own bytes need. It stays
    /// under nginx's <c>client_max_body_size 4m</c> so the two limits can never disagree about which
    /// of them refuses.</para>
    /// </remarks>
    public const long MaxBodyBytes = MaxPromptBytes + (512 * 1024);

    /// <summary>What a caller refused for a full queue is told to wait.</summary>
    private const string RetryAfterSeconds = "30";

    public static void MapReviewEndpoints(
        this WebApplication app, JobStore jobs, VendorCatalogHost catalog, CallerFilter gate,
        AcceptedRoles roles, QueueWaiting waiting, TimeSpan? queueWait = null, ClientOptionsPolicy? options = null)
    {
        app.MapPost("/api/reviews", async (HttpContext ctx, ReviewRequestDto request) =>
        {
            var caller = ctx.CallerOf();
            var current = catalog.Current;

            if (Refusal(current, request, roles) is { } refusal)
            {
                return Results.Json(new ErrorDto(refusal), ServerJsonContext.Default.ErrorDto,
                    statusCode: StatusCodes.Status400BadRequest);
            }

            // The list allows a model whatever its case, and a page may rewrite the list now (#1292): one model is one name from
            // here on, in the job, in the fingerprint of a repeated request and in the ledger.
            request = request with { Model = current.Spelling(request.Vendor!, request.Model) };

            // `Refusal` found the vendor; what it runs on decides which effort it can take (E2.5).
            var taken = ClientOptions.Take(request, current.Find(request.Vendor!)!.Runtime, options ?? new ClientOptionsPolicy());
            // The counting fields (story 4.2): read by hand, a malformed one dropped with a note — never a refusal. Not
            // in the idempotency fingerprint, deliberately: a retry of a lost submit carries the same round and less
            // time left, and it is the same request.
            var round = RoundFields.Take(request);
            var now = DateTimeOffset.UtcNow;
            var key = request.IdempotencyKey?.Trim() ?? string.Empty;
            var (job, refused, position) = jobs.Submit(
                Accepted(caller, request, taken, key, now, queueWait, roles) with
                {
                    Round = round.Round,
                    ClientAttempt = round.Attempt,
                    StatedBudget = round.Budget,
                },
                now);

            if (Rejected(ctx, jobs, refused, key) is { } rejection)
            {
                return rejection;
            }

            await Task.CompletedTask;

            return Results.Json(
                new ReviewAcceptedDto(job!.Id, position, NotesOrNone([.. taken.Dropped, .. round.Dropped]), NotesOrNone(taken.Clamped)),
                ServerJsonContext.Default.ReviewAcceptedDto,
                statusCode: StatusCodes.Status202Accepted);
        }).RequireCaller(gate);

        app.MapGet("/api/reviews/{id}", async (HttpContext ctx, string id, int? wait) =>
        {
            var caller = ctx.CallerOf();
            // A READ that writes, deliberately: this is the only evidence the server has that anybody
            // is still listening. A job nobody polls holds a slot on a shared account and answers into
            // nothing — the client that submitted it can die without saying so, and the cancel on tab
            // close is best-effort by construction. `Polled` also decides the boundary, so a poll
            // arriving after the window cannot revive what the sweep was entitled to drop.
            var job = jobs.Polled(id, caller.Email, DateTimeOffset.UtcNow);

            // A finished job answers AT ONCE, whatever `wait` says. Waiting for a "change" that has
            // already happened is how a client that reconnects after a blip sits for 25 seconds
            // staring at an answer the server already has. (Plan round.)
            if (job is not null && !job.IsTerminal && wait is > 0)
            {
                var deadline = DateTimeOffset.UtcNow
                    + TimeSpan.FromSeconds(Math.Min(wait.Value, MaxWait.TotalSeconds));
                var was = job.Status;

                // Loops until THIS job moves or the budget is gone. One wake is not enough: the
                // waiter can be signalled while the job is still in the same state (a requeue onto
                // another account is a change, but not the one the caller is waiting for), and
                // returning then would turn a long poll into a busy poll.
                while (job is not null && !job.IsTerminal && job.Status == was && DateTimeOffset.UtcNow < deadline)
                {
                    await jobs.WaitForChangeAsync(id, deadline - DateTimeOffset.UtcNow, ctx.RequestAborted);
                    // Stamped again on every wake, not only when the request arrived: a long poll IS
                    // somebody listening for as long as it is open, and a client holding one for
                    // twenty-five seconds must not age towards abandonment while it does.
                    job = jobs.Polled(id, caller.Email, DateTimeOffset.UtcNow);
                }
            }

            return job is null
                ? Missing(id, caller.Email, jobs)
                : Results.Json(Describe(job, jobs, waiting.For(job, DateTimeOffset.UtcNow)), ServerJsonContext.Default.ReviewStatusDto);
        }).RequireCaller(gate);

        app.MapDelete("/api/reviews/{id}", (HttpContext ctx, string id) =>
        {
            var caller = ctx.CallerOf();

            return jobs.Cancel(id, caller.Email, DateTimeOffset.UtcNow) is not null
                ? Results.NoContent()
                : Missing(id, caller.Email, jobs);
        }).RequireCaller(gate);
    }

    /// <summary>
    /// The job a well-formed request becomes.
    /// </summary>
    /// <remarks>
    /// Out of the handler because it is a dozen lines of construction and none of it is a decision —
    /// which is what made the handler read as though it had more branches than it has. (SonarCloud
    /// S3776: 19 against the 15 this repository allows.)
    /// </remarks>
    private static JobRecord Accepted(
        Caller caller, ReviewRequestDto request, TakenOptions taken, string key, DateTimeOffset now, TimeSpan? queueWait,
        AcceptedRoles roles)
    {
        // Its shape was checked by `Refusal` before anything reached here, so this cannot fail.
        JobKinds.TryRead(request.Kind, out var kind);

        // Canonicalised ONCE, here, and used for BOTH the record and the fingerprint below. That is
        // the whole of the ingress rule: two clients disagreeing about the case of a role must not
        // become two jobs that a later ledger view has to merge. (codex, the plan round.)
        var role = roles.Canonical(request.Role);

        return new JobRecord(
            JobId.New(),
            caller.Email,
            request.Vendor,
            request.Model,
            role,
            taken.Prompt,
            JobStatus.Queued,
            now,
            now + (queueWait ?? JobTransitions.DefaultQueueWait),
            TimeSpan.FromSeconds(request.TimeoutSeconds),
            kind,
            IdempotencyKey: key,
            Fingerprint: key.Length == 0
                ? string.Empty
                : Idempotency.Fingerprint(
                    caller.Email, request.Vendor, request.Model, role, taken.Prompt, kind,
                    request.TimeoutSeconds, taken.Effort),
            Effort: taken.Effort,
            SystemPromptSha: taken.SystemPromptSha,
            // What became of the request's effort, carried to the job's ledger line (story 3.4).
            EffortFrom: taken.EffortFrom);
    }

    /// <summary>A contract-1 response has no notes at all, so an empty list is left out rather than sent.</summary>
    private static IReadOnlyList<FieldNoteDto>? NotesOrNone(IReadOnlyList<FieldNoteDto> notes) => notes.Count == 0 ? null : notes;

    /// <summary>
    /// What the STORE refused, as an answer — or null when it refused nothing.
    /// </summary>
    /// <remarks>
    /// Two refusals, and they are different kinds of wrong. A 409 says the request is well formed and
    /// so is the key: what disagrees is the two of them against something this server already
    /// accepted, and the fix is a new key, so the message names the one that collided. A 429 says the
    /// person is holding as many waiting reviews as they may, and it carries a time — a queue nobody
    /// drains is just a way to hold other people's turn, and a silent accept that never runs is worse
    /// than being told.
    /// </remarks>
    private static IResult? Rejected(HttpContext ctx, JobStore jobs, SubmitRefusal refused, string key)
    {
        if (refused == SubmitRefusal.KeyUsedForSomethingElse)
        {
            return Results.Json(
                new ErrorDto(
                    $"the idempotency key '{key}' was already used for a different request. A repeat "
                    + "must carry the same vendor, model, role, kind, prompt and timeout; use a new key "
                    + "for a new question."),
                ServerJsonContext.Default.ErrorDto,
                statusCode: StatusCodes.Status409Conflict);
        }

        if (refused == SubmitRefusal.TooManyQueued)
        {
            ctx.Response.Headers.RetryAfter = RetryAfterSeconds;

            return Results.Json(
                new ErrorDto(
                    $"you already have {jobs.PerCallerQueued} reviews waiting. They run as accounts "
                    + "free up; this one was not accepted so it cannot sit behind them."),
                ServerJsonContext.Default.ErrorDto,
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        return null;
    }

    /// <summary>Why this submission cannot be accepted, or null.</summary>
    /// <remarks>
    /// The allowlist is checked HERE, before anything is queued, and the refusal NAMES what is
    /// allowed. A caller who asked for a model the company does not pay for should not have to guess
    /// which of the two names was wrong.
    /// </remarks>
    private static string? Refusal(VendorCatalog catalog, ReviewRequestDto request, AcceptedRoles roles)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            return "a review needs a prompt";
        }

        // BYTES, never characters. UTF-8 is what travels and what every limit above this one counts,
        // so a character check would let a document of Cyrillic or CJK through at three times the
        // size it claims — and then meet nginx, which answers an HTML page nothing here can turn into
        // a sentence. (gemini, plan 5's plan round.)
        var bytes = System.Text.Encoding.UTF8.GetByteCount(request.Prompt);
        if (bytes > MaxPromptBytes)
        {
            return $"the prompt is {bytes:N0} bytes and the limit is {MaxPromptBytes:N0}. That limit "
                + "is about what this server will hold in memory for one review, not about what your "
                + "model can read: send less context, or review the change in parts.";
        }

        var seconds = request.TimeoutSeconds;
        if (seconds < MinBudget.TotalSeconds || seconds > MaxBudget.TotalSeconds)
        {
            return $"timeoutSeconds must be between {MinBudget.TotalSeconds:0} and "
                + $"{MaxBudget.TotalSeconds:0}; you asked for {seconds}";
        }

        // What this job IS, checked FIRST, against the role it carries. The whole table is in
        // `JobKinds`, where it can be read as a table rather than reconstructed from branches.
        //
        // The order matters and used to be the other way round. A chat carrying an unknown role was
        // told "'Invented' is not a review role. Accepted: …"; the client picked one of the names it
        // had just been handed, sent it, and was told "a chat carries no review role". Two refusals
        // contradicting each other, one request apart. Whether a job may carry a role at all is a
        // question about the KIND, and it is answered before which roles exist. (gemini, story 2's
        // code round.)
        //
        // For a `review` this also settles the role: `JobKinds` asks `AcceptedRoles` about both the
        // missing one and the unknown one.
        if (JobKinds.Refusal(request.Kind, request.Role, roles) is { } wrongKind)
        {
            return wrongKind;
        }

        // An OLD client names no kind, so `JobKinds` judged nothing at all about its role — that row
        // returns null by design, because every installed copy of the extension and the shim depends
        // on it. Its role is checked here instead, so "is this a role this server runs" is asked of
        // every client exactly once: there and not here for a new one, here and not there for an old.
        if (!JobKinds.WasSaid(request.Kind)
            && !string.IsNullOrWhiteSpace(request.Role)
            && roles.Refusal(request.Role) is { } badRole)
        {
            return badRole;
        }

        if (Idempotency.Refusal(request.IdempotencyKey) is { } badKey)
        {
            return badKey;
        }

        if (catalog.Find(request.Vendor ?? string.Empty) is not { } vendor)
        {
            return catalog.Vendors.Count == 0
                ? "this server has no vendors configured yet"
                : $"'{request.Vendor}' is not a vendor here. Available: "
                    + string.Join(", ", catalog.Vendors.Select(v => v.Id));
        }

        return catalog.Allows(vendor.Id, request.Model ?? string.Empty)
            ? null
            : $"'{request.Model}' is not allowed for {vendor.Id}. Allowed: " + string.Join(", ", vendor.Models);
    }

    /// <summary>
    /// The answer for an id this caller cannot read.
    /// </summary>
    /// <remarks>
    /// <b>403 when it exists and belongs to somebody else</b>, 404 otherwise. The first draft hid
    /// existence behind a 404 for both, and two reviewers said the same thing about it: every caller
    /// here is an authenticated member of one company and a job id is an unguessable
    /// <c>&lt;epoch&gt;-&lt;guid&gt;</c>, so confirming existence to a colleague leaks nothing worth
    /// having — while the debugging story it created was real. Somebody chasing a missing review
    /// could not tell "I mistyped the id" from "the server dropped it", and the two lead in opposite
    /// directions.
    /// </remarks>
    private static IResult Missing(string id, string email, JobStore jobs)
    {
        if (jobs.BelongsToSomeoneElse(id, email))
        {
            return Results.Json(
                new ErrorDto("that review belongs to somebody else on this server"),
                ServerJsonContext.Default.ErrorDto,
                statusCode: StatusCodes.Status403Forbidden);
        }

        return Results.Json(
            new ErrorDto(JobId.Explain(JobId.Classify(id, JobId.Epoch))),
            ServerJsonContext.Default.ErrorDto,
            statusCode: StatusCodes.Status404NotFound);
    }

    /// <param name="waiting">Why a queued job cannot start now (<see cref="QueueWaiting"/>, story 5.3b) — or empty.</param>
    private static ReviewStatusDto Describe(JobRecord job, JobStore jobs, string waiting) =>
        new(
            job.Id,
            job.Status.ToString().ToLowerInvariant(),
            jobs.PositionOf(job),
            job.Answer,
            Math.Round(job.Elapsed.TotalSeconds, 1),
            job.TokensIn,
            job.TokensOut,
            job.Failure == FailureKind.None ? string.Empty : Wire(job.Failure),
            job.Reason,
            // A NEW optional field rather than a new failure name: every
            // shipped client branches on `status` and only renders `failure` inside a sentence, and a field an older client
            // never reads is a field it cannot misread — `failure` stays `cancelled`, as it has been.
            job.EndCause,
            // Its own field too, and for the same reason: `reason` is a FAILURE's words, rendered inside a failure sentence.
            waiting);

    /// <summary>The failure name a client already renders.</summary>
    private static string Wire(FailureKind kind) => kind switch
    {
        FailureKind.NonZeroExit => "non_zero_exit",
        FailureKind.TimedOut => "timed_out",
        FailureKind.UnparseableByVendor => "unparseable_by_vendor",
        FailureKind.RateLimited => "rate_limited",
        FailureKind.NotStarted => "not_started",
        FailureKind.Cancelled => "cancelled",
        FailureKind.Lost => "lost",
        // Its own name: the client's shim reads it by name — exit
        // `RemoteAsk.NoBudget` — and an older shim renders it inside its failure sentence, as it does every name here.
        FailureKind.NoBudget => "no_budget",
        _ => string.Empty,
    };
}
