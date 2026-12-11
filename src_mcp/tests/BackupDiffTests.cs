using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>E1.S5.T1 of <c>todo/PLAN_data_folder_backup.md</c> — the manifest difference of D11 as a pure function, as a table.</summary>
public sealed class BackupDiffTests
{
    private static readonly string Old = BackupKit.Id(1);

    private static string H(char c) => new(c, 64);

    private static BackupManifestEntry Entry(string path, char hash, long size = 10, string? @in = null, string? encoding = null, char? plain = null, bool changed = false) =>
        new(path, size, H(hash), @in ?? Old, encoding, plain is { } p ? H(p) : null, plain is null ? null : 100, changed);

    private static BackupLocalFile Local(string path, char hash, long size = 10, bool append = false) => new(path, H(hash), size, append, "/x/" + path, null);

    private static BackupManifest Manifest(params BackupManifestEntry[] files) => new(BackupManifest.CurrentFormat, Old, DateTimeOffset.UnixEpoch, files, [], []);

    private static BackupDiff Diff(BackupManifest? previous, BackupLocalFile[] local, Func<BackupManifestEntry, bool>? inHome = null) =>
        BackupDiffer.Of(previous, local, inHome ?? (_ => true));

    [Fact]
    public void WithNoEarlierRestorePointEverythingIsCopied()
    {
        var diff = Diff(null, [Local("sessions/a.json", 'a'), Local("usage.jsonl", 'b')]);

        diff.ToCopy.Select(file => file.Path).Should().Equal("sessions/a.json", "usage.jsonl");
        diff.Carried.Should().BeEmpty();
    }

    [Fact]
    public void AFileWithTheSamePathAndHashIsCarriedWithItsOldIn()
    {
        var diff = Diff(Manifest(Entry("sessions/a.json", 'a', @in: "2026-11-30T01-00-00Z")), [Local("sessions/a.json", 'a')]);

        diff.ToCopy.Should().BeEmpty();
        diff.Carried.Should().ContainSingle().Which.In.Should().Be("2026-11-30T01-00-00Z");
    }

    [Fact]
    public void AChangedFileIsCopied_AndNamesTheEntryItFallsBackTo()
    {
        var old = Entry("sessions/a.json", 'a');

        var diff = Diff(Manifest(old), [Local("sessions/a.json", 'b')]);

        diff.ToCopy.Select(file => file.Path).Should().Equal("sessions/a.json");
        diff.Carried.Should().BeEmpty();
        diff.Fallbacks["sessions/a.json"].Should().Be(old);
    }

    [Fact]
    public void ASameHashWithAnotherSizeIsNotTheSameFile()
    {
        Diff(Manifest(Entry("sessions/a.json", 'a', size: 10)), [Local("sessions/a.json", 'a', size: 11)]).ToCopy.Should().HaveCount(1);
    }

    [Fact]
    public void ANewFileIsCopied_AndAFileThatIsGoneIsNotInTheResultAtAll()
    {
        var diff = Diff(Manifest(Entry("sessions/gone.json", 'a')), [Local("sessions/new.json", 'b')]);

        diff.ToCopy.Select(file => file.Path).Should().Equal("sessions/new.json");
        diff.Carried.Should().BeEmpty();
        diff.Fallbacks.Should().BeEmpty();
    }

    [Fact]
    public void AnEntryWhoseBytesAreNoLongerInTheHomeIsCopiedAgain()
    {
        var diff = Diff(Manifest(Entry("sessions/a.json", 'a')), [Local("sessions/a.json", 'a')], _ => false);

        diff.ToCopy.Select(file => file.Path).Should().Equal("sessions/a.json");
        diff.Carried.Should().BeEmpty();
        diff.Fallbacks.Should().BeEmpty("there is nothing in the home to fall back to");
    }

    [Fact]
    public void AFileThatWasReadWhileItGrewIsNeverCarried()
    {
        var diff = Diff(Manifest(Entry("usage.jsonl", 'a', changed: true)), [Local("usage.jsonl", 'a', append: true)]);

        diff.ToCopy.Should().HaveCount(1);
        diff.Carried.Should().BeEmpty();
    }

    [Fact]
    public void AFileThatCouldNotBeHashedIsCopied()
    {
        var diff = Diff(Manifest(Entry("sessions/a.json", 'a')), [new BackupLocalFile("sessions/a.json", string.Empty, 10, false, "/x", null)]);

        diff.ToCopy.Should().HaveCount(1);
    }

    [Theory]
    [InlineData('p', "gzip", 'p', "gzip", true)]
    [InlineData('p', "gzip", 'q', "gzip", false)]
    [InlineData('p', "gzip", 'p', null, false)]
    [InlineData('p', null, 'p', null, true)]
    public void TheDatabaseIsCarriedOnlyWhenItsPlainHashAndEncodingAreBothEqual(char oldPlain, string? oldEncoding, char newPlain, string? newEncoding, bool carried)
    {
        var old = oldEncoding is null ? Entry("coai.db", oldPlain) : Entry("coai.db", 'z', encoding: oldEncoding, plain: oldPlain);
        var packed = new BackupPackedDatabase("/stage/coai.db", newEncoding, H(newPlain), 100);
        var local = new BackupLocalFile("coai.db", H(newPlain), 100, false, "/stage/coai.db", packed);

        var diff = Diff(Manifest(old), [local]);

        diff.Carried.Count.Should().Be(carried ? 1 : 0);
        diff.ToCopy.Count.Should().Be(carried ? 0 : 1);
    }

    [Fact]
    public void TheHomeIsAskedOnlyAboutTheEntriesTheRunMightCarry()
    {
        var asked = new List<string>();

        Diff(Manifest(Entry("a", 'a'), Entry("b", 'b'), Entry("c", 'c')), [Local("a", 'a'), Local("b", 'x')], entry => { asked.Add(entry.Path); return true; });

        asked.Should().BeEquivalentTo("a", "b");
    }

    [Fact]
    public void TheOrderOfTheFilesIsKept()
    {
        var diff = Diff(null, [Local("z", 'a'), Local("a", 'b'), Local("m", 'c')]);

        diff.ToCopy.Select(file => file.Path).Should().Equal("z", "a", "m");
    }
}
