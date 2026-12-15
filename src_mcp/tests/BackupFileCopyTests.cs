using System.Security.Cryptography;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S3.T4 and T5 of <c>research/PLAN_data_folder_backup.md</c> — copy ONE file and prove it (D9): the stamp around the read, the hash, the write, the read-back, the
/// three tries, the append-only exception. The seams stand where a live writer and a bad disk would act. The definition of done is the first test of the damaged copy:
/// no file is counted as stored without an equal read-back hash.
/// </summary>
public sealed class BackupFileCopyTests
{
    private static readonly DateTime Moment = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static byte[] Random(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);

        return bytes;
    }

    private static Task<FileCopyOutcome> Copy(string source, string destination, bool appendOnly = false, BackupCopySeams? seams = null) =>
        BackupFileCopy.CopyAsync(source, destination, appendOnly, BackupThrottle.Unlimited, seams ?? new BackupCopySeams(), RootOf(source), CancellationToken.None);

    /// <summary>The root a source file is expected to be below: its own folder, fixed now.</summary>
    private static ReadRoot RootOf(string source) => HandleRead.Trust(Path.GetDirectoryName(source)!);

    // ---------- a file that holds still ----------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(81920)]
    [InlineData(300_000)]
    public async Task AFileIsCopiedByteForByte_AndItsHashIsTheSha256OfWhatWasRead(int length)
    {
        using var dir = TempDir.For("copy-");
        var bytes = Random(length, length);
        await File.WriteAllBytesAsync(dir.At("source"), bytes);

        var outcome = await Copy(dir.At("source"), dir.At("destination"));

        var stored = outcome.Should().BeOfType<FileCopyOutcome.Stored>().Subject;
        stored.Sha256.Should().Be(Sha(bytes));
        stored.Bytes.Should().Be(length);
        stored.ChangedWhileRead.Should().BeFalse();
        (stored.Reads, stored.Writes).Should().Be((1, 1));
        (await File.ReadAllBytesAsync(dir.At("destination"))).Should().Equal(bytes);
    }

    [Fact]
    public async Task AFileThatIsGone_IsVanished_AndLeavesNothingAtTheDestination()
    {
        using var dir = TempDir.For("copy-");

        var outcome = await Copy(dir.At("not-there"), dir.At("destination"));

        outcome.Should().BeOfType<FileCopyOutcome.Vanished>();
        File.Exists(dir.At("destination")).Should().BeFalse();
    }

    [Fact]
    public async Task AFileThatIsGoneBetweenTheStampAndTheRead_IsVanishedToo()
    {
        using var dir = TempDir.For("copy-");
        await File.WriteAllBytesAsync(dir.At("source"), Random(1000, 1));
        var reads = 0;
        var seams = new BackupCopySeams(AfterRead: path =>
        {
            if (++reads == 1)
            {
                File.Delete(path);
            }
        });

        var outcome = await Copy(dir.At("source"), dir.At("destination"), seams: seams);

        outcome.Should().BeOfType<FileCopyOutcome.Vanished>("the file changed under the read and is gone on the second look");
        File.Exists(dir.At("destination")).Should().BeFalse();
    }

    [Fact]
    public async Task AFileHeldOpenByItsWriter_IsStillRead()
    {
        using var dir = TempDir.For("copy-");
        await using var writer = new FileStream(dir.At("session.json"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        await writer.WriteAsync(Random(5000, 2));
        await writer.FlushAsync();

        var outcome = await Copy(dir.At("session.json"), dir.At("destination"));

        outcome.Should().BeOfType<FileCopyOutcome.Stored>();
    }

    // ---------- E1.S3.T5: the hash failure ----------

    [Fact]
    public async Task ADestinationThatReadsBackDifferent_IsNeverStored_ThreeTriesThenVerifyFailedNamingThePath()
    {
        using var dir = TempDir.For("copy-");
        await File.WriteAllBytesAsync(dir.At("source"), Random(50_000, 3));
        var writes = 0;
        var seams = new BackupCopySeams(AfterWrite: path =>
        {
            writes++;
            var bytes = File.ReadAllBytes(path);
            bytes[1234] ^= 0x01;
            File.WriteAllBytes(path, bytes);
        });

        var outcome = await Copy(dir.At("source"), dir.At("destination"), seams: seams);

        writes.Should().Be(3, "three writes, then the copy is given up");
        var failed = outcome.Should().BeOfType<FileCopyOutcome.VerifyFailed>().Subject;
        failed.Destination.Should().Be(dir.At("destination"));
        failed.Reason.Should().Be("verify-failed");
        failed.Sentence.Should().Contain(dir.At("destination"));
        File.Exists(dir.At("destination")).Should().BeFalse("a file that did not read back equal is not left behind to be mistaken for a copy");
    }

    [Fact]
    public async Task ADestinationThatIsDamagedOnce_IsWrittenAgain_AndTheSecondWriteIsTheOneThatCounts()
    {
        using var dir = TempDir.For("copy-");
        var bytes = Random(50_000, 4);
        await File.WriteAllBytesAsync(dir.At("source"), bytes);
        var writes = 0;
        var seams = new BackupCopySeams(AfterWrite: path =>
        {
            if (++writes == 1)
            {
                var damaged = File.ReadAllBytes(path);
                damaged[0] ^= 0xFF;
                File.WriteAllBytes(path, damaged);
            }
        });

        var outcome = await Copy(dir.At("source"), dir.At("destination"), seams: seams);

        var stored = outcome.Should().BeOfType<FileCopyOutcome.Stored>().Subject;
        stored.Writes.Should().Be(2);
        (await File.ReadAllBytesAsync(dir.At("destination"))).Should().Equal(bytes);
    }

    [Fact]
    public async Task ADestinationThatIsTruncatedAfterItsWrite_IsCaughtToo()
    {
        using var dir = TempDir.For("copy-");
        await File.WriteAllBytesAsync(dir.At("source"), Random(50_000, 5));
        var seams = new BackupCopySeams(AfterWrite: path => File.WriteAllBytes(path, File.ReadAllBytes(path)[..49_999]));

        var outcome = await Copy(dir.At("source"), dir.At("destination"), seams: seams);

        outcome.Should().BeOfType<FileCopyOutcome.VerifyFailed>();
    }

    // ---------- E1.S3.T5: the source does not hold still ----------

    [Fact]
    public async Task ARewriteInPlaceOfTheSameSizeDuringTheRead_IsReadAgain_AndTheNewBytesAreWhatIsStored()
    {
        using var dir = TempDir.For("copy-");
        var path = dir.At("session.json");
        await File.WriteAllTextAsync(path, new string('a', 4000));
        File.SetLastWriteTimeUtc(path, Moment);
        var reads = 0;
        var seams = new BackupCopySeams(AfterRead: _ =>
        {
            if (++reads == 1)
            {
                File.WriteAllText(path, new string('b', 4000));
                File.SetLastWriteTimeUtc(path, Moment.AddSeconds(30));
            }
        });

        var outcome = await Copy(path, dir.At("destination"), seams: seams);

        var stored = outcome.Should().BeOfType<FileCopyOutcome.Stored>().Subject;
        stored.Reads.Should().Be(2, "the stamp after the first read was not the stamp before it, though the size was the same");
        stored.ChangedWhileRead.Should().BeFalse("the second read held still");
        (await File.ReadAllTextAsync(dir.At("destination"))).Should().Be(new string('b', 4000));
        stored.Sha256.Should().Be(Sha(File.ReadAllBytes(path)));
    }

    [Fact]
    public async Task OnLinux_ARewriteOfTheSameSizeThatPutsTheModificationTimeBack_IsReadAgainToo()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "only Linux gives a change time");
        using var dir = TempDir.For("copy-");
        var path = dir.At("session.json");
        await File.WriteAllTextAsync(path, new string('a', 4000));
        File.SetLastWriteTimeUtc(path, Moment);
        var reads = 0;
        var seams = new BackupCopySeams(AfterRead: _ =>
        {
            if (++reads == 1)
            {
                Thread.Sleep(50);
                File.WriteAllText(path, new string('b', 4000));
                File.SetLastWriteTimeUtc(path, Moment);
            }
        });

        var outcome = await Copy(path, dir.At("destination"), seams: seams);

        outcome.Should().BeOfType<FileCopyOutcome.Stored>().Which.Reads.Should().Be(2, "size and modification time are equal; the change time is not");
        (await File.ReadAllTextAsync(dir.At("destination"))).Should().Be(new string('b', 4000));
    }

    [Fact]
    public async Task ALedgerThatGrowsWhileItIsRead_IsReadAgain_AndStoredWholeWhenItSettles()
    {
        using var dir = TempDir.For("copy-");
        var path = dir.At("usage.jsonl");
        await File.WriteAllTextAsync(path, "{\"a\":1}\n");
        var reads = 0;
        var seams = new BackupCopySeams(AfterRead: _ =>
        {
            if (++reads == 1)
            {
                File.AppendAllText(path, "{\"a\":2}\n");
            }
        });

        var outcome = await Copy(path, dir.At("destination"), appendOnly: true, seams: seams);

        var stored = outcome.Should().BeOfType<FileCopyOutcome.Stored>().Subject;
        stored.Reads.Should().Be(2);
        stored.ChangedWhileRead.Should().BeFalse("the second read saw the file still");
        (await File.ReadAllTextAsync(dir.At("destination"))).Should().Be("{\"a\":1}\n{\"a\":2}\n");
    }

    [Fact]
    public async Task ALedgerThatNeverStopsGrowing_IsStoredAsRead_ListedAsChangedWhileRead_AndEndsAtAWholeLinePrefix()
    {
        using var dir = TempDir.For("copy-");
        var path = dir.At("usage.jsonl");
        await File.WriteAllTextAsync(path, "{\"n\":0}\n");
        var line = 0;
        var seams = new BackupCopySeams(AfterRead: _ => File.AppendAllText(path, $"{{\"n\":{++line}}}\n"));

        var outcome = await Copy(path, dir.At("destination"), appendOnly: true, seams: seams);

        var stored = outcome.Should().BeOfType<FileCopyOutcome.Stored>().Subject;
        stored.Reads.Should().Be(BackupFileCopy.MaxReads);
        stored.ChangedWhileRead.Should().BeTrue();
        var kept = await File.ReadAllBytesAsync(dir.At("destination"));
        kept.Should().HaveCount((int)stored.Bytes);
        kept.Should().Equal(File.ReadAllBytes(path)[..kept.Length], "what is stored is the file as it began, never bytes that were not there");
        kept.Length.Should().BeLessThan(File.ReadAllBytes(path).Length);
        kept[^1].Should().Be((byte)'\n', "the stored prefix ends at a whole line, because every append was a whole line");
        stored.Sha256.Should().Be(Sha(kept), "the hash is of what was stored, and the read-back agreed with it");
    }

    [Fact]
    public async Task AFileThatIsNotAppendOnlyAndNeverSettles_IsNotStored_AndNothingIsLeftBehind()
    {
        using var dir = TempDir.For("copy-");
        var path = dir.At("callers.txt");
        await File.WriteAllTextAsync(path, "1\n");
        var round = 0;
        // Each rewrite has a new size: off Linux a stamp is size + modification time, and two same-size writes inside one clock tick look still.
        var seams = new BackupCopySeams(AfterRead: _ => File.WriteAllText(path, new string('7', ++round + 2) + "\n"));

        var outcome = await Copy(path, dir.At("destination"), appendOnly: false, seams: seams);

        outcome.Should().BeEquivalentTo(new FileCopyOutcome.NotStored("never-settled"));
        File.Exists(dir.At("destination")).Should().BeFalse("a file that may be torn is never marked verified");
    }

    // ---------- the speed cap and the stop ----------

    [Fact]
    public async Task TheSpeedCapSlowsTheWriteAndTheReadBack_OnTheRealClock()
    {
        using var dir = TempDir.For("copy-");
        await File.WriteAllBytesAsync(dir.At("source"), Random(100 * 1024, 6));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var outcome = await BackupFileCopy.CopyAsync(dir.At("source"), dir.At("destination"), false, new BackupThrottle(200, TimeProvider.System), new BackupCopySeams(), RootOf(dir.At("source")), CancellationToken.None);

        outcome.Should().BeOfType<FileCopyOutcome.Stored>();
        watch.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(0.9), "100 KB written and 100 KB read back through a 200 KB/s cap is a second");
    }

    [Fact]
    public async Task ACancelledCopyStopsAtTheLeafRead()
    {
        using var dir = TempDir.For("copy-");
        await File.WriteAllBytesAsync(dir.At("source"), Random(10_000, 7));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var copy = async () => await BackupFileCopy.CopyAsync(dir.At("source"), dir.At("destination"), false, BackupThrottle.Unlimited, new BackupCopySeams(), RootOf(dir.At("source")), cts.Token);

        await copy.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ADestinationFolderThatDoesNotExist_IsAFault_NotSomethingThisUnitMakes()
    {
        using var dir = TempDir.For("copy-");
        await File.WriteAllBytesAsync(dir.At("source"), Random(100, 8));

        var copy = async () => await Copy(dir.At("source"), dir.At("no-folder", "destination"));

        await copy.Should().ThrowAsync<DirectoryNotFoundException>("the run makes its own folders; this unit never makes one");
        Directory.Exists(dir.At("no-folder")).Should().BeFalse();
    }
}
