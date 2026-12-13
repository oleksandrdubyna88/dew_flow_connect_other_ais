using System.Runtime.Versioning;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate fixes 7 and 8 of E2 (<c>research/PLAN_data_folder_backup.md</c>): SQLite is bound to the VERIFIED <c>coai.db</c> — a swap to a link to another database is refused
/// <c>source-redirected</c> and nothing from it reaches the staging or the share — and a folder that cannot be looked into is a named failure, not a silent hole.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class BackupE2GateSourceTests
{
    private static void SkipWindows() => Assert.SkipWhen(OperatingSystem.IsWindows(), "symbolic links need a privilege on Windows");

    private static void SkipPrivileged() => Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "permission bits are not enforced against this account");

    private static (string Data, string Elsewhere, string Staging, string Marker) Bed(TempDir data, TempDir other, TempDir staging)
    {
        BackupKit.MakeDatabase(data.At("coai.db"), compressible: true);
        BackupKit.MakeDatabase(other.At("another.db"), compressible: true);
        using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={other.At("another.db")};Pooling=False"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "CREATE TABLE secret_marker (v TEXT); INSERT INTO secret_marker VALUES ('bk-other-database'); PRAGMA user_version = 7";
            command.ExecuteNonQuery();
        }

        return (data, other.At("another.db"), staging.At("s"), "bk-other-database");
    }

    private static void NothingOf(string folder, string marker)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith(".gz", StringComparison.Ordinal)))
        {
            System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(file)).Should().NotContain(marker, $"{file} must hold nothing of the other database");
        }
    }

    [Fact]
    public void ACoaiDbThatIsALinkToAnotherDatabaseIsRefused_AndNothingIsStaged()
    {
        SkipWindows();
        using var data = TempDir.For("bk-link-data-");
        using var other = TempDir.For("bk-link-other-");
        using var staging = TempDir.For("bk-link-stage-");
        var (_, another, stage, marker) = Bed(data, other, staging);
        File.Delete(data.At("coai.db"));
        File.CreateSymbolicLink(data.At("coai.db"), another);

        var (packed, refusal) = BackupDatabasePack.Pack(data.At("coai.db"), stage);

        packed.Should().BeNull();
        refusal.Should().NotBeNull();
        refusal!.Reason.Should().Be("source-redirected");
        NothingOf(staging, marker);
    }

    [Fact]
    public void ACoaiDbSwappedForALinkAfterItWasCheckedAndBeforeSqliteOpenedIt_IsRefusedToo()
    {
        SkipWindows();
        using var data = TempDir.For("bk-race-data-");
        using var other = TempDir.For("bk-race-other-");
        using var staging = TempDir.For("bk-race-stage-");
        var (_, another, stage, marker) = Bed(data, other, staging);
        var swap = new BackupDatabaseSeams(AfterCheck: () =>
        {
            File.Delete(data.At("coai.db"));
            File.CreateSymbolicLink(data.At("coai.db"), another);
        });

        var (packed, refusal) = BackupDatabasePack.Pack(data.At("coai.db"), stage, seams: swap);

        packed.Should().BeNull("the connection that was opened is not the file that was checked");
        refusal!.Reason.Should().Be("source-redirected");
        NothingOf(staging, marker);
    }

    [Fact]
    public void AnOrdinaryCoaiDbIsStillPacked_BySqliteOnTheVerifiedFile()
    {
        using var data = TempDir.For("bk-plain-data-");
        using var other = TempDir.For("bk-plain-other-");
        using var staging = TempDir.For("bk-plain-stage-");
        var (_, _, stage, _) = Bed(data, other, staging);

        var (packed, refusal) = BackupDatabasePack.Pack(data.At("coai.db"), stage);

        refusal.Should().BeNull();
        packed.Should().NotBeNull();
    }

    // ---------- 8: a folder that cannot be looked into ----------

    [Fact]
    public void AFolderOfTheSetThatCannotBeSearchedIsAProblemOfTheListing_NotASilentHole()
    {
        SkipPrivileged();
        using var data = TempDir.For("bk-hole-");
        BackupKit.Seed(data);
        var locked = data.At("sessions");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            var listing = BackupFileLister.List(data);

            listing.Problem.Should().NotBeNull("an access error is not a missing folder");
            listing.Problem!.Path.Should().Be("sessions");
            listing.Problem.Sentence.Should().Contain("sessions");
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void AFolderThatMayBeReadButNotSearchedIsAProblemToo_NotFilesThatSilentlyVanish()
    {
        SkipPrivileged();
        using var data = TempDir.For("bk-hole2-");
        BackupKit.Seed(data);
        var readOnly = data.At("sessions");
        File.SetUnixFileMode(readOnly, UnixFileMode.UserRead);
        try
        {
            var listing = BackupFileLister.List(data);

            listing.Problem.Should().NotBeNull("the names can be read but no file can be looked at: Exists would have said false for every one");
            listing.Files.Select(file => file.Path).Should().NotContain(path => path.StartsWith("sessions/", StringComparison.Ordinal));
        }
        finally
        {
            File.SetUnixFileMode(readOnly, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void AFolderThatIsNotThereIsNoProblem()
    {
        using var data = TempDir.For("bk-nothole-");
        BackupKit.Put(data, "usage.jsonl", "{}\n");

        var listing = BackupFileLister.List(data);

        listing.Problem.Should().BeNull();
        listing.Files.Select(file => file.Path).Should().Contain("usage.jsonl");
    }

    [Fact]
    public async Task ARunWhoseSourceCannotBeListedFailsWithItsOwnReason_AndLeavesNoRestorePoint()
    {
        SkipPrivileged();
        using var data = TempDir.For("bk-holerun-");
        using var share = TempDir.For("bk-holerun-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var locked = data.At("sessions");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            var result = await BackupKit.Work(settings, BackupKit.Id(5));

            result.Ok.Should().BeFalse();
            result.Reason.Should().Be("source-unreadable");
            result.Sentence.Should().Contain("sessions");
            BackupKit.Points(settings).Should().BeEmpty();
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
