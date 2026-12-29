using System.Diagnostics;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The roads of <c>AskHookMode</c> AFTER the reservation, over the <c>roadFor</c> seam (security verify E1S-7): a road that throws, a road that does not end, a stdout that
/// fails, a question the road refuses — and every road that fails BEFORE the mode starts (the exit-70 question): each ends with exit 0 and nothing on stdout.
/// </summary>
public sealed class TheAskHookRoadsOfTheModeTests : IDisposable
{
    private readonly TempDir _data = TempDir.For("coai-askhook-roads-");
    private readonly List<string> _notes = [];

    public void Dispose() => _data.Dispose();

    private string? Env(string name) => name == "COAI_DATA_DIR" ? _data.Path : null;

    private static MemoryStream Stdin() => new(AskHookFixtures.Bytes(AskHookFixtures.OneQuestionCall()));

    private string AskHookFolder => Path.Combine(_data.Path, "ask-hook");

    private sealed class StandinRoad(Func<AskHookAsk> ask, Func<Task<AskHookAnswer?>> answer) : IAskHookRoad
    {
        public List<string> Failures { get; } = [];

        public AskHookAsk Ask(AskHookCall call) => ask();

        public Task<AskHookAnswer?> AnswerAsync(AskHookCall call, AskHookAsk.Question ask, TimeSpan remaining, CancellationToken ct) => answer();

        public void Failed(string reason, string detail) => Failures.Add(reason);
    }

    private static AskHookAsk Fine() => new AskHookAsk.Question("a question");

    private async Task<(int Code, string Out)> RunAsync(StandinRoad road, TextWriter? stdout = null, TimeSpan? age = null)
    {
        var buffer = new StringWriter();
        var code = await AskHookMode.RunAsync(Stdin(), stdout ?? buffer, _notes.Add, Env, _data.Path, TimeProvider.System, age ?? TimeSpan.Zero, _ => Task.FromResult<IAskHookRoad>(road));

        return (code, buffer.ToString());
    }

    [Fact]
    public async Task ARoadThatNeverEnds_ExitsZero_AfterTheGrace_PrintsNothing_AndWritesTheDeadlineNotice()
    {
        var never = new TaskCompletionSource<AskHookAnswer?>();
        var road = new StandinRoad(Fine, () => never.Task);
        var watch = Stopwatch.StartNew();

        var (code, output) = await RunAsync(road, age: AskHookMode.Deadline - TimeSpan.FromMilliseconds(300));

        watch.Stop();
        code.Should().Be(0);
        output.Should().BeEmpty();
        road.Failures.Should().Equal(AskHookFailures.Deadline);
        watch.Elapsed.Should().BeGreaterThanOrEqualTo(AskHookMode.KillGrace - TimeSpan.FromMilliseconds(200)).And.BeLessThan(TimeSpan.FromSeconds(15));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("false")]
    [InlineData(" Off ")]
    [InlineData("no")]
    public async Task TheSwitch_ReadsEveryUsualSpellingOfOff_AndMakesNoFile(string value)
    {
        var road = new StandinRoad(Fine, () => Task.FromResult<AskHookAnswer?>(new AskHookAnswer("{}", () => { })));
        var buffer = new StringWriter();

        var code = await AskHookMode.RunAsync(Stdin(), buffer, _notes.Add, name => name == "COAI_ASK_HOOK" ? value : Env(name), _data.Path, TimeProvider.System, TimeSpan.Zero, _ => Task.FromResult<IAskHookRoad>(road));

        code.Should().Be(0);
        buffer.ToString().Should().BeEmpty();
        Directory.Exists(AskHookFolder).Should().BeFalse();
    }

    // ---------- every road before the mode starts: the exit-70 question ----------

    private async Task<(int Code, string Out)> StartAsync(Func<Stream>? stdin = null, Func<string>? cwd = null, Action<string>? note = null, Func<TextWriter>? stdout = null)
    {
        var buffer = new StringWriter();
        var road = new StandinRoad(Fine, () => Task.FromResult<AskHookAnswer?>(null));
        var code = await AskHookMode.StartAsync(
            note ?? _notes.Add, stdin ?? (() => Stdin()), stdout ?? (() => buffer), Env, cwd ?? (() => _data.Path), TimeProvider.System, () => TimeSpan.Zero, _ => Task.FromResult<IAskHookRoad>(road));

        return (code, buffer.ToString());
    }
}
