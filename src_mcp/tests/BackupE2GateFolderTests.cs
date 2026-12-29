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
}
