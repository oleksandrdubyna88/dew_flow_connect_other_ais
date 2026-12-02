using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Hooks;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The consask question and context made from the tool input (epoch 4 E1 s3 t1): each question with its number, its labels, its descriptions and its flag; the
/// context with the options again and the last assistant text; a transcript read only inside the Claude projects folder; nothing secret leaves.
/// </summary>
public sealed class TheAskHookQuestionTests : IDisposable
{
    private const string Instruction = "# Answer in the place of the person\nReply with ONE JSON object.";

    private readonly TempDir _root = TempDir.For("coai-askhook-question-");

    private static readonly string SessionFile = AskHookFixtures.SessionId + ".jsonl";

    private ClaudeHome Home => new(_root.At("projects"), _root.At("sessions"));

    private static AskHookCall Two => AskHookFixtures.Accepted(AskHookFixtures.TwoQuestionCall());

    public void Dispose() => _root.Dispose();

    private static string TextOf(AskHookAsk ask) => ask.Should().BeOfType<AskHookAsk.Question>().Subject.Text;

    [Fact]
    public void TheQuestion_HoldsTheInstruction_AndEachQuestionWithItsNumberLabelsDescriptionsAndFlag()
    {
        var multi = AskHookFixtures.AcceptedMulti(AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty,
            AskHookFixtures.ColorQuestionNode(), AskHookFixtures.Question("Which of these should be done?", true, "Tests", "Write tests.", "Docs", "Write docs.")));

        var text = TextOf(AskHookQuestion.Ask(multi, Instruction));

