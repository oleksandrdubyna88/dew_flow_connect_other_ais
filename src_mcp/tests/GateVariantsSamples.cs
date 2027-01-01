using System.Text.Json;
using CoaiMcp.Core.GateVariants;

namespace CoaiMcp.Tests;

/// <summary>Small, valid variants files for the gate tests, with one screen or diagram of each variant replaceable.</summary>
internal static class GateVariantsSamples
{
    internal const string Svg =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 300 100\">"
        + "<g data-block=\"coai-mcp\" data-change=\"same\" data-explain=\"The coai server. It runs the review rounds.\"><rect x=\"10\" y=\"10\" width=\"120\" height=\"40\"/><text x=\"20\" y=\"35\">coai-mcp</text></g>"
        + "<g data-block=\"gates\" data-change=\"added\" data-explain=\"The new folder that keeps the gate files.\"><rect x=\"170\" y=\"10\" width=\"120\" height=\"40\"/></g>"
        + "<g data-flow=\"\" data-change=\"added\" data-explain=\"The server writes the page here.\"><line x1=\"130\" y1=\"30\" x2=\"170\" y2=\"30\"/></g>"
        + "</svg>";

    internal const string Screen =
        "<div class=\"vs\"><div class=\"h\" data-change=\"removed\">Active gates</div>"
        + "<div class=\"h\" data-change=\"added\" data-note=\"The new list\" data-goto=\"Details\">Design gates</div></div>";

    /// <summary>A file for <paramref name="gate"/> whose variant 1 shows <paramref name="picture"/> (markup or diagram).</summary>
    internal static string File(GateKind gate, string? picture = null, string css = "")
    {
        var design = gate == GateKind.Design;
        Dictionary<string, object?> Variant(string id, string body)
        {
            var variant = new Dictionary<string, object?>
            {
                ["id"] = id,
                ["name"] = "Variant " + id,
                ["summary"] = "Two new sections in the sidebar.",
                ["good"] = new[] { "Each gate has its own list." },
                ["bad"] = new[] { "The sidebar gets longer." },
                ["effort"] = "small",
                ["risk"] = "low",
            };
            if (design)
            {
                variant["screens"] = new object[] { new { name = "Main", markup = body, css = id == "v1" ? css : string.Empty }, new { name = "Details", markup = "<p data-change=\"added\">More</p>" } };
            }
            else
            {
                variant["diagram"] = body;
            }

            return variant;
        }

        var today = design
            ? (object)new { screens = new object[] { new { name = "Main", markup = "<div class=\"vs\"><div class=\"h\" data-change=\"removed\">Active gates</div></div>" } } }
            : new { diagram = Svg.Replace("data-change=\"added\"", "data-change=\"removed\"", StringComparison.Ordinal) };
        var document = new Dictionary<string, object?>
        {
            ["gate"] = GateVariantsReader.Word(gate),
            ["title"] = "Gate files in the sidebar",
            ["problem"] = "Nobody sees which gate waits.",
            ["whatChanges"] = "The sidebar shows gate files.",
            ["how"] = "Two lists replace two old ones.",
            ["affects"] = "The coai sidebar.",
            ["today"] = today,
            ["variants"] = new[] { Variant("v1", picture ?? (design ? Screen : Svg)), Variant("v2", design ? Screen : Svg) },
            ["comparison"] = new { difference = "Two lists or one.", better = "Two lists are clearer.", worse = "One list is shorter.", tradeOffs = "Space against clarity.", why = "The owner reads per gate." },
            ["recommendation"] = new { variant = "v1", why = "It is the clearest." },
        };
        return JsonSerializer.Serialize(document, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
    }
}
