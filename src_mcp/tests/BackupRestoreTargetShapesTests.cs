using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupByHandKit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// Plan gate finding 1 (D16 of <c>research/PLAN_data_folder_backup.md</c>): the targets a folder picker really returns. A picker returns an EXISTING empty folder, often inside a parent the person
/// may not write to (a drive's root, a mount point). The restore stages INSIDE such a target and moves the entries up, so it never renames or deletes the target itself; it cleans up after a
/// failure; and a target that does not exist yet in a parent that cannot be written fails with a sentence, not an exception.
/// </summary>
public sealed class BackupRestoreTargetShapesTests
{

    private static IEnumerable<string> Leftovers(string folder) => Directory.EnumerateFileSystemEntries(folder, BackupRestoreStaging.Prefix + "*", SearchOption.AllDirectories);

    [Fact]
    public async Task AMoveUpThatFailsHalfWay_PutsNothingInTheTarget()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);
        var moved = 0;

        var result = await Restore(bed, bed.Request(), new BackupRestoreSeams(At: step =>
        {
            if (step.StartsWith("moved:", StringComparison.Ordinal) && ++moved == 2)
            {
                throw new IOException("the drive went away");
            }
        }));

        moved.Should().BeGreaterThanOrEqualTo(2, "the entries are moved one by one and the seam says so");
        result.Ok.Should().BeFalse();
        result.Reason.Should().Be(BackupRestoreFile.WriteFailed);
        Directory.GetFileSystemEntries(bed.Target).Should().BeEmpty("what was moved up is moved out again, and the staging folder is removed");
    }
}
