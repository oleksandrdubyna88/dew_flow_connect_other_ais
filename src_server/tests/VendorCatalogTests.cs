using System.Text;
using CoaiMcp.Tests;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// <c>vendors.json</c> is the only thing between a caller and an arbitrary model on somebody else's
/// subscription, and it is edited by hand on a live box. These are the states that edit can be in.
/// </summary>
public sealed class VendorCatalogTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For(
        "coai-catalog-");

    public void Dispose() => _dir.Dispose();

    private string Path_ => System.IO.Path.Combine(_dir, "vendors.json");

    private void WriteFile(string json) => File.WriteAllText(Path_, json, Encoding.UTF8);

    private const string Good = """
        [{ "id": "codex", "runtime": "codex", "models": ["gpt-5.6-luna"], "slots": ["a"] }]
        """;

    [Fact]
    public void UnparseableJsonIsRefusedWithoutTakingTheServerDown()
    {
        WriteFile(Good);
        var host = new VendorCatalogHost(_dir);
        host.Current.Vendors.Should().ContainSingle();

        WriteFile("{ not json at all");

        host.Current.Error.Should().Contain("not valid JSON");
        host.Current.Vendors.Should().ContainSingle();
    }
}
