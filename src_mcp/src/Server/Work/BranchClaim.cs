using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>The claim of an integration branch (epoch 3 E5 s5 t2 d5): the branch, the data folder and the job id of the run that holds it, and when it was taken.</summary>
internal sealed record BranchClaimRecord(string Branch, string DataDir, string JobId, string TakenAt);

/// <summary>What the claim of a branch says of the run that holds it, as the judge (<see cref="IClaimJudge"/>) reads the run's own folder.</summary>
internal abstract record ClaimView
{
    private ClaimView()
    {
    }

    /// <summary>The run is alive (its lease is held, or it has not been silent past the grace, or its job is being made): the start is refused with the claim.</summary>
    public sealed record Live(string Why) : ClaimView;

    /// <summary>The run is dead by E1's rule, or it is over and still holds its claim, or it never made its job: the recovery runs before the claim is cleared.</summary>
    public sealed record NeedsRecovery(string Why) : ClaimView;

    /// <summary>The run's data folder or job cannot be read: nothing is guessed, and the start is refused with the claim's content.</summary>
    public sealed record Unreadable(string Why) : ClaimView;
}

/// <summary>The judgement of a claim and its recovery: the product's is <see cref="ClaimJudge"/> (and <see cref="WorkRecovery"/>); a test brings its own.</summary>
internal interface IClaimJudge
{
    ClaimView Judge(BranchClaimRecord claim);

    /// <summary>The recovery of the run that holds <paramref name="claim"/>, called under <c>coai/work.lock</c>: empty when every step held, else the sentence that names the step that failed (the claim stays).</summary>
    Task<string> RecoverAsync(BranchClaimRecord claim, CancellationToken ct);
}

/// <summary>What <see cref="BranchClaim.TakeAsync"/> came to.</summary>
internal abstract record ClaimTake
{
    private ClaimTake()
    {
    }

    /// <summary>The claim is written: the job may be made now.</summary>
    public sealed record Taken(BranchClaimRecord Claim) : ClaimTake;

    /// <summary>The start is refused: <see cref="Sentence"/> carries the holder's claim; <see cref="Holder"/> is it when it could be read.</summary>
    public sealed record Refused(string Sentence, BranchClaimRecord? Holder) : ClaimTake;
}

/// <summary>What reading the claim of a branch found.</summary>
internal abstract record ClaimRead
{
    private ClaimRead()
    {
    }

    public sealed record Absent : ClaimRead;

    public sealed record Found(BranchClaimRecord Claim) : ClaimRead;

    /// <summary>The file is there and is not a claim (too big, not a regular file, not strict JSON, another branch, bad values).</summary>
    public sealed record Unreadable(string Why, string Content) : ClaimRead;
}

/// <summary>
/// The claim of an integration branch, ONE for the REPOSITORY and not for a data folder (epoch 3 E5 s5 t2 d5; plan gate F1; R10; SPEC section D): <c>coai/work.lock</c> and <c>coai/work-claims/&lt;branch id&gt;.json</c> in the repository's COMMON git folder — the same for every worktree and every data folder.
/// </summary>
/// <remarks>
/// <para><b>Take is one step under <c>coai/work.lock</c></b> (<see cref="HeldFile"/>: the kernel frees it when the holder dies): read the claim; a run that holds it refuses the start with the claim; a run that is dead is recovered first (<see cref="IClaimJudge.RecoverAsync"/>, under the same lock) and only then is the claim replaced;
/// write the new claim; free the lock. Only then is the job made. A job that could not be made removes its claim (<see cref="Release"/>), and a run removes its claim at its end.</para>
/// <para><b>A claim is read with a size limit and a strict reader.</b> A claim whose data folder cannot be read refuses the start with its content: nothing is guessed. The data folder of a claim is used only to open a role-job store (<see cref="ClaimJudge"/>).</para>
/// <para>coai makes only this folder, its lock and the claim files in the repository's git folder, and a link in place of the folder is refused. A coder cannot write there: the main checkout and its git folder are read-only in the coder's OS layer.</para>
/// </remarks>
internal sealed class BranchClaim(string commonGitDir, TimeProvider clock)
{
    /// <summary>The most bytes of a claim file that are read.</summary>
    public const int MaxBytes = 4096;

    /// <summary>How long a start waits for <c>coai/work.lock</c>.</summary>
    public static readonly TimeSpan LockWait = TimeSpan.FromSeconds(10);

    private const string RecoveryStopped = "is dead and its recovery stopped";

