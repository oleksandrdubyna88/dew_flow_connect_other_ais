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

    private sealed class ThrowingWriter : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override void WriteLine(string? value) => throw new IOException("the pipe is closed");

        public override void Flush() => throw new IOException("the pipe is closed");
    }

    private async Task<(int Code, string Out)> RunAsync(StandinRoad road, TextWriter? stdout = null, TimeSpan? age = null)
    {
        var buffer = new StringWriter();
        var code = await AskHookMode.RunAsync(Stdin(), stdout ?? buffer, _notes.Add, Env, _data.Path, TimeProvider.System, age ?? TimeSpan.Zero, _ => Task.FromResult<IAskHookRoad>(road));

        return (code, buffer.ToString());
    }

    [Fact]
    public async Task ARoadThatThrows_ExitsZero_PrintsNothing_AndWritesTheFailureNotice()
    {
        var road = new StandinRoad(Fine, () => throw new InvalidOperationException("a fault of the road"));

        var (code, output) = await RunAsync(road);

        code.Should().Be(0);
        output.Should().BeEmpty();
        road.Failures.Should().Equal(AskHookFailures.Unexpected);
        _notes.Should().NotContain(note => note.Contains("a fault of the road"), "only the type of the fault is said, never its text");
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

    [Fact]
    public async Task AStdoutThatFails_ExitsZero_WritesTheOutputNotWrittenNotice_AndNeverCallsDelivered()
    {
        var delivered = 0;
        var road = new StandinRoad(Fine, () => Task.FromResult<AskHookAnswer?>(new AskHookAnswer("{}", () => delivered++)));

        var (code, _) = await RunAsync(road, new ThrowingWriter());

        code.Should().Be(0);
        road.Failures.Should().Equal(AskHookFailures.OutputNotWritten);
        delivered.Should().Be(0, "the notice and the mark on the record come only after the answer left the process");
    }

    [Fact]
    public async Task AnAnswerThatIsPrinted_CallsDeliveredOnce_AfterThePrint()
    {
        var delivered = 0;
        var road = new StandinRoad(Fine, () => Task.FromResult<AskHookAnswer?>(new AskHookAnswer("{\"a\":1}", () => delivered++)));

        var (code, output) = await RunAsync(road);

        code.Should().Be(0);
        output.Trim().Should().Be("{\"a\":1}");
        delivered.Should().Be(1);
    }

    [Theory]
    [InlineData("question-too-long")]
    [InlineData("secret-shape")]
    public async Task AQuestionTheRoadRefuses_MakesNoFileUnderAskHook_AndNeverAsksTheRows(string why)
    {
        var asked = 0;
        var road = new StandinRoad(() => new AskHookAsk.Refused(why), () => { asked++; return Task.FromResult<AskHookAnswer?>(null); });

        var (code, output) = await RunAsync(road);

        code.Should().Be(0);
        output.Should().BeEmpty();
        asked.Should().Be(0);
        Directory.Exists(AskHookFolder).Should().BeFalse("the question is judged BEFORE the window store is touched");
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

    [Fact]
    public async Task AWorkingFolderThatIsGone_ExitsZero_NotTheCrashExit70()
    {
        var (code, output) = await StartAsync(cwd: () => throw new DirectoryNotFoundException("the folder was deleted"));

        code.Should().Be(0);
        output.Should().BeEmpty();
    }

    [Fact]
    public async Task AStdinThatCannotBeOpened_ExitsZero()
    {
        var (code, output) = await StartAsync(stdin: () => throw new IOException("no stdin"));

        code.Should().Be(0);
        output.Should().BeEmpty();
    }

    [Fact]
    public async Task AStderrThatThrows_ExitsZero_OnEveryRoadThatNotesSomething()
    {
        var (code, output) = await StartAsync(stdin: () => throw new IOException("no stdin"), note: _ => throw new IOException("stderr is closed"));
        var (code2, output2) = await StartAsync(stdin: () => new MemoryStream("not json"u8.ToArray()), note: _ => throw new IOException("stderr is closed"));

        (code, code2).Should().Be((0, 0));
        (output + output2).Should().BeEmpty();
    }

    [Fact]
    public async Task TheProcessAgeThatThrows_ExitsZero()
    {
        var buffer = new StringWriter();

        var code = await AskHookMode.StartAsync(_notes.Add, () => Stdin(), () => buffer, Env, () => _data.Path, TimeProvider.System, () => throw new InvalidOperationException("no clock"));

        code.Should().Be(0);
        buffer.ToString().Should().BeEmpty();
    }

    [Fact]
    public void TheAgeOfTheProcess_NeverThrows()
    {
        var age = AskHookMode.ProcessAge;

        age.Should().NotThrow();
    }

    [Fact]
    public async Task OnTheNormalRoad_StartAsyncPrintsTheAnswer_AndExitsZero()
    {
        var buffer = new StringWriter();
        var road = new StandinRoad(Fine, () => Task.FromResult<AskHookAnswer?>(new AskHookAnswer("{\"ok\":true}", () => { })));

        var code = await AskHookMode.StartAsync(_notes.Add, () => Stdin(), () => buffer, Env, () => _data.Path, TimeProvider.System, () => TimeSpan.Zero, _ => Task.FromResult<IAskHookRoad>(road));

        code.Should().Be(0);
        buffer.ToString().Trim().Should().Be("{\"ok\":true}");
    }

    [Fact]
    public async Task AStdoutThatCannotBeOpened_ExitsZero_BecauseTheReadIsInsideTheCatch()
    {
        var (code, output) = await StartAsync(stdout: () => throw new IOException("stdout is closed"));

        code.Should().Be(0);
        output.Should().BeEmpty();
    }
}
