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
}