    private const string CannotJudge = "cannot be judged";

    /// <summary>The folder inside the common git folder.</summary>
    public string Folder => Path.Combine(commonGitDir, "coai");

    public string LockFile => Path.Combine(Folder, "work.lock");

    public string ClaimsFolder => Path.Combine(Folder, "work-claims");

    /// <summary>The id of a branch in a file name: the first 16 hex digits of the SHA-256 of its name.</summary>
    public static string BranchId(string branch) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(branch)))[..16];

    public string ClaimFile(string branch) => Path.Combine(ClaimsFolder, BranchId(branch) + ".json");

    // ---------- read ----------

    /// <summary>The claim of <paramref name="branch"/>: none, the claim, or the sentence that says the file is not one.</summary>
    public ClaimRead Read(string branch)
    {
        var file = ClaimFile(branch);
        try
        {
            if (RealPath.Lstat(Folder).Kind is not (CoaiMcp.Runners.Files.EntryKind.Directory or CoaiMcp.Runners.Files.EntryKind.Missing) || RealPath.Lstat(ClaimsFolder).Kind is not (CoaiMcp.Runners.Files.EntryKind.Directory or CoaiMcp.Runners.Files.EntryKind.Missing))
            {
                return new ClaimRead.Unreadable("the folder of the claims is a link or a file, not a folder", string.Empty);
            }

            return WorkJson.ReadWhole(file, MaxBytes) switch
            {
                BoundedRead.Absent => new ClaimRead.Absent(),
                BoundedRead.Text text => Parsed(text.Value, branch),
                BoundedRead.Refused refused => new ClaimRead.Unreadable(refused.Why, string.Empty),
                _ => new ClaimRead.Unreadable("the claim could not be read", string.Empty),
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new ClaimRead.Unreadable($"the claim could not be read: {e.GetType().Name}", string.Empty);
        }
    }

    private static ClaimRead Parsed(string text, string branch)
    {
        var shown = Shown(text);
        if (WorkJson.TryRead(text, WorkJsonContext.Default.BranchClaimRecord) is not { } claim)
        {
            return new ClaimRead.Unreadable("it is not a strict claim document", shown);
        }

        return claim.Branch == branch && RoleJobIds.IsValid(claim.JobId) && claim.DataDir is { Length: > 0 and <= 1024 } && Path.IsPathRooted(claim.DataDir) && !claim.DataDir.Any(char.IsControl)
            && DateTimeOffset.TryParse(claim.TakenAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _)
            ? new ClaimRead.Found(claim)
            : new ClaimRead.Unreadable("its values are not the values of a claim of this branch", shown);
    }

    // ---------- take, release ----------

    /// <summary>Takes the claim of <paramref name="branch"/> for the run <paramref name="jobId"/> of <paramref name="dataDir"/>, or refuses with the holder's claim. See the remarks of the class.</summary>
    public async Task<ClaimTake> TakeAsync(string branch, string dataDir, string jobId, IClaimJudge judge, CancellationToken ct)
    {
        var made = Prepared();
        if (made.Length > 0)
        {
            return new ClaimTake.Refused(made, null);
        }

        return await UnderLockAsync<ClaimTake>(async () =>
        {
            switch (Read(branch))
            {
                case ClaimRead.Unreadable bad:
                    return new ClaimTake.Refused($"the claim of {branch} cannot be read ({bad.Why}); nothing is guessed, so the start is refused. Its content: {(bad.Content.Length == 0 ? "(none)" : bad.Content)}", null);
                case ClaimRead.Found found:
                    if (await ClearedAsync(found.Claim, judge, ct) is { } refused)
                    {
                        return refused;
                    }

                    break;
            }

            var mine = new BranchClaimRecord(branch, dataDir, jobId, clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));

            return Write(mine) is { Length: > 0 } failed ? new ClaimTake.Refused(failed, null) : new ClaimTake.Taken(mine);
        }, ct, new ClaimTake.Refused($"coai/work.lock of the repository was not free within {LockWait.TotalSeconds:0.#} seconds; another start is in progress, try again in a moment", null));
    }

    /// <summary>A claim that exists: the run that holds it is alive (refused), cannot be judged (refused), or is recovered and the claim removed. Null when the claim is gone and the start may go on.</summary>
    private async Task<ClaimTake.Refused?> ClearedAsync(BranchClaimRecord claim, IClaimJudge judge, CancellationToken ct)
    {
        switch (judge.Judge(claim))
        {
            case ClaimView.Live live:
                return new ClaimTake.Refused($"a run holds the integration branch {claim.Branch}: {Describe(claim)} ({live.Why}); wait for it, or cancel it with work_cancel", claim);
            case ClaimView.Unreadable unreadable:
                return new ClaimTake.Refused($"the run that holds the integration branch {claim.Branch} {CannotJudge} ({unreadable.Why}); nothing is guessed. Its claim: {Describe(claim)}", claim);
            case ClaimView.NeedsRecovery:
                if (await judge.RecoverAsync(claim, ct) is { Length: > 0 } failed)
                {
                    return new ClaimTake.Refused($"the run that held the integration branch {claim.Branch} {RecoveryStopped}: {failed}. The claim stays. Its claim: {Describe(claim)}", claim);
                }

                RemoveFile(ClaimFile(claim.Branch));

                return null;
            default:
                return new ClaimTake.Refused("the claim could not be judged", claim);
        }
    }

    /// <summary>What <see cref="ClearDeadAsync"/> found.</summary>
    public abstract record Cleared
    {
        private Cleared()
        {
        }

        /// <summary>There is no claim, or it is the claim of a run that is alive: nothing was done. <see cref="Holder"/> is the live claim when there is one.</summary>
        public sealed record Nothing(BranchClaimRecord? Holder) : Cleared;

        /// <summary>The run that held the claim was dead: it was recovered and the claim removed.</summary>
        public sealed record Recovered(BranchClaimRecord Claim) : Cleared;

        /// <summary>The claim cannot be judged, or a step of the recovery failed: the claim stays, and the sentence says why.</summary>
        public sealed record Failed(string Sentence, BranchClaimRecord? Claim) : Cleared;
    }

    /// <summary>
    /// The recovery of <c>work_status</c> (SPEC section D): under <c>coai/work.lock</c>, a claim whose run is dead is recovered and removed; one whose run is alive is left alone. Nothing is made.
    /// </summary>
    public async Task<Cleared> ClearDeadAsync(string branch, IClaimJudge judge, CancellationToken ct) =>
        await UnderLockAsync<Cleared>(async () => Read(branch) switch
        {
            ClaimRead.Found found => await ClearedAsync(found.Claim, judge, ct) is { } refused
                ? refused.Sentence.Contains(RecoveryStopped, StringComparison.Ordinal) || refused.Sentence.Contains(CannotJudge, StringComparison.Ordinal) ? new Cleared.Failed(refused.Sentence, found.Claim) : new Cleared.Nothing(found.Claim)
                : new Cleared.Recovered(found.Claim),
            ClaimRead.Unreadable bad => new Cleared.Failed($"the claim of {branch} cannot be read ({bad.Why})", null),
            _ => new Cleared.Nothing(null),
        }, ct, new Cleared.Failed($"coai/work.lock was not free within {LockWait.TotalSeconds:0.#} seconds, so no recovery was made", null));

    /// <summary>Removes the claim of <paramref name="branch"/> when it is the claim of <paramref name="jobId"/> (a run's end; a start whose job could not be made). The remover runs inside <paramref name="fence"/> when it is given. Empty when done or nothing was there.</summary>
    public async Task<string> ReleaseAsync(string branch, string jobId, IWorkFence? fence, CancellationToken ct)
    {
        return await UnderLockAsync(async () =>
        {
            if (Read(branch) is not ClaimRead.Found { Claim.JobId: var holder } || holder != jobId)
            {
                return string.Empty;
            }

            if (fence is null)
            {
                RemoveFile(ClaimFile(branch));

                return string.Empty;
            }

            var stepped = await fence.StepAsync(_ =>
            {
                RemoveFile(ClaimFile(branch));

                return Task.FromResult(true);
            }, ct);

            return stepped is FenceStep<bool>.Refused refused ? $"the claim of {branch} was not removed: {refused.Sentence}" : string.Empty;
        }, ct, $"coai/work.lock was not free within {LockWait.TotalSeconds:0.#} seconds, so the claim of {branch} stays");
    }

    /// <summary>Runs <paramref name="work"/> holding <c>coai/work.lock</c>; <paramref name="busy"/> when it was not free in <see cref="LockWait"/>. The recovery of <c>work_status</c> runs through here.</summary>
    public async Task<T> UnderLockAsync<T>(Func<Task<T>> work, CancellationToken ct, T busy)
    {
        var until = clock.GetTimestamp() + (long)(LockWait.TotalSeconds * clock.TimestampFrequency);
        while (true)
        {
            if (Prepared().Length > 0)
            {
                return busy;
            }

            if (HeldFile.TryHold(LockFile) is { } held)
            {
                using (held)
                {
                    return await work();
                }
            }

            if (clock.GetTimestamp() >= until)
            {
                return busy;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(2, 8)), ct);
        }
    }

    // ---------- the files ----------

    /// <summary>The folders are made (and are not links): empty when ready, else the sentence.</summary>
    private string Prepared()
    {
        try
        {
            if (RealPath.Lstat(Folder).Kind is not (CoaiMcp.Runners.Files.EntryKind.Directory or CoaiMcp.Runners.Files.EntryKind.Missing))
            {
                return "the folder coai/ of the repository's git folder is a link or a file, not a folder; nothing was made";
            }

            Directory.CreateDirectory(Folder);
            if (RealPath.Lstat(ClaimsFolder).Kind is not (CoaiMcp.Runners.Files.EntryKind.Directory or CoaiMcp.Runners.Files.EntryKind.Missing))
            {
                return "the folder coai/work-claims of the repository's git folder is a link or a file, not a folder; nothing was made";
            }

            Directory.CreateDirectory(ClaimsFolder);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"the claim folder of the repository's git folder could not be made: {e.GetType().Name}: {e.Message}";
        }
    }

    private string Write(BranchClaimRecord claim)
    {
        try
        {
            AtomicFile.Write(ClaimFile(claim.Branch), JsonSerializer.Serialize(claim, WorkJsonContext.Default.BranchClaimRecord), AtomicFile.SharingRetry);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"the claim of {claim.Branch} could not be written: {e.GetType().Name}: {e.Message}";
        }
    }

    private static void RemoveFile(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a claim that could not be removed stays; the next start judges it again
        }
    }

    /// <summary>The claim in a sentence: the run, its data folder and when it was taken.</summary>
    public static string Describe(BranchClaimRecord claim) => $"run {claim.JobId} of the data folder {claim.DataDir}, taken at {claim.TakenAt}";

    private static string Shown(string text)
    {
        var line = new string([.. text.Select(c => char.IsControl(c) ? ' ' : c)]);

        return line.Length <= 300 ? line : line[..300] + "…";
    }
}

