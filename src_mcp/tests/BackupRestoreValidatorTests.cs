using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S1.T1 of <c>research/PLAN_data_folder_backup.md</c> (D19): the one validator, with table tests, and every reader of a manifest — the restore, the prune, the incremental reference check and
/// <c>--adopt-series</c> — goes through it. The paths and ids of the tables are the hostile ones the restore and the script are shown to refuse (<c>BackupRestoreHostileTests</c>).
/// </summary>
public sealed class BackupRestoreValidatorTests
{
    private static readonly string Id = BackupKit.Id(1);

    private static BackupManifest With(string path, string folder) =>
        new(BackupManifest.CurrentFormat, Id, DateTimeOffset.UnixEpoch, [new BackupManifestEntry(path, 3, new string('a', 64), folder)], [], []);

    [Theory]
    [InlineData("C:x")]
    [InlineData("a\0b")]
    [InlineData("sessions/./a.json")]
    [InlineData("./a.json")]
    [InlineData("\\\\server\\share\\a.json")]
    [InlineData("sessions/a.json/")]
    [InlineData("sessions/a:stream")]
    [InlineData("sessions/..")]
    public void APathTheRestoreWouldEscapeWithIsBadManifest(string path)
    {
        BackupManifestValidator.Check(With(path, Id), Id)!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Theory]
    [InlineData("2026-12-01T10-00-00")]
    [InlineData("2026-12-01T10-00-00Zx")]
    [InlineData("2026-13-01T10-00-00Z")]
    [InlineData(" 2026-12-01T10-00-00Z")]
    [InlineData("2026-12-01T10-00-00Z/data")]
    public void AFolderNameThatIsNotADatedFolderIsBadManifest(string folder)
    {
        BackupManifestValidator.Check(With("sessions/a.json", folder), Id)!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Fact]
    public void EveryReaderOfAManifestGoesThroughTheValidator()
    {
        var parsers = ProductionSources.FilesMentioning("ParseManifest(").Keys.Where(file => !file.EndsWith("BackupStateStore.cs", StringComparison.Ordinal)).Order().ToList();

        parsers.Should().Equal(
            "src_mcp/src/Server/Backup/BackupPrevious.cs",
            "src_mcp/src/Server/Backup/BackupRestorePoints.cs");
        foreach (var file in parsers)
        {
            ProductionSources.CodeOf(file).Should().Contain("BackupManifestValidator.Check(", $"{file} reads a manifest and judges it by the one validator");
        }

        ProductionSources.CodeOf("src_mcp/src/Server/Backup/BackupRetention.cs").Should().Contain("BackupPrevious.ManifestOf(", "the prune reads a point's manifest through the reference check, which is the validator's");
        ProductionSources.CodeOf("src_mcp/src/Server/Backup/BackupSeries.cs").Should().Contain("BackupRestorePoints.", "--adopt-series reads the newest point through the restore points, which are the validator's");
    }

    [Fact]
    public void ARestoreReadsNothingFromTheShareByAPlainOpen()
    {
        foreach (var file in new[] { "BackupRestoreChoice", "BackupRestoreFile", "BackupRestoreFiles", "BackupRestore", "BackupRestorePoints", "BackupShare" })
        {
            var code = ProductionSources.CodeOf($"src_mcp/src/Server/Backup/{file}.cs");

            code.Should().NotContain("File.ReadAllText").And.NotContain("File.OpenRead").And.NotContain("File.Exists", $"{file} reads the share only by the no-follow road (BackupShare, HandleRead.Open)");
        }
    }
}
