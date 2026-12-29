using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consult line names the CONSULTATION its turn belongs to — E3.S4 of <c>todo/PLAN_the_round_counter_tail_E3.md</c>, the
/// <c>coai-mcp</c> half: the extension divides consultation money by consultations, and a line that cannot say which
/// consultation it is part of can only be counted as a turn of its own.
/// </summary>
/// <remarks>
/// <para>Decision D8: a consultant CHECK has no consultation behind it, and neither has a new consultation refused before its launch —
/// its record was never written, and an id invented for the line would merge unrelated turns. Both carry none.</para>
/// <para>Every test steers the fake CLI through the process environment, so the class runs in the collection that does not run in parallel.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class AConsultLineCarriesItsConsultationTests : ConsultScenarioBase
{
    private static string Text(JsonElement line, string name) =>
        line.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    private List<JsonElement> Lines() =>
        [.. File.ReadAllLines(Path.Combine(_data, "usage.jsonl")).Select(l => JsonDocument.Parse(l).RootElement.Clone())];

    private sealed class Environ : IDisposable
    {
        private readonly List<(string Name, string? Before)> _saved = [];

        public Environ Set(string name, string value)
        {
            _saved.Add((name, Environment.GetEnvironmentVariable(name)));
            Environment.SetEnvironmentVariable(name, value);

            return this;
        }

        public void Dispose()
        {
            foreach (var (name, before) in _saved)
            {
                Environment.SetEnvironmentVariable(name, before);
            }
        }
    }
}
