using System.Text.Json;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The capability record <c>claude.askHook</c> of <c>shared/install-clients.json</c> (epoch 4 E1 s1 t2) and the code that reads it
/// (<see cref="AskHookSpikeFacts"/>). The record is the shipped result of the spike of story 1; the version in it is history and gates nothing (ledger entry 1.8).
/// </summary>
public sealed class TheAskHookCapabilityRecordTests
{
    private static readonly string[] SupportedModes = ["default", "plan", "acceptEdits", "auto"];

    private static JsonElement ReadRecord()
    {
        var text = File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "install-clients.json"));

        return JsonDocument.Parse(text).RootElement.GetProperty("claude").GetProperty("askHook").Clone();
    }

    private static string RecordText() => File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "install-clients.json"));

    [Fact]
    public void TheStatusIsOneOfTheTwoLegalWords_AndTheDateAndTheVersionAreThere()
    {
        var record = ReadRecord();

        record.GetProperty("status").GetString().Should().BeOneOf("measured", "failed");
        DateOnly.TryParseExact(record.GetProperty("measuredOn").GetString(), "yyyy-MM-dd", out _).Should().BeTrue("the date of the measure is recorded");
        record.GetProperty("version").GetString().Should().NotBeNullOrWhiteSpace("the measured version is history");
        record.GetProperty("results").GetString().Should().Be("v2/epoch-4/e1-ask-hook/RESULTS_s1_spike.md");
    }

    [Fact]
    public void AMeasuredRecord_HasAtLeastOneAnswerMode()
    {
        var record = ReadRecord();

        if (record.GetProperty("status").GetString() == "measured")
        {
            record.GetProperty("answerModes").EnumerateArray().Should().NotBeEmpty("a measured record with no mode that answers is a failed record");
        }
    }

    [Fact]
    public void TheStatusFollowsTheRuleOfTheTable_EveryModeFailsOpen_AndAtLeastOneModeAnswers()
    {
        var record = ReadRecord();
        var modes = record.GetProperty("modes");

        modes.EnumerateObject().Select(m => m.Name).Should().BeEquivalentTo(SupportedModes, "the table has every supported permission mode and no other");

        var failsOpenEverywhere = modes.EnumerateObject().All(m => m.Value.GetProperty("failsOpen").GetBoolean());
        var answering = modes.EnumerateObject().Where(m => m.Value.GetProperty("answers").GetBoolean() && m.Value.GetProperty("failsOpen").GetBoolean()).Select(m => m.Name).ToList();
        var expected = failsOpenEverywhere && answering.Count > 0 ? "measured" : "failed";

        record.GetProperty("status").GetString().Should().Be(expected, "measured only when EVERY mode fails open and at least one mode answers (SPEC A)");
    }

    [Fact]
    public void AModeThatFailsOpenAndDoesNotAnswer_IsLeftOutOfAnswerModes_AndAModeThatDoesNotFailOpenNeverIsIn()
    {
        var record = ReadRecord();
        var expected = record.GetProperty("modes").EnumerateObject()
            .Where(m => m.Value.GetProperty("failsOpen").GetBoolean() && m.Value.GetProperty("answers").GetBoolean())
            .Select(m => m.Name)
            .ToList();
        var listed = record.GetProperty("answerModes").EnumerateArray().Select(e => e.GetString()).ToList();

        listed.Should().BeEquivalentTo(expected, "answerModes is the modes that fail open and answer");
        listed.Should().OnlyContain(mode => SupportedModes.Contains(mode));
    }

    [Fact]
    public void EveryModeOfTheTable_HasTheFourMeasuredCases_AndTheSeconds()
    {
        foreach (var mode in ReadRecord().GetProperty("modes").EnumerateObject())
        {
            var open = mode.Value.GetProperty("failOpenCases");

            open.EnumerateObject().Select(c => c.Name).Should().BeEquivalentTo(["prints-nothing", "exits-non-zero", "broken-json", "past-timeout"], mode.Name);
            mode.Value.GetProperty("failsOpen").GetBoolean().Should().Be(open.EnumerateObject().All(c => c.Value.GetProperty("widget").GetBoolean()), "fails open means all four cases show the widget");
        }
    }

    [Fact]
    public void TheMultiSelectFormatIsRecorded_AsTheMeasuredSeparator()
    {
        var multi = ReadRecord().GetProperty("multiSelect");

        multi.GetProperty("separator").GetString().Should().Be(", ", "M1: Claude Code joins two labels with a comma and one space");
        multi.GetProperty("measured").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public void TheCodeAnswersWhatTheRecordSays()
    {
        var record = ReadRecord();

        AskHookSpikeFacts.Status.Should().Be(record.GetProperty("status").GetString());
        AskHookSpikeFacts.AnswerModes.Should().Equal(record.GetProperty("answerModes").EnumerateArray().Select(e => e.GetString()!));
        AskHookSpikeFacts.MultiSelectSeparator.Should().Be(record.GetProperty("multiSelect").GetProperty("separator").GetString());
    }

    [Fact]
    public void TheRecordSaysWhatWasNotMeasured_AndNothingThatGatesReadsIt()
    {
        var record = ReadRecord();
        var notMeasured = record.GetProperty("notMeasured");

        notMeasured.GetProperty("permissionModes").EnumerateArray().Select(e => e.GetString()).Should().BeEquivalentTo(["bypassPermissions", "dontAsk"]);
        notMeasured.GetProperty("exitCode2").GetString().Should().Contain("not measured");
        notMeasured.GetProperty("timeout120Seconds").GetString().Should().Contain("not measured");
        notMeasured.GetProperty("whyAccepted").GetString().Should().Contain("prints nothing").And.Contain("fail-open");
        record.GetProperty("modes").EnumerateObject().Select(m => m.Name).Should().NotContain(["bypassPermissions", "dontAsk"], "a mode that was not measured has no row in the table");
        File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "src", "Hooks", "AskHookCapability.cs")).Should().NotContain("notMeasured", "no code reads the field (E1S-16)");
    }

    private static string CodeOf(string text) => string.Join('\n', text.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    [Fact]
    public void NoCodeReadsTheVersionToDecideSomething()
    {
        var root = RepoPaths.Root();
        var readers = new[] { "Hooks/AskHookCapability.cs", "Hooks/AskHookSpikeFacts.cs", "Hooks/AskHookMode.cs", "Hooks/AskHookInput.cs" }
            .Select(f => File.ReadAllText(Path.Combine(root, "src_mcp", "src", f)));

        readers.Should().OnlyContain(text => !text.Contains("GetProperty(\"version\")", StringComparison.Ordinal) && !text.Contains(".Version", StringComparison.Ordinal) && !CodeOf(text).Contains("version", StringComparison.OrdinalIgnoreCase), "ledger entry 1.8: the measured version is history");
    }

    [Fact]
    public void ARecordThatIsNotMeasured_TurnsTheHookOff_InEveryMode()
    {
        var failed = AskHookCapability.Read("""{"claude":{"askHook":{"status":"failed","answerModes":["auto"],"multiSelect":{"separator":", "}}}}"""u8.ToArray());

        failed.Status.Should().Be("failed");
        failed.AnswerModes.Should().BeEmpty("a failed record never lets the hook answer");
        failed.MultiSelectSeparator.Should().BeNull();
    }

    [Theory]
    [InlineData("""{"claude":{"askHook":{"status":"measured","answerModes":[],"multiSelect":{"separator":", "}}}}""")]
    [InlineData("""{"claude":{"askHook":{"status":"measured","multiSelect":{"separator":", "}}}}""")]
    [InlineData("""{"claude":{"askHook":{"status":"maybe","answerModes":["auto"]}}}""")]
    [InlineData("""{"claude":{"askHook":{"status":"measured","answerModes":["auto",""]}}}""")]
    [InlineData("""{"claude":{"askHook":{"status":"measured","answerModes":[7]}}}""")]
    [InlineData("""{"claude":{}}""")]
    [InlineData("""[1,2]""")]
    [InlineData("not json")]
    [InlineData("")]
    public void ARecordThatIsBrokenOrEmpty_TurnsTheHookOff_AndDoesNotThrow(string text)
    {
        var read = AskHookCapability.Read(System.Text.Encoding.UTF8.GetBytes(text));

        read.AnswerModes.Should().BeEmpty();
        read.MultiSelectSeparator.Should().BeNull();
        read.Status.Should().NotBe("measured");
    }

    [Fact]
    public void AMeasuredRecord_GivesItsModesAndItsSeparator()
    {
        var read = AskHookCapability.Read("""{"claude":{"askHook":{"status":"measured","answerModes":["plan","auto"],"multiSelect":{"measured":true,"separator":"; "}}}}"""u8.ToArray());

        read.Status.Should().Be("measured");
        read.AnswerModes.Should().Equal("plan", "auto");
        read.MultiSelectSeparator.Should().Be("; ");
    }

    [Fact]
    public void ARecordWithoutAFormat_StillAnswers_ButRefusesMultiSelect()
    {
        var read = AskHookCapability.Read("""{"claude":{"askHook":{"status":"measured","answerModes":["auto"]}}}"""u8.ToArray());

        read.Status.Should().Be("measured");
        read.MultiSelectSeparator.Should().BeNull("no format measured: the parser refuses every multiSelect call");
    }

    [Fact]
    public void TheRecordIsInsideTheBinary_AndItIsTheFileOfTheRepository()
    {
        var embedded = typeof(AskHookSpikeFacts).Assembly.GetManifestResourceStream(AskHookCapability.Resource);

        embedded.Should().NotBeNull("the build embeds shared/install-clients.json");
        using var reader = new StreamReader(embedded!);
        JsonDocument.Parse(reader.ReadToEnd()).RootElement.GetProperty("claude").GetProperty("askHook").GetProperty("status").GetString()
            .Should().Be(ReadRecord().GetProperty("status").GetString());
        RecordText().Should().Contain("\"askHook\"");
    }
}
