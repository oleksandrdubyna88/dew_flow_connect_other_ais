using System.Diagnostics;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>E1.S3.T4 — the speed cap (<c>COAI_BACKUP_MAX_KBPS</c>): the arithmetic as a pure table, and once on a real clock.</summary>
public sealed class BackupThrottleTests
{
    [Theory]
    [InlineData(0, 0, 0, 0.0)]
    [InlineData(5_000_000, 0, 0, 0.0)]
    [InlineData(1024, 0, 1, 1.0)]
    [InlineData(1024 * 200, 0, 200, 1.0)]
    [InlineData(1024 * 200, 0.4, 200, 0.6)]
    [InlineData(1024 * 200, 1.0, 200, 0.0)]
    [InlineData(1024 * 200, 7.0, 200, 0.0)]
    [InlineData(-5, 0, 200, 0.0)]
    public void TheDelayIsWhatTheCapPaysForMinusWhatHasPassed(long bytes, double elapsedSeconds, int kbps, double expectedSeconds)
    {
        BackupThrottle.DelayFor(bytes, TimeSpan.FromSeconds(elapsedSeconds), kbps).TotalSeconds.Should().BeApproximately(expectedSeconds, 0.0001);
    }

    [Fact]
    public async Task ACapOfZeroNeverWaits()
    {
        var watch = Stopwatch.StartNew();

        await BackupThrottle.Unlimited.PaceAsync(int.MaxValue, CancellationToken.None);

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task ACapHoldsTheBytesBackToTheSpeed_OnTheRealClock()
    {
        var throttle = new BackupThrottle(100, TimeProvider.System);
        var watch = Stopwatch.StartNew();

        for (var chunk = 0; chunk < 4; chunk++)
        {
            await throttle.PaceAsync(25 * 1024, CancellationToken.None);
        }

        watch.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(0.9), "100 KB at 100 KB/s is a second; the lower bound is the guarantee, the upper bound would be a flake");
    }

    [Fact]
    public async Task AWaitingThrottleIsEndedByCancellation()
    {
        var throttle = new BackupThrottle(1, TimeProvider.System);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var wait = async () => await throttle.PaceAsync(10 * 1024 * 1024, cts.Token);

        await wait.Should().ThrowAsync<OperationCanceledException>();
    }
}
