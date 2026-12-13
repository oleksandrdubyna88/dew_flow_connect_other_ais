using System.IO.Compression;
using System.Security.Cryptography;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S5.T4 and T5 of <c>research/PLAN_data_folder_backup.md</c> — runs after runs against a changing data folder: eight runs give seven restore points that each restore
/// exactly; thirty runs with files added, changed and deleted keep, after every prune, exactly the bytes the kept manifests name and no folder nobody refers to.
/// </summary>
public sealed class BackupRetentionScenarioTests
{
    private sealed record Bed(TempDir Data, TempDir Share, BackupSettings Settings) : IDisposable
    {
        public void Dispose()
        {
            Data.Dispose();
            Share.Dispose();
        }
    }

    private static async Task<Bed> Make()
    {
        var data = TempDir.For("bk-scn-");
        var share = TempDir.For("bk-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);

        return new Bed(data, share, settings);
    }

    /// <summary>What a restore of the point would put back, by path: each entry read from the folder that holds its bytes, both hashes checked.</summary>
    private static Dictionary<string, byte[]> Restored(BackupSettings settings, BackupRestorePoint point)
    {
        Dictionary<string, byte[]> files = [];
        foreach (var entry in point.Manifest.Files)
        {
            var bytes = File.ReadAllBytes(Path.Combine(settings.Home, entry.In, "data", entry.StoredPath.Replace('/', Path.DirectorySeparatorChar)));
            Hex(bytes).Should().Be(entry.Sha256, $"{entry.Path} as stored in {entry.In}");
            if (entry.Encoding == BackupManifestEntry.Gzip)
            {
                using var plain = new MemoryStream();
                using (var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
                {
                    gzip.CopyTo(plain);
                }

                bytes = plain.ToArray();
                Hex(bytes).Should().Be(entry.PlainSha256, $"{entry.Path} unpacked");
            }

            files[entry.Path] = bytes;
        }

        return files;
    }

    private static string Hex(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>The files of the set as they are on disk now, by path (the database is checked by its header only).</summary>
    private static Dictionary<string, byte[]> Expected(string data) =>
        BackupFileLister.List(data).Files.ToDictionary(file => file.Path, file => File.ReadAllBytes(Path.Combine(data, file.Path.Replace('/', Path.DirectorySeparatorChar))));

    private static void ShouldRestoreExactly(Dictionary<string, byte[]> restored, Dictionary<string, byte[]> expected, string id)
    {
        restored.Keys.Where(path => path != "coai.db").Order(StringComparer.Ordinal).Should().Equal(expected.Keys.Order(StringComparer.Ordinal), $"the file list of {id}");
        foreach (var (path, bytes) in expected)
        {
            restored[path].Should().Equal(bytes, $"{path} of {id}");
        }

        restored["coai.db"].Take(15).Should().Equal("SQLite format 3"u8.ToArray(), $"the database of {id}");
    }

    [Fact]
    public async Task EightRunsWithChangesGiveSevenRestorePoints_AndEachRestoresExactly()
    {
        using var bed = await Make();
        Dictionary<string, Dictionary<string, byte[]>> expected = [];
        for (var run = 1; run <= 8; run++)
        {
            BackupKit.Put(bed.Data, $"sessions/s{run}.json", $"{{\"run\":{run}}}");
            BackupKit.Put(bed.Data, "sessions/a.json", $"{{\"changed\":{run}}}");
            File.AppendAllText(Path.Combine(bed.Data, "usage.jsonl"), $"{{\"u\":{run}}}\n");
            if (run == 4)
            {
                File.Delete(Path.Combine(bed.Data, "sessions", "b.json"));
            }

            (await BackupKit.Work(bed.Settings, BackupKit.Id(run))).Ok.Should().BeTrue();
            expected[BackupKit.Id(run)] = Expected(bed.Data);
        }

        var points = BackupKit.Points(bed.Settings);
        points.Should().Equal(Enumerable.Range(2, 7).Reverse().Select(BackupKit.Id));
        foreach (var id in points)
        {
            ShouldRestoreExactly(Restored(bed.Settings, BackupKit.PointOf(bed.Settings, id)), expected[id], id);
        }
    }

    [Fact]
    public async Task ThirtyRunsOfAddsChangesAndDeletes_KeepExactlyTheBytesTheKeptManifestsName()
    {
        using var bed = await Make();
        var random = new Random(20261211);
        Dictionary<string, Dictionary<string, byte[]>> expected = [];
        for (var run = 1; run <= 30; run++)
        {
            Mutate(bed.Data, random, run);
            (await BackupKit.Work(bed.Settings, BackupKit.Id(run))).Ok.Should().BeTrue($"run {run}");
            expected[BackupKit.Id(run)] = Expected(bed.Data);

            var kept = BackupKit.Points(bed.Settings);
            kept.Should().Equal(Enumerable.Range(Math.Max(1, run - 6), Math.Min(run, 7)).Reverse().Select(BackupKit.Id), $"after run {run}");
            HomeHoldsExactlyWhatTheKeptManifestsName(bed.Settings, kept);
            foreach (var id in kept)
            {
                ShouldRestoreExactly(Restored(bed.Settings, BackupKit.PointOf(bed.Settings, id)), expected[id], id);
            }
        }
    }

    private static void Mutate(string data, Random random, int run)
    {
        var sessions = Directory.GetFiles(Path.Combine(data, "sessions")).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        switch (random.Next(5))
        {
            case 0:
                BackupKit.Put(data, $"sessions/new{run}.json", $"{{\"new\":{run}}}");
                break;
            case 1 when sessions.Count > 0:
                BackupKit.Put(data, $"sessions/{sessions[random.Next(sessions.Count)]}", $"{{\"changed\":{run}}}");
                break;
            case 2 when sessions.Count > 1:
                File.Delete(Path.Combine(data, "sessions", sessions[random.Next(sessions.Count)]!));
                break;
            case 3:
                File.AppendAllText(Path.Combine(data, "usage.jsonl"), $"{{\"u\":{run}}}\n");
                break;
            default:
                break;
        }
    }

    private static void HomeHoldsExactlyWhatTheKeptManifestsName(BackupSettings settings, IReadOnlyList<string> kept)
    {
        var named = kept.SelectMany(id => BackupKit.PointOf(settings, id).Manifest.Files).Select(entry => $"{entry.In}|{entry.StoredPath}").ToHashSet(StringComparer.Ordinal);
        var onDisk = BackupRestorePoints.Ids(settings.Home).SelectMany(id => DataFilesOf(settings, id)).ToHashSet(StringComparer.Ordinal);

        onDisk.Should().BeEquivalentTo(named, "the home holds exactly the bytes the kept manifests name");
        var referenced = named.Select(pair => pair.Split('|')[0]).ToHashSet(StringComparer.Ordinal);
        foreach (var id in BackupRestorePoints.Ids(settings.Home))
        {
            (kept.Contains(id) || referenced.Contains(id)).Should().BeTrue($"{id} is neither kept nor named by a kept manifest");
            if (!kept.Contains(id))
            {
                File.Exists(Path.Combine(settings.Home, id, "complete.json")).Should().BeFalse($"{id} is no longer a restore point");
            }
        }
    }

    private static IEnumerable<string> DataFilesOf(BackupSettings settings, string id)
    {
        var data = Path.Combine(settings.Home, id, "data");

        return Directory.Exists(data)
            ? Directory.EnumerateFiles(data, "*", SearchOption.AllDirectories).Select(file => $"{id}|{Path.GetRelativePath(data, file).Replace('\\', '/')}")
            : [];
    }
}
