using System.Collections.Immutable;
using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4 of the "plan gate reads the committed plan E1" plan (parent D12): every plan reviewer is told
/// where the plan ends, and a reviewer that says the plan did not reach it is a failed reviewer, not an answer.
/// </summary>
/// <remarks>
/// The sentinel is a detector, not a proof — it catches a cut tail, a pointer-only body and a reviewer's own statement
/// that it saw no plan. The hollow pass it exists for (a plan the classifier cut, reviewed clean) was a
/// <c>planText</c> round, so these rounds are <c>planText</c> rounds.
/// </remarks>
[Collection("fakecli-env")]
public sealed class EveryPlanReviewerSeesWhereThePlanEndsTests : FakeCliRoundTests
{
    private const string Plan = "# PLAN — a thing\n\n## Build order\n\n1. one\n2. two\n\n" + Declared.Lines + "\n\nthe very last line of the plan";

    private static readonly string Id = DocumentRules.ArtifactIdOf(Plan);

    private static string TokenFinding(string id) => $$"""
        {"severity": "blocking", "category": "completeness", "file": "", "line": 0,
         "title": "PLAN_INCOMPLETE {{id}}", "why": "the plan did not reach me", "fix": "send it whole"}
        """;

    private static string Answer(params string[] findings) => "{\"findings\": [" + string.Join(",", findings) + "]}";

    private const string RealFinding = """
        {"severity": "major", "category": "reliability", "file": "", "line": 0,
         "title": "no timeout on the poll", "why": "a hung peer hangs the loop", "fix": "add one"}
        """;

    private const string OtherFinding = """
        {"severity": "minor", "category": "clarity", "file": "", "line": 0,
         "title": "the second step is vague", "why": "it names no owner", "fix": "name one"}
        """;

    private static Finding Titled(string title) =>
        new(Severity.Blocking, Category.Completeness, string.Empty, 0, title, "why", "fix", ["codex"]);

    private static ReviewerOutcome.Ok Answered(params Finding[] findings) =>
        new(new NormalisedReview([.. findings], ImmutableArray<RejectedEntry>.Empty), false, Usage.None);

    private static ReviewerOutcome Folded(Stage stage, ReviewerOutcome outcome, string plan = Plan) =>
        PlanIncomplete.Settle(stage, PlanIncomplete.TitleOf(plan), outcome);

    private PanelService TwoVendors() =>
        ServiceFor(Defaults() with
        {
            Rounds = PanelConfig.Uniform(3, 2),
            Providers = [new("codex") { ExecutablePath = FakeCliExe }, new("gemini") { ExecutablePath = FakeCliExe }],
        });

    /// <summary>Codex reads the file after <c>-o</c>, gemini reads stdout: two answers in one round.</summary>
    private static void Script(string codex, string gemini)
    {
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", codex);
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", gemini);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
    }

    private async Task<(JsonElement Answer, string[] Prompts)> RoundRecordingPrompts(PanelService service, string plan)
    {
        var record = TempDir.For("coai-plan-end-").Path;
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            await service.OpenAsync(_repo, "feature");
            var answer = Parse(await service.ReviewPlanAsync(_repo, "feature", Declared.Plan(plan), TestContext.Current.CancellationToken));
            string[] prompts =
            [
                .. Directory.GetFiles(record, "*.argv").Select(f => LaunchRecords.Read(f).Split('\0')[^1]),
            ];

            return (answer, prompts);
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(record, recursive: true);
        }
    }

    private static string Instruction(string id) =>
        $"The plan below is marked by `BEGIN OF PLAN {id}` (the first line under its heading) and `END OF PLAN {id}` (its last "
        + "line). If you cannot see BOTH, or the section holds no plan body (only a path or a pointer), answer with exactly "
        + $"one blocking finding titled exactly `PLAN_INCOMPLETE {id}` and nothing else.";

    private static string Restated(string id) =>
        $"Reminder: if the first line under the heading was not `BEGIN OF PLAN {id}`, answer with exactly one blocking "
        + $"finding titled exactly `PLAN_INCOMPLETE {id}` and nothing else.";

    [Fact]
    public async Task APlanTextRound_IsTodaysPromptPlusTwoLines()
    {
        // T14, the prompt half: everything from the heading on is today's bytes, with the instruction line before
        // the heading and the end line after the plan — and nothing else added anywhere.
        Script(Clean, Clean);

        var (_, prompts) = await RoundRecordingPrompts(TwoVendors(), Plan);

        prompts.Should().HaveCount(2);
        foreach (var prompt in prompts)
        {
            var heading = prompt.IndexOf("## The plan under review", StringComparison.Ordinal);
            prompt[heading..].Should().Be($"## The plan under review\nBEGIN OF PLAN {Id}\n\n{Plan}\n\n{Restated(Id)}\nEND OF PLAN {Id}");
            prompt[..heading].Should().EndWith($"{Instruction(Id)}\n\n");
            prompt.Split("END OF PLAN").Should().HaveCount(3, "the instruction names the line once and the section ends with it once");
            prompt.Split("BEGIN OF PLAN").Should().HaveCount(4, "the instruction, the begin line and the reminder each name it once");
        }
    }

    [Theory]
    [InlineData("`PLAN_INCOMPLETE {id}`")]
    [InlineData("**PLAN_INCOMPLETE {id}**")]
    [InlineData("\"PLAN_INCOMPLETE {id}\"")]
    [InlineData("\u201CPLAN_INCOMPLETE {id}\u201D")]
    [InlineData("'PLAN_INCOMPLETE {id}'")]
    [InlineData(" _`**PLAN_INCOMPLETE {id}**`_ ")]
    public void ATokenWrappedInMarkdownOrQuotes_IsStillTheToken(string wrapped)
    {
        // The instruction shows the title in backticks and models copy what they are shown.
        var outcome = Folded(Stage.PlanReview, Answered(Titled(wrapped.Replace("{id}", Id))));

        outcome.Should().BeOfType<ReviewerOutcome.Unparseable>();
    }

    [Fact]
    public async Task TheTokenBesideTwoRealFindings_IsNoAnswer_AndNoneOfTheThreeIsMerged()
    {
        // T19, the fold half, as decided on the cadence consultation: a reviewer that says the plan did not reach it did
        // not review the plan, so its other findings are set aside — and the reviewer line says how many.
        Script(Answer(TokenFinding(Id), RealFinding, OtherFinding), Answer(TokenFinding(Id), RealFinding, OtherFinding));
        var service = ServiceFor(Defaults() with { Rounds = PanelConfig.Uniform(3, 2) });
        await service.OpenAsync(_repo, "feature");

        var answer = Parse(await service.ReviewPlanAsync(_repo, "feature", Declared.Plan(Plan), TestContext.Current.CancellationToken));

        answer.GetProperty("reviewers").GetString().Should().Contain("0 of 1 reviewers answered").And.Contain("2 other findings set aside");
        answer.GetProperty("findings").GetArrayLength().Should().Be(0);
        answer.GetProperty("verdict").GetString().Should().Be("not_reviewed");
    }
}
