using System.Diagnostics;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server;

namespace CoaiMcp.Hooks;

/// <summary>What the mode knows about this start, handed to the factory of the road.</summary>
/// <param name="Configuration">The layered settings: the environment over the settings file of the data folder.</param>
internal sealed record AskHookRun(Func<string, string?> Env, Func<string, string?> Configuration, string DataDir, string WorkingDirectory);

/// <summary>
/// <c>coai-mcp --ask-hook</c>: the <c>PreToolUse</c> hook of <c>AskUserQuestion</c> (epoch 4 E1 SPEC B). A one-shot mode, chosen by <c>args[0]</c> before any
/// transport is opened; its stdout is its entire interface.
/// </summary>
/// <remarks>
/// <para><b>Exit 0 always</b>, and stdout holds <b>one JSON object or nothing</b>. Bad input, an exception, the switch <c>COAI_ASK_HOOK=0</c>, a missing named
/// data root and the deadline all end the same way: exit 0, empty stdout, and Claude Code shows its own widget. The hook FAILS OPEN. The rule names 64 and only
/// 64 for "never heard of that mode" (PROJECT.md): this mode knows itself, so it answers nothing else than 0.</para>
/// <para><b>The order is the contract.</b> Read stdin (at most <see cref="AskHookLimits.MaxStdinBytes"/>, at most <see cref="StdinLimit"/>) → strict parse →
/// the question → the named data root and the switch → ONLY THEN the window store. A call with no legal session id, or with two equal question texts, reads
/// and makes no file and no folder under <c>ask-hook/</c>.</para>
/// <para><b>The deadline</b> is <see cref="Deadline"/> (the hook timeout of 120 seconds minus 15) and starts with the PROCESS, not with this method; it covers
/// the read of stdin. At the deadline the token fires, the launcher kills every row's process tree, and the mode waits at most <see cref="KillGrace"/> for it.
/// The read of stdin is not cancellable on a pipe, so it runs on a pool thread that is simply left behind when the limit passes — the process ends anyway.</para>
/// <para>Notes go to stderr and carry counts, sizes and closed code words only: no value of stdin is written to a log.</para>
/// </remarks>
internal static class AskHookMode
{
    public const string Argument = "--ask-hook";

    /// <summary>The switch. <c>0</c> (or <c>false</c>) turns the hook off without a new install; read like every other setting, from the layered configuration.</summary>
    public const string SwitchKey = "COAI_ASK_HOOK";

    /// <summary>The hook timeout of the installed handler (120 seconds) minus 15 seconds for the process to end.</summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(105);

    /// <summary>The read of stdin alone: Claude Code writes the payload at once, so five seconds with nothing more means it will not.</summary>
    public static readonly TimeSpan StdinLimit = TimeSpan.FromSeconds(5);

    /// <summary>What the mode waits for the road to end after the deadline fired.</summary>
    public static readonly TimeSpan KillGrace = TimeSpan.FromSeconds(3);

    /// <summary>How old this process is — the deadline starts then. A clock that cannot say gives zero.</summary>
    public static TimeSpan ProcessAge()
    {
        try
        {
            var age = DateTime.UtcNow - Process.GetCurrentProcess().StartTime.ToUniversalTime();

            return age < TimeSpan.Zero ? TimeSpan.Zero : age > StdinLimit ? StdinLimit : age;
        }
        catch (Exception)
        {
            // Any reason: the age is only a way to start the deadline earlier; the process must not end for it.
            return TimeSpan.Zero;
        }
    }

