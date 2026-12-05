using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The payloads of <c>fixtures/ask-hook</c>: the stdin of the hook as recorded in the real session of story 1 (M1 to M4), with stand-in names (epoch 4 E1 s1 t2).
/// The strict parse accepts each one: a fixture the code refuses proves nothing.
/// </summary>
public sealed class TheAskHookFixturesAreRecordedPayloadsTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "ask-hook");

    private static readonly string[] RecordedKeys =
        ["cwd", "effort", "hook_event_name", "permission_mode", "prompt_id", "scratchpad_dir", "session_id", "tool_input", "tool_name", "tool_use_id", "transcript_path"];

    public static TheoryData<string> Files()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Folder, "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal))
        {
            data.Add(file!);
        }

        return data;
    }

    private static IEnumerable<string> StringsOf(JsonNode? node) => node switch
    {
        JsonObject map => map.SelectMany(pair => StringsOf(pair.Value)),
        JsonArray list => list.SelectMany(StringsOf),
        JsonValue value when value.TryGetValue<string>(out var text) => [text],
        _ => [],
    };

    private static JsonObject Load(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, name)))!.AsObject();

    [Fact]
    public void TheFolderHoldsThePayloadsOfM1ToM4()
    {
        var names = Directory.GetFiles(Folder, "*.json").Select(Path.GetFileName).ToList();

        names.Should().Contain(["m1-multiselect-two-questions.auto.json", "m4-parallel-call-1.auto.json", "m4-parallel-call-2.auto.json", "m4-two-sessions-a.auto.json", "m4-two-sessions-b.auto.json"]);
        foreach (var mode in new[] { "default", "plan", "acceptEdits", "auto" })
        {
            names.Should().Contain($"m2-m3-single-question.{mode}.json");
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryFixtureHasTheRecordedKeys_AndIsAcceptedByTheStrictParse(string name)
    {
        var payload = Load(name);

        payload.Select(p => p.Key).Order(StringComparer.Ordinal).Should().Equal(RecordedKeys);
        AskHookInput.Parse(AskHookFixtures.Bytes(payload), AskHookSpikeFacts.AnswerModes, AskHookSpikeFacts.MultiSelectSeparator).Should().BeOfType<AskHookInputResult.Accepted>(name);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryFixtureHoldsStandInNamesOnly(string name)
    {
        var text = File.ReadAllText(Path.Combine(Folder, name));
        var payload = Load(name);

        var real = new[] { Environment.UserName, Path.GetFileName(RepoPaths.Root()), Path.GetFileName(Path.GetDirectoryName(RepoPaths.Root()) ?? string.Empty), Path.GetFileName(Environment.GetEnvironmentVariable("HOME") ?? string.Empty) }
            .Where(word => word.Length >= 3 && word is not ("tmp" or "home" or "git" or "root"));
        // Whole path parts only: a bare substring search goes red on a machine whose folder is named like a common word of a fixture ("proj", "claude").
        var parts = StringsOf(payload).Where(value => value.StartsWith('/')).SelectMany(value => value.Split('/', StringSplitOptions.RemoveEmptyEntries)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var word in real)
        {
            parts.Should().NotContain(word, "a fixture holds no real user name, folder or worktree name (found at run time, not written in this file)");
        }

        var home = Environment.GetEnvironmentVariable("HOME") ?? string.Empty;
        if (home.Length > 1)
        {
            text.Should().NotContain(home, "a fixture holds no real home path");
        }

        text.Should().NotContain($"/{Environment.UserName}/", "a fixture holds no real user name as a path part");

        payload["session_id"]!.GetValue<string>().Should().StartWith("00000000-0000-4000-8000-", "the session id is a stand-in");
        payload["tool_use_id"]!.GetValue<string>().Should().StartWith("toolu_STANDIN");
        payload["prompt_id"]!.GetValue<string>().Should().StartWith("00000000-0000-4000-8000-", "the prompt id is a stand-in");
        // The scratchpad root is stand-in data; its first folder name is written with a tilde and the tilde is taken out when the test runs.
        payload["scratchpad_dir"]!.GetValue<string>().Should().StartWith("/t~mp/claude-standin/".Replace("~", string.Empty, StringComparison.Ordinal), "the scratchpad path is a stand-in");
        payload["transcript_path"]!.GetValue<string>().Should().StartWith("/home/standin/.claude/projects/");
        payload["cwd"]!.GetValue<string>().Should().StartWith("/home/standin/");
    }

    [Fact]
    public void TheMultiSelectFixture_HasOneMultiSelectQuestionAndOneSingleSelect_AndItsLabelsDoNotHoldTheSeparator()
    {
        var questions = Load("m1-multiselect-two-questions.auto.json")["tool_input"]!["questions"]!.AsArray();

        questions.Select(q => q!["multiSelect"]!.GetValue<bool>()).Should().Equal(true, false);
        questions.SelectMany(q => q!["options"]!.AsArray()).Select(o => o!["label"]!.GetValue<string>()).Should().OnlyContain(l => !l.Contains(AskHookSpikeFacts.MultiSelectSeparator!, StringComparison.Ordinal));
    }

    [Fact]
    public void TheRecordedMultiSelectCall_GetsItsAnswerAsTheTwoLabelsJoinedByTheRecordedSeparator_AndTheSingleSelectOneAsItsLabel()
    {
        var parsed = AskHookInput.Parse(AskHookFixtures.Bytes(Load("m1-multiselect-two-questions.auto.json")), AskHookSpikeFacts.AnswerModes);
        var call = parsed.Should().BeOfType<AskHookInputResult.Accepted>().Which.Call;
        var choices = call.Questions.Select(q => new AskHookChoice(q.Text, q.MultiSelect ? [q.Options[0].Label, q.Options[1].Label] : [q.Options[1].Label], [], string.Empty)).ToList();

        var answers = JsonNode.Parse(AskHookVerdict.Output(call, choices))!["hookSpecificOutput"]!["updatedInput"]!["answers"]!.AsObject();

        answers["M1f q1: pick any of X, Y, Z?"]!.GetValue<string>().Should().Be("X, Y", "M1: the string the real widget gives for two labels");
        answers["M1f q2: A or B?"]!.GetValue<string>().Should().Be("B");
    }

    [Fact]
    public void TheParallelCalls_ShareASessionAndAPrompt_AndHaveTwoToolIds()
    {
        var one = Load("m4-parallel-call-1.auto.json");
        var two = Load("m4-parallel-call-2.auto.json");

        one["session_id"]!.GetValue<string>().Should().Be(two["session_id"]!.GetValue<string>());
        one["prompt_id"]!.GetValue<string>().Should().Be(two["prompt_id"]!.GetValue<string>());
        one["tool_use_id"]!.GetValue<string>().Should().NotBe(two["tool_use_id"]!.GetValue<string>(), "the tool id is the one field that tells parallel calls apart");
    }

    [Fact]
    public void TheTwoSessions_HaveTwoSessionIds()
    {
        var a = Load("m4-two-sessions-a.auto.json");
        var b = Load("m4-two-sessions-b.auto.json");

        a["session_id"]!.GetValue<string>().Should().NotBe(b["session_id"]!.GetValue<string>());
        a["tool_use_id"]!.GetValue<string>().Should().NotBe(b["tool_use_id"]!.GetValue<string>());
    }

    [Fact]
    public void EachModeFixtureNamesItsMode()
    {
        foreach (var mode in new[] { "default", "plan", "acceptEdits", "auto" })
        {
            Load($"m2-m3-single-question.{mode}.json")["permission_mode"]!.GetValue<string>().Should().Be(mode);
        }
    }
}
