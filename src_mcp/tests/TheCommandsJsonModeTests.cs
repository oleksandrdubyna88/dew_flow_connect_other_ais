using System.Text;
using System.Text.Json;
using CoaiMcp.Install;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --commands-json</c> (epoch 4 E4 s2 t2): ONE JSON object with every text coai gives to the MAIN AI — the server instructions, each MCP tool's description, the MCP prompt <c>cons</c>, the text of the roles
/// hook and the codex instruction block — read-only, each with its facet, bytes, a token estimate and the mark <c>long</c>.
/// </summary>
/// <remarks>
/// <para>The tool rows are held to the tools of a REAL <c>initialize</c> and <c>tools/list</c> of the binary (d2): the mode reads the definitions the server registers, and this is the test that says so. The reader rules are
/// those of <c>--prompts-json</c>: never makes the data directory, 0 / 65 / 74, never 64.</para>
/// </remarks>
[Collection("console-out")]
public sealed class TheCommandsJsonModeTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-commands-json-").Path;
    private readonly string? _dirWas = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly string? _sideWas = Environment.GetEnvironmentVariable("COAI_DATA_SIDE");

    public TheCommandsJsonModeTests()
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

    private Func<string, string?> Env => name => name == "COAI_DATA_DIR" ? _data : null;

    private (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = CommandsJsonMode.Run(args, Env, output, errors.Add);

        return (code, output.ToString(), string.Join('\n', errors));
    }

    private JsonElement Object()
    {
        var (code, said, err) = Run("--commands-json");
        code.Should().Be(0, err);

        return JsonDocument.Parse(said).RootElement.Clone();
    }

    private List<JsonElement> Rows() => [.. Object().GetProperty("commands").EnumerateArray()];

    private JsonElement Row(string id) => Rows().Should().ContainSingle(row => row.GetProperty("id").GetString() == id, $"one row for '{id}'").Subject;
}
