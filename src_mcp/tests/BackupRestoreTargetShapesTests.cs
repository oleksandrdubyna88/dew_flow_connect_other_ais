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
    private static void NeedPermissions()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "file modes are a Unix thing; Windows ACLs are not set by a test");
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "a privileged process ignores a read-only folder");
    }

    private static IEnumerable<string> Leftovers(string folder) => Directory.EnumerateFileSystemEntries(folder, BackupRestoreStaging.Prefix + "*", SearchOption.AllDirectories);

    [Fact]
    public async Task AnExistingEmptyFolder_WhatAPickerReturns_IsRestoredInto_AndKeepsItsPlace()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);

        var result = await Restore(bed, bed.Request());

        result.Result.Should().Be(BackupRestoreResult.Restored, result.Sentence);
        File.Exists(Path.Combine(bed.Target, "sessions", "a.json")).Should().BeTrue();
        File.Exists(Path.Combine(bed.Target, "backup", "identity.json")).Should().BeTrue();
        Leftovers(bed.Out).Should().BeEmpty("the staging folder inside the target went with the move");
    }

    [Fact]
    public async Task AnExistingEmptyFolderInAParentThatCannotBeWritten_IsRestoredInto_BecauseTheTargetIsNeverRenamedOrRemoved()
    {
        NeedPermissions();
        using var bed = await Make();
        var parent = Path.Combine(bed.Out, "locked-parent");
        var target = Path.Combine(parent, "picked");
        Directory.CreateDirectory(target);
        ReadOnly(parent);
        try
        {
            var result = await Restore(bed, bed.Request(string.Empty, target));

            result.Result.Should().Be(BackupRestoreResult.Restored, result.Sentence);
            Hashes(target).Should().ContainKey("sessions/a.json");
            Leftovers(parent).Should().BeEmpty();
        }
        finally
        {
            Writable(parent);
        }
    }

    [Fact]
    public async Task AFailedRestoreIntoAnExistingEmptyFolder_LeavesItEmpty_AndASecondTryWorks()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);
        var damaged = Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data", "prompts", "p.md");
        var original = File.ReadAllText(damaged);
        File.WriteAllText(damaged, "DAMAGED");

        var failed = await Restore(bed, bed.Request());

        failed.Ok.Should().BeFalse();
        Directory.GetFileSystemEntries(bed.Target).Should().BeEmpty("the target is as it was: empty, and still there");
        File.WriteAllText(damaged, original);
        (await Restore(bed, bed.Request())).Result.Should().Be(BackupRestoreResult.Restored);
    }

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

    [Fact]
    public async Task ANewTargetInAParentThatCannotBeWritten_IsRefusedWithASentence_AndNothingIsMade()
    {
        NeedPermissions();
        using var bed = await Make();
        var parent = Path.Combine(bed.Out, "locked-parent");
        Directory.CreateDirectory(parent);
        ReadOnly(parent);
        try
        {
            var result = await Restore(bed, bed.Request(string.Empty, Path.Combine(parent, "new")));

            result.Ok.Should().BeFalse();
            result.Sentence.Should().Contain(parent).And.Contain("existing empty folder");
            Directory.GetFileSystemEntries(parent).Should().BeEmpty();
        }
        finally
        {
            Writable(parent);
        }
    }
}
