using Xunit;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// The order of the work list is the order reviewers actually start.
/// </summary>
/// <remarks>
/// <para><b>This was an assumption, and shuffling the providers rests on it.</b> Two reviewers on
/// the plan round said so from opposite directions: one asked whether reordering could matter at
/// all if the only gate were per-provider, and one pointed out that .NET does not promise a
/// semaphore hands slots out in the order tasks were created.</para>
/// <para>It holds, for a reason worth writing down rather than trusting. `RunAllAsync` builds its
/// tasks with `work.Select(async w =&gt; ...)`; an async lambda runs synchronously until its first
/// await, which here is the GLOBAL semaphore, and `Task.WhenAll` enumerates the sequence in list
/// order. So every reviewer reaches the machine's gate in list order, and `SemaphoreSlim` releases
/// its waiters first-in-first-out. The machine's cap being taken BEFORE the per-provider one is the
/// other half: with a cap smaller than the round, list order decides who gets the machine.</para>
/// <para>Measured with the cap at one, which turns the fan-out into exactly the sequence under
/// test. A test that allowed two at once would be asserting a race.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class SubmissionOrderIsTheDispatchOrderTests : IDisposable
{
    private readonly ReviewerExecutor _executor = new(new ProcessLauncher());
    private readonly string _dir = TempDir.For("coai-order-").Path;

    /// <summary>Swept whether the assertions pass or throw — xUnit's own teardown.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temp directory that outlives one run is litter, not a failed test.
        }
    }
}
