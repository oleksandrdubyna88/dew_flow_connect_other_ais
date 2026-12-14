using System.Security.Cryptography;
using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>What the restore tests of E3 share: a home with restore points made by the real worker, a restore into a folder beside it, and the one way a hostile manifest is planted.</summary>
internal static class BackupRestoreKit
{
    internal sealed record Bed(TempDir Data, TempDir Share, TempDir Out, BackupSettings Settings) : IDisposable
    {
        public string Target => Path.Combine(Out, "restored");

        public BackupRestoreRequest Request(string id = "", string? to = null, bool verifyOnly = false) =>
            new(Settings.Home, id, verifyOnly ? string.Empty : to ?? Target, Data, verifyOnly);

        public void Dispose()
        {
            Data.Dispose();
            Share.Dispose();
            Out.Dispose();
        }
    }

    /// <summary>A home with <paramref name="points"/> restore points, the first made at <c>Id(1)</c>; <paramref name="between"/> changes the data folder before each later one.</summary>
    internal static async Task<Bed> Make(int points = 1, bool compressible = true, Action<TempDir, int>? between = null)
    {
        var data = TempDir.For("bk-rst-");
        var share = TempDir.For("bk-rshare-");
        var output = TempDir.For("bk-rout-");
        BackupKit.Seed(data, compressible);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        for (var minute = 1; minute <= points; minute++)
        {
            between?.Invoke(data, minute);
            (await BackupKit.Work(settings, BackupKit.Id(minute))).Ok.Should().BeTrue("the home is made by the real worker");
        }

        return new Bed(data, share, output, settings);
    }

    internal static Task<BackupRestoreResult> Restore(Bed bed, BackupRestoreRequest request, BackupRestoreSeams? seams = null) =>
        BackupRestore.RunAsync(request, TimeProvider.System, seams, CancellationToken.None);

    /// <summary>Every file below <paramref name="root"/> (relative, <c>/</c>) with its SHA-256.</summary>
    internal static SortedDictionary<string, string> Hashes(string root) =>
        new(Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .ToDictionary(file => Path.GetRelativePath(root, file).Replace('\\', '/'), file => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)))), StringComparer.Ordinal);

    /// <summary>Writes <paramref name="mutate"/>'s manifest over the manifest of restore point <paramref name="id"/> and a <c>complete.json</c> that hashes it, so the folder is still "complete".</summary>
    internal static void Plant(Bed bed, string id, Func<BackupManifest, BackupManifest> mutate, BackupRestorePoint? from = null)
    {
        var folder = BackupKit.DatedFolder(bed.Settings, id);
        var original = from ?? BackupKit.PointOf(bed.Settings, id);
        var manifest = mutate(original.Manifest);
        var text = BackupStateStore.ManifestText(manifest);
        File.WriteAllText(Path.Combine(folder, BackupRestorePoints.ManifestFile), text);
        var complete = original.Complete with { ManifestSha256 = BackupRestorePoints.HashOf(text) };
        File.WriteAllText(Path.Combine(folder, BackupRestorePoints.CompleteFile), JsonSerializer.Serialize(complete, ServerJsonContext.Default.BackupComplete));
    }
}
