using System.Diagnostics;

namespace CoaiMcp.Server;

/// <summary>
/// What a worker tells its supervisor while it runs, in a local file of its own (<c>progress/&lt;run&gt;.json</c>): the phase, the files done and the bytes whose hash
/// or write has FINISHED, and a beat. The supervisor owns <c>state.json</c>; a late worker can therefore never overwrite a newer run's state with its own beat.
/// </summary>
/// <remarks>
/// The stall limit reads <see cref="BytesDone"/> only. A beat that goes on while the byte count does not move is exactly a worker blocked in a call on the share, and
/// the supervisor treats it as no progress. The beat is a separate task so that the file keeps changing while the worker is blocked: a status reader sees "alive,
/// not moving", and a worker that cannot write its beat at all is seen as stalled the same way.
/// </remarks>
internal sealed class BackupProgressReporter(BackupLayout layout, string runId, TimeProvider clock, TimeSpan beatEvery) : IDisposable
{
    private readonly object _gate = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly int _pid = Environment.ProcessId;
    private readonly DateTimeOffset _startedUtc = StartOf(Environment.ProcessId, clock);
    private string _phase = "starting";
    private int _files;
    private long _bytes;
    private Task _beat = Task.CompletedTask;

    public long BytesDone => Interlocked.Read(ref _bytes);

    /// <summary>The number of files the run has finished (copied, carried or counted).</summary>
    public int Files => Volatile.Read(ref _files);

    /// <summary>Starts the beat; call once.</summary>
    public void Begin()
    {
        Write(null);
        _beat = Task.Run(BeatAsync, CancellationToken.None);
    }

    public void Phase(string phase)
    {
        lock (_gate)
        {
            _phase = phase;
        }

        Write(null);
    }

    public void AddBytes(int count) => Interlocked.Add(ref _bytes, count);

    public void FileDone() => Interlocked.Increment(ref _files);

    /// <summary>The last write: how the run ended. Stops the beat first, so no later beat can hide the result.</summary>
    public void Finish(BackupWorkerResult result)
    {
        Stop();
        Write(result);
    }

    private async Task BeatAsync()
    {
        using var timer = new PeriodicTimer(beatEvery, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(_stop.Token))
            {
                Write(null);
            }
        }
        catch (OperationCanceledException)
        {
            // the run ended
        }
    }

    private void Write(BackupWorkerResult? result)
    {
        lock (_gate)
        {
            try
            {
                BackupStateStore.WriteProgress(layout, new BackupProgress(runId, _pid, _startedUtc, _phase, Files, BytesDone, clock.GetUtcNow(), result));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The local disk refused one beat; the next one tries again, and a worker that cannot write at all is seen as stalled.
            }
        }
    }

    private void Stop()
    {
        _stop.Cancel();
        _beat.Wait(TimeSpan.FromSeconds(2), CancellationToken.None);
    }

    public void Dispose()
    {
        Stop();
        _stop.Dispose();
    }

    /// <summary>When this process started, as the operating system says — what a later run compares to tell this pid from a new one that reuses the number.</summary>
    internal static DateTimeOffset StartOf(int pid, TimeProvider clock)
    {
        try
        {
            using var process = Process.GetProcessById(pid);

            return new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            return clock.GetUtcNow();
        }
    }
}