        text.Should().StartWith(Instruction);
        text.Should().Contain("Question 1 (exactly one label): " + AskHookFixtures.ColorQuestion);
        text.Should().Contain("Question 2 (several labels may be chosen): Which of these should be done?");
        text.Should().Contain("- \"Red\": You prefer the color red.").And.Contain("- \"Docs\": Write docs.");
    }

    [Fact]
    public void TheShippedPrompt_IsEmbedded_AsTheIdAskHook_AndAsksForTheJsonShape()
    {
        var text = RolePrompts.ShippedDefaultFor(AskHookQuestion.PromptId);

        text.Should().Contain("\"answers\"").And.Contain("\"index\"").And.Contain("\"labels\"").And.Contain("\"why\"");
        text.Should().Contain("copy each label exactly");
        new RolePrompts(_root.Path).For(AskHookQuestion.PromptId).Should().Be(text, "no override is on disk, so the shipped text is read");
    }

    [Fact]
    public void APersonsOverride_WinsOverTheShippedPrompt_LikeEveryPrompt()
    {
        var prompts = new RolePrompts(_root.Path);
        prompts.Override(AskHookQuestion.PromptId, "my own words");

        prompts.For(AskHookQuestion.PromptId).Should().Be("my own words");
    }

    [Fact]
    public void AQuestionThatDoesNotFitFourKilobytes_IsRefused_NeverCut()
    {
        var long1 = AskHookFixtures.Accepted(AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty,
            [.. Enumerable.Range(1, 4).Select(n => AskHookFixtures.Question(new string((char)('a' + n), AskHookLimits.MaxQuestionChars), false, new string('x', AskHookLimits.MaxLabelChars), new string('d', AskHookLimits.MaxDescriptionChars), "Other label", new string('e', AskHookLimits.MaxDescriptionChars)))]));

        AskHookQuestion.Ask(long1, Instruction).Should().BeOfType<AskHookAsk.Refused>().Which.Why.Should().Be("question-too-long");
    }

    [Fact]
    public void AQuestionWithTheShapeOfASecret_IsRefused_NotRedacted()
    {
        var secret = AskHookFixtures.Accepted(AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty,
            AskHookFixtures.ColorQuestionNode("Should I use the key sk-ant-api03-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA for this?")));

        AskHookQuestion.Ask(secret, Instruction).Should().BeOfType<AskHookAsk.Refused>().Which.Why.Should().Be("secret-shape");
    }

    [Fact]
    public void TheContext_HoldsTheOptionsAgain_AndTheLastAssistantText()
    {
        var context = AskHookQuestion.Context(Two, "I looked at both and I could not decide.");

        context.Should().Contain("Question 1").And.Contain("\"Red\"").And.Contain("\"Dog\"");
        context.Should().Contain("I could not decide.");
        context.Should().NotContain("You prefer the color red.", "the descriptions are in the question; the context repeats the options");
    }

    [Fact]
    public void TheContext_WithNoTranscriptText_IsTheOptionsOnly_AndIsNeverEmpty()
    {
        var context = AskHookQuestion.Context(Two, string.Empty);

        context.Should().Contain("\"Cat\"").And.NotContain("The last thing the AI wrote");
    }

    [Fact]
    public void TheContext_IsCutToTheToolsLimit_AndTheTextOfTheAssistantIsRedacted()
    {
        var long1 = string.Join("\n", Enumerable.Range(0, 2000).Select(n => $"line {n} of what was said"));
        var context = AskHookQuestion.Context(Two, long1 + "\nkey sk-ant-api03-BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB");

        Encoding.UTF8.GetByteCount(context).Should().BeLessThanOrEqualTo(QuestionConsultService.MaxContextBytes);
        context.Should().Contain("[…cut]");
        AskHookQuestion.Context(Two, "key sk-ant-api03-BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB").Should().NotContain("BBBBBBBBBB");
    }

    // ---------- the transcript ----------

    private string Transcript(string folder, string name, params string[] lines)
    {
        var path = _root.At(Path.Combine(folder, name));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, lines);

        return path;
    }

    private static string AssistantLine(string text) =>
        new JsonObject
        {
            ["type"] = "assistant",
            ["message"] = new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }) },
        }.ToJsonString();

    private static string UserLine(string text) => new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["content"] = text } }.ToJsonString();

    [Fact]
    public void ATranscriptInsideTheProjectsFolder_GivesTheLastAssistantText()
    {
        var path = Transcript("projects/example-project", SessionFile,
            UserLine("first"), AssistantLine("early words"), UserLine("second"), AssistantLine("the last words"), "{ torn line");

        AskHookQuestion.LastAssistantText(path, Home, AskHookFixtures.SessionId).Should().Be("the last words");
    }

    [Fact]
    public void AnAssistantEntryWithOnlyAToolUse_DoesNotReplaceTheLastTextEntry()
    {
        var toolOnly = new JsonObject { ["type"] = "assistant", ["message"] = new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "tool_use", ["name"] = "AskUserQuestion" }) } }.ToJsonString();
        var path = Transcript("projects/example-project", SessionFile, AssistantLine("the text before"), toolOnly);

        AskHookQuestion.LastAssistantText(path, Home, AskHookFixtures.SessionId).Should().Be("the text before");
    }

    [Fact]
    public void ATranscriptOutsideTheProjectsFolder_IsNeverOpened()
    {
        var outside = Transcript("elsewhere", SessionFile, AssistantLine("must not be read"));

        AskHookQuestion.LastAssistantText(outside, Home, AskHookFixtures.SessionId).Should().BeEmpty();
    }

    [Fact]
    public void ADotDotPathThatLeavesTheProjectsFolder_IsNeverOpened()
    {
        Transcript("elsewhere", SessionFile, AssistantLine("must not be read"));
        Directory.CreateDirectory(Home.ProjectsDir);
        var sneaky = Path.Combine(Home.ProjectsDir, "..", "elsewhere", "session.jsonl");

        AskHookQuestion.LastAssistantText(sneaky, Home, AskHookFixtures.SessionId).Should().BeEmpty();
    }

    [Fact]
    public void ALinkInsideTheProjectsFolder_ThatPointsOutside_IsNeverOpened()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // a symbolic link needs a privilege on Windows; the real path walk is the same code and runs on the other hosts
        }

        var outside = Transcript("elsewhere", SessionFile, AssistantLine("must not be read"));
        var inside = _root.At("projects/example-project/" + SessionFile);
        Directory.CreateDirectory(Path.GetDirectoryName(inside)!);
        File.CreateSymbolicLink(inside, outside);

        AskHookQuestion.LastAssistantText(inside, Home, AskHookFixtures.SessionId).Should().BeEmpty("the real path of the link is outside");
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative/session.jsonl")]
    public void AnEmptyOrARelativePath_GivesNothing(string path)
    {
        AskHookQuestion.LastAssistantText(path, Home, AskHookFixtures.SessionId).Should().BeEmpty();
    }

    [Fact]
    public void AMissingTranscript_OrOneThatIsADirectory_GivesTheOptionsOnly()
    {
        Directory.CreateDirectory(Home.ProjectsDir);
        Directory.CreateDirectory(_root.At("projects/example-project/" + SessionFile));

        AskHookQuestion.LastAssistantText(Path.Combine(Home.ProjectsDir, SessionFile), Home, AskHookFixtures.SessionId).Should().BeEmpty();
        AskHookQuestion.LastAssistantText(_root.At("projects/example-project/" + SessionFile), Home, AskHookFixtures.SessionId).Should().BeEmpty();
    }

    [Fact]
    public void TheShippedPrompt_PassesTheWebSanitiser_WithRoomForAQuestion_SoWebRowsCanAnswer()
    {
        var prompt = RolePrompts.ShippedDefaultFor(AskHookQuestion.PromptId);
        var whole = TextOf(AskHookQuestion.Ask(AskHookFixtures.Accepted(AskHookFixtures.OneQuestionCall()), prompt));

        prompt.Trim().Length.Should().BeLessThan(WebQuestionSanitiser.MaxChars / 2, "the whole question — the prompt, the question text, the labels — must fit one web question");
        WebQuestionSanitiser.Check(prompt.Trim(), WebQuestionContext.None).Should().BeOfType<WebQuestion.Clean>();
        whole.Length.Should().BeLessThanOrEqualTo(WebQuestionSanitiser.MaxChars);
        WebQuestionSanitiser.Check(whole, WebQuestionContext.None).Should().BeOfType<WebQuestion.Clean>("a web row of the hook is never refused for the length of the shipped prompt");
    }

    [Fact]
    public void ATranscriptOfAnotherSession_IsNeverOpened_EvenInsideTheProjectsFolder()
    {
        var other = Transcript("projects/example-project", "another-session.jsonl", AssistantLine("the words of another session"));

        AskHookQuestion.LastAssistantText(other, Home, AskHookFixtures.SessionId).Should().BeEmpty();
    }

    [Theory]
    [InlineData("projects-evil/", "a folder that only STARTS with the name of the projects folder")]
    [InlineData("projects/../elsewhere/", "a part that leaves the folder")]
    public void ThePathIsJudgedAsTextBeforeAnyDiskAccess(string middle, string why)
    {
        var path = _root.Path + "/" + middle + SessionFile;

        AskHookQuestion.LooksLikeThisSessionsTranscript(path, Home, AskHookFixtures.SessionId).Should().BeFalse(why);
        Directory.Exists(_root.At(middle)).Should().BeFalse("the judgement made no folder and the test made none");
    }

    [Fact]
    public void AUncOrDeviceStylePath_IsRefusedAsText_OnWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return; // the rule is the Windows one: a UNC path makes the machine connect to that host while the path is walked
        }

        AskHookQuestion.LooksLikeThisSessionsTranscript(@"\\host\share\" + SessionFile, Home, AskHookFixtures.SessionId).Should().BeFalse();
        AskHookQuestion.LooksLikeThisSessionsTranscript(@"\\?\UNC\host\share\" + SessionFile, Home, AskHookFixtures.SessionId).Should().BeFalse();
        AskHookQuestion.LooksLikeThisSessionsTranscript("//host/share/" + SessionFile, Home, AskHookFixtures.SessionId).Should().BeFalse();
    }

    [Fact]
    public void APathInsideTheFolderWithTheRightName_IsAccepted_AsText()
    {
        AskHookQuestion.LooksLikeThisSessionsTranscript(Path.Combine(Home.ProjectsDir, "example-project", SessionFile), Home, AskHookFixtures.SessionId).Should().BeTrue();
    }

    [Fact]
    public void ALineWithABrokenTextEscape_GivesTheOptionsOnly_NeverAFault()
    {
        var path = Transcript("projects/example-project", SessionFile,
            "{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"text\",\"text\":\"broken \\ud800 escape\"}]}}");

        var read = () => AskHookQuestion.LastAssistantText(path, Home, AskHookFixtures.SessionId);

        read.Should().NotThrow("the reader may take the text or give nothing, but a broken escape is never a fault of the hook");
    }
}
