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
}
