using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s4 t3 — the resolver's output (spec G): strict JSON, one decision and one reason for each finding, and one named fault for each way it can be wrong. d1: what is valid; d2 (X6): each invalid output is
/// one named fault; d3 (X7): the text of a finding never changes the rule. Pure: no folder, no clock, no process.
/// </summary>
public sealed class AResolverContractTests
{
    private static readonly string[] Ids = ["f1", "f2", "f3"];

    private static JsonObject Valid() => JsonNode.Parse("""
        {"decisions":[
          {"id":"f1","decision":"accept","reason":"the null check is missing at line 12"},
          {"id":"f2","decision":"reject","reason":"the helper is covered by the test in ATests"},
          {"id":"f3","decision":"reject","reason":"a style choice that the project allows"}]}
        """)!.AsObject();

    private static ResolverRead ReadOf(string text, params string[] ids) => ResolverOutput.Read(text, ids.Length == 0 ? Ids : ids);

    private static ResolverRead.Invalid Invalid(string text, params string[] ids) => ReadOf(text, ids).Should().BeOfType<ResolverRead.Invalid>().Subject;

    private static JsonArray Decisions(JsonObject output) => output["decisions"]!.AsArray();

    [Fact]
    public void D1_TheResultOfAJob_WithCoaisOwnWarningsMember_IsRead_ButTheModelsOutputWithOneIsNot()
    {
        const string withWarnings = """{"decisions":[],"warnings":[{"code":"model-mismatch","text":"asked for fable, ran claude-opus-5-5"}]}""";

        ResolverOutput.ReadResult(withWarnings, []).Should().BeOfType<ResolverRead.Valid>("coai adds warnings after the job ended (E4): the run reads the decisions");
        ResolverOutput.Read(withWarnings, []).Should().BeOfType<ResolverRead.Invalid>().Which.Fault.Should().Be(ResolverFaults.UnknownMember, "the model's own output keeps the strict rule: no other member");
        ResolverOutput.ReadResult("""{"decisions":[],"warnings":5}""", []).Should().BeOfType<ResolverRead.Invalid>("only an array of warnings is coai's; anything else is read as it is");
        ResolverOutput.ReadResult("not json", []).Should().BeOfType<ResolverRead.Invalid>();
    }
}
