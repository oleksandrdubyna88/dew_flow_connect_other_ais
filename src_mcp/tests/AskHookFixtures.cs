using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Hooks;

namespace CoaiMcp.Tests;

/// <summary>
/// The stdin payloads of the AskUserQuestion hook, built from the recorded spike with stand-in names.
/// </summary>
/// <remarks>
/// <para>The keys and the shape of <c>tool_input</c> are what <c>v2/spikes/RESULTS_spikes_2026-11-23.md</c> recorded on claude 2.1.330 and what the real session of story 1 recorded again on 2.1.335
/// (the payloads themselves are in <c>fixtures/ask-hook</c>, read by <c>TheAskHookFixturesAreRecordedPayloadsTests</c>; <c>effort</c> is an object <c>{level}</c>): <c>session_id, transcript_path, cwd, scratchpad_dir, prompt_id, permission_mode, effort, hook_event_name, tool_name, tool_input,
/// tool_use_id</c>, and <c>tool_input.questions[]</c> with <c>question, header, options[{label, description}], multiSelect</c>. Every value is a stand-in: the session id is made up,
/// the paths are examples, no word of a real session is here.</para>
/// </remarks>
internal static class AskHookFixtures
{
    public const string SessionId = "5d1c9f0e-3a42-4b6e-9c77-0a1b2c3d4e5f";

    public const string ColorQuestion = "Which color do you prefer, red or blue?";

    public const string AnimalQuestion = "Which animal do you prefer, a cat or a dog?";

    /// <summary>Spike 1b: one question, two options, no multiSelect.</summary>
    public static JsonObject OneQuestionCall(string session = SessionId, string transcriptPath = "/home/example/.claude/projects/example-project/session.jsonl") => Call(session, transcriptPath, ColorQuestionNode());

    /// <summary>Spike 1c: two questions in one call (the color and the animal).</summary>
    public static JsonObject TwoQuestionCall(string session = SessionId) => Call(session, string.Empty, ColorQuestionNode(), AnimalQuestionNode());

    public static JsonObject ColorQuestionNode(string text = ColorQuestion, bool multi = false) => Question(text, multi, "Red", "You prefer the color red.", "Blue", "You prefer the color blue.");

    public static JsonObject AnimalQuestionNode() => Question(AnimalQuestion, false, "Cat", "You prefer a cat.", "Dog", "You prefer a dog.");

    public static JsonObject Question(string text, bool multi, string first, string firstText, string second, string secondText) => new()
    {
        ["question"] = text,
        ["header"] = "Choice",
        ["options"] = new JsonArray(
            new JsonObject { ["label"] = first, ["description"] = firstText },
            new JsonObject { ["label"] = second, ["description"] = secondText }),
        ["multiSelect"] = multi,
    };

    public static JsonObject Call(string session, string transcriptPath, params JsonObject[] questions) => new()
    {
        ["session_id"] = session,
        ["transcript_path"] = transcriptPath,
        ["cwd"] = "/work/example-project",
        ["scratchpad_dir"] = "/work/scratch-example",
        ["prompt_id"] = "00000000-0000-4000-8000-000000000001",
        ["permission_mode"] = "auto",
        ["effort"] = new JsonObject { ["level"] = "medium" },
        ["hook_event_name"] = "PreToolUse",
        ["tool_name"] = "AskUserQuestion",
        ["tool_input"] = new JsonObject { ["questions"] = new JsonArray([.. questions]) },
        ["tool_use_id"] = "toolu_example0001",
    };

    public static byte[] Bytes(JsonNode node) => Encoding.UTF8.GetBytes(node.ToJsonString());

    /// <summary>The accepted call of a payload — the parse is asserted once here, so a fixture the parser would refuse fails loudly (testing.md: a fixture the code rejects proves nothing).</summary>
    public static AskHookCall Accepted(JsonNode payload) =>
        AskHookInput.Parse(Bytes(payload), AskHookSpikeFacts.AnswerModes) is AskHookInputResult.Accepted accepted
            ? accepted.Call
            : throw new InvalidOperationException("the fixture is refused by the strict parse");

    /// <summary>The measured join text of a multiSelect answer, as a hypothetical record of story 1 would give it: the product has NONE (not measured) and refuses multiSelect, so the tests of the multiSelect rules pass it in.</summary>
    public const string MeasuredSeparator = ", ";

    public static AskHookCall AcceptedMulti(JsonNode payload) =>
        AskHookInput.Parse(Bytes(payload), AskHookSpikeFacts.AnswerModes, MeasuredSeparator) is AskHookInputResult.Accepted accepted
            ? accepted.Call
            : throw new InvalidOperationException("the fixture is refused by the strict parse");

    /// <summary>The questions node of a payload, for a test that breaks it.</summary>
    public static JsonObject ToolInput(JsonObject payload) => payload["tool_input"]!.AsObject();

    public static JsonArray Questions(JsonObject payload) => ToolInput(payload)["questions"]!.AsArray();
}
