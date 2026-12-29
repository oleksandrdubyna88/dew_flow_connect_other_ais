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
}
