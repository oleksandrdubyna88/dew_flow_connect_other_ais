using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>
/// <c>shared/prompt-facets.json</c>, embedded: the facet of each prompt and of each command text, for the pages that group them (epoch 4 E4 s2). Read once. An embedded file that does not parse, and a text the file does
/// not name, are build faults and throw — a text is never grouped by a default.
/// </summary>
internal sealed class PromptFacets
{
    internal const string Resource = "CoaiMcp.prompt-facets.json";

    private static readonly Lazy<PromptFacets> Shipped = new(() => Parse(ReadSeed()));

    private PromptFacets(IReadOnlyList<(string Id, string Title)> facets, IReadOnlyDictionary<string, string> prompts, IReadOnlyDictionary<string, string> commands)
    {
        Facets = facets;
        Prompts = prompts;
        Commands = commands;
    }

    internal static PromptFacets Current => Shipped.Value;

    /// <summary>The facets, in the order the pages show them.</summary>
    internal IReadOnlyList<(string Id, string Title)> Facets { get; }

    /// <summary>The facet of each prompt id.</summary>
    internal IReadOnlyDictionary<string, string> Prompts { get; }

    /// <summary>The facet of each command row id (<see cref="CommandSources"/> names them).</summary>
    internal IReadOnlyDictionary<string, string> Commands { get; }

    internal string ForPrompt(string id) => Named(Prompts, id, "prompt");

    internal string ForCommand(string id) => Named(Commands, id, "command text");

    private static string Named(IReadOnlyDictionary<string, string> map, string id, string what) =>
        map.TryGetValue(id, out var facet)
            ? facet
            : throw new InvalidOperationException($"the {what} '{id}' has no facet — add it to shared/prompt-facets.json");

    private static string ReadSeed()
    {
        using var stream = typeof(PromptFacets).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"the embedded {Resource} is missing — the build did not embed shared/prompt-facets.json");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    /// <summary>The facets of <paramref name="json"/> — internal to the tests, which read the file from the repository.</summary>
    internal static PromptFacets Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var facets = root.GetProperty("facets").EnumerateArray()
            .Select(facet => (Id: facet.GetProperty("id").GetString() ?? string.Empty, Title: facet.GetProperty("title").GetString() ?? string.Empty))
            .ToList();
        var known = facets.Select(facet => facet.Id).ToHashSet(StringComparer.Ordinal);

        return new PromptFacets(facets, Map(root, "prompts", known), Map(root, "commands", known));
    }

    private static Dictionary<string, string> Map(JsonElement root, string section, HashSet<string> known)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in root.GetProperty(section).EnumerateObject())
        {
            var facet = entry.Value.GetString() ?? string.Empty;
            map[entry.Name] = known.Contains(facet)
                ? facet
                : throw new InvalidOperationException($"shared/prompt-facets.json: '{entry.Name}' of '{section}' names the facet '{facet}', which is not one of: {string.Join(", ", known)}");
        }

        return map;
    }
}
