using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CoaiMcp.Install;
using CoaiMcp.Roles;
using CoaiMcp.Server;

namespace CoaiMcp;

/// <summary>One text coai gives to the MAIN AI: what it is called, which kind it is, and the text.</summary>
/// <param name="Id">The row id — <c>server-instructions</c>, <c>tool:&lt;name&gt;</c>, <c>mcp-prompt:&lt;name&gt;</c>, <c>hook:roles-claude</c> or <c>block:codex-roles</c> — the key of <c>shared/prompt-facets.json</c>.</param>
/// <param name="Kind"><c>instructions</c>, <c>tool</c>, <c>prompt</c>, <c>hook</c> or <c>block</c>.</param>
/// <param name="Name">The name the main AI sees (a tool's or a prompt's name); empty for the others.</param>
/// <param name="Title">What a page calls it.</param>
/// <param name="Text">The text itself: the instructions, a tool's description, the message a prompt hands over, the hook's text, the codex block.</param>
/// <param name="Description">A prompt's description as <c>prompts/list</c> serves it; empty for every other kind.</param>
internal sealed record CommandSource(string Id, string Kind, string Name, string Title, string Text, string Description = "");

/// <summary>
/// <c>coai-mcp --commands-json</c> (epoch 4 E4 s2 t2): ONE JSON object with every text coai gives to the main AI — the server instructions, each MCP tool's description, the MCP prompt <c>cons</c>, the text of
/// <c>--roles --format claude-hook</c> and the codex instruction block — each with its facet, its bytes, a token estimate and the mark <c>long</c>. READ-ONLY by the owner's decision: these texts are the product's, and a page shows them.
/// </summary>
/// <remarks>
/// <para><b>The same definitions the server serves.</b> The tool rows come from <see cref="Tools.All"/> and the prompt rows from <see cref="Prompts.Definitions"/> (which <see cref="Prompts.All"/> registers), each with the text ITS OWN definition renders for no words — the collections the server registers — minus the v1 names
/// <see cref="RenamedTools"/> hides from <c>tools/list</c>, so the rows are the tools a client sees; <c>TheCommandsJsonModeTests</c> compares them with a real <c>initialize</c> and <c>tools/list</c> of the binary. The hook text is
/// asked of <see cref="RolesAnswer"/> for the person's own settings (the table the hook would print today).</para>
/// <para><b>A reader</b>, like <c>--prompts-json</c> (<see cref="PromptsJsonMode"/>): it opens no home, lock or network, never makes the data directory, answers 0, 65 for any argument after the mode, 74 for a settings file the disk
/// will not read — never 64.</para>
/// </remarks>
internal static class CommandsJsonMode
{
    internal const string Usage = "--commands-json takes no other argument";

    private const string ListingOnly = "--commands-json lists the tools; it serves none";

    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static int Run(string[] args, Func<string, string?> env, TextWriter output, Action<string> note)
    {
        if (args.Length != 1)
        {
            note(Usage);

            // 65, NOT 64: this binary HAS the mode and is refusing the request.
            return 65; // EX_DATAERR
        }

        try
        {
            output.WriteLine(Answer(env));

            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note($"--commands-json could not read the settings of the data directory: {e.Message}");

            return 74; // EX_IOERR
        }
    }

    /// <summary>Every text, in the order the page lists them: the instructions, the tools as the server lists them, the prompt, the hook, the codex block.</summary>
    internal static IReadOnlyList<CommandSource> Sources(Func<string, string?> env) => Sources(env, Prompts.Definitions);

    /// <summary><see cref="Sources(Func{string, string?})"/> over a given list of prompts — a seam, so a test can add a second prompt beside <c>cons</c>.</summary>
    internal static IReadOnlyList<CommandSource> Sources(Func<string, string?> env, IReadOnlyList<PromptDefinition> prompts) =>
    [
        new CommandSource("server-instructions", "instructions", string.Empty, "Server instructions", Program.Instructions),
        .. Tools.All(new RefusingServiceSource(ListingOnly))
            .Where(tool => !RenamedTools.Tools.ContainsKey(tool.ProtocolTool.Name))
            .Select(tool => new CommandSource($"tool:{tool.ProtocolTool.Name}", "tool", tool.ProtocolTool.Name, tool.ProtocolTool.Title ?? tool.ProtocolTool.Name, tool.ProtocolTool.Description ?? string.Empty)),
        .. prompts
            .Where(prompt => !RenamedTools.Prompts.ContainsKey(prompt.Name))
            .Select(prompt => new CommandSource($"mcp-prompt:{prompt.Name}", "prompt", prompt.Name, prompt.Title, Prompts.TextOf(prompt.Get(string.Empty)), prompt.Description)),
        new CommandSource("hook:roles-claude", "hook", string.Empty, "The roles hook text (claude)", RolesAnswer.HookText(RolesAnswer.Compute(RolesMode.Layered(env), string.Empty, string.Empty, claudeHook: true))),
        new CommandSource("block:codex-roles", "block", string.Empty, "The codex instruction block", $"{CodexInstructions.Start}\n{CodexInstructions.Line}\n{CodexInstructions.End}"),
    ];

    /// <summary>The object, on one line.</summary>
    internal static string Answer(Func<string, string?> env)
    {
        var facets = PromptFacets.Current;

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            json.WriteString("tokensEstimateNote", TextSizes.EstimateNote);
            json.WriteNumber("longBytes", TextSizes.LongBytes);
            json.WriteBoolean("editable", false);
            json.WriteStartArray("commands");
            foreach (var source in Sources(env))
            {
                WriteRow(json, source, facets.ForCommand(source.Id));
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteRow(Utf8JsonWriter json, CommandSource source, string facet)
    {
        var bytes = TextSizes.Bytes(source.Text);

        json.WriteStartObject();
        json.WriteString("id", source.Id);
        json.WriteString("facet", facet);
        json.WriteString("kind", source.Kind);
        json.WriteString("name", source.Name);
        json.WriteString("title", source.Title);
        json.WriteBoolean("editable", false);
        json.WriteString("text", source.Text);
        if (source.Description.Length > 0)
        {
            json.WriteString("description", source.Description);
        }

        json.WriteNumber("bytes", bytes);
        json.WriteNumber("tokensEstimate", TextSizes.TokensEstimate(bytes));
        json.WriteBoolean("long", TextSizes.IsLong(bytes));
        json.WriteEndObject();
    }
}
