using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The verdict of the rows (epoch 4 E1 s3 t3): a strict parse of each row, a strict majority of the LAUNCHED rows for each question, all questions or none, and
/// the one JSON object.
/// </summary>
public sealed class TheAskHookVerdictTests
{
    private static readonly AskHookCall One = AskHookFixtures.Accepted(AskHookFixtures.OneQuestionCall());

    private static readonly AskHookCall Two = AskHookFixtures.Accepted(AskHookFixtures.TwoQuestionCall());

    private static string Answer(params (int Index, string[] Labels)[] entries) =>
        new JsonObject
        {
            ["answers"] = new JsonArray([.. entries.Select(e => (JsonNode)new JsonObject
            {
                ["index"] = e.Index,
                ["labels"] = new JsonArray([.. e.Labels.Select(l => (JsonNode)JsonValue.Create(l)!)]),
                ["why"] = "because",
            })]),
        }.ToJsonString();

    private static AskHookRowAnswer Row(string id, string text) => new(id, "model-" + id, text);

    private static AskHookVerdictResult Decide(AskHookCall call, params AskHookRowAnswer[] rows) => AskHookVerdict.Decide(call, rows);

    [Fact]
    public void AFailedRowCountsAsLaunched_SoOneValidAnswerOfThreeIsNoAnswer()
    {
        var verdict = Decide(One, Row("a", Answer((1, ["Red"]))), Row("b", string.Empty), Row("c", "I think Red."));

        var unsettled = verdict.Should().BeOfType<AskHookVerdictResult.NotSettled>().Subject;
        unsettled.Launched.Should().Be(3);
        unsettled.Valid.Should().Be(1);
    }

    [Fact]
    public void ExactlyHalf_IsNotAMajority()
    {
        Decide(One, Row("a", Answer((1, ["Red"]))), Row("b", Answer((1, ["Red"]))), Row("c", Answer((1, ["Blue"]))), Row("d", Answer((1, ["Blue"]))))
            .Should().BeOfType<AskHookVerdictResult.NotSettled>("two of four is not more than half");
    }

    [Fact]
    public void AllOrNone_OneQuestionWithoutAMajorityMakesNothing_NeverAPartialMap()
    {
        var verdict = Decide(Two,
            Row("a", Answer((1, ["Red"]), (2, ["Cat"]))),
            Row("b", Answer((1, ["Red"]), (2, ["Dog"]))));

        verdict.Should().BeOfType<AskHookVerdictResult.NotSettled>().Which.Question.Should().Be(2);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"answers\":{}}")]
    [InlineData("{\"answers\":[]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":[\"Purple\"]}]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":[\"red\"]}]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":[]}]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":[\"Red\",\"Blue\"]}]}")]
    [InlineData("{\"answers\":[{\"index\":2,\"labels\":[\"Red\"]}]}")]
    [InlineData("{\"answers\":[{\"index\":0,\"labels\":[\"Red\"]}]}")]
    [InlineData("{\"answers\":[{\"index\":\"1\",\"labels\":[\"Red\"]}]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":\"Red\"}]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":[5]}]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":[\"Red\"]},{\"index\":1,\"labels\":[\"Red\"]}]}")]
    [InlineData("Sure: {\"answers\":[{\"index\":1,\"labels\":[\"Red\"]}]}")]
    [InlineData("{\"answers\":[{\"index\":1,\"labels\":[\"Red\"]}]} done")]
    public void ARowThatBreaksTheContract_IsNotAValidAnswer(string text)
    {
        var verdict = Decide(One, Row("a", text));

        verdict.Should().BeOfType<AskHookVerdictResult.NotSettled>().Which.Valid.Should().Be(0, text);
    }

    [Fact]
    public void TheOutput_IsOneObject_OfTheSpikeShape_WithTheAnswersKeyedByTheQuestionText()
    {
        var settled = (AskHookVerdictResult.Settled)Decide(Two, Row("a", Answer((1, ["Blue"]), (2, ["Cat"]))));

        var output = JsonNode.Parse(AskHookVerdict.Output(Two, settled.Choices))!.AsObject();

        output.Select(p => p.Key).Should().Equal("hookSpecificOutput");
        var specific = output["hookSpecificOutput"]!.AsObject();
        specific["hookEventName"]!.GetValue<string>().Should().Be("PreToolUse");
        specific["permissionDecision"]!.GetValue<string>().Should().Be("allow");
        var updated = specific["updatedInput"]!.AsObject();
        updated["questions"]!.ToJsonString().Should().Be(JsonNode.Parse(Two.ToolInputJson)!["questions"]!.ToJsonString(), "the questions are returned as received");
        var answers = updated["answers"]!.AsObject();
        answers[AskHookFixtures.ColorQuestion]!.GetValue<string>().Should().Be("Blue");
        answers[AskHookFixtures.AnimalQuestion]!.GetValue<string>().Should().Be("Cat");
        answers.Count.Should().Be(2);
    }
}
