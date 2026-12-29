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

    // ---------- d3: a reader ----------

    [Fact]
    public void ItIsAMode_NotTheUnknownArgumentAnOldBinaryAnswers()
    {
        Program.Classify(["--commands-json"]).Should().Be(Program.Startup.CommandsJson, "an unknown flag exits 64, and the extension takes 64 for an old binary");
        Program.WriterModes.Should().NotContain(Program.Startup.CommandsJson, "it writes nothing, so a missing named data folder must not stop it");
    }

    [Fact]
    public void ARunOverAMissingDataFolder_AnswersWithTheObject_AndMakesNoFolder()
    {
        var missing = Path.Combine(_data, "not-made-yet");
        var output = new StringWriter();

        var code = CommandsJsonMode.Run(["--commands-json"], name => name == "COAI_DATA_DIR" ? missing : null, output, _ => { });

        code.Should().Be(0);
        JsonDocument.Parse(output.ToString()).RootElement.GetProperty("commands").GetArrayLength().Should().BeGreaterThan(0);
        Directory.Exists(missing).Should().BeFalse("a reader never makes the data directory");
        Directory.GetFileSystemEntries(_data).Should().BeEmpty();
    }

    [Fact]
    public void AWrongArgumentIsAnAnswerOf65_NeverOf64_AndStdoutStaysEmpty()
    {
        foreach (var args in new[] { new[] { "--commands-json", "--bogus" }, ["--commands-json", "extra"], ["--commands-json", "--commands-json"] })
        {
            var (code, said, err) = Run(args);

            code.Should().Be(65, $"`{string.Join(' ', args)}` is a request fault in a mode this binary knows");
            said.Should().BeEmpty("a refusal's sentence goes to stderr, never into the object a caller parses");
            err.Should().Contain("--commands-json");
        }
    }

    [Fact]
    public async Task TheProcessEntryAnswersTheSameWay_OnOneLine()
    {
        var (said, code) = await Stdout.OfAsync(() => Program.RunAsync(["--commands-json"]));

        code.Should().Be(0);
        said.TrimEnd('\n').Should().NotContain("\n", "one JSON object on one line, and nothing else on stdout");
        JsonDocument.Parse(said).RootElement.GetProperty("commands").GetArrayLength().Should().BeGreaterThan(0);

        var (refused, refusedCode) = await Stdout.OfAsync(() => Program.RunAsync(["--commands-json", "--nope"]));
        refusedCode.Should().Be(65);
        refused.Should().BeEmpty();
    }

    [Fact]
    public void TheModeIsInTheHelp_AndInTheOneShotList()
    {
        Program.HelpText.Should().Contain("`--commands-json`");
        File.ReadAllText(Path.Combine(ProductionSources.RepositoryRoot(), ".agents", "PROJECT.md"))
            .Should().Contain("`--commands-json`", "adding a one-shot mode means adding it to PROJECT.md's list");
    }

    // ---------- d1: the rows ----------

    [Fact]
    public void TheObjectHasARowForEachKindOfText_EachWithItsFacetSizeEstimateAndLongMark()
    {
        var rows = Rows();
        var root = Object();

        root.GetProperty("tokensEstimateNote").GetString().Should().Contain("estimate");
        root.GetProperty("longBytes").GetInt32().Should().Be(TextSizes.LongBytes);
        rows.Select(row => row.GetProperty("kind").GetString()).Distinct().Should().BeEquivalentTo("instructions", "tool", "prompt", "hook", "block");
        rows.Where(row => row.GetProperty("kind").GetString() == "tool").Should().HaveCount(21, "the twenty-one tools the server lists");
        foreach (var row in rows)
        {
            var id = row.GetProperty("id").GetString();
            var text = row.GetProperty("text").GetString()!;
            text.Should().NotBeNullOrWhiteSpace($"'{id}' has a text");
            row.GetProperty("facet").GetString().Should().BeOneOf(PromptFacets.Current.Facets.Select(facet => facet.Id), $"the facet of '{id}'");
            row.GetProperty("editable").GetBoolean().Should().BeFalse($"a command text is read-only: '{id}'");
            var bytes = row.GetProperty("bytes").GetInt32();
            bytes.Should().Be(Encoding.UTF8.GetByteCount(text));
            row.GetProperty("tokensEstimate").GetInt32().Should().Be((bytes + 3) / 4);
            row.GetProperty("long").GetBoolean().Should().Be(bytes > TextSizes.LongBytes);
        }

        root.GetProperty("editable").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void TheRowIdsAreTheOnesTheFacetFileNames_AndTheFailureNamesWhatIsMissing()
    {
        var ids = Rows().Select(row => row.GetProperty("id").GetString()!).ToList();

        ids.Should().OnlyHaveUniqueItems();
        ids.Where(id => !PromptFacets.Current.Commands.ContainsKey(id)).Should().BeEmpty("a text with no facet in shared/prompt-facets.json: the ids named here");
        PromptFacets.Current.Commands.Keys.Except(ids).Should().BeEmpty("an entry of shared/prompt-facets.json whose text is gone: the ids named here");
    }

    [Fact]
    public void TheHookTextIsTheTextOfTheRolesModeInClaudeHookFormat_AndTheCodexBlockIsTheInstallersOwn()
    {
        Row("hook:roles-claude").GetProperty("text").GetString().Should().StartWith("coai roles (settings ");
        Row("block:codex-roles").GetProperty("text").GetString().Should().Be($"{CodexInstructions.Start}\n{CodexInstructions.Line}\n{CodexInstructions.End}");
        Row("server-instructions").GetProperty("text").GetString().Should().Be(Program.Instructions);
        Row("mcp-prompt:cons").GetProperty("name").GetString().Should().Be("cons");
        Row("mcp-prompt:cons").GetProperty("description").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void EveryPromptRowShowsTheTextOfItsOwnDefinition_NeverTheTextOfCons()
    {
        // A second prompt beside `cons`, as a later build may add one: its row must carry ITS text, which a row filled from the cons function would not.
        var other = new PromptDefinition("summarise", "Summarise the session", "Hands the session to a summariser.",
            problem => new ModelContextProtocol.Protocol.GetPromptResult
            {
                Messages = [new ModelContextProtocol.Protocol.PromptMessage { Role = ModelContextProtocol.Protocol.Role.User, Content = new ModelContextProtocol.Protocol.TextContentBlock { Text = $"SUMMARISE-TEXT {problem}".TrimEnd() } }],
            });
        var cons = Prompts.Definitions.Single(prompt => prompt.Name == Prompts.ConsultName);

        var rows = CommandsJsonMode.Sources(Env, [cons, other]).Where(source => source.Kind == "prompt").ToList();

        rows.Select(row => row.Id).Should().Equal("mcp-prompt:cons", "mcp-prompt:summarise");
        rows.Single(row => row.Name == "summarise").Text.Should().Be("SUMMARISE-TEXT");
        rows.Single(row => row.Name == "cons").Text.Should().Be(Prompts.TextOf(cons.Get(string.Empty)));
        rows.Select(row => row.Text).Should().OnlyHaveUniqueItems("two prompts with two definitions show two texts");
    }

    [Fact]
    public void ThePromptRowsAreTheRegisteredPrompts_EachWithTheTextItsOwnDefinitionHandsOut()
    {
        var registered = Prompts.All().Select(prompt => prompt.ProtocolPrompt.Name).Where(name => !RenamedTools.Prompts.ContainsKey(name)).ToList();
        var rows = CommandsJsonMode.Sources(Env).Where(source => source.Kind == "prompt").ToList();

        rows.Select(row => row.Name).Should().Equal(registered);
        foreach (var row in rows)
        {
            row.Text.Should().Be(Prompts.TextOf(Prompts.Definitions.Single(prompt => prompt.Name == row.Name).Get(string.Empty)), $"the text of '{row.Name}'");
        }
    }

    // ---------- d2: the same definitions the server serves ----------

    [Fact]
    public async Task TheToolRowsAreTheToolsOfARealInitializeAndToolsList_WithTheirNamesTitlesAndDescriptions()
    {
        using var server = StdioServer.Start(_data);
        try
        {
            var init = await StdioServer.RoundTrip(server, """
                {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"contract-test","version":"0"}}}
                """);
            await server.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            await server.StandardInput.FlushAsync();
            var listed = await StdioServer.RoundTrip(server, """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
            var prompts = await StdioServer.RoundTrip(server, """{"jsonrpc":"2.0","id":3,"method":"prompts/list"}""");

            var served = listed.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray()
                .Select(tool => (Name: tool.GetProperty("name").GetString()!, Title: Optional(tool, "title"), Text: Optional(tool, "description")))
                .ToList();
            var rows = Rows().Where(row => row.GetProperty("kind").GetString() == "tool")
                .Select(row => (Name: row.GetProperty("name").GetString()!, Title: row.GetProperty("title").GetString()!, Text: row.GetProperty("text").GetString()!))
                .ToList();

            rows.Select(row => row.Name).Should().BeEquivalentTo(served.Select(tool => tool.Name), "the rows are the tools a client sees, the v1 aliases not among them");
            foreach (var tool in served)
            {
                var row = rows.Single(candidate => candidate.Name == tool.Name);
                row.Text.Should().Be(tool.Text, $"the description of '{tool.Name}' is the one the server serves");
                row.Title.Should().Be(tool.Title.Length > 0 ? tool.Title : tool.Name, $"the title of '{tool.Name}'");
            }

            Row("server-instructions").GetProperty("text").GetString().Should().Be(init.RootElement.GetProperty("result").GetProperty("instructions").GetString(),
                "the instructions are the ones initialize serves");
            var prompt = prompts.RootElement.GetProperty("result").GetProperty("prompts").EnumerateArray().Should().ContainSingle().Subject;
            Row("mcp-prompt:cons").GetProperty("description").GetString().Should().Be(prompt.GetProperty("description").GetString());
        }
        finally
        {
            await StdioServer.StopAsync(server);
        }
    }

    private static string Optional(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
