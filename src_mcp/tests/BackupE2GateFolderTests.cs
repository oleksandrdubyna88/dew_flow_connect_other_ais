using System.Runtime.CompilerServices;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate fixes 0 and 3 of E2 (<c>research/PLAN_data_folder_backup.md</c>): the observer of a look is registered BEFORE the caller's cancellation can be thrown, and the fault of a look
/// that was given up on is told through the logger the seams carry — never to the console.
/// </summary>
public sealed class BackupE2GateFolderTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<bool> CancelledWhileLooking(string marker, ILogger log, ManualResetEventSlim gate, ManualResetEventSlim thrown)
    {
        using var cts = new CancellationTokenSource();
        var seams = new BackupFolderSeams(TimeSpan.FromSeconds(60), BackupVolumes.Read, log);
        var call = seams.Bounded<int>(
            () =>
            {
                try
                {
                    gate.Wait();
                    throw new IOException(marker);
                }
                finally
                {
                    thrown.Set();
                }
            },
            cts.Token);
        await cts.CancelAsync();
        try
        {
            await call;

            return false;
        }
        catch (OperationCanceledException)
        {
            return true;
        }
    }

    [Fact]
    public async Task ALookGivenUpOnBecauseTheCallerCancelledHasItsFaultObservedAndLoggedThroughTheSeams()
    {
        var marker = "bk-cancelled-" + Guid.NewGuid().ToString("N");
        var sink = new ListSink();
        using var log = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        var unobserved = new List<string>();
        void Handler(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            if (e.Exception.Flatten().InnerExceptions.Any(inner => inner.Message == marker))
            {
                lock (unobserved)
                {
                    unobserved.Add(marker);
                }
            }
        }

        TaskScheduler.UnobservedTaskException += Handler;
        try
        {
            using var gate = new ManualResetEventSlim(false);
            using var thrown = new ManualResetEventSlim(false);

            (await CancelledWhileLooking(marker, log, gate, thrown)).Should().BeTrue("the caller's cancellation is thrown");
            gate.Set();
            thrown.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
            await BackupKit.Eventually(() => sink.Lines.Any(line => line.Contains(marker, StringComparison.Ordinal)), "the abandoned fault to be logged through the seams' logger", seconds: 10);
            for (var pass = 0; pass < 3; pass++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                await Task.Delay(50);
            }

            unobserved.Should().BeEmpty("the observer was in place before the cancellation was thrown");
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= Handler;
        }
    }

    [Fact]
    public async Task ALookGivenUpOnAtItsBoundIsLoggedThroughTheSeams_AndNotToTheConsole()
    {
        var marker = "bk-bound-" + Guid.NewGuid().ToString("N");
        var sink = new ListSink();
        using var log = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        var seams = new BackupFolderSeams(TimeSpan.FromMilliseconds(100), BackupVolumes.Read, log);
        using var gate = new ManualResetEventSlim(false);
        var console = new StringWriter();
        var before = Console.Error;
        Console.SetError(console);
        try
        {
            var (answered, _) = await seams.Bounded<int>(() => { gate.Wait(); throw new IOException(marker); }, CancellationToken.None);
            gate.Set();
            await BackupKit.Eventually(() => sink.Lines.Any(line => line.Contains(marker, StringComparison.Ordinal)), "the abandoned fault to be logged", seconds: 10);

            answered.Should().BeFalse();
            console.ToString().Should().NotContain(marker, "the console is not where a backup's faults go");
        }
        finally
        {
            Console.SetError(before);
        }
    }

    [Fact]
    public async Task AFaultOfALookTheCallerWaitedFor_IsNotLoggedAsAbandoned()
    {
        var sink = new ListSink();
        using var log = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        var seams = new BackupFolderSeams(TimeSpan.FromSeconds(10), BackupVolumes.Read, log);

        var (answered, _) = await seams.Bounded<int>(() => throw new IOException("bk-waited-for"), CancellationToken.None);
        await Task.Delay(200);

        answered.Should().BeFalse();
        sink.Lines.Should().BeEmpty("a failure the caller received is the caller's to report");
    }
}
