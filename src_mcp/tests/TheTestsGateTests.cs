using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Core.TestsGate;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The tests gate (issue #1136), Critical only: the count rule, the stage order, the inputs refused before any reviewer, and
/// one round end to end through the fake CLI.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheTestsGateTests
{
    private const string Done = """
        # Definition of done

        A cart total is the sum of its lines, rounded once at the end to two decimals. An empty cart totals zero. A line with
        a negative quantity is refused with a message naming the line. The checkout page shows the same total the cart does.
        """;

    private const string Checks = """
        [{"check": "run the cart tests and read the totals", "by": "claude"},
         {"by": "person", "id": "total", "when": "before", "title": "The total on the checkout page", "affects": "the checkout", "where": "the shop window",
          "steps": ["open the checkout page and see the total"], "expect": "the total is there", "failure": "no total", "whyHuman": {"kind": "looks", "text": "a person looks at the rendered page"}}]
        """;

    private static string Person(string changed) => "[{" + string.Join(", ", new Dictionary<string, string>
    {
        ["by"] = "\"person\"",
        ["id"] = "\"total\"",
        ["when"] = "\"before\"",
        ["title"] = "\"The total\"",
        ["affects"] = "\"the checkout\"",
        ["where"] = "\"the window\"",
        ["steps"] = "[\"look\"]",
        ["expect"] = "\"a total\"",
        ["failure"] = "\"none\"",
        ["whyHuman"] = """{"kind": "looks", "text": "seen"}""",
    }.Where(field => changed.Length == 0 || !changed.StartsWith($"\"{field.Key}\"", StringComparison.Ordinal)).Select(field => $"\"{field.Key}\": {field.Value}").Concat(changed.Length == 0 ? [] : [changed])) + "}]";

    [Theory]
    [InlineData("", "")]
    [InlineData("\"expect\": \"\"", "`expect` is missing")]
    [InlineData("\"when\": \"after\"", "whyNotBefore")]
    [InlineData("\"whyHuman\": {\"kind\": \"busy\", \"text\": \"no time\"}", "whyHuman.kind")]
    [InlineData("\"steps\": [\"1\",\"2\",\"3\",\"4\",\"5\",\"6\",\"7\",\"8\",\"9\"]", "9 steps")]
    public void ACheckForAPerson_IsAWholeTest_OrTheRoundIsRefused(string changed, string refused)
    {
        var (inputs, refusal) = TestsInputs.Parse(Inventory(1, 0), Done, Person(changed));

        (inputs is null).Should().Be(refused.Length > 0, refusal);
        refusal.Contains(refused, StringComparison.Ordinal).Should().BeTrue(refusal);
    }


    private static string Inventory(int critical, int additional) => JsonSerializer.Serialize(
        Enumerable.Range(0, critical).Select(i => new Dictionary<string, string> { ["name"] = $"critical {i}", ["suite"] = "critical" })
            .Concat(Enumerable.Range(0, additional).Select(i => new Dictionary<string, string> { ["name"] = $"additional {i}", ["suite"] = "additional" }))
            .ToList());

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(5, 5, true)]
    [InlineData(5, 6, false)]
    [InlineData(6, 3, true)]
    [InlineData(6, 4, false)]
    [InlineData(7, 3, true)]
    [InlineData(7, 4, false)]
    public void TheCountRule_HoldsAtItsBoundaries_AndABreachIsRefusedWithTheCounts(int critical, int additional, bool holds)
    {
        var (inputs, refusal) = TestsInputs.Parse(Inventory(critical, additional), Done, "[]");

        (inputs is not null).Should().Be(holds, refusal);
        if (!holds)
        {
            refusal.Should().Contain($"{critical} Critical and {additional} Additional").And.Contain($"at most {TestCountRule.LimitFor(critical)} Additional");
        }
    }

    [Fact]
    public void TheTestsGate_ComesAfterTheCodeStage_AndAnOpenTestsStageHoldsTheCodeGate()
    {
        var planOnly = new SessionState("s-1", "D:/repo", "feature/x", new PanelConfig()) with { Stage = Stage.CodeReview, PlanProceeded = true };
        RoundMachine.BeginTestsRound(planOnly).Should().BeOfType<Transition.Refused>().Which.Sentence.Should().Be(RoundMachine.CodeStageFirst);

        var codeDone = planOnly with { Stage = Stage.Done, RoundsRunThisStage = 0 };
        var tests = RoundMachine.BeginTestsRound(codeDone with { RoundsRunThisStage = 1 }).Should().BeOfType<Transition.Moved>().Which.State;
        tests.Stage.Should().Be(Stage.TestsReview);
        tests.RoundsRunThisStage.Should().Be(0, "a fresh tests stage starts its own budget");

        RoundMachine.BeginTestsRound(codeDone with { AwaitingResolve = true }).Should().BeOfType<Transition.Refused>();
        RoundMachine.BeginCodeRound(tests).Should().BeOfType<Transition.Refused>().Which.Sentence.Should().Be(RoundMachine.TestsStageOpen);
        RoundMachine.BeginCodeRoundAgain(tests).Should().BeOfType<Transition.Moved>().Which.State.Stage.Should().Be(Stage.CodeReview);
    }

    [Fact]
    public async Task ATestsRound_RunsAfterTheCodeRound_RefusesABreachSpendingNothing_AndResolvesToDone()
    {
        await using var harness = new CodeRoundHarness();
        await harness.InitializeAsync();
        using var records = TempDir.For("coai-tests-gate-record-");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", records.Path);
        var service = harness.Service();
        await service.OpenAsync(harness.Repo, "feature");
        await service.ReviewPlanAsync(harness.Repo, "feature", Declared.Plan(CodeRoundHarness.Scope));
        await service.ResolveAsync(harness.Repo, "feature", "[]");

        var tooEarly = await service.ReviewTestsAsync(harness.Repo, "feature", "main", Inventory(1, 0), Done, Checks, string.Empty, string.Empty);
        tooEarly.Should().Contain("review_code first");

        await service.ReviewCodeAsync(harness.Repo, "feature", "main", CodeRoundHarness.Scope);
        await service.ResolveAsync(harness.Repo, "feature", "[]");
        var launchesBefore = Directory.GetFiles(records.Path, "*.argv").Length;

        var breach = await service.ReviewTestsAsync(harness.Repo, "feature", "main", Inventory(2, 3), Done, Checks, string.Empty, string.Empty);
        breach.Should().Contain("breaks the count rule");
        Directory.GetFiles(records.Path, "*.argv").Should().HaveCount(launchesBefore, "a breach is refused before any reviewer");
        StageOf(await service.StatusAsync(harness.Repo, "feature", string.Empty)).Should().Be(nameof(Core.Rounds.Stage.Done), "a refusal leaves the session as it was");

        var answer = await service.ReviewTestsAsync(harness.Repo, "feature", "main", Inventory(2, 2), Done, Checks, string.Empty, string.Empty);
        JsonDocument.Parse(answer).RootElement.GetProperty("verdict").GetString().Should().Be("proceed", answer);
        var sent = Directory.GetFiles(records.Path, "*.argv").Select(LaunchRecords.Read).ToList();
        sent.Should().Contain(prompt => prompt.Contains("critical 1", StringComparison.Ordinal)
            && prompt.Contains("An empty cart totals zero", StringComparison.Ordinal)
            && prompt.Contains("open the checkout page and see the total", StringComparison.Ordinal),
            "the reviewers are sent the inventory, the definition of done and the acceptance checks");

        var resolved = await service.ResolveAsync(harness.Repo, "feature", "[]");
        JsonDocument.Parse(resolved).RootElement.GetProperty("stage").GetString().Should().Be(nameof(Core.Rounds.Stage.Done), resolved);
        resolved.Should().Contain("show_manual_tests", "the agent hears that a person has to look before the merge");
        var manual = JsonDocument.Parse(await service.StatusAsync(harness.Repo, "feature", string.Empty)).RootElement.GetProperty("manualTests");
        manual.GetProperty("before").GetString().Should().Be("not_shown");
    }

    private static string StageOf(string status) => JsonDocument.Parse(status).RootElement.GetProperty("stage").GetString() ?? string.Empty;
}
