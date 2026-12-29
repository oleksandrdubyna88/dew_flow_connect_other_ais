using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A reader of the job claim sees a whole claim or no file — never an empty one.
/// </summary>
/// <remarks>
/// <para><b>What this is for.</b> The claim file is the ONLY thing that survives a killed shim, and
/// the parent reads it to cancel a job that is still costing money on a Team server. `Claim` wrote
/// it with `File.WriteAllText`, which truncates first and writes second: a process killed between
/// those two steps leaves a file that exists and names nothing. `ReadClaim` then returns
/// `RemoteClaim.None`, `CancelAbandonedAsync` gives up, and the job runs to its queue deadline while
/// somebody is billed for a review nobody can explain — the exact loss `Claim`'s own docstring says
/// must not happen silently.</para>
/// <para><b>How it was found.</b> Not by reading: `AKilledShimLEAVESAClaimTheParentCanActOn` failed
/// on a win-x64 release runner and nowhere else, expecting `job-77` and getting `""`. The test waited
/// for the file to EXIST and then killed the shim, which on a slower machine is a kill inside the
/// write. The flake and the defect are the same fact.</para>
/// </remarks>
public sealed class ClaimIsWrittenAtomicallyTests
{
    private static string TempFile() =>
        Path.Combine(TempDir.Root, $"coai-claim-{Guid.NewGuid():N}.json");

    /// <summary>
    /// The write goes THROUGH the sibling — asserted deterministically, with no seam in the product.
    /// </summary>
    /// <remarks>
    /// <para>The gate asked for this twice and was right both times: the kill test reproduces the CI
    /// failure but cannot be made to fail on a fast machine, so a return to a direct
    /// `File.WriteAllText` could have slipped past every other test here. A synchronisation point
    /// injected into the shim would have proved it, at the cost of test-only machinery on a path that
    /// runs in production.</para>
    /// <para>The filesystem is the seam instead. Block the SIBLING's path — put a directory where the
    /// `.writing` file must go — and the two implementations answer differently and deterministically:
    /// a create-then-rename writer cannot write and reports why, while a direct writer neither needs
    /// the sibling nor notices it and publishes the claim happily. Verified by reverting the fix: this
    /// test goes red with `Claim` returning empty and a claim on disk.</para>
    /// </remarks>
    [Fact]
    public void WithTheSiblingsPathBlocked_NoClaimIsPublished()
    {
        var dir = Path.Combine(TempDir.Root, $"coai-blocked-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var jobFile = Path.Combine(dir, "job.json");
        // A directory cannot be opened for writing, so the sibling write is refused.
        Directory.CreateDirectory(jobFile + ".writing");

        var failure = RemoteRuntime.Claim(jobFile, "https://coai.example.com", "job-77", "t.json");

        failure.Should().NotBeEmpty("the write could not reach its sibling and must say so");
        File.Exists(jobFile).Should().BeFalse(
            "a claim that never went through the sibling was written straight at the destination, "
            + "which is the truncate-then-write this whole change removed");
        Directory.Delete(dir, recursive: true);
    }

    /// <summary>
    /// A claim some other process holds for an instant is still READ — never taken for no claim.
    /// </summary>
    /// <remarks>
    /// <para>Issue #462. The write side learned long ago that a scanner or an indexer opens a file that
    /// has just been renamed into place (`Replace`'s own remark); the READ side never did. `ReadClaim`
    /// answered every `IOException` with `None`, so a claim that exists and names its job read as one
    /// that names nothing — the killed-shim test's failure message, and in the product a parent that
    /// gives up on a job it could have cancelled while it keeps costing money.</para>
    /// </remarks>
    /// <remarks>
    /// <para>The hold is released from a DEDICATED thread, not the pool: the failure this issue is about
    /// shows up on a starved machine, and a release that waits for a pool thread could then outlast the
    /// reader's whole budget (at least 280 ms) and fail for a reason of its own. Fifty milliseconds
    /// leaves that budget a margin of more than five times. (our own reviewer, the code round.)</para>
    /// </remarks>
    [Fact]
    public async Task AClaimHeldForAnInstant_IsStillRead()
    {
        var jobFile = TempFile();
        RemoteRuntime.Claim(jobFile, "https://coai.example.com", "job-77", "t.json").Should().BeEmpty();
        var holder = new FileStream(jobFile, FileMode.Open, FileAccess.Read, FileShare.None);
        var releaser = new Thread(() =>
        {
            Thread.Sleep(HeldFor);
            holder.Dispose();
        });
        try
        {
            releaser.Start();

            var claim = await RemoteRuntime.ReadClaimAsync(jobFile, TestContext.Current.CancellationToken);

            claim.JobId.Should().Be("job-77", "a claim held for an instant by another reader still names its job");
        }
        finally
        {
            releaser.Join();
            holder.Dispose();
            File.Delete(jobFile);
        }
    }

    /// <summary>How long another process holds the claim — well inside the reader's retry budget.</summary>
    private static readonly TimeSpan HeldFor = TimeSpan.FromMilliseconds(50);
}
