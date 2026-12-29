using System.Diagnostics;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A notice offered in the last second of a session still lands — and the promise says what it delivers.
/// </summary>
/// <remarks>
/// <para><b>What was broken.</b> <see cref="NoticeWriter.Offer"/> hands a record to one background
/// thread and returns; that is the whole point of it, and story 2.2's code round is why. But
/// <c>ServeAsync</c> has two clean exits — after <c>server.RunAsync()</c> and in the
/// <c>catch (IOException or ObjectDisposedException)</c> that is the ordinary "the client hung up"
/// road — and neither waited for the queue. A refusal answered as the client disconnects was a
/// refusal the panel never showed.</para>
///
/// <para><b>And two documents contradicted each other.</b> The plan and <c>module_server.md</c> both
/// said "every refusal now leaves a line" while <c>NoticeWriter</c>'s own docstring said a full queue
/// drops. §8 of the parent plan is about exactly that: a claim a list can make and a codebase can
/// quietly break. The promise is one paragraph now, and it says what is delivered.</para>
///
/// <para><b>What the plan round changed.</b> Thirteen findings, all accepted, and three of them were
/// the same thing: waiting on the in-flight COUNT is not waiting on the writer. If an append hangs,
/// the count never reaches zero and the draining task is still holding the file when the process
/// leaves. <see cref="NoticeWriter.Drain"/> waits on the TASK. codex added the honest name: a record
/// dequeued and mid-append may already be on disk, so what the drain answers is what is
/// UNRESOLVED, not what is lost.</para>
/// </remarks>
public sealed class TheWriterDrainsBeforeTheProcessLeavesTests : IDisposable
{
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);

    private readonly string _dir = TempDir.For("coai-drain-").Path;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private ResolvedDataDir Data => ResolvedDataDir.For(_dir);

    private string[] Lines()
    {
        var file = Path.Combine(_dir, ServerNotices.Name);

        return File.Exists(file) ? File.ReadAllLines(file) : [];
    }

    private static NoticeWriter Writing(Func<ResolvedDataDir, ServerNotice, bool>? append = null) =>
        new(append ?? ((dir, notice) => ServerNotices.Append(dir, notice)));

    private static ServerNotice Notice(string title) => new()
    {
        Utc = ServerNotice.Iso(DateTimeOffset.UtcNow),
        Class = "refusal",
        Source = "coai-mcp",
        Code = ServerNoticeCodes.Refused,
        Title = title,
    };

    private bool Offer(NoticeWriter writer, string title, Serilog.ILogger? log = null) =>
        writer.Offer(() => Data, Notice(title), log ?? Silent);

    [Fact]
    public void AWriterThatHangs_DoesNotHoldTheProcess()
    {
        // Three findings of the plan round were the same thing: waiting on the in-flight COUNT is not
        // waiting on the writer. An append that hangs never decrements it, so the wait has to be on
        // the task and it has to be bounded. The comparison is against a GENEROUS ceiling rather than
        // the bound itself — a test that asserts "returned within 200 ms" of a 200 ms bound is a test
        // that fails on a loaded machine and proves nothing on a fast one.
        var stuck = new ManualResetEventSlim(false);
        try
        {
            var wedged = Writing((_, _) => { stuck.Wait(Generous); return true; });
            Offer(wedged, "into the void");
            var clock = Stopwatch.StartNew();

            var unresolved = wedged.Drain(TimeSpan.FromMilliseconds(200));

            clock.Stop();
            unresolved.Should().BeGreaterThan(0, "the notice is unresolved, and the count says so");
            clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10),
                "a wedged share must not hold a process that is trying to leave");
        }
        finally
        {
            stuck.Set();
        }
    }

    private static Serilog.ILogger Silent => Serilog.Core.Logger.None;

    private static Serilog.ILogger Watching(List<string> said) =>
        new Serilog.LoggerConfiguration().WriteTo.Sink(new Collecting(said)).CreateLogger();

    private sealed class Collecting(List<string> said) : Serilog.Core.ILogEventSink
    {
        public void Emit(Serilog.Events.LogEvent logEvent)
        {
            lock (said)
            {
                said.Add(logEvent.RenderMessage());
            }
        }
    }
}
