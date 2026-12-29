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
    public async Task ConsaskSwitchedOff_GivesNoAnswer_AndNothingIsSent()
    {
        var launcher = Scripted();

        var consulted = await AskAsync(Consultants(launcher, enabled: false), ct: TestContext.Current.CancellationToken);

        consulted.Reason.Should().Be(HookConsulted.Off);
        launcher.Vendors.Should().BeEmpty();
        Directory.Exists(Path.Combine(_data, "question-consults")).Should().BeFalse("no record of a question that was never asked");
    }
}
