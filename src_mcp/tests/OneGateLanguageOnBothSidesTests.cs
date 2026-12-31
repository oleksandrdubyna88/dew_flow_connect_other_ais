using System.Reflection;
using System.Text.Json;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The language of the gate texts (issue #1248), the server's half: every key, code and reading of
/// <c>shared/gate-language-vectors.json</c>, which the extension's test reads too, and coai's own words in all five languages.
/// </summary>
public sealed class OneGateLanguageOnBothSidesTests
{
    [Fact]
    public void Every_code_and_reading_of_the_shared_vector_is_read_the_same_by_the_server()
    {
        using var vector = JsonDocument.Parse(File.ReadAllText(Path.Combine(ProductionSources.RepositoryRoot(), "shared", "gate-language-vectors.json")));
        var root = vector.RootElement;
        var key = root.GetProperty("key").GetString()!;
        string Read(string? value) => PanelSettings.FromEnvironment(name => name == key ? value : null).GateLanguage;

        GateLanguages.All.Should().Equal(root.GetProperty("values").EnumerateArray().Select(v => v.GetString()));
        Read(null).Should().Be(root.GetProperty("default").GetString());
        foreach (var code in GateLanguages.All)
        {
            Read(code).Should().Be(code);
        }

        foreach (var reading in root.GetProperty("read").EnumerateObject())
        {
            Read(reading.Name).Should().Be(reading.Value.GetString(), $"'{reading.Name}'");
        }
    }

    [Fact]
    public void A_code_the_server_does_not_know_is_said_and_not_passed_over()
    {
        PanelSettings.FromEnvironment(name => name == "COAI_GATE_LANGUAGE" ? "fr" : null).Unrecognised
            .Should().ContainSingle(sentence => sentence.Contains("'fr'") && sentence.Contains("English"));
    }

    /// <summary>A label that is the same as in English is a copy somebody forgot to translate.</summary>
    [Fact]
    public void Every_label_has_its_own_words_in_every_language()
    {
        var labels = typeof(GateLabels).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(string) && p.Name != nameof(GateLabels.Language)).ToList();
        labels.Should().NotBeEmpty();
        foreach (var language in GateLanguages.All.Where(l => l != GateLanguages.English))
        {
            foreach (var label in labels)
            {
                var text = (string)label.GetValue(GateLabels.In(language))!;
                text.Should().NotBeNullOrWhiteSpace($"{label.Name} in {language}");
                text.Should().NotBe((string)label.GetValue(GateLabels.In(GateLanguages.English))!, $"{label.Name} in {language}");
            }
        }

    }
}
