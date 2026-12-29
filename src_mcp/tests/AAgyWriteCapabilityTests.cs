using System.Text.Json;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s6 t1 (V6, the owner's decision of 2026-11-26): an agy coder is launched on whatever release is installed. What it asks is what the INSTALLED CLI declares in its help — <c>--mode</c> with <c>accept-edits</c>, <c>--agent</c>, <c>--add-dir</c>, <c>--conversation</c> and the
/// stream formats — and a flag that is not declared is a refusal that names the flag, never a release. The release is a record: named beside the last measured one, and nothing compares the two.
/// </summary>
/// <remarks>
/// The fixture is the REAL usage text of agy as it printed it for an unknown flag (<c>fixtures/role-stops/agy-bad-flag.json</c>, recorded on the measuring machine); the broken variants are that text with one line taken out, so each refusal is tested against a help that is otherwise acceptable.
/// No real agy is started: the launcher is a stand-in.
/// </remarks>
public sealed class AAgyWriteCapabilityTests
{
    private const string Printed = "1.5.18\n";

    private static string Help()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "role-stops", "agy-bad-flag.json")));
        var stderr = fixture.RootElement.GetProperty("stderr").GetString()!;

        return stderr[stderr.IndexOf("Usage of agy:", StringComparison.Ordinal)..];
    }

    private static AgyWriteCapability.Refused Refusal(string version, string help) =>
        AgyWriteCapability.Judge(version, help).Should().BeOfType<AgyWriteCapability.Refused>().Subject;

    // ---------- d2: the release is a record ----------

    [Theory]
    [InlineData("1.5.19")]
    [InlineData("1.5.17")]
    [InlineData("1.6.0")]
    [InlineData("0.9.1")]
    [InlineData("agy 1.5.18")]
    [InlineData("1.5.19 (build 77)")]
    public void ANewerAnOlderAndAReleaseWithWordsAround_IsReady_AsPrinted(string printed)
    {
        var judged = AgyWriteCapability.Judge(printed + "\n", Help());

        var ready = judged.Should().BeOfType<AgyWriteCapability.Ready>().Subject;
        ready.Version.Should().MatchRegex(@"^\d+\.\d+\.\d+$").And.Be(System.Text.RegularExpressions.Regex.Match(printed, @"\d+\.\d+\.\d+").Value);
    }
}
