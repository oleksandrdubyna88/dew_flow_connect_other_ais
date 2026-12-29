using System.Text.Json;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>The conformance vectors of the owner record (<c>shared/owner-vectors.json</c>). The contract has two
/// implementations here — the Node helper (<c>src_vs_code/scripts/leftovers/owned.mjs</c>) and this one — so the vectors are
/// the one table both are held to. A missing or unreadable file FAILS the test that needs it.</summary>
internal static class OwnerVectors
{
    public static readonly string File = Path.Combine(RepositoryRoot.Path, "shared", "owner-vectors.json");

    /// <summary>The <c>vectors</c> of one table (<c>names</c>, <c>windows-owner</c>, <c>hostnames</c>, <c>record</c>,
    /// <c>grammar</c>, <c>scope</c>, <c>verdicts</c>).</summary>
    public static IReadOnlyList<JsonElement> Table(string name)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(File));
        return doc.RootElement.GetProperty(name).GetProperty("vectors").EnumerateArray().Select(v => v.Clone()).ToList();
    }

    public static string Text(this JsonElement vector, string property) => vector.GetProperty(property).GetString()!;

    public static string? TextOrNull(this JsonElement vector, string property) =>
        vector.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
