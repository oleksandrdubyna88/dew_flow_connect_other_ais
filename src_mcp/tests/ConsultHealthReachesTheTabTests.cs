using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consultation's outcome reaches <c>consultations/health/consultants.json</c> the moment it is recorded — the file the
/// OTHER side's window reads — without a re-probe, and the notice a failed turn leaves names its kind.
/// </summary>
/// <remarks>
/// The whole-branch review of PLAN_the_consultant_works_on_every_vendor.md (2026-10-03), findings A1 and D. Before it,
/// a failure was written to the caller kind's health file only, and <c>consultants.json</c> — rewritten by a survey
/// alone — went on telling a plain Windows window that the WSL consultant was healthy until the next server start.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ConsultHealthReachesTheTabTests : ConsultScenarioBase
{
    private string ConsultantsFile => Path.Combine(_data, "consultations", "health", "consultants.json");

    private JsonNode Row(string kind) =>
        JsonNode.Parse(File.ReadAllText(ConsultantsFile))!["consultants"]!.AsArray().Single(row => (string?)row!["callerKind"] == kind)!;

    private static void Fails()
    {
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", "error: unknown option '--restricted'");
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "1");
    }
}
