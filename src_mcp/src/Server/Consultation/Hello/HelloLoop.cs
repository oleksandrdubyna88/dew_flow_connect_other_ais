using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The background hellos of a serving coai-mcp (issue #1266): while there is work, it asks each consultant of its own kind of caller every
/// few minutes, so a caller learns in an instant who answers and never waits out a turn with one that does not.
/// </summary>
/// <remarks>
/// <para>ONE server of a side and a kind of caller does it: the one that holds the lock file. A held lock goes with its process, so nothing
/// has to be cleaned up after a crash. A server whose interval is zero never takes it.</para>
/// <para>The settings are read at every look, so a changed interval needs no restart.</para>
/// </remarks>
internal sealed class HelloLoop(Func<CancellationToken, ValueTask<PanelService>> service, Serilog.ILogger log, TimeProvider clock) : IDisposable
{
    /// <summary>How often the loop looks whether a hello is due. A look reads small local files and asks only the consultants whose hello is due.</summary>
    public static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(30);

    private FileStream? _held;

    public static Task RunInBackground(IPanelServiceSource source, Serilog.ILogger log, CancellationToken ct) =>
        Task.Run(() => RunAsync(source, log, ct), CancellationToken.None);

    private static async Task RunAsync(IPanelServiceSource source, Serilog.ILogger log, CancellationToken ct)
    {
        using var loop = new HelloLoop(source.CurrentAsync, log, TimeProvider.System);
        try
        {
            await source.Ready.WaitAsync(ct);
            using var beat = new PeriodicTimer(LookEvery);
            do
            {
                await loop.LookSafelyAsync(ct);
            }
            while (await beat.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception failure)
        {
            log.Warning("consultants' hello: not started, the server never became ready: {Why}", failure.Message);
        }
    }

    private async Task LookSafelyAsync(CancellationToken ct)
    {
        try
        {
            await LookAsync(ct);
        }
        catch (Exception failure) when (failure is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.Warning(failure, "consultants' hello: a look failed");
        }
    }

    /// <summary>One look: says the hellos that are due, and answers how many it said.</summary>
    internal async Task<int> LookAsync(CancellationToken ct)
    {
        var consultations = (await service(ct)).ConsultationsService;
        var desk = consultations.Hello;
        if (!consultations.SaysHello || !Holds(desk.Store, consultations.CallerKind))
        {
            return 0;
        }

        if (!desk.Store.WorkedWithin(HelloPace.QuietAfter, clock.GetUtcNow().UtcDateTime))
        {
            return 0;
        }

        var due = consultations.HelloSeats().Where(seat => desk.Due(seat) && !consultations.IsAsking(seat.Row.Provider)).ToList();

        return (await Task.WhenAll(due.Select(seat => AskedAloneAsync(desk, seat, ct)))).Count(asked => asked);
    }

    /// <summary>
    /// Says the hello unless another server is saying it: the consultants of two kinds of caller can be the same program, account and model, and one paid word is enough for both.
    /// </summary>
    private static async Task<bool> AskedAloneAsync(HelloDesk desk, HelloSeat seat, CancellationToken ct)
    {
        using var held = (desk.Store.Alone(seat) as Hold.Taken)?.Stream;
        if (held is null || !desk.Due(seat))
        {
            return false;
        }

        await desk.AskAsync(seat, ct);

        return true;
    }

    private bool Holds(HelloStore store, string callerKind)
    {
        if (_held is not null)
        {
            return true;
        }

        Directory.CreateDirectory(store.Folder);
        _held = HeldFile.TryHold(store.LockFor(callerKind));

        return _held is not null;
    }

    public void Dispose() => _held?.Dispose();
}

/// <summary>A service source that says coai is being worked with each time a tool asks for the service.</summary>
internal sealed class WorkedWith(IPanelServiceSource source) : IPanelServiceSource
{
    private static readonly TimeSpan SayAtMost = TimeSpan.FromMinutes(1);

    private long _said;

    public Task Ready => source.Ready;

    public async ValueTask<PanelService> CurrentAsync(CancellationToken ct = default)
    {
        var service = await source.CurrentAsync(ct);
        var last = Interlocked.Read(ref _said);
        if ((last == 0 || TimeProvider.System.GetElapsedTime(last) >= SayAtMost)
            && Interlocked.CompareExchange(ref _said, TimeProvider.System.GetTimestamp(), last) == last)
        {
            service.ConsultationsService.Hello.Store.Touch();
        }

        return service;
    }
}
