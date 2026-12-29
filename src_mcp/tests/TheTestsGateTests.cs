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
         {"check": "open the checkout page and see the total", "by": "person", "why": "a person looks at the rendered page"}]
        """;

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

    [Theory]
    [InlineData("not json", Checks)]
    [InlineData("""[{"name": "a", "suite": "important"}]""", Checks)]
    [InlineData("""[{"name": "a", "suite": "critical"}, {"name": "a", "suite": "critical"}]""", Checks)]
    [InlineData("""[{"name": "a", "suite": "critical", "file": "../outside.cs"}]""", Checks)]
    [InlineData("""[{"name": "a", "suite": "critical"}]""", """[{"check": "look at it", "by": "person"}]""")]
    [InlineData("""[{"name": "a", "suite": "critical"}]""", """[{"check": "look at it", "by": "robot"}]""")]
    public void AMalformedInput_IsRefused(string tests, string acceptance) =>
        TestsInputs.Parse(tests, Done, acceptance).Inputs.Should().BeNull();

    [Fact]
    public void AShortDefinitionOfDone_IsRefused() =>
        TestsInputs.Parse(Inventory(1, 0), "it works", Checks).Inputs.Should().BeNull();

    /// <summary>An argument a client left out arrives as null: refused as malformed, never a crash of the tool.</summary>
    [Fact]
    public void ANullArgument_IsRefused_NotThrown()
    {
        TestsInputs.Parse(null!, Done, Checks).Inputs.Should().BeNull();
        TestsInputs.Parse(Inventory(1, 0), Done, null!).Inputs.Should().BeNull();
        TestsInputs.Parse(Inventory(1, 0), null!, Checks).Inputs.Should().BeNull();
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
        await service.ReviewPlanAsync(harness.Repo, "feature", CodeRoundHarness.Scope);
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
    }

    /// <summary>
    /// `again` from an OPEN tests stage is measured from the last code round, as it is from `Done`: the same commit is
    /// refused, never a paid code round over nothing new (the CodeRabbit review of #1137).
    /// </summary>
    [Fact]
    public async Task AgainFromAnOpenTestsStage_WithNoNewCommit_IsRefused()
    {
        await using var harness = new CodeRoundHarness();
        await harness.InitializeAsync();
        var service = harness.Service(threshold: 0);
        await service.OpenAsync(harness.Repo, "feature");
        await service.ReviewPlanAsync(harness.Repo, "feature", CodeRoundHarness.Scope);
        await service.ResolveAsync(harness.Repo, "feature", "[]");
        await service.ReviewCodeAsync(harness.Repo, "feature", "main", CodeRoundHarness.Scope);
        await service.ResolveAsync(harness.Repo, "feature", "[]");

        CodeRoundHarness.SetAnswer(CodeRoundHarness.OneMajor);
        var tests = JsonDocument.Parse(await service.ReviewTestsAsync(
            harness.Repo, "feature", "main", Inventory(1, 0), Done, Checks, string.Empty, string.Empty)).RootElement;
        tests.GetProperty("verdict").GetString().Should().Be("revise", tests.ToString());
        var accepted = Enumerable.Range(0, tests.GetProperty("findings").GetArrayLength())
            .Select(index => "{\"finding\": " + index + ", \"action\": \"accept\"}");
        await service.ResolveAsync(harness.Repo, "feature", "[" + string.Join(",", accepted) + "]");
        StageOf(await service.StatusAsync(harness.Repo, "feature", string.Empty)).Should().Be(nameof(Core.Rounds.Stage.TestsReview));

        var again = await service.ReviewCodeAsync(harness.Repo, "feature", "main", CodeRoundHarness.Scope, again: true);
        again.Should().Contain("no new commit since code round");
    }

    private static string StageOf(string status) => JsonDocument.Parse(status).RootElement.GetProperty("stage").GetString() ?? string.Empty;
}
