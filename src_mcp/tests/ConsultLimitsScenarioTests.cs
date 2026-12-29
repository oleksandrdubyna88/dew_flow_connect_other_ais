using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The consultant's three limits, each held for every kind it applies to, and the idle close happening
/// while the server RUNS (<c>research/PLAN_consult_limits_kinds_and_help.md</c>, story 1).
/// </summary>
/// <remarks>
/// <para>Turns per consultation and the idle close apply to every kind. Calls per session applies only to
/// a stuck consultation: an ordered one (a group of epics, a risky piece) is bounded by the gate instead.
/// Before this story the idle close ran only when a <see cref="PanelService"/> was BUILT, so a consultation
/// idle past its budget read <c>open</c> until the server restarted.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ConsultLimitsScenarioTests : ConsultScenarioBase
{
    private static string Id(JsonElement reply)
    {
        reply.TryGetProperty("error", out _).Should().BeFalse(reply.ToString());

        return reply.GetProperty("consultationId").GetString()!;
    }

    /// <summary>Moves a record's last activity into the past, as the clock would.</summary>
    private static void Backdate(ConsultationStore store, string id, TimeSpan by)
    {
        var record = store.Read(id)!;
        store.Write(record with { UpdatedUtc = ConsultationStore.Stamp(DateTime.UtcNow - by) });
    }
}
