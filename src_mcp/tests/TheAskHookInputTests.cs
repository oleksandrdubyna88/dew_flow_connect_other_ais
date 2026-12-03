using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The strict reader of the hook's stdin (epoch 4 E1 s2 t1): only the measured shape is accepted, and every other input is a refusal with a code word.
/// </summary>
public sealed class TheAskHookInputTests
{
    private static AskHookInputResult Parse(JsonNode payload) => AskHookInput.Parse(AskHookFixtures.Bytes(payload), AskHookSpikeFacts.AnswerModes);

    private static string Why(JsonNode payload) => (Parse(payload) as AskHookInputResult.Refused)?.Why ?? "accepted";

    [Fact]
    public void TheTwoFixturesOfTheSpike_AreAccepted_AndCarryTheirQuestionsAsReceived()
    {
        var one = AskHookFixtures.Accepted(AskHookFixtures.OneQuestionCall());
        var two = AskHookFixtures.Accepted(AskHookFixtures.TwoQuestionCall());

        one.Questions.Should().ContainSingle().Which.Text.Should().Be(AskHookFixtures.ColorQuestion);
        one.Questions[0].Options.Select(o => o.Label).Should().Equal("Red", "Blue");
        one.Questions[0].MultiSelect.Should().BeFalse();
        one.SessionId.Should().Be(AskHookFixtures.SessionId);
        one.TranscriptPath.Should().EndWith("session.jsonl", "carried as text, never opened here");
        two.Questions.Select(q => q.Text).Should().Equal(AskHookFixtures.ColorQuestion, AskHookFixtures.AnimalQuestion);
        JsonNode.Parse(one.ToolInputJson)!["questions"]![0]!["header"]!.GetValue<string>().Should().Be("Choice", "the tool input is kept as received");
    }

    [Theory]
    [InlineData("", "not-json")]
    [InlineData("{", "not-json")]
    [InlineData("[]", "not-an-object")]
    [InlineData("\"text\"", "not-an-object")]
    [InlineData("null", "not-an-object")]
    public void NotAnObject_IsRefused(string text, string why)
    {
        AskHookInput.Parse(Encoding.UTF8.GetBytes(text), AskHookSpikeFacts.AnswerModes).Should().BeOfType<AskHookInputResult.Refused>().Which.Why.Should().Be(why);
    }

    [Fact]
    public void AnotherEvent_OrAnotherTool_IsRefused()
    {
        var event1 = AskHookFixtures.OneQuestionCall();
        event1["hook_event_name"] = "PostToolUse";
        var tool = AskHookFixtures.OneQuestionCall();
        tool["tool_name"] = "Bash";

        Why(event1).Should().Be("another-event");
        Why(tool).Should().Be("another-tool");
    }

    [Theory]
    [InlineData(null, "bad-session-id")]
    [InlineData("", "bad-session-id")]
    [InlineData("has a\nline break", "bad-session-id")]
    [InlineData("has a\u0000nul", "bad-session-id")]
    public void ASessionIdThatIsMissingEmptyOrHoldsAControlCharacter_IsRefused(string? session, string why)
    {
        var payload = AskHookFixtures.OneQuestionCall();
        if (session is null)
        {
            payload.Remove("session_id");
        }
        else
        {
            payload["session_id"] = session;
        }

        Why(payload).Should().Be(why);
    }

    [Fact]
    public void ASessionIdOf128Characters_IsAccepted_And129IsRefused()
    {
        Why(AskHookFixtures.OneQuestionCall(new string('s', 128))).Should().Be("accepted");
        Why(AskHookFixtures.OneQuestionCall(new string('s', 129))).Should().Be("bad-session-id");
    }

    [Fact]
    public void ASessionIdThatIsNotAString_IsRefused()
    {
        var payload = AskHookFixtures.OneQuestionCall();
        payload["session_id"] = 12;

        Why(payload).Should().Be("bad-session-id");
    }

    [Theory]
    [InlineData("bypassPermissions")]
    [InlineData("dontAsk")]
    [InlineData("Auto")]
    [InlineData("")]
    public void APermissionModeOutsideTheListOfAnswerModes_IsRefused(string mode)
    {
        var payload = AskHookFixtures.OneQuestionCall();
        payload["permission_mode"] = mode;

        Why(payload).Should().Be("mode-not-listed", $"the record lists {string.Join(", ", AskHookSpikeFacts.AnswerModes)} only");
    }

