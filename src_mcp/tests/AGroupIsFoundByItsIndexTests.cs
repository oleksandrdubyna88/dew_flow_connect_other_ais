using System.Collections.Concurrent;
using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The code gate of 2026-12-10 on E1.S4 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D7, and the deviation that gave a group an index): a follow-up or a
/// close finds a call's members by <c>consultations/groups/&lt;group id&gt;.json</c>, written under the repository lock BEFORE any launch, never by reading the
/// whole consultation history. The cost is counted in file reads through the store's seam, never timed.
/// </summary>
[Collection("fakecli-env")]
public sealed class AGroupIsFoundByItsIndexTests : ConsultGroupScenarioBase
{
    private const string Problem = "The parser returns 3 where 4 is expected, after two fix attempts.";
    private const string Verified = "I printed the field count and it is 3: the separator is counted as a field.";

    private static readonly Dictionary<string, Says> Both = new()
    {
        ["codex-a"] = new("Advice from A."),
        ["codex-b"] = new("Advice from B."),
    };

    private readonly ConcurrentQueue<string> _reads = new();

    private string IdOf(JsonElement reply, string name) => Row(reply, name).GetProperty("id").GetString()!;

    private IReadOnlyList<string> Read() => [.. _reads.Distinct().Order(StringComparer.Ordinal)];

    private IReadOnlyList<string> Files(params string[] paths) => [.. paths.Order(StringComparer.Ordinal)];

    // ---------- the retention sweep ----------

    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private ConsultationRecord Written(ConsultationStore store, string group)
    {
        var record = new ConsultationRecord(ConsultationStore.NewId(), "caller", "claude", "s", "/repo", "main", "sha", "codex", "m", "codex", ConsultationMemories.VendorRemembers, 5, ConsultationStore.Stamp(Now))
        {
            Group = group,
            Status = ConsultationStatuses.Closed,
            EndedUtc = ConsultationStore.Stamp(Now),
        };
        store.Write(record);

        return record;
    }

    private static void Aged(string path, int days) => File.SetLastWriteTimeUtc(path, Now.AddDays(-days));
}
