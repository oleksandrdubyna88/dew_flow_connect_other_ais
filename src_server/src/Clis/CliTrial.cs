using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;

namespace CoaiServer;

/// <summary>One real review with a CLI that nobody else uses yet: only a version that passed it comes into use.</summary>
/// <remarks>
/// <para><b>It runs with a real account, and never touches that account's sign-in files itself.</b> A CLI may refresh its sign-in during any
/// review. Tokens rotate, so after that an older copy of the file is dead, and putting one back would break an account that works. So nothing
/// is copied and nothing is restored, whatever the trial's end. What remains: a new version that rewrites the file in a form the old one
/// cannot read costs that one account a new sign-in. An account with a long-lived token file has nothing to rewrite, and is taken first.</para>
/// <para>The account is leased until the CLI's process is gone, so no other review can meet it half-way.</para>
/// </remarks>
public sealed class CliTrial(VendorCatalogHost catalog, SlotRegistry slots, IProcessLauncher launcher, UsageLedger? ledger = null)
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);

    private const string Prompt = """Answer with exactly this JSON and nothing else: {"findings":[]}""";

    /// <summary>Empty when <paramref name="entry"/> may come into use; otherwise why not.</summary>
    public async Task<string> RunAsync(string runtime, string entry, string version, string by, CancellationToken ct)
    {
        if (await SaysAsync(runtime, entry, ct) is var said && said != version)
        {
            return $"The prepared program says it is version '{said}' and not {version}.";
        }

        var known = catalog.Current;
        var vendors = known.Vendors.Where(v => string.Equals(v.Runtime, runtime, StringComparison.OrdinalIgnoreCase)).ToList();

        // No vendor uses this CLI: nothing to try, and nothing to break. With a broken or an empty file that is not known, so it is not assumed.
        return vendors.Count > 0 ? await ReviewAsync(vendors, entry, by, ct)
            : known.Error.Length > 0 ? $"No trial review was possible: {known.Error}"
            : known.Vendors.Count == 0 ? "No trial review was possible: vendors.json names no vendor."
            : string.Empty;
    }

    private async Task<string> SaysAsync(string runtime, string entry, CancellationToken ct)
    {
        var health = await VendorProbe.RunAsync(
            launcher, new VendorIdentity(runtime, runtime, string.Empty), enabled: true, executablePath: entry, model: string.Empty, hasVaultKey: false, ct: ct);

        return CliMailbox.VersionNumber().Match(health.Version).Value;
    }

    private async Task<string> ReviewAsync(IReadOnlyList<VendorConfig> vendors, string entry, string by, CancellationToken ct)
    {
        foreach (var vendor in vendors)
        {
            using var lease = await LeaseAsync(vendor, ct);
            if (lease is not null)
            {
                return Why(await LaunchAsync(vendor, lease.Slot, entry, by, ct), lease.Slot);
            }
        }

        return "No account of this CLI is ready for the trial review now. Try again when one is.";
    }

    private async Task<SlotLease?> LeaseAsync(VendorConfig vendor, CancellationToken ct)
    {
        var left = slots.SlotsOf(vendor).ToList();
        while (Next(vendor, left) is { } slot)
        {
            if (await slots.AcquireAsync(slot, TimeSpan.Zero, ct: ct) is Acquisition.Taken taken)
            {
                return taken.Lease;
            }

            left.RemoveAll(s => s.Name == slot.Name);
        }

        return null;
    }

    private AccountSlot? Next(VendorConfig vendor, IReadOnlyList<AccountSlot> left)
    {
        var now = DateTimeOffset.UtcNow;

        return SlotSelector.Pick(left.Where(s => slots.TokenFor(s, vendor.Runtime).Length > 0), now) ?? SlotSelector.Pick(left, now);
    }

    private async Task<ReviewAttempt> LaunchAsync(VendorConfig vendor, AccountSlot slot, string entry, string by, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var job = new JobRecord(
            JobId.New(), by, vendor.Id, vendor.Models[0], "PlanCritique", Prompt, JobStatus.Running, now, now + Limit, Limit, JobKind.Canary, StartedUtc: now);
        var attempt = await new ReviewLauncher(new Instead(launcher, entry))
            .RunAsync(vendor, slot, job, SlotEnvironment.For(vendor.Runtime, slot.Directory, slots.TokenFor(slot, vendor.Runtime)), ct);
        Record(vendor, slot, job, attempt);

        return attempt;
    }

    private string Why(ReviewAttempt attempt, AccountSlot slot)
    {
        if (attempt is ReviewAttempt.Failed { Outcome: ReviewerOutcome.RateLimited limited })
        {
            slots.MarkCoolingDown(slot, limited.Reason.Length > 0 ? limited.Reason : "rate limited", DateTimeOffset.UtcNow);

            return "The account of the trial review has no quota left now. Try again later.";
        }

        return attempt is ReviewAttempt.Failed failed ? $"The trial review failed: {Said(failed.Outcome)}" : string.Empty;
    }

    private static string Said(ReviewerOutcome outcome) => outcome switch
    {
        ReviewerOutcome.NonZeroExit exit => Short(exit.StdErrTail, $"the CLI stopped with code {exit.ExitCode}"),
        ReviewerOutcome.TimedOut => $"no answer within {Limit.TotalMinutes:0} minutes",
        ReviewerOutcome.Unparseable bad => Short(bad.Reason, "it gave no answer"),
        ReviewerOutcome.NotStarted missing => Short(missing.Reason, "it did not start"),
        _ => "it was stopped",
    };

    /// <summary>A vendor's own words, on one line, short, and without anything that looks like a credential: they are kept, logged and read in a card.</summary>
    private static string Short(string text, string otherwise)
    {
        var line = string.Join(' ', new string([.. text.Select(c => char.IsControl(c) ? ' ' : c)]).Split(' ', StringSplitOptions.RemoveEmptyEntries));

        return line.Length == 0 ? otherwise : Redaction.SafeText(line, 300);
    }

    /// <summary>The trial is paid for like any other launch, so it is in the ledger, as the kind that no person's total counts.</summary>
    private void Record(VendorConfig vendor, AccountSlot slot, JobRecord job, ReviewAttempt attempt) =>
        ledger?.RecordJob(
            job.Email, vendor.Id, job.Model, job.Role, attempt is ReviewAttempt.Answered ? LaunchLines.Answered : nameof(FailureKind.NonZeroExit),
            DateTimeOffset.UtcNow - job.SubmittedUtc, attempt is ReviewAttempt.Failed failed ? failed.Usage : ((ReviewAttempt.Answered)attempt).Usage,
            kind: JobKinds.Wire(JobKind.Canary), stage: "TeamServer", turn: job.Id, attempt: LaunchAttempts.First,
            ranWith: attempt.RanWith, job: job.Id, slot: slot.Name, gauge: GaugeOnLine.None);

    /// <summary>The same review as any other, with the prepared program in place of the one on the PATH.</summary>
    private sealed class Instead(IProcessLauncher inner, string entry) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            inner.RunAsync(request with { Executable = entry }, ct);
    }
}
