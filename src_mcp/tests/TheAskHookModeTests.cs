using System.Globalization;
using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --ask-hook</c> as a real process (epoch 4 E1 s2 t3): exit 0 always, one JSON object or nothing, no file for an input with no legal session id,
/// the window decides the winner, the data root rules. The rows are the FAKE CLI: no paid call. The payloads have the shape that the real session of story 1 recorded (fixtures/ask-hook).
/// </summary>
[Collection("fakecli-env")]
public sealed class TheAskHookModeTests : IAsyncLifetime
{
    private readonly string _data = TempDir.For("coai-askhook-mode-data-").Path;
    private readonly string _home = TempDir.For("coai-askhook-mode-home-").Path;
    private TempGitRepo _repo = null!;
    private IDisposable _steering = FakeCliSteering.Unwritten;

    public async ValueTask InitializeAsync()
    {
        _repo = await AskHookProcess.RepoAsync();
        _steering = FakeCliSteering.Write(new Dictionary<string, string> { ["FAKECLI_OUTFILE_TEXT"] = AskHookProcess.AnswerFor("Blue") });
    }

    public async ValueTask DisposeAsync()
    {
        _steering.Dispose();
        await _repo.DisposeAsync();
        foreach (var dir in (string[])[_data, _home])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private AskHookOutcome Run(byte[] stdin, string? rows = null, string? dataDir = null, bool keepOpen = false, TimeSpan? limit = null, IReadOnlyDictionary<string, string>? more = null) =>
        AskHookProcess.Run(AskHookProcess.StartInfo(dataDir ?? _data, _home, _repo.Path, rows ?? AskHookProcess.RowsJson(1), more), stdin, keepOpen, limit);

    private string AskHookFolder => Path.Combine(_data, "ask-hook");

    private void StateOf(string session, DateTimeOffset reserved)
    {
        var path = new QuestionWindowStore(_data, TimeProvider.System).StatePathOf(session);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var ends = reserved + TimeSpan.FromMinutes(30);
        string Iso(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        File.WriteAllText(path, $"{{\"state\":\"answering\",\"reservedUtc\":\"{Iso(reserved)}\",\"windowEndsUtc\":\"{Iso(ends)}\"}}");
    }

    public static TheoryData<string, byte[]> BadInputs()
    {
        static JsonObject Mutated(Action<JsonObject> change)
        {
            var payload = AskHookFixtures.OneQuestionCall();
            change(payload);

            return payload;
        }

        static byte[] B(JsonNode node) => AskHookFixtures.Bytes(node);

        var five = AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, [.. Enumerable.Range(1, 5).Select(n => AskHookFixtures.ColorQuestionNode($"Question number {n}?"))]);
        var noLabel = AskHookFixtures.OneQuestionCall();
        AskHookFixtures.Questions(noLabel)[0]!["options"]![0]!.AsObject().Remove("label");

        return new TheoryData<string, byte[]>
        {
            { "empty", [] },
            { "300 KiB", new byte[300 * 1024] },
            { "not JSON", "this is not json"u8.ToArray() },
            { "another tool", B(Mutated(p => p["tool_name"] = "Bash")) },
            { "no questions", B(Mutated(p => p["tool_input"] = new JsonObject())) },
            { "five questions", B(five) },
            { "an option with no label", B(noLabel) },
            { "two equal question texts", B(AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.ColorQuestionNode(), AskHookFixtures.ColorQuestionNode())) },
            { "no session_id", B(Mutated(p => p.Remove("session_id"))) },
            { "an empty session_id", B(Mutated(p => p["session_id"] = string.Empty)) },
            { "a mode outside answerModes", B(Mutated(p => p["permission_mode"] = "bypassPermissions")) },
            { "a multiSelect question with a label that holds the join text", B(AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty, AskHookFixtures.Question("Pick some?", true, "Tests" + AskHookFixtures.MeasuredSeparator + "all", "d", "Docs", "d"))) },
        };
    }
}