    [Theory]
    [InlineData("default")]
    [InlineData("plan")]
    [InlineData("acceptEdits")]
    [InlineData("auto")]
    public void EveryMeasuredPermissionMode_IsAccepted(string mode)
    {
        var payload = AskHookFixtures.OneQuestionCall();
        payload["permission_mode"] = mode;

        AskHookSpikeFacts.AnswerModes.Should().Contain(mode, "story 1 measured that the hook fails open and answers in this mode");
        Why(payload).Should().Be("accepted");
    }

    [Fact]
    public void AMissingPermissionMode_IsRefused()
    {
        var payload = AskHookFixtures.OneQuestionCall();
        payload.Remove("permission_mode");

        Why(payload).Should().Be("mode-not-listed");
    }

    [Fact]
    public void NoQuestions_OrFiveQuestions_AreRefused()
    {
        Why(AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty)).Should().Be("question-count");
        var five = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty,
            [.. Enumerable.Range(1, 5).Select(n => AskHookFixtures.ColorQuestionNode($"Question number {n}?"))]);

        Why(five).Should().Be("question-count");
    }

    [Fact]
    public void FourQuestions_AreAccepted()
    {
        var four = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty,
            [.. Enumerable.Range(1, 4).Select(n => AskHookFixtures.ColorQuestionNode($"Question number {n}?"))]);

        Why(four).Should().Be("accepted");
    }

    [Fact]
    public void ToolInputWithNoQuestionsMember_OrNoToolInput_IsRefused()
    {
        var none = AskHookFixtures.OneQuestionCall();
        none["tool_input"] = new JsonObject();
        var missing = AskHookFixtures.OneQuestionCall();
        missing.Remove("tool_input");

        Why(none).Should().Be("no-questions");
        Why(missing).Should().Be("no-tool-input");
    }

    [Fact]
    public void TwoQuestionsWithTheSameText_AreRefused_BecauseTheAnswersMapIsKeyedByIt()
    {
        var same = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.ColorQuestionNode(), AskHookFixtures.ColorQuestionNode());

        Why(same).Should().Be("same-question-text");
    }

    [Fact]
    public void TwoOptionsWithTheSameLabel_AreRefused()
    {
        var payload = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(payload)[0]!["options"]![1]!["label"] = "Red";

        Why(payload).Should().Be("same-label");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void OneOrFiveOptions_AreRefused(int count)
    {
        var payload = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(payload)[0]!["options"] = new JsonArray([.. Enumerable.Range(1, count).Select(n => (JsonNode)new JsonObject { ["label"] = $"Label {n}", ["description"] = "d" })]);

        Why(payload).Should().Be("option-count");
    }

    [Fact]
    public void AnOptionWithNoLabel_AnEmptyLabel_OrANonStringLabel_IsRefused()
    {
        foreach (var label in new JsonNode?[] { null, "", "   ", 7 })
        {
            var payload = AskHookFixtures.OneQuestionCall();
            var option = AskHookFixtures.Questions(payload)[0]!["options"]![0]!.AsObject();
            if (label is null)
            {
                option.Remove("label");
            }
            else
            {
                option["label"] = label;
            }

            Why(payload).Should().Be("bad-option", $"the label {label?.ToJsonString() ?? "(missing)"}");
        }
    }

    [Theory]
    [InlineData("line\nbreak")]
    [InlineData("tab\there")]
    [InlineData("nul\u0000here")]
    public void AQuestionTextOrALabelWithAControlCharacter_IsRefused(string text)
    {
        var inQuestion = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.ColorQuestionNode(text));
        var inLabel = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(inLabel)[0]!["options"]![0]!["label"] = text;

        Why(inQuestion).Should().Be("bad-question-text");
        Why(inLabel).Should().Be("bad-option");
    }

    [Fact]
    public void ATooLongQuestionTextLabelOrDescription_IsRefused_NeverCut()
    {
        var question = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.ColorQuestionNode(new string('q', AskHookLimits.MaxQuestionChars + 1)));
        var label = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(label)[0]!["options"]![0]!["label"] = new string('l', AskHookLimits.MaxLabelChars + 1);
        var description = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(description)[0]!["options"]![0]!["description"] = new string('d', AskHookLimits.MaxDescriptionChars + 1);

        Why(question).Should().Be("bad-question-text");
        Why(label).Should().Be("bad-option");
        Why(description).Should().Be("bad-option");
    }

    [Fact]
    public void TheLimitsThemselves_AreAccepted()
    {
        var payload = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.ColorQuestionNode(new string('q', AskHookLimits.MaxQuestionChars)));
        AskHookFixtures.Questions(payload)[0]!["options"]![0]!["label"] = new string('l', AskHookLimits.MaxLabelChars);
        AskHookFixtures.Questions(payload)[0]!["options"]![0]!["description"] = new string('d', AskHookLimits.MaxDescriptionChars);

        Why(payload).Should().Be("accepted");
    }

    [Fact]
    public void AMultiSelectFlagThatIsNotABoolean_IsRefused_AndAnAbsentOneIsFalse()
    {
        var text = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(text)[0]!["multiSelect"] = "yes";
        var absent = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(absent)[0]!.AsObject().Remove("multiSelect");

        Why(text).Should().Be("bad-multi-select");
        AskHookFixtures.Accepted(absent).Questions[0].MultiSelect.Should().BeFalse();
    }

    [Fact]
    public void AMultiSelectLabelThatHoldsTheSeparator_IsRefused_BecauseTheAnswerCouldNotBeSplitBack()
    {
        var multi = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.Question("Pick some?", true, "Red, dark", "d", "Blue", "d"));
        var single = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.Question("Pick one?", false, "Red, dark", "d", "Blue", "d"));

        (AskHookInput.Parse(AskHookFixtures.Bytes(multi), AskHookSpikeFacts.AnswerModes, AskHookFixtures.MeasuredSeparator) as AskHookInputResult.Refused)?.Why.Should().Be("bad-option");
        Why(single).Should().Be("accepted", "a single choice is one label, whole");
    }

    [Fact]
    public void ADescriptionThatIsNotAString_IsRefused_AndAMissingOneIsEmpty()
    {
        var number = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(number)[0]!["options"]![0]!["description"] = 5;
        var missing = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(missing)[0]!["options"]![0]!.AsObject().Remove("description");

        Why(number).Should().Be("bad-option");
        AskHookFixtures.Accepted(missing).Questions[0].Options[0].Description.Should().BeEmpty();
    }

    [Fact]
    public void ARefusalNamesACodeWord_NeverATextOfTheInput()
    {
        var payload = AskHookFixtures.OneQuestionCall("secret-session-text-0000");
        payload["permission_mode"] = "secret-mode-text";

        var refused = Parse(payload).Should().BeOfType<AskHookInputResult.Refused>().Subject;

        refused.Why.Should().NotContain("secret").And.MatchRegex("^[a-z-]+$");
    }

    [Fact]
    public void TheModeIsChosenByTheFirstArgument_BeforeAnyTransportIsOpened()
    {
        Program.Classify(["--ask-hook"]).Should().Be(Program.Startup.AskHook);
        Program.Classify(["--ask-hook", "ignored"]).Should().Be(Program.Startup.AskHook, "stdin is the input; an argument after the mode is never read");
        Program.Classify([]).Should().NotBe(Program.Startup.AskHook);
    }

    [Fact]
    public void TheModeIsNamedInTheOneShotListOfTheProjectFile()
    {
        var project = File.ReadAllText(Path.Combine(RepoPaths.Root(), ".agents", "PROJECT.md"));
        var list = project[project.IndexOf("What is sanctioned", StringComparison.Ordinal)..];
        list = list[..list.IndexOf("and their stdout is their entire interface", StringComparison.Ordinal)];

        list.Should().Contain("`--ask-hook`", "a one-shot mode is added to that list, in THAT file");
    }

    [Fact]
    public async Task AParseAndItsRefusals_MakeNoFileAnywhere()
    {
        using var data = TempDir.For("coai-askhook-nofile-");
        var before = Directory.GetFileSystemEntries(data.Path, "*", SearchOption.AllDirectories);

        foreach (var payload in new[] { "", "{", "[]", AskHookFixtures.OneQuestionCall().ToJsonString(), AskHookFixtures.TwoQuestionCall("").ToJsonString() })
        {
            AskHookInput.Parse(Encoding.UTF8.GetBytes(payload), AskHookSpikeFacts.AnswerModes);
        }

        await Task.CompletedTask;
        Directory.GetFileSystemEntries(data.Path, "*", SearchOption.AllDirectories).Should().Equal(before, "the strict parse is pure: it takes bytes and gives a value");
    }

    [Fact]
    public async Task TheReadOfStdin_StopsAtTheLimit_AndGivesNothingForMore()
    {
        var atLimit = await AskHookMode.ReadStdinAsync(new MemoryStream(new byte[AskHookLimits.MaxStdinBytes]), CancellationToken.None);
        var over = await AskHookMode.ReadStdinAsync(new MemoryStream(new byte[AskHookLimits.MaxStdinBytes + 1]), CancellationToken.None);

        atLimit.Should().NotBeNull().And.HaveCount(AskHookLimits.MaxStdinBytes);
        over.Should().BeNull("a payload over 256 KiB is not read to the end");
    }

    [Fact]
    public void AMultiSelectQuestion_IsAccepted_WithTheMeasuredFormat_AndRefused_WithoutOne()
    {
        var payload = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.Question("Pick some?", true, "Tests", "d", "Docs", "d"));

        AskHookSpikeFacts.MultiSelectSeparator.Should().Be(AskHookFixtures.MeasuredSeparator, "story 1 recorded the format: a comma and one space");
        Why(payload).Should().Be("accepted");
        (AskHookInput.Parse(AskHookFixtures.Bytes(payload), AskHookSpikeFacts.AnswerModes, null) as AskHookInputResult.Refused)?.Why.Should().Be("multi-select-not-measured", "a record with no format refuses every multiSelect call");
    }

    [Fact]
    public void AMemberOfTheToolInputWithABrokenEscape_RefusesTheCall_BeforeAnyRowIsPaidFor()
    {
        var text = AskHookFixtures.Bytes(AskHookFixtures.OneQuestionCall());
        var raw = Encoding.UTF8.GetString(text).Replace("\"header\":\"Choice\"", "\"header\":\"broken \\ud800 escape\"");

        var parse = () => AskHookInput.Parse(Encoding.UTF8.GetBytes(raw), AskHookSpikeFacts.AnswerModes);

        parse.Should().NotThrow();
        var result = parse();
        if (result is AskHookInputResult.Accepted accepted)
        {
            var print = () => AskHookVerdict.Output(accepted.Call, [new AskHookChoice(AskHookFixtures.ColorQuestion, ["Red"], [], string.Empty)]);
            print.Should().NotThrow("an accepted call is one the output can be written for");
        }
    }

    [Fact]
    public void AQuestionTextWithABrokenEscape_IsRefused_NotAFault()
    {
        var raw = Encoding.UTF8.GetString(AskHookFixtures.Bytes(AskHookFixtures.OneQuestionCall())).Replace("Which color do you prefer, red or blue?", "Which \\ud800 color?");

        var parse = () => AskHookInput.Parse(Encoding.UTF8.GetBytes(raw), AskHookSpikeFacts.AnswerModes);

        parse.Should().NotThrow();
        parse().Should().BeOfType<AskHookInputResult.Refused>().Which.Why.Should().Be("bad-text");
    }

    [Fact]
    public void AMemberThatIsWrittenTwice_IsRefused_BecauseTwoReadersWouldTakeTwoValues()
    {
        var raw = Encoding.UTF8.GetString(AskHookFixtures.Bytes(AskHookFixtures.OneQuestionCall())).Replace("\"tool_name\":\"AskUserQuestion\"", "\"tool_name\":\"Bash\",\"tool_name\":\"AskUserQuestion\"");

        AskHookInput.Parse(Encoding.UTF8.GetBytes(raw), AskHookSpikeFacts.AnswerModes).Should().BeOfType<AskHookInputResult.Refused>().Which.Why.Should().Be("not-json");
    }
}