    /// <summary>
    /// The whole process of the mode, from what <c>Program</c> hands over: EVERY road ends with exit 0 and nothing else on stdout, also a road that fails before
    /// <see cref="RunAsync"/> starts — the working folder that is gone, a stdin that cannot be opened, a signal that cannot be registered, a stderr that is closed.
    /// <c>Program.Main</c>'s own catch would answer 70 (<c>HostCrash</c>), which this mode never does (security verify, the exit-70 question).
    /// </summary>
    /// <param name="prepare">What the process does before anything is read: it takes the data folder of its command line into its environment. A fault of it is a fault of the mode.</param>
    public static async Task<int> StartAsync(
        Action<string> note, Func<Stream> openStdin, Func<TextWriter> openStdout, Func<string, string?> env, Func<string> currentDirectory, TimeProvider clock, Func<TimeSpan> processAge,
        Func<AskHookRun, Task<IAskHookRoad>>? roadFor = null, Action? prepare = null)
    {
        var quiet = Quiet(note);
        try
        {
            prepare?.Invoke();
            using var stopping = new CancellationTokenSource();
            using var signals = Runners.Processes.StopSignals.Into(stopping);

            return await RunAsync(openStdin(), openStdout(), quiet, env, currentDirectory(), clock, processAge(), roadFor, stopping.Token);
        }
        catch (Exception e)
        {
            quiet($"ask-hook: nothing printed, {e.GetType().Name}");

            return 0;
        }
    }

    /// <summary>A note that can never throw: a closed or full stderr is not a reason to end with another exit code.</summary>
    private static Action<string> Quiet(Action<string> note) => text =>
    {
        try
        {
            note(text);
        }
        catch (Exception)
        {
            // Nothing to say it to.
        }
    };

    /// <param name="roadFor">How the answer road is made once the call is known to be worth answering; null is the production road.</param>
    public static async Task<int> RunAsync(
        Stream stdin, TextWriter stdout, Action<string> note, Func<string, string?> env, string workingDirectory,
        TimeProvider clock, TimeSpan processAge, Func<AskHookRun, Task<IAskHookRoad>>? roadFor = null, CancellationToken stopping = default)
    {
        note = Quiet(note);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        deadline.CancelAfter(Deadline - processAge);
        try
        {
            await RunInsideAsync(stdin, stdout, note, env, workingDirectory, clock, roadFor ?? (run => AskHookRoadFactory.ForThisMachineAsync(run, note, clock, deadline.Token)), deadline.Token);
        }
        catch (Exception e)
        {
            // The outermost edge: nothing leaves this mode but exit 0 (SPEC B). Only the type is said — the message may hold a path.
            note($"ask-hook: nothing printed, {e.GetType().Name}");
        }

        return 0;
    }

    private static async Task RunInsideAsync(
        Stream stdin, TextWriter stdout, Action<string> note, Func<string, string?> env, string workingDirectory,
        TimeProvider clock, Func<AskHookRun, Task<IAskHookRoad>> roadFor, CancellationToken ct)
    {
        var bytes = await ReadStdinAsync(stdin, ct);
        if (bytes is null)
        {
            note("ask-hook: nothing printed, stdin was too big, too slow or unreadable");

            return;
        }

        var parsed = AskHookInput.Parse(bytes, AskHookSpikeFacts.AnswerModes);
        if (parsed is not AskHookInputResult.Accepted accepted)
        {
            note($"ask-hook: nothing printed, input refused ({(parsed as AskHookInputResult.Refused)?.Why}), {bytes.Length} bytes");

            return;
        }

        var dataDir = PanelSettings.DataDirectoryFor(env).Path;
        if (PanelSettings.NamedRootMissing(env, File.GetAttributes).Length > 0)
        {
            note("ask-hook: nothing printed, the named data folder is missing");

            return;
        }

        var configuration = SettingsFile.Layer(dataDir, env, note);
        if (!PanelSettings.NotSwitchedOff(configuration, SwitchKey) || IsSwitchedOffByAnyOtherSpelling(configuration(SwitchKey)))
        {
            return;
        }

        var road = await roadFor(new AskHookRun(env, configuration, dataDir, workingDirectory));
        if (road.Ask(accepted.Call) is not AskHookAsk.Question question)
        {
            note("ask-hook: nothing printed, the question cannot be asked as it is");

            return;
        }

        await WinnerAnswersAsync(new QuestionWindowStore(dataDir, clock), road, accepted.Call, question, stdout, note, ct);
    }

