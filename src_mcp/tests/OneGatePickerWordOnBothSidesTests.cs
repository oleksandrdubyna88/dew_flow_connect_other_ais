using System.Text.Json;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Critical test 8 of issue #1174, the server's half: every word of <c>shared/gate-picker-vectors.json</c> — the keys and the values
/// the extension writes — is the word the server reads. A miss makes "let the models pick" silently never happen.
/// </summary>
public sealed class OneGatePickerWordOnBothSidesTests
{
    [Fact]
    public void Every_key_and_value_of_the_shared_vector_is_read_by_the_server()
    {
        using var vector = JsonDocument.Parse(File.ReadAllText(Path.Combine(ProductionSources.RepositoryRoot(), "shared", "gate-picker-vectors.json")));
        var keys = vector.RootElement.GetProperty("keys");
        var values = vector.RootElement.GetProperty("values").EnumerateArray().Select(v => v.GetString()!).ToList();

        values.Should().BeEquivalentTo([GatePickers.Person, GatePickers.Models]);
        foreach (var (gate, word) in new[] { (GateKind.Design, "design"), (GateKind.Architecture, "architecture") })
        {
            var key = keys.GetProperty(word).GetString()!;
            foreach (var value in values)
            {
                var settings = PanelSettings.FromEnvironment(name => name == key ? value : null);
                settings.PickerOf(gate).Should().Be(value, $"{key}={value}");
            }

            PanelSettings.FromEnvironment(_ => null).PickerOf(gate).Should().Be(vector.RootElement.GetProperty("default").GetString());
        }
    }
}
