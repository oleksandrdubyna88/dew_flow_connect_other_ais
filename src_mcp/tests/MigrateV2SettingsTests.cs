using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Server.Migrations;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The settings half of the v2 migration (E1.S4, scenario 16): keys v2 does not read leave <c>settings.json</c> for <c>settings.v1-removed.json</c> — under the
/// extension's own <c>settings.lock</c> — and every other key stays exactly as it was.
/// </summary>
public sealed class MigrateV2SettingsTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-migrate-v2-");

    private string Data => _dir.Path;

    private string Settings => Path.Combine(Data, "settings.json");

    private string Removed => Path.Combine(Data, "settings.v1-removed.json");

    private string Lock => Path.Combine(Data, "settings.lock");

    public void Dispose() => _dir.Dispose();

    private static JsonObject Read(string file) => JsonNode.Parse(File.ReadAllText(file))!.AsObject();

    // ---------- the lock ----------

    [Fact]
    public void S16_WhileAnotherWindowHoldsTheSettingsLock_TheKeysAreDeferred_AndTheNextRunMovesThem()
    {
        File.WriteAllText(Settings, """{"COAI_ON_EXHAUSTED": "human", "COAI_MAX_ROUNDS": 3}""");
        var original = File.ReadAllBytes(Settings);
        File.WriteAllText(Lock, "4242:1:the-other-window");

        var report = MigrateV2Data.Apply(Data);

        report.Status.Should().Be("partial");
        report.Counts.Deferred.Should().Be(1);
        File.ReadAllBytes(Settings).Should().Equal(original, "the window that holds the lock is writing this file");
        File.Exists(Removed).Should().BeFalse();
        File.ReadAllText(Lock).Should().Be("4242:1:the-other-window", "somebody else's lock is not ours to delete");
        File.Exists(MigrationV2.MarkerFile(Data)).Should().BeFalse("deferred work keeps the marker away");

        File.Delete(Lock);
        var next = MigrateV2Data.Apply(Data);

        next.Status.Should().Be("done");
        next.Counts.SettingsRemoved.Should().Be(1);
        Read(Settings).Select(m => m.Key).Should().Equal("COAI_MAX_ROUNDS");
        File.Exists(Lock).Should().BeFalse("the migration releases the lock it took");
    }
}
