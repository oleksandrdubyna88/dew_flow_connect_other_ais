using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// One reading of a failed consultation launch, one word per thing a person would do differently, and one
/// vocabulary both halves of the product hold.
/// </summary>
/// <remarks>
/// Epic 2 of PLAN_the_consultant_works_on_every_vendor.md, E2.1 and E2.2. The scenario half — the words
/// reaching the caller, the record, the database and the health files through the real flow — is
/// <see cref="ConsultFailureScenarioTests"/> and <see cref="ConsultAntigravityDenialScenarioTests"/>.
/// </remarks>
public sealed class ConsultFailureTests
{
    private static readonly IConsultantRuntime Agy = new AntigravityConsultant(new AntigravityRuntime());
    private static readonly IConsultantRuntime Codex = new CodexConsultant(new CodexRuntime());

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "antigravity", name));

    private static ReviewerLaunch Ended(ReviewerOutcome outcome, string stdout = "", string stderr = "", bool cancelled = false) =>
        new(outcome, null, Usage.None, string.Empty, new ProcessResult(1, stdout, stderr, outcome is ReviewerOutcome.TimedOut, cancelled));

    private static ReviewerLaunch Silent(string stdout, string stderr) =>
        new(null, string.Empty, Usage.None, $"--- stdout ---\n{stdout}\n--- stderr ---\n{stderr}", new ProcessResult(0, stdout, stderr, false));

    // ---------- the vocabulary ----------

    private static JsonElement Shared()
    {
        var path = Path.Combine(ProductionSources.RepositoryRoot(), "shared", "consult-failure-kinds.json");
        using var parsed = JsonDocument.Parse(File.ReadAllBytes(path));

        return parsed.RootElement.Clone();
    }

    /// <summary>Every case of the closed hierarchy, by reflection — never a list this test keeps.</summary>
    private static IReadOnlyList<ConsultFailure> EveryCase() =>
        [.. typeof(ConsultFailure).GetNestedTypes()
            .Where(type => type.IsSealed && typeof(ConsultFailure).IsAssignableFrom(type))
            .Select(type => (ConsultFailure)RuntimeHelpers.GetUninitializedObject(type))];

    [Fact]
    public void WhichKindsGiveTheCallBack_AgreesWithTheSharedFile()
    {
        var shared = Shared().GetProperty("kinds").EnumerateArray()
            .ToDictionary(kind => kind.GetProperty("word").GetString()!, kind => kind.GetProperty("givesTheCallBack").GetBoolean());

        foreach (var failure in EveryCase())
        {
            failure.GivesTheCallBack.Should().Be(shared[failure.Kind], failure.Kind);
        }

        shared.Where(pair => !pair.Value).Select(pair => pair.Key).Should().BeEquivalentTo(["cancelled", "tree-changed"]);
    }

    // ---------- the builders ----------

    private static ConsultationRecord Asking() =>
        new("c0ffee00", "caller", "claude", "no-session", "/repo", "main", "0123abc", "antigravity", "m", "antigravity", "vendorRemembers", 5, "2026-10-02T10:00:00.0000000Z")
        {
            Status = ConsultationStatuses.Asking,
        };

    private static TurnFailure Turn(string handle = "") =>
        new(Asking(), "antigravity", handle, new Usage(100, 10, null), "2026-10-02T10:01:00.0000000Z");
}
