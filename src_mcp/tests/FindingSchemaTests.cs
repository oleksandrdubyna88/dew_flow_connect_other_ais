using System.Text.Json;
using Xunit;
using CoaiMcp.Core.Findings;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// The schema is handed to a VENDOR, and that vendor has rules. OpenAI's structured outputs (what
/// `codex exec --output-schema` feeds) require, for every object in the schema:
/// <c>additionalProperties: false</c>, and <c>required</c> listing EVERY key in
/// <c>properties</c> — an optional field is expressed as a nullable type, not as an absent
/// requirement.
/// </summary>
/// <remarks>
/// Written after the real run of 2026-08-31, where Codex answered
/// <c>400 invalid_json_schema: 'required' … Missing 'file'</c> on every single reviewer. The suite
/// had asserted the schema's CONTENT (that it names every severity and field) and nothing about
/// whether a vendor would accept it.
/// </remarks>
public sealed class FindingSchemaTests
{
    /// <summary>Every shape the product hands a vendor — every rule below holds for each.</summary>
    public static TheoryData<string> Schemas => [nameof(FindingSchema.Json), nameof(FindingSchema.FeatureJson)];

    private static string Schema(string name) => name switch
    {
        nameof(FindingSchema.Json) => FindingSchema.Json,
        nameof(FindingSchema.FeatureJson) => FindingSchema.FeatureJson,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "not a schema this product ships"),
    };

    [Theory]
    [MemberData(nameof(Schemas))]
    public void EveryObject_ForbidsAdditionalProperties(string schema)
    {
        using var doc = JsonDocument.Parse(Schema(schema));

        foreach (var (path, obj) in Objects(doc.RootElement, "$"))
        {
            obj.TryGetProperty("additionalProperties", out var additional).Should().BeTrue($"{path} must say so");
            additional.GetBoolean().Should().BeFalse($"{path} must forbid extras");
        }
    }

    [Theory]
    [MemberData(nameof(Schemas))]
    public void EveryObject_RequiresEveryPropertyItDeclares(string schema)
    {
        using var doc = JsonDocument.Parse(Schema(schema));

        foreach (var (path, obj) in Objects(doc.RootElement, "$"))
        {
            var declared = obj.GetProperty("properties").EnumerateObject().Select(p => p.Name).ToList();
            var required = obj.TryGetProperty("required", out var r)
                ? r.EnumerateArray().Select(x => x.GetString()).ToList()
                : [];

            required.Should().BeEquivalentTo(declared,
                $"{path}: OpenAI requires every declared property to be required — optionality is a nullable TYPE");
        }
    }

    /// <summary>Every schema node that declares `properties` — the ones the vendor's rules apply to.</summary>
    private static IEnumerable<(string Path, JsonElement Object)> Objects(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        if (element.TryGetProperty("properties", out _))
        {
            yield return (path, element);
        }

        foreach (var property in element.EnumerateObject())
        {
            foreach (var found in Objects(property.Value, $"{path}.{property.Name}"))
            {
                yield return found;
            }
        }
    }
}
