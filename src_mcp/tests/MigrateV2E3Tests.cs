using System.Text.Json.Nodes;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server.Migrations;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What coai v2 E3 adds to the E1 migration: the settings keys the server stopped reading and the ones it renamed (E3.S2, E3.S3 — rows of <see cref="MigrationV2Tables"/>),
/// and the start-up sweep that archives an answered or expired card 30 days old (E1.S4 SPEC risk 7, decided there for E3).
/// </summary>
public sealed class MigrateV2E3Tests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDir _dir = TempDir.For("coai-migrate-v2-e3-");

    private string Data => _dir.Path;

    private string Settings => Path.Combine(Data, "settings.json");

    private string Removed => Path.Combine(Data, "settings.v1-removed.json");

    public void Dispose() => _dir.Dispose();

    private static JsonObject Read(string file) => JsonNode.Parse(File.ReadAllText(file))!.AsObject();

    // ---------- the settings tables ----------

    private const string V1Settings = """
        {
          "COAI_PROVIDERS": "codex,gemini",
          "COAI_AUTONOMOUS": true,
          "COAI_COMMANDS": "[{\"name\":\"x\"}]",
          "COAI_COMMAND_MODELS": "{}",
          "COAI_SPLIT_PLAN": true,
          "COAI_SPLIT_WITH_FABLE": false,
          "COAI_GATE_PER": "task",
          "COAI_STOP_LOCAL_WHEN_QUIET": true,
          "COAI_DEAL_PLAN": true,
          "COAI_DEAL_CODE": true,
          "COAI_ROTATE_PROMPTS": true,
          "COAI_PROMPTS_PER_ROUND": "{\"plan\":2}",
          "COAI_SECURITY_LANE": "on",
          "COAI_QCONSULT_MODE": "free",
          "COAI_QCONSULT_FREE_BATCHES": 3,
          "COAI_CADENCE_MODE": "require",
          "COAI_CADENCE_EVERY": 3,
          "COAI_CADENCE_RISK_THRESHOLD": 6,
          "COAI_CADENCE_RISK_MAX": 2,
          "COAI_CONSULT_ENABLED": "0",
          "COAI_CONSULT_TURNS": 7,
          "COAI_CONSULT_CALLS_PER_SESSION": 12,
          "COAI_CONSULT_IDLE_MINUTES": 20,
          "COAI_QCONSULT_ENABLED": "1",
          "COAI_QCONSULT_ROWS": "[\"codex\"]",
          "COAI_QCONSULT_PROMPTS": "{}",
          "COAI_QCONSULT_ROOTS": "[\"/work\"]",
          "COAI_QCONSULT_ROW_MINUTES": 9,
          "COAI_QCONSULT_QUESTIONS_PER_SESSION": 4,
          "COAI_MAX_ROUNDS": 3
        }
        """;

    private static readonly string[] RemovedByE3 =
    [
        "COAI_AUTONOMOUS", "COAI_COMMANDS", "COAI_COMMAND_MODELS", "COAI_SPLIT_PLAN", "COAI_SPLIT_WITH_FABLE", "COAI_GATE_PER", "COAI_STOP_LOCAL_WHEN_QUIET",
        "COAI_DEAL_PLAN", "COAI_DEAL_CODE", "COAI_ROTATE_PROMPTS", "COAI_PROMPTS_PER_ROUND", "COAI_SECURITY_LANE", "COAI_QCONSULT_MODE", "COAI_QCONSULT_FREE_BATCHES",
        "COAI_CADENCE_MODE", "COAI_CADENCE_EVERY", "COAI_CADENCE_RISK_THRESHOLD", "COAI_CADENCE_RISK_MAX",
    ];

    [Fact]
    public void E3_AV1SettingsFile_MovesTheRemovedKeysAside_AndRenamesTheOthers_ExactlyOnce()
    {
        File.WriteAllText(Settings, V1Settings);

        var first = MigrateV2Data.Apply(Data);

        first.Counts.SettingsRemoved.Should().Be(RemovedByE3.Length);
        first.Counts.SettingsRenamed.Should().Be(10);
        var settings = Read(Settings);
        settings.Select(m => m.Key).Should().Equal(
            "COAI_PROVIDERS", "COAI_CONS_ENABLED", "COAI_CONS_TURNS", "COAI_CONS_CALLS_PER_SESSION", "COAI_CONS_IDLE_MINUTES",
            "COAI_CONSASK_ENABLED", "COAI_CONSASK_ROWS", "COAI_CONSASK_PROMPTS", "COAI_CONSASK_ROOTS", "COAI_CONSASK_ROW_MINUTES", "COAI_CONSASK_QUESTIONS_PER_SESSION",
            "COAI_MAX_ROUNDS");
        settings["COAI_CONS_TURNS"]!.GetValue<int>().Should().Be(7, "a renamed key keeps its value and its kind");
        settings["COAI_CONSASK_ROOTS"]!.GetValue<string>().Should().Be("[\"/work\"]");
        var removed = Read(Removed);
        removed.Select(m => m.Key).Should().BeEquivalentTo(RemovedByE3, "every removed key — and no renamed one — is in the removed file");
        removed["COAI_AUTONOMOUS"]!.GetValue<bool>().Should().BeTrue();
        removed["COAI_CADENCE_EVERY"]!.GetValue<int>().Should().Be(3);
        removed["COAI_GATE_PER"]!.GetValue<string>().Should().Be("task");

        var settingsBytes = File.ReadAllBytes(Settings);
        var removedBytes = File.ReadAllBytes(Removed);
        var second = MigrateV2Data.Apply(Data);

        second.Counts.SettingsRemoved.Should().Be(0, "exactly once: the second run finds nothing to move");
        second.Counts.SettingsRenamed.Should().Be(0);
        File.ReadAllBytes(Settings).Should().Equal(settingsBytes);
        File.ReadAllBytes(Removed).Should().Equal(removedBytes);
    }

    // ---------- the 30-day sweep of answered and expired cards ----------

    private string Cards => Path.Combine(Data, "escalations");

    private string Archive => Path.Combine(Cards, "archive");

    private MigrationV2 At(DateTimeOffset now) => new(Data, _ => { }, MigrateV2Data.Sink(Data), clock: new FixedClock(now));
}
