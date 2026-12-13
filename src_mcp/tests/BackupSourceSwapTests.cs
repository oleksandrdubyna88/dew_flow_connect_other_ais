using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate fix 3 of E1 (<c>research/PLAN_data_folder_backup.md</c>, SECURITY): a file listed in the data folder and swapped for a link to <c>keys/</c> before it is opened must
/// never be followed. The open is by a handle that is shown to be the listed file (<see cref="HandleRead"/>): <c>O_NOFOLLOW</c> on the final component, and the handle's
/// own real path compared with the listed path under the data folder's real path, so a linked FOLDER above the file is refused too. Nothing from <c>keys/</c> may reach
/// the destination or the share. A destination that is a link is replaced, never written through.
/// </summary>
public sealed class BackupSourceSwapTests
{
    private const string Secret = "SECRET-KEY-MATERIAL";

    private static void Skip() => Assert.SkipWhen(OperatingSystem.IsWindows(), "symbolic links need a privilege on Windows; its check is the handle's final path, held by HandleReadTests");

    private static TempDir Data(bool seeded = false)
    {
        var data = TempDir.For("bk-swap-");
        if (seeded)
        {
            BackupKit.Seed(data);
        }

        BackupKit.Put(data, "sessions/a.json", "{\"a\":1}");
        BackupKit.Put(data, "keys/claude/k1", Secret);
        BackupKit.Put(data, "keys/claude/a.json", Secret + "-2");

        return data;
    }

    private static Task<FileCopyOutcome> Copy(string data, string relative, string destination, BackupCopySeams? seams = null) =>
        BackupFileCopy.CopyAsync(Path.Combine(data, relative), destination, false, BackupThrottle.Unlimited, seams ?? new BackupCopySeams(), HandleRead.Trust(data), CancellationToken.None);

    private static void NothingSecretIn(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.ReadAllText(file).Should().NotContain(Secret, $"{file} must hold nothing from keys/");
        }
    }

    [Fact]
    public async Task AFileSwappedForALinkToKeysIsRefused_AndNothingReachesTheDestination()
    {
        Skip();
        using var data = Data();
        using var share = TempDir.For("bk-swap-share-");
        File.Delete(data.At("sessions", "a.json"));
        File.CreateSymbolicLink(data.At("sessions", "a.json"), data.At("keys", "claude", "k1"));

        var outcome = await Copy(data, "sessions/a.json", share.At("a.json"));

        outcome.Should().BeOfType<FileCopyOutcome.Redirected>().Which.Reason.Should().Be("source-redirected");
        File.Exists(share.At("a.json")).Should().BeFalse();
        NothingSecretIn(share);
    }

    [Fact]
    public async Task AFolderSwappedForALinkToKeysIsRefused_AndNothingReachesTheDestination()
    {
        Skip();
        using var data = Data();
        using var share = TempDir.For("bk-swap-share-");
        Directory.Delete(data.At("sessions"), recursive: true);
        Directory.CreateSymbolicLink(data.At("sessions"), data.At("keys", "claude"));

        var outcome = await Copy(data, "sessions/a.json", share.At("a.json"));

        outcome.Should().BeOfType<FileCopyOutcome.Redirected>();
        File.Exists(share.At("a.json")).Should().BeFalse();
        NothingSecretIn(share);
    }

    [Fact]
    public async Task ASwapBetweenTheListAndTheOpenIsRefused()
    {
        Skip();
        using var data = Data();
        using var share = TempDir.For("bk-swap-share-");
        var seams = new BackupCopySeams(BeforeOpen: _ =>
        {
            File.Delete(data.At("sessions", "a.json"));
            File.CreateSymbolicLink(data.At("sessions", "a.json"), data.At("keys", "claude", "k1"));
        });

        var outcome = await Copy(data, "sessions/a.json", share.At("a.json"), seams);

        outcome.Should().BeOfType<FileCopyOutcome.Redirected>();
        NothingSecretIn(share);
    }

    [Fact]
    public async Task ADataFolderThatIsItselfALinkStillCopies_ItsRealPathIsTheRoot()
    {
        Skip();
        using var real = Data();
        using var holder = TempDir.For("bk-swap-link-");
        using var share = TempDir.For("bk-swap-share-");
        var link = holder.At("data-link");
        Directory.CreateSymbolicLink(link, real);

        var outcome = await Copy(link, "sessions/a.json", share.At("a.json"));

        outcome.Should().BeOfType<FileCopyOutcome.Stored>();
        (await File.ReadAllTextAsync(share.At("a.json"))).Should().Be("{\"a\":1}");
    }

    [Fact]
    public async Task ADestinationThatIsALinkIsReplaced_NotWrittenThrough()
    {
        Skip();
        using var data = Data();
        using var share = TempDir.For("bk-swap-share-");
        BackupKit.Put(data, "sessions/b.json", "{\"b\":2}");
        File.CreateSymbolicLink(share.At("a.json"), data.At("sessions", "b.json"));

        var outcome = await Copy(data, "sessions/a.json", share.At("a.json"));

        outcome.Should().BeOfType<FileCopyOutcome.Stored>();
        (await File.ReadAllTextAsync(data.At("sessions", "b.json"))).Should().Be("{\"b\":2}", "the data folder's own file is never overwritten through a link on the share");
        new FileInfo(share.At("a.json")).LinkTarget.Should().BeNull("the destination is a file of its own now");
    }

    [Fact]
    public async Task ARunWhoseFileIsSwappedAfterThePlanFailsWithItsReason_AndPublishesNothing()
    {
        Skip();
        using var data = Data(seeded: true);
        using var share = TempDir.For("bk-swap-share-");
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var seams = new BackupWorkerSeams(
            At: step =>
            {
                if (step == "planned")
                {
                    File.Delete(data.At("sessions", "a.json"));
                    File.CreateSymbolicLink(data.At("sessions", "a.json"), data.At("keys", "claude", "k1"));
                }
            },
            IsCurrent: () => true,
            KnownDead: _ => true);

        var result = await BackupKit.Work(settings, BackupKit.Id(1), seams);

        result.Ok.Should().BeFalse();
        result.Reason.Should().Be("source-redirected");
        BackupKit.Points(settings).Should().BeEmpty();
        NothingSecretIn(share);
    }
}
