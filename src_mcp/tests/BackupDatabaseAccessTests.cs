using System.Runtime.Versioning;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate fix 5 of E1 (<c>research/PLAN_data_folder_backup.md</c>): a database that is missing is no failure and a run goes on with the files alone, but a database that
/// cannot be LOOKED AT or opened (a folder that may not be searched, a file that may not be read) is a named snapshot error, never "missing".
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class BackupDatabaseAccessTests
{
    private static void Skip() => Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "permission bits are not enforced against this account");

    [Fact]
    public async Task AnUnreadableDatabaseFailsTheRunWithTheSnapshotWord()
    {
        Skip();
        using var data = TempDir.For("bk-dbx-");
        using var share = TempDir.For("bk-dbx-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        File.SetUnixFileMode(data.At("coai.db"), UnixFileMode.None);
        try
        {
            var result = await BackupKit.Work(settings, BackupKit.Id(1));

            result.Ok.Should().BeFalse();
            result.Reason.Should().Be(BackupDatabasePack.SnapshotFailed);
            BackupKit.Points(settings).Should().BeEmpty("a run without its database is not a restore point");
        }
        finally
        {
            File.SetUnixFileMode(data.At("coai.db"), UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }
}