/// <summary>
/// The product's judge of a claim (epoch 3 E5 s5 t2 d5): it opens the role-job store of the claim's data folder — and only that — and asks E1's own question of the run's job. A job that is live (the lease held, or silent for less than the grace) is <see cref="ClaimView.Live"/>; a job with a free lease that is not over and
/// has been silent past the grace, or a job that is over, is <see cref="ClaimView.NeedsRecovery"/>; a claim that is young and has no job yet is <see cref="ClaimView.Live"/> (the start that took it is making the job); an old one with no job is recovered (there is nothing to stop). A data folder that cannot be read is <see cref="ClaimView.Unreadable"/>.
/// </summary>
internal sealed class ClaimJudge(TimeProvider clock, Serilog.ILogger log, Func<BranchClaimRecord, CancellationToken, Task<string>> recover) : IClaimJudge
{
    /// <summary>How long a claim with no job is believed to belong to a start that is making its job.</summary>
    public static readonly TimeSpan JobBeingMade = TimeSpan.FromMinutes(2);

    public ClaimView Judge(BranchClaimRecord claim)
    {
        if (!Directory.Exists(claim.DataDir))
        {
            return new ClaimView.Unreadable($"its data folder {claim.DataDir} cannot be read");
        }

        var store = new RoleJobStore(claim.DataDir, clock, log);
        var job = store.Read(claim.JobId);
        if (job is null)
        {
            var age = DateTimeOffset.TryParse(claim.TakenAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var taken) ? clock.GetUtcNow() - taken : TimeSpan.Zero;

            return age < JobBeingMade ? new ClaimView.Live("its job is being made") : new ClaimView.NeedsRecovery("its job was never made");
        }

        if (job.Terminal)
        {
            return new ClaimView.NeedsRecovery($"its job is {job.State} and the claim was not removed");
        }

        var seen = store.Observe(claim.JobId);

        return seen is { Dead: true } ? new ClaimView.NeedsRecovery("its runner is dead: nothing holds its lease") : new ClaimView.Live(seen is { LeaseHeld: true } ? "its lease is held" : "its runner has not been silent for the grace yet");
    }

    public Task<string> RecoverAsync(BranchClaimRecord claim, CancellationToken ct) => recover(claim, ct);
}
