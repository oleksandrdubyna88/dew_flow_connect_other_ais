using System.Runtime.CompilerServices;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Code-gate fix 0 of E1 (<c>research/PLAN_data_folder_backup.md</c>): a folder look that was abandoned at its bound and fails later has its fault observed, never left to the finalizer.</summary>
public sealed class BackupFolderSeamsTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<bool> AbandonAFailingLook(string marker, TimeSpan bound, ManualResetEventSlim gate, ManualResetEventSlim thrown)
    {
        var seams = new BackupFolderSeams(bound, BackupVolumes.Read);
        var (answered, _) = await seams.Bounded<int>(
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
            CancellationToken.None);

        return answered;
    }

    [Fact]
    public async Task AFaultOfALookAbandonedAtItsBoundIsObserved_NotLeftUnobserved()
    {
        var marker = "bk-abandoned-" + Guid.NewGuid().ToString("N");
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

            var answered = await AbandonAFailingLook(marker, TimeSpan.FromMilliseconds(100), gate, thrown);
            gate.Set();
            thrown.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue("the abandoned look ended with its fault");
            await Task.Delay(300);
            for (var pass = 0; pass < 3; pass++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                await Task.Delay(50);
            }

            answered.Should().BeFalse("the look did not answer inside its bound");
            unobserved.Should().BeEmpty("the fault of an abandoned look is read, so the finalizer has nothing to report");
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= Handler;
        }
    }
}
