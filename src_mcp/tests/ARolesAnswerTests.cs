using System.Text.Json;
using CoaiMcp.Roles;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// v2 E3.S7 t1 — the roles answer: the owner's Claude table, ordered failover lists, bands, Haiku kinds and the work method, with a person's <c>COAI_ROLES_*</c> over them, and no model
/// name for codex or agy that this repository does not already hold.
/// </summary>
public sealed class ARolesAnswerTests
{
    private static readonly string NoCodexRow = """[{"id":"claude","runtime":"claude"}]""";

    private static Func<string, string?> Env(params (string Name, string Value)[] values) =>
        name => values.Where(one => one.Name == name).Select(one => one.Value).FirstOrDefault();

    private static JsonElement Answer(Func<string, string?> env, string client = "claude-code", bool hook = false) =>
        JsonDocument.Parse(RolesAnswer.Json(RolesAnswer.Compute(env, client, "2.1.330", hook))).RootElement.Clone();

    private static string[] Models(JsonElement answer, string role) =>
        [.. answer.GetProperty("roles").GetProperty(role).GetProperty("models").EnumerateArray().Select(one => $"{one.GetProperty("model").GetString()}:{one.GetProperty("vendor").GetString()}")];

    [Fact]
    public void TheImportantRole_FailsOverToCodexOnlyWhenACodexRowIsConfigured()
    {
        Models(Answer(Env()), "important").Should().Equal("fable:claude", "astra:codex");
        Models(Answer(Env(("COAI_VENDORS", """[{"id":"my-codex","runtime":"codex"}]"""))), "important").Should().Equal("fable:claude", "astra:codex");
        Models(Answer(Env(("COAI_VENDORS", NoCodexRow))), "important").Should().Equal("fable:claude");
        Models(Answer(Env(("COAI_VENDORS", """[{"id":"antigravity","runtime":"antigravity"}]"""))), "important").Should().Equal("fable:claude");
    }

    [Fact]
    public void ASetting_ReplacesTheDefaultOfItsKey_AndTheOrderIsKept()
    {
        var answer = Answer(Env(
            (RolesKeys.Models, """{"coder":[{"model":"opus","vendor":"claude"},{"model":"sonnet","vendor":"claude"}]}"""),
            (RolesKeys.Bands, """[{"min":0,"max":5,"model":"sonnet","vendor":"claude"},{"min":6,"max":10,"model":"opus","vendor":"claude"}]"""),
            (RolesKeys.HaikuKinds, """["Translate"," lint "]"""),
            (RolesKeys.WorkMethod, """{"maxEpicsPerEpoch":3,"mvpEpics":{"min":2,"max":2}}""")));

        Models(answer, "coder").Should().Equal("opus:claude", "sonnet:claude");
        Models(answer, "scout").Should().Equal("sonnet:claude", "haiku:claude", "terra:codex"); // a role the setting did not name keeps its default, and its failover (the codex entry comes with the default codex row)
        answer.GetProperty("complexityBands").GetArrayLength().Should().Be(2);
        answer.GetProperty("haikuKinds").EnumerateArray().Select(kind => kind.GetString()).Should().Equal("translate", "lint");
        answer.GetProperty("workMethod").GetProperty("maxEpicsPerEpoch").GetInt32().Should().Be(3);
        answer.GetProperty("workMethod").GetProperty("mvpEpics").GetProperty("min").GetInt32().Should().Be(2);
        answer.GetProperty("workMethod").GetProperty("minConsultsPerEpoch").GetInt32().Should().Be(1, "a work-method number the setting did not name keeps its default");
        answer.GetProperty("unrecognised").GetArrayLength().Should().Be(0);
    }
}
