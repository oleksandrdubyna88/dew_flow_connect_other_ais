using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// One consultation turn makes one launch or two — never three — and bills the two once; the prompt
/// names the tools a vendor actually has, for the vendor that has said which.
/// </summary>
/// <remarks>
/// The scenario half (the real streams, the whole <c>consult</c> flow) is
/// <see cref="ConsultAntigravityDenialScenarioTests"/>. This half pins the decisions those runs cannot
/// isolate: that the tree is NOT asked again when no follow-up is coming, that no time left means no
/// follow-up, and the billing rule's three shapes.
/// </remarks>
public sealed class ConsultantTurnTests
{
    private const string Conversation = "5e1f2a3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b";

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "antigravity", name));

    private static ReviewerInvocation First(TimeSpan timeout) =>
        new AntigravityConsultant(new AntigravityRuntime()).Build(new ConsultantLaunch(
            TempDir.Root, "where is the sweep invoked?", string.Empty, TempDir.Root,
            new ReviewerSettings("antigravity") { Timeout = timeout }));

    /// <summary>Answers each launch from a script, in order, and remembers what it was handed.</summary>
    private sealed class Scripted(params ProcessResult[] answers) : IProcessLauncher
    {
        public List<ProcessRequest> Launched { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Launched.Add(request);

            return Task.FromResult(answers[Math.Min(Launched.Count, answers.Length) - 1]);
        }
    }

    private static ProcessResult Denied => new(0, Fixture("consult-denied.ndjson"), Fixture("consult-denied.stderr.txt"), false);

    private static ProcessResult Advice => new(0, Fixture("consult-advice.ndjson"), string.Empty, false);

    private static async Task<(ConsultantTurnResult Result, Scripted Launcher, int TreeAsked)> Run(
        ProcessResult[] script,
        bool clean = true,
        TimeSpan? timeout = null,
        TimeSpan? treeTakes = null)
    {
        var launcher = new Scripted(script);
        var asked = 0;
        var landed = new List<ReviewerLaunch>();
        var result = await ConsultantTurn.RunAsync(
            new ReviewerExecutor(launcher),
            new AntigravityConsultant(new AntigravityRuntime()),
            First(timeout ?? TimeSpan.FromMinutes(1)),
            async token =>
            {
                asked++;
                await Task.Delay(treeTakes ?? TimeSpan.Zero, token);
                return clean ? [] : (IReadOnlyList<TreeChange>)[new TreeChange("written.txt", "appeared")];
            },
            landed.Add,
            TestContext.Current.CancellationToken);

        landed.Should().HaveCount(launcher.Launched.Count, "every launch is handed to the caller as it lands");

        return (result, launcher, asked);
    }

    [Fact]
    public async Task AFollowUpDeniedAgain_IsNotFollowedUpAgain()
    {
        var (result, launcher, _) = await Run([Denied, Denied, Advice]);

        launcher.Launched.Should().HaveCount(2, "never a third launch");
        result.FollowedUp.Should().BeTrue();
        ConsultantTurn.AnsweredNothing(result.Final).Should().BeTrue();
    }

    [Fact]
    public async Task ATreeThatChangedBeforeTheFollowUp_IsABreach_WithOneLaunch()
    {
        var (result, launcher, asked) = await Run([Denied, Advice], clean: false);

        launcher.Launched.Should().ContainSingle();
        asked.Should().Be(1);
        result.Breached.Should().BeTrue();
        result.ChangesBeforeFollowUp.Should().ContainSingle().Which.Path.Should().Be("written.txt", "the changes that stopped the turn travel on it");
        result.FollowedUp.Should().BeFalse();
        result.SurvivingHandle.Should().Be(Conversation, "the first launch's conversation is still the record's");
    }

    // ---------- the toolbox ----------

    private static ConsultantPromptInput Prompt(string toolbox) =>
        new("You are a CONSULTANT.", new TurnBudget(5, 0), "ab12cd34", "why?", [], "main", "0123abc", Toolbox: toolbox);
}
