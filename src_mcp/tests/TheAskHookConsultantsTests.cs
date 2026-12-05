using System.Text.Json.Nodes;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Hooks;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The consask rows run from the one-shot process (epoch 4 E1 s3 t2) through the SAME service as the tool: the enabled rows in parallel, the record written and
/// marked, a row budget that fits the deadline, no row when consask cannot answer, nothing sent then. The rows are scripted launches: no paid call.
/// </summary>
public sealed class TheAskHookConsultantsTests : IAsyncLifetime
{
    private static readonly string Answer = new JsonObject
    {
        ["answers"] = new JsonArray(new JsonObject { ["index"] = 1, ["labels"] = new JsonArray("Red"), ["why"] = "a stand-in answer" }),
    }.ToJsonString();

    private readonly ProcessLauncher _real = new();
    private int _keyReads;
    private readonly string _data = TempDir.For("coai-askhook-rows-").Path;
    private TempGitRepo _repo = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_real, "coai-askhook-repo-");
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

    private static QuestionRow Row(string id, string vendor, string model, bool enabled = true) =>
        new(id, vendor, vendor, model, string.Empty, string.Empty, string.Empty, "question-opinion", enabled);

    private static readonly IReadOnlyList<QuestionRow> TwoRows = [Row("sonnet", "claude", "sonnet"), Row("astra", "codex", "gpt-6-astra")];

    private AskHookConsultants Consultants(
        ScriptedLauncher launcher, IReadOnlyList<QuestionRow>? rows = null, bool enabled = true, int perSession = 10, TimeSpan? rowBudget = null, VaultKeys? keys = null)
    {
        var settings = new PanelSettings
        {
            Rounds = new PanelConfig(),
            DataDir = _data,
            Providers = [],
            QuestionConsult = new QuestionConsultSettings { Enabled = enabled, Rows = rows ?? TwoRows, QuestionsPerSession = perSession, RowBudget = rowBudget ?? TimeSpan.FromMinutes(5) },
        };

        return new AskHookConsultants(settings, launcher, _ => { Interlocked.Increment(ref _keyReads); return Task.FromResult(keys ?? VaultKeys.None("no vault in tests")); }, Logger.None, _ => null);
    }

    private ScriptedLauncher Scripted(Func<ScriptedLaunch, Task<ScriptedAnswer?>>? script = null) => new(_real, script ?? Agreeing);

    private static Task<ScriptedAnswer?> Agreeing(ScriptedLaunch launch) => Task.FromResult<ScriptedAnswer?>(
        launch.Request.Executable == "claude" ? ScriptedAnswer.Claude(Answer)
        : launch.Request.Executable == "codex" ? ScriptedAnswer.Codex(Answer)
        : null);

    private Task<AskHookConsulted> AskAsync(AskHookConsultants consultants, TimeSpan? remaining = null, CancellationToken ct = default) =>
        consultants.AskAsync(_repo.Path, "Question 1: Which color?", "The options again.", AskHookFixtures.SessionId, remaining ?? TimeSpan.FromSeconds(100), ct);

    [Fact]
    public async Task TheEnabledRows_RunInParallel_ThroughTheServiceOfTheTool_AndEveryLaunchedRowAnswers()
    {
        var launcher = Scripted();
        var consultants = Consultants(launcher, [.. TwoRows, Row("off", "claude", "opus", enabled: false)]);

        var consulted = await AskAsync(consultants, ct: TestContext.Current.CancellationToken);

        consulted.Reason.Should().BeEmpty();
        consulted.Launched.Select(r => r.RowId).Should().BeEquivalentTo(["sonnet", "astra"], "the row that is switched off is not launched and not counted");
        consulted.Launched.Should().OnlyContain(row => row.Text.Contains("\"labels\""));
        launcher.Vendors.Select(v => v.Request.Executable).Should().BeEquivalentTo(["claude", "codex"]);
    }

    [Fact]
    public async Task TheRecord_IsWrittenLikeAConsaskCall_AndMarkedAsAskedByTheHook()
    {
        var consultants = Consultants(Scripted());
        var consulted = await AskAsync(consultants, ct: TestContext.Current.CancellationToken);

        var record = consulted.Record!;

        record.SessionId.Should().Be(AskHookConsultants.RecordSession(AskHookFixtures.SessionId)).And.StartWith("ask-hook:");
        record.SessionId.Should().NotContain(AskHookFixtures.SessionId, "the Claude session id is never kept");
        record.Status.Should().Be(QuestionConsultStatuses.Answered);
        record.Question.Should().Contain("Which color?");
        consultants.Ended(consulted, QuestionOutcomes.AnsweredByHook);
        var onDisk = new QuestionConsultStore(_data, _ => { }, _ => { }).Read(record.Id);
        onDisk.Should().NotBeNull();
        onDisk!.Outcome.Should().Be(QuestionOutcomes.AnsweredByHook);
    }

    [Fact]
    public async Task EachRow_GetsTheTimeThatIsLeft_NeverMoreThanItsOwnRowBudget()
    {
        var launcher = Scripted();

        await AskAsync(Consultants(launcher), TimeSpan.FromSeconds(40), TestContext.Current.CancellationToken);

        launcher.Vendors.Should().NotBeEmpty();
        launcher.Vendors.Select(v => v.Request.Timeout).Should().OnlyContain(t => t <= TimeSpan.FromSeconds(35), "40 seconds left minus the margin of 5");

        var short1 = Scripted();
        await AskAsync(Consultants(short1, rowBudget: TimeSpan.FromSeconds(20)), TimeSpan.FromSeconds(100), TestContext.Current.CancellationToken);

        short1.Vendors.Select(v => v.Request.Timeout).Should().OnlyContain(t => t <= TimeSpan.FromSeconds(20), "the row's own budget is the smaller number");
    }

    [Fact]
    public async Task WithTooLittleTimeLeft_NoRowIsStarted()
    {
        var launcher = Scripted();

        var consulted = await AskAsync(Consultants(launcher), TimeSpan.FromSeconds(12), TestContext.Current.CancellationToken);

        consulted.Reason.Should().Be(AskHookFailures.Deadline);
        launcher.Vendors.Should().BeEmpty();
    }

    [Fact]
    public async Task AtTheDeadline_TheRowsAreCancelled_AndTheCallEndsAtOnce()
    {
        var launcher = Scripted(_ => Task.FromResult<ScriptedAnswer?>(ScriptedAnswer.Hangs()));
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var started = DateTime.UtcNow;

        try
        {
            var consulted = await AskAsync(Consultants(launcher), ct: deadline.Token);
            consulted.Launched.Should().OnlyContain(row => row.Text.Length == 0, "a row that was stopped has no answer");
        }
        catch (OperationCanceledException)
        {
            // The cancellation reached the leaf call, which is what the kill of the process tree rides on; the mode catches it and exits 0.
        }

        (DateTime.UtcNow - started).Should().BeLessThan(TimeSpan.FromSeconds(20), "a row that hangs for a day does not hold the call past the deadline");
    }

    [Fact]
    public async Task ConsaskSwitchedOff_GivesNoAnswer_AndNothingIsSent()
    {
        var launcher = Scripted();

        var consulted = await AskAsync(Consultants(launcher, enabled: false), ct: TestContext.Current.CancellationToken);

        consulted.Reason.Should().Be(HookConsulted.Off);
        launcher.Vendors.Should().BeEmpty();
        Directory.Exists(Path.Combine(_data, "question-consults")).Should().BeFalse("no record of a question that was never asked");
    }

    [Fact]
    public async Task NoRowEnabled_GivesNoAnswer_AndNothingIsSent()
    {
        var launcher = Scripted();

        var consulted = await AskAsync(Consultants(launcher, [Row("off", "claude", "sonnet", enabled: false)]), ct: TestContext.Current.CancellationToken);

        consulted.Reason.Should().Be(HookConsulted.NoRow);
        launcher.Vendors.Should().BeEmpty();
    }

    [Fact]
    public async Task ASpentQuota_GivesNoAnswer_AndNothingIsSentTheSecondTime()
    {
        var launcher = Scripted();
        var consultants = Consultants(launcher, perSession: 1);
        (await AskAsync(consultants, ct: TestContext.Current.CancellationToken)).Reason.Should().BeEmpty();
        var launched = launcher.Vendors.Count;

        var second = await AskAsync(consultants, ct: TestContext.Current.CancellationToken);

        second.Reason.Should().Be(HookConsulted.QuotaSpent);
        launcher.Vendors.Count.Should().Be(launched);
    }

    [Fact]
    public async Task APathThatIsNoRepository_GivesNoAnswer_AndNothingIsSent()
    {
        var launcher = Scripted();
        var nowhere = TempDir.For("coai-askhook-norepo-");

        var consulted = await Consultants(launcher).AskAsync(nowhere.Path, "Question 1: Which color?", "The options again.", AskHookFixtures.SessionId, TimeSpan.FromSeconds(100), TestContext.Current.CancellationToken);

        consulted.Reason.Should().Be(HookConsulted.NoRepository);
        launcher.Vendors.Should().BeEmpty();
        nowhere.Dispose();
    }

    [Fact]
    public async Task ARowThatFails_IsCountedAsLaunched_WithNoText()
    {
        var launcher = Scripted(launch => Task.FromResult<ScriptedAnswer?>(launch.Request.Executable == "claude" ? ScriptedAnswer.Claude(Answer) : launch.Request.Executable == "codex" ? new ScriptedAnswer(ExitCode: 3, StdErr: "boom") : null));

        var consulted = await AskAsync(Consultants(launcher), ct: TestContext.Current.CancellationToken);

        consulted.Launched.Should().HaveCount(2, $"reason: {consulted.Reason}, rows: {string.Join(", ", consulted.Record?.Rows.Select(r => r.RowId + "=" + r.Status) ?? [])}");
        consulted.Launched.Count(row => row.Text.Length == 0).Should().Be(1);
    }

    [Fact]
    public async Task NoSecretValueIsInArgvOrInThePrompt_WhenTheVaultHoldsKeys()
    {
        const string secret = "sk-test-0123456789-not-a-real-key";
        var launcher = Scripted();
        var keys = new VaultKeys(new Dictionary<string, string> { ["claude"] = secret, ["codex"] = secret }, string.Empty);

        await AskAsync(Consultants(launcher, keys: keys), ct: TestContext.Current.CancellationToken);

        launcher.Vendors.Should().NotBeEmpty();
        launcher.Vendors.Should().OnlyContain(v => !v.Request.Arguments.Any(a => a.Contains(secret)) && !v.Prompt.Contains(secret));
    }

    [Fact]
    public async Task ARefusedRow_IsAFailedRow_ItCountsAsLaunched_WithNoText()
    {
        var launcher = Scripted();
        var secretShape = "Should I use the key sk-ant-api03-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA for this?";

        var consulted = await Consultants(launcher).AskAsync(_repo.Path, secretShape, "The options again.", AskHookFixtures.SessionId, TimeSpan.FromSeconds(100), TestContext.Current.CancellationToken);

        consulted.Reason.Should().BeEmpty();
        consulted.Record!.Rows.Should().OnlyContain(row => row.Status == RowOutcomes.Refused, "the secret check refused every row");
        consulted.Launched.Should().HaveCount(2, "a refused row is a failed row and is in the count (SPEC decision 2, D3)");
        consulted.Launched.Should().OnlyContain(row => row.Text.Length == 0);
        launcher.Vendors.Should().BeEmpty("a refused row is launched by nobody");
    }

    [Fact]
    public async Task TheVaultIsReadOnlyWhenARowWillRun()
    {
        var offConsask = Scripted();
        await AskAsync(Consultants(offConsask, enabled: false), ct: TestContext.Current.CancellationToken);
        await AskAsync(Consultants(offConsask, [Row("off", "claude", "sonnet", enabled: false)]), ct: TestContext.Current.CancellationToken);
        _keyReads.Should().Be(0, "consask off, or no row on: no key reader starts for nothing");

        await AskAsync(Consultants(Scripted()), ct: TestContext.Current.CancellationToken);

        _keyReads.Should().Be(1);
    }

    [Fact]
    public void TheSameRowIdTwice_DoesNotStopTheNoticeOfAnAnsweredCall()
    {
        var consulted = new AskHookConsulted(string.Empty, null, [new AskHookRowAnswer("a", "m1", "x"), new AskHookRowAnswer("a", "m2", "y")]);

        consulted.ModelOfRow.Should().ContainSingle().Which.Value.Should().Be("m1");
    }
}
