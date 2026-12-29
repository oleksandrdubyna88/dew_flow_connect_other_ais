using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The pieces epic 2 added beneath the consultation: the bounded, fenced give-back of a call; the caller
/// kind's health files and the one rule that reads them; the bounded evidence file; and a running bill that
/// loses no field.
/// </summary>
/// <remarks>PLAN_the_consultant_works_on_every_vendor.md, E2.2, E2.3 and E2.5.</remarks>
public sealed class ConsultHealthAndGiveBackTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-consult-health-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static readonly DateTime Now = new(2026, 10, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AGiveBack_IsBoundedPerWindow()
    {
        var counter = new ConsultCallCounter(_data);
        var given = Enumerable.Range(0, ConsultCallCounter.GivesBackPerWindow + 1)
            .Select(_ => counter.GiveBack(counter.TryTake("caller-1", 10, Now).Take, Now))
            .ToList();

        given.Should().Equal(true, true, true, false);
    }

    private string CounterFile(string caller) =>
        Path.Combine(_data, "consultations", "callers",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(caller))) + ".txt");

    [Theory]
    [InlineData("")]
    [InlineData("2026-10-02T11:")]
    public void ACounterFileThatExistsButDoesNotParse_IsTheCapReached_NotAFreshWindow(string torn)
    {
        // A truncated write leaves a file that reads as nothing; counting it as a fresh window is the cap
        // failing open — every call it already spent handed back at once.
        Directory.CreateDirectory(Path.Combine(_data, "consultations", "callers"));
        File.WriteAllText(CounterFile("caller-1"), torn);

        var refused = new ConsultCallCounter(_data).TryTake("caller-1", 5, Now);

        refused.Allowed.Should().BeFalse();
        refused.Note.Should().Contain(CounterFile("caller-1"), "the sentence names the file a person has to look at");
    }

    // ---------- the bill ----------

    private static ConsultationRecord Record() =>
        new("c0ffee00", "caller", "claude", "no-session", "/repo", "main", "0123abc", "antigravity", "m", "antigravity", "vendorRemembers", 5, "2026-10-02T10:00:00.0000000Z");
}
