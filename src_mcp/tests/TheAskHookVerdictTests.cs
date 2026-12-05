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

    private static AskHookCall Multi() => AskHookFixtures.AcceptedMulti(AskHookFixtures.Call(
        AskHookFixtures.SessionId, string.Empty,
        AskHookFixtures.Question("Which of these should be done?", true, "Tests", "d", "Docs", "d")));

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
    public void WithOneRow_ThatRowDecides()
    {
        var verdict = Decide(One, Row("a", Answer((1, ["Red"]))));

        verdict.Should().BeOfType<AskHookVerdictResult.Settled>().Which.Choices.Should().ContainSingle()
            .Which.Labels.Should().Equal("Red");
    }

    [Fact]
    public void WithTwoRows_BothMustAgree()
    {
        Decide(One, Row("a", Answer((1, ["Red"]))), Row("b", Answer((1, ["Red"])))).Should().BeOfType<AskHookVerdictResult.Settled>();
        Decide(One, Row("a", Answer((1, ["Red"]))), Row("b", Answer((1, ["Blue"])))).Should().BeOfType<AskHookVerdictResult.NotSettled>();
    }

    [Fact]
    public void AFailedRowCountsAsLaunched_SoOneValidAnswerOfThreeIsNoAnswer()
    {
        var verdict = Decide(One, Row("a", Answer((1, ["Red"]))), Row("b", string.Empty), Row("c", "I think Red."));

        var unsettled = verdict.Should().BeOfType<AskHookVerdictResult.NotSettled>().Subject;
        unsettled.Launched.Should().Be(3);
        unsettled.Valid.Should().Be(1);
    }

    [Fact]
    public void AnAbstainingRow_IsAnInvalidRow_SoTwoAbstainingAndOneValidOfThreeIsNoAnswer()
    {
        // The prompt (ask-hook.md) lets a consultant abstain with {"answers":[]}: no entry for the question, so the row is invalid and counts against the majority.
        var verdict = Decide(One, Row("a", "{\"answers\":[]}"), Row("b", "{\"answers\":[]}"), Row("c", Answer((1, ["Red"]))));

        var unsettled = verdict.Should().BeOfType<AskHookVerdictResult.NotSettled>().Subject;
        unsettled.Launched.Should().Be(3);
        unsettled.Valid.Should().Be(1);
    }

    [Fact]
    public void TwoValidAnswersOfThree_AreAMajority()
    {
        var verdict = Decide(One, Row("a", Answer((1, ["Blue"]))), Row("b", Answer((1, ["Blue"]))), Row("c", Answer((1, ["Red"]))));

        var settled = verdict.Should().BeOfType<AskHookVerdictResult.Settled>().Subject;
        settled.Choices[0].Labels.Should().Equal("Blue");
        settled.Choices[0].AgreeingRows.Should().BeEquivalentTo(["a", "b"]);
    }

    [Fact]
    public void ExactlyHalf_IsNotAMajority()
    {
        Decide(One, Row("a", Answer((1, ["Red"]))), Row("b", Answer((1, ["Red"]))), Row("c", Answer((1, ["Blue"]))), Row("d", Answer((1, ["Blue"]))))
            .Should().BeOfType<AskHookVerdictResult.NotSettled>("two of four is not more than half");
    }

    [Fact]
    public void NoRowAtAll_IsNotSettled()
    {
        Decide(One).Should().BeOfType<AskHookVerdictResult.NotSettled>();
    }

    [Fact]
    public void AllOrNone_OneQuestionWithoutAMajorityMakesNothing_NeverAPartialMap()
    {
        var verdict = Decide(Two,
            Row("a", Answer((1, ["Red"]), (2, ["Cat"]))),
            Row("b", Answer((1, ["Red"]), (2, ["Dog"]))));

        verdict.Should().BeOfType<AskHookVerdictResult.NotSettled>().Which.Question.Should().Be(2);
    }

    [Fact]
    public void TwoQuestions_BothSettled_AreBothInTheMap_InQuestionOrder()
    {
        var verdict = Decide(Two, Row("a", Answer((2, ["Dog"]), (1, ["Blue"]))));

        var choices = verdict.Should().BeOfType<AskHookVerdictResult.Settled>().Subject.Choices;
        choices.Select(c => c.Question).Should().Equal(AskHookFixtures.ColorQuestion, AskHookFixtures.AnimalQuestion);
        choices.Select(c => c.Labels.Single()).Should().Equal("Blue", "Dog");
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
    public void ARowThatMissesAQuestion_IsInvalidWhole_EvenWhenTheOtherQuestionIsRight()
    {
        Decide(Two, Row("a", Answer((1, ["Red"])))).Should().BeOfType<AskHookVerdictResult.NotSettled>().Which.Valid.Should().Be(0);
    }

    [Fact]
    public void AnExtraAnswerForAQuestionThatDoesNotExist_MakesTheRowInvalid()
    {
        Decide(One, Row("a", Answer((1, ["Red"]), (2, ["Cat"])))).Should().BeOfType<AskHookVerdictResult.NotSettled>().Which.Valid.Should().Be(0);
    }

    [Fact]
    public void AnObjectInOneCodeFence_IsRead_AsModelsAddOne()
    {
        var text = "```json\n" + Answer((1, ["Red"])) + "\n```";

        Decide(One, Row("a", text)).Should().BeOfType<AskHookVerdictResult.Settled>();
    }

    [Fact]
    public void ForMultiSelect_OneOrMoreLabelsAreAllowed_AndTheSetIsCompared_NotTheOrder()
    {
        var verdict = Decide(Multi(),
            Row("a", Answer((1, ["Docs", "Tests"]))),
            Row("b", Answer((1, ["Tests", "Docs"]))));

        var choice = verdict.Should().BeOfType<AskHookVerdictResult.Settled>().Subject.Choices.Single();
        choice.Labels.Should().Equal(["Tests", "Docs"], "labels come out in the order the options were offered");
    }

    [Fact]
    public void ForMultiSelect_AnEmptySet_OrARepeatedLabel_IsInvalid()
    {
        Decide(Multi(), Row("a", Answer((1, [])))).Should().BeOfType<AskHookVerdictResult.NotSettled>();
        Decide(Multi(), Row("a", Answer((1, ["Docs", "Docs"])))).Should().BeOfType<AskHookVerdictResult.NotSettled>();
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

    [Fact]
    public void TheOutput_JoinsTheLabelsOfAMultiSelectQuestion_WithTheNamedSeparator()
    {
        var call = Multi();
        var settled = (AskHookVerdictResult.Settled)Decide(call, Row("a", Answer((1, ["Tests", "Docs"]))));

        var answers = JsonNode.Parse(AskHookVerdict.Output(call, settled.Choices, AskHookFixtures.MeasuredSeparator))!["hookSpecificOutput"]!["updatedInput"]!["answers"]!.AsObject();

        answers["Which of these should be done?"]!.GetValue<string>().Should().Be("Tests" + AskHookFixtures.MeasuredSeparator + "Docs");
    }

    [Fact]
    public void TheOutput_ReplacesAnAnswersMemberTheInputAlreadyHad_AndKeepsTheOtherMembers()
    {
        var payload = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.ToolInput(payload)["answers"] = new JsonObject { ["old"] = "x" };
        AskHookFixtures.ToolInput(payload)["metadata"] = new JsonObject { ["source"] = "example" };
        var call = AskHookFixtures.Accepted(payload);
        var settled = (AskHookVerdictResult.Settled)Decide(call, Row("a", Answer((1, ["Red"]))));

        var updated = JsonNode.Parse(AskHookVerdict.Output(call, settled.Choices))!["hookSpecificOutput"]!["updatedInput"]!.AsObject();

        updated["answers"]!.AsObject().Select(p => p.Key).Should().Equal(AskHookFixtures.ColorQuestion);
        updated["metadata"]!["source"]!.GetValue<string>().Should().Be("example");
    }

    [Fact]
    public void ATextOfARowThatIsNotALabel_NeverReachesTheOutput()
    {
        var settled = (AskHookVerdictResult.Settled)Decide(One, Row("a", Answer((1, ["Red"]))));
        settled.Choices[0].Why.Should().Be("because");

        var output = AskHookVerdict.Output(One, settled.Choices);

        output.Should().NotContain("because", "the why of a row goes to the notice, not to Claude");
    }

    [Fact]
    public void ARowWithABrokenEscapeInItsReason_IsOneInvalidRow_AndNeverStopsTheOthers()
    {
        var broken = "{\"answers\":[{\"index\":1,\"labels\":[\"Red\"],\"why\":\"x \\ud800 y\"}]}";

        var verdict = Decide(One, Row("a", Answer((1, ["Red"]))), Row("b", Answer((1, ["Red"]))), Row("c", broken));

        verdict.Should().BeOfType<AskHookVerdictResult.Settled>("two of three launched rows agree; the third is one row that answered badly");
        Decide(One, Row("a", broken)).Should().BeOfType<AskHookVerdictResult.NotSettled>().Which.Valid.Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public void RefusedRowsAreInTheCount_SoTwoRefusedAndOneValidIsNoAnswer()
    {
        var verdict = Decide(One, Row("web-a", string.Empty), Row("web-b", string.Empty), Row("none-c", Answer((1, ["Red"]))));

        var unsettled = verdict.Should().BeOfType<AskHookVerdictResult.NotSettled>().Subject;
        unsettled.Launched.Should().Be(3);
        unsettled.Valid.Should().Be(1);
    }

    [Fact]
    public void TheOutputOfAMultiSelectQuestion_NeverGuessesAFormat_WhenItIsNotMeasured()
    {
        var call = Multi();
        var settled = (AskHookVerdictResult.Settled)Decide(call, Row("a", Answer((1, ["Tests", "Docs"]))));

        var print = () => AskHookVerdict.Output(call, settled.Choices, null);

        print.Should().Throw<InvalidOperationException>();
    }
}
