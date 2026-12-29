using System.Diagnostics;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The runner of one job, in process (epoch 3 E1 s1, scenarios A3 and A6 at the runner's end; the exit codes of <c>--role-run</c>). The work is the <c>probe</c> role, driven by its brief — succeed, sleep, fail, a CHILD —
/// and the runner is the real <see cref="RoleRunner"/> over the real store, with a heartbeat and a watch fast enough to test.
/// </summary>
/// <remarks>In the serial <c>fakecli-env</c> collection: the runner applies <c>env.json</c> to THIS process's environment, which other classes read.</remarks>
[Collection("fakecli-env")]
public sealed class ARoleRunnerTests
{
    private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(100);

    private static RoleRunner RunnerFor(RoleJobWorld world, TimeProvider? clock = null, List<string>? said = null) =>
        new(world.Store, RoleDescriptors.Shipped, clock ?? TimeProvider.System, line => said?.Add(line), world.Log) { WatchEvery = Fast, HeartbeatEvery = Fast };

    private static void WaitForState(RoleJobWorld world, string jobId, Func<RoleJobRecord, bool> reached, string what, int seconds = 20) =>
        RoleJobWorld.WaitFor(() => world.Store.Read(jobId) is { } job && reached(job), what, seconds);

    [Fact]
    public async Task TheJobsOwnTimeout_ClosesItFailed_WithTheTimeoutNamed()
    {
        var clock = new ManualClock(new DateTimeOffset(2026, 11, 23, 9, 0, 0, TimeSpan.Zero));
        using var world = new RoleJobWorld(clock);
        var job = world.NewJob("sleep 60", timeoutMinutes: 2);
        var running = Task.Run(() => RunnerFor(world, clock).RunAsync(job.JobId, CancellationToken.None), TestContext.Current.CancellationToken);
        WaitForState(world, job.JobId, current => current.State == RoleJobStates.Running, "the runner to run");
        await clock.WhenTimersAsync(2);

        clock.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
        var exit = await running;

        exit.Should().Be(RoleRunner.Done);
        var after = world.Store.Read(job.JobId)!;
        (after.State, after.Stop).Should().Be((RoleJobStates.Failed, "timeout"));
        after.Reason.Should().Contain("2 minute");
    }
}