    private static async Task WinnerAnswersAsync(
        QuestionWindowStore store, IAskHookRoad road, AskHookCall call, AskHookAsk.Question question, TextWriter stdout, Action<string> note, CancellationToken ct)
    {
        if (store.TryReserve(call.SessionId, ct) is WindowDecision.NotWinner notWinner)
        {
            note($"ask-hook: nothing printed, {notWinner.Why}");

            return;
        }

        var answering = AnswerSafelyAsync(road, call, question, ct);
        // The deadline fired: the road kills its rows. Wait for that, but never longer than the grace.
        if (await Task.WhenAny(answering, GraceAfterAsync(ct)) != answering)
        {
            road.Failed(AskHookFailures.Deadline, "The deadline came and the rows did not stop in time; the person got the widget.");

            return;
        }

        if (await answering is { } answer)
        {
            Print(stdout, answer, road, note);
        }
    }

    /// <summary>The road, with an exception of its own turned into the failure notice and "nothing printed" (security verify E1S-2, E1S-7).</summary>
    private static async Task<AskHookAnswer?> AnswerSafelyAsync(IAskHookRoad road, AskHookCall call, AskHookAsk.Question question, CancellationToken ct)
    {
        try
        {
            return await road.AnswerAsync(call, question, Deadline, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            road.Failed(AskHookFailures.Deadline, "The deadline came while the rows ran; every row was stopped and the person got the widget.");

            return null;
        }
        catch (Exception e)
        {
            road.Failed(AskHookFailures.Unexpected, $"The hook stopped on a fault ({e.GetType().Name}); the person got the widget.");

            return null;
        }
    }

    /// <summary>
    /// For THIS switch a typo must not keep the hook on (security verify E1S-8): the value is trimmed, and <c>off</c> and <c>no</c> read as off like <c>0</c> and <c>false</c>.
    /// </summary>
    private static bool IsSwitchedOffByAnyOtherSpelling(string? value) =>
        value?.Trim().ToLowerInvariant() is "0" or "false" or "off" or "no";

    /// <summary>Ends <see cref="KillGrace"/> after the deadline token fired — and never before it: until then it waits for the token.</summary>
    private static async Task GraceAfterAsync(CancellationToken deadline)
    {
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, deadline);
        }
        catch (OperationCanceledException)
        {
            // The deadline fired: that is the signal this wait exists for.
        }

        // The process ends after this; a token that cannot be cancelled here would be the grace for nothing.
        await Task.Delay(KillGrace, CancellationToken.None);
    }

    private static void Print(TextWriter stdout, AskHookAnswer answer, IAskHookRoad road, Action<string> note)
    {
        try
        {
            stdout.WriteLine(answer.Json);
            stdout.Flush();
        }
        catch (Exception e)
        {
            // The outermost edge of the mode: whatever stops the write, the answer was not delivered.
            note($"ask-hook: the output could not be written, {e.GetType().Name}");
            road.Failed(AskHookFailures.OutputNotWritten, "The answer could not be written to the hook's output; the person got the widget.");

            return;
        }

        answer.Delivered();
    }

    /// <summary>Stdin up to <see cref="AskHookLimits.MaxStdinBytes"/> within <see cref="StdinLimit"/>, or null: too big, too slow, or cancelled.</summary>
    internal static async Task<byte[]?> ReadStdinAsync(Stream stdin, CancellationToken ct)
    {
        // No token: a read of a pipe cannot be cancelled. A read that never ends is left on its pool thread, and the process ends without it.
        var reading = Task.Run(() => ReadAll(stdin), CancellationToken.None);
        // When the limit wins, nobody awaits this task. A later fault of the read is observed here, so it is never unobserved.
        _ = reading.ContinueWith(
            t => _ = t.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        try
        {
            return await Task.WhenAny(reading, Task.Delay(StdinLimit, ct)) == reading ? await reading : null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private static byte[]? ReadAll(Stream stdin)
    {
        var all = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = stdin.Read(buffer, 0, buffer.Length)) > 0)
        {
            all.Write(buffer, 0, read);
            if (all.Length > AskHookLimits.MaxStdinBytes)
            {
                return null;
            }
        }

        return all.ToArray();
    }
}
