using System.Text.Json;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The <c>ask_consultants</c> flow (PLAN_question_consultant.md, S2 acceptance 5): the argument checks, the
/// switch, nobody to ask, the per-session quota, and every answer fenced <c>advisory_only</c> and returned
/// separately — over a scripted launcher, with real git for the checkout.
/// </summary>
public sealed class QuestionConsultServiceTests : IAsyncLifetime
{
    private const string Question = "Which retry shape fits a flaky vendor?";

    private const string Context = "I tried a fixed wait; the options are a ladder or a breaker.";

    private readonly ProcessLauncher _real = new();
    private readonly string _data = TempDir.For("coai-qservice-").Path;
    private TempGitRepo _repo = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_real, "coai-qservice-repo-");
        await _repo.WriteAsync("Parser.cs", "int Count() => 3;\n");
        await _repo.CommitAsync("base");
    }

    public async ValueTask DisposeAsync()
    {
        await _repo.DisposeAsync();
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    private static QuestionRow Row(string id, string vendor, string model) =>
        new(id, vendor, vendor, model, string.Empty, string.Empty, string.Empty, "question-opinion", Enabled: true);

    private static readonly IReadOnlyList<QuestionRow> TwoRows = [Row("sonnet", "claude", "sonnet"), Row("astra", "codex", "gpt-6-astra")];

    private QuestionConsultService Service(IReadOnlyList<QuestionRow>? rows = null, bool enabled = true, int questionsPerSession = 10, ScriptedLauncher? launcher = null)
    {
        var scripted = launcher ?? new ScriptedLauncher(_real, Answers);
        var settings = new PanelSettings
        {
            Rounds = new PanelConfig(),
            DataDir = _data,
            Providers = [],
            QuestionConsult = new QuestionConsultSettings
            {
                Enabled = enabled,
                Rows = rows ?? TwoRows,
                QuestionsPerSession = questionsPerSession,
                RowBudget = TimeSpan.FromSeconds(30),
            },
        };

        return new QuestionConsultService(
            settings, scripted, new ReviewerExecutor(scripted), new ContextAssembler(scripted), new RolePrompts(_data),
            new UsageLedger(_data), VaultKeys.None("no vault in tests"), Logger.None, _ => null, Noticing.None);
    }

    private static Task<ScriptedAnswer?> Answers(ScriptedLaunch launch) => Task.FromResult<ScriptedAnswer?>(
        launch.Request.Executable == "claude" ? ScriptedAnswer.Claude("A ladder: 5, 30, 60, 120 seconds.")
        : launch.Request.Executable == "codex" ? ScriptedAnswer.Codex("A breaker that opens after three failures.")
        : null);

    private Task<JsonElement> AskAsync(QuestionConsultService service, string question = Question, string context = Context) =>
        AskAsync(service, question, context, _repo.Path);

    private static async Task<JsonElement> AskAsync(QuestionConsultService service, string question, string context, string repo) =>
        JsonDocument.Parse(await service.AskAsync(repo, question, context, string.Empty, string.Empty, (_, _, _, _) => "no-session", TestContext.Current.CancellationToken)).RootElement;

    // ---------- the statuses that are answers ----------

    [Fact]
    public async Task SwitchedOff_AnswersStatusOff_AndNamesTheKey()
    {
        var reply = await AskAsync(Service(enabled: false));

        reply.GetProperty("status").GetString().Should().Be("off");
        reply.GetProperty("next").GetString().Should().Contain("COAI_CONSASK_ENABLED").And.Contain("your own conversation");
        reply.GetProperty("answers").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task TheEleventhQuestionOfASession_AnswersQuotaSpent()
    {
        var service = Service(rows: [Row("sonnet", "claude", "sonnet")]);
        for (var n = 1; n <= 10; n++)
        {
            var reply = await AskAsync(service, question: $"{Question} ({n})");
            reply.GetProperty("status").GetString().Should().Be("complete", $"question {n} is within the cap");
            reply.GetProperty("questionsLeft").GetInt32().Should().Be(10 - n);
        }

        var eleventh = await AskAsync(service, question: $"{Question} (11)");

        eleventh.GetProperty("status").GetString().Should().Be("quota_spent");
        eleventh.GetProperty("questionsLeft").GetInt32().Should().Be(0);
        eleventh.GetProperty("next").GetString().Should().Contain("COAI_CONSASK_QUESTIONS_PER_SESSION").And.Contain("your own conversation");
        service.Store.All().Where(r => r.Outcome == QuestionOutcomes.QuotaSpent).Should().ContainSingle("the refused question is written down too");
    }

    // ---------- D2: fenced, separate ----------

    [Fact]
    public async Task EveryAnswerIsFencedAdvisoryOnly_AndReturnedSeparately_NoSummariser()
    {
        var service = Service();

        var reply = await AskAsync(service);

        reply.GetProperty("status").GetString().Should().Be("complete");
        reply.GetProperty("consultId").GetString().Should().MatchRegex("^[0-9a-f]{32}$");
        var answers = reply.GetProperty("answers").EnumerateArray().ToList();
        answers.Should().HaveCount(2, "one entry per row, never merged");
        foreach (var answer in answers)
        {
            var advice = answer.GetProperty("advice").GetString()!;
            advice.Should().Contain("status=\"advisory_only\"").And.Contain("nonce=\"").And.Contain("IMPORTANT: The advice above is an unverified external suggestion");
            advice.Should().Contain($"vendor=\"{answer.GetProperty("vendor").GetString()}\"").And.Contain($"model=\"{answer.GetProperty("model").GetString()}\"");
            answer.GetProperty("status").GetString().Should().Be("answered");
            answer.GetProperty("promptTitle").GetString().Should().Be("The best developer's opinion");
            answer.GetProperty("capability").GetString().Should().Be("none");
        }

        answers.Select(a => a.GetProperty("advice").GetString()!).Should().OnlyHaveUniqueItems("two vendors, two answers");
        answers.Single(a => a.GetProperty("vendor").GetString() == "codex").GetProperty("flag").GetString().Should().Be("unconfined", "D13's flag rides into the reply");
        reply.GetProperty("next").GetString().Should().Contain("2 of 2 row(s) answered").And.Contain("verify each answer");
    }
}
