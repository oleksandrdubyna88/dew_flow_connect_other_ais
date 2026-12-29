using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --prompts-json</c> (epoch 4 E4 s2 t1): ONE JSON object with every prompt this build sends to another model — id, facet, title, the shipped text, the effective text the resolver gives, the override, whether it is
/// editable and why not, the bytes, a token estimate and the mark <c>long</c> — for the page of prompts.
/// </summary>
/// <remarks>
/// <para>A reader: it never makes the data directory (<c>AReaderModeNeverMakesTheDataDirectoryTests</c> lists the mode), answers 0, 65 for a wrong argument, 74 for a file the disk will not read — never 64. That an editable
/// id is read by its real invocation is <c>ASavedOverrideReachesTheRealInvocationTests</c>; here the list is only asked for and shown.</para>
/// </remarks>
[Collection("console-out")]
public sealed class ThePromptsJsonModeTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-prompts-json-").Path;
    private readonly string? _dirWas = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly string? _sideWas = Environment.GetEnvironmentVariable("COAI_DATA_SIDE");

    public ThePromptsJsonModeTests()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _data);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", null);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dirWas);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", _sideWas);
        Directory.Delete(_data, recursive: true);
    }

    private (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = PromptsJsonMode.Run(args, name => name == "COAI_DATA_DIR" ? _data : null, output, errors.Add);

        return (code, output.ToString(), string.Join('\n', errors));
    }

    private JsonElement Object()
    {
        var (code, said, err) = Run("--prompts-json");
        code.Should().Be(0, err);

        return JsonDocument.Parse(said).RootElement.Clone();
    }

    private JsonElement Row(string id) =>
        Object().GetProperty("prompts").EnumerateArray().Should().ContainSingle(row => row.GetProperty("id").GetString() == id, $"one row for '{id}'").Subject;

    private static string[] Ids(JsonElement root) => [.. root.GetProperty("prompts").EnumerateArray().Select(row => row.GetProperty("id").GetString()!)];

    private static bool CanRead(string file)
    {
        try
        {
            _ = File.ReadAllText(file);

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
