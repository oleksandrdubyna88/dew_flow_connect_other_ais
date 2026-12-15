using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Ten parallel calls of one session (epoch 4 E1 s3 t4): exactly one answers, nine print nothing, ten times in a row. The rows are the FAKE CLI; no paid call.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheAskHookHasOneWinnerTests : IAsyncLifetime
{
    private readonly string _home = TempDir.For("coai-askhook-win-home-").Path;
    private TempGitRepo _repo = null!;
    private IDisposable _steering = FakeCliSteering.Unwritten;

    public async ValueTask InitializeAsync()
    {
        _repo = await AskHookProcess.RepoAsync();
        _steering = FakeCliSteering.Write(new Dictionary<string, string> { ["FAKECLI_OUTFILE_TEXT"] = AskHookProcess.AnswerFor("Red") });
    }

    public async ValueTask DisposeAsync()
    {
        _steering.Dispose();
        await _repo.DisposeAsync();
        try
        {
            Directory.Delete(_home, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    [Fact]
    public async Task TenProcessesOfOneSession_OneJsonObjectAndNineEmptyOutputs_TenTimesInARow()
    {
        for (var round = 0; round < 10; round++)
        {
            using var data = TempDir.For("coai-askhook-win-data-");
            var gate = new Barrier(10);
            // Ten threads of their own: the barrier needs all ten blocked at once, and the pool starts only as many as the machine has cores.
            var tasks = Enumerable.Range(0, 10).Select(_ => Task.Factory.StartNew(() =>
            {
                var info = AskHookProcess.StartInfo(data.Path, _home, _repo.Path, AskHookProcess.RowsJson(1));
                gate.SignalAndWait();

                return AskHookProcess.Run(info, AskHookFixtures.Bytes(AskHookFixtures.OneQuestionCall()));
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

            var runs = await Task.WhenAll(tasks);

            runs.Should().OnlyContain(r => r.Code == 0, $"round {round}: every call exits 0");
            runs.Count(r => r.Out.Length > 0).Should().Be(1, $"round {round}: exactly one stdout JSON; stderr of the others: {string.Join(" | ", runs.Select(r => r.Err.Trim()).Take(3))}");
            runs.Count(r => r.Out.Length == 0).Should().Be(9, $"round {round}");
            runs.Single(r => r.Out.Length > 0).Out.Should().Contain("\"permissionDecision\":\"allow\"");
            Directory.GetFiles(Path.Combine(data.Path, "ask-hook"), "*.json").Should().ContainSingle($"round {round}");
        }
    }
}
