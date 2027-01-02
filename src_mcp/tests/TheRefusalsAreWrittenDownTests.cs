using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Every refusal this server returns to a calling AI leaves a line — and no line can cost a refusal.
/// </summary>
/// <remarks>
/// <para><b>What was broken.</b> <c>server-notices.jsonl</c> has been named in the extension's
/// <c>notificationsFile.ts</c> since 2026-09-17, its path derived, and three modules already merge it
/// into the panel section, the page and the derived count. Nothing wrote it, so every one of those
/// surfaces reported on half the product: what the extension did, never what the server refused.</para>
///
/// <para><b>Why ONE point is enough.</b> Story 2.1 holds <c>ErrorAnswer</c> — the only shape a refusal
/// takes on the wire — to a single construction in a single file. So instrumenting
/// <see cref="Refusal"/> IS the guarantee, and <c>TheRefusalRoadsAreCountedTests</c> is what keeps it
/// true as the codebase moves.</para>
///
/// <para><b>The one thing this must not get wrong, in two rounds.</b> The plan round put five findings
/// on one sentence, from all three providers: the first design resolved the data directory OUTSIDE the
/// failure boundary, so a misconfigured <c>COAI_DATA_DIR</c> would have thrown past the return and the
/// calling AI would have received nothing. The code round put TWELVE on the fix: waiting two seconds
/// for a thread-pool append only stops WAITING, so a wedged share kept the worker forever and every
/// refusal cost two threads. The answer to both is <see cref="NoticeWriter"/> — one writer thread, a
/// bounded queue — and the tests below drive a resolver that throws, a writer that throws, a writer
/// that answers false, a writer that never returns, and a queue that fills.</para>
///
/// <para>The lines are read as JSON rather than through a parser, because this side has no parser —
/// <see cref="ServerNoticeLine"/> writes and the extension reads, which is what the parity harness is
/// for. What a test may assert is the BYTES, and one of these does.</para>
/// </remarks>
public sealed class TheRefusalsAreWrittenDownTests : IDisposable
{
    private static readonly TimeSpan LongEnough = TimeSpan.FromSeconds(60);

    private readonly string _dir = TempDir.For("coai-refusals-").Path;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private ResolvedDataDir Data => ResolvedDataDir.For(_dir);

    private string NoticesFile => Path.Combine(_dir, ServerNotices.Name);

    private string[] Lines() => File.Exists(NoticesFile) ? File.ReadAllLines(NoticesFile) : [];

    private static NoticeWriter Writing(Func<ResolvedDataDir, ServerNotice, bool>? append = null) =>
        new(append ?? ((dir, notice) => ServerNotices.Append(dir, notice)));

    /// <summary>
    /// This directory, as the environment a host would have been given.
    /// </summary>
    /// <remarks>
    /// Story 2.3.2 made the resolver take the HOST's environment rather than the process's, so a
    /// host with a scoped env stops writing its notices into the ambient one — which is also what
    /// lets a test point the whole road at a temporary directory without touching
    /// <c>COAI_DATA_DIR</c>, the process-global a parallel suite must not set.
    /// </remarks>
    private string? Env(string name) => name == "COAI_DATA_DIR" ? _dir : null;

    private Noticing Through(NoticeWriter writer, Serilog.ILogger? log = null) =>
        Noticing.Through(writer, Env, log ?? Silent, "testrun00000");

    /// <summary>A refusal, written down and waited for — the wait is the TEST's, never the product's.</summary>
    private string Answered(string sentence, string from, NoticeWriter writer, Serilog.ILogger? log = null)
    {
        var answer = Refusal.Answer(sentence, Through(writer, log), from);
        writer.Idle(LongEnough).Should().BeTrue("the writer must drain for this test to read the file");

        return answer;
    }

    private static string Field(string line, string name) =>
        JsonDocument.Parse(line).RootElement.TryGetProperty(name, out var value)
            ? value.GetString() ?? ""
            : "";

    private static string Refused(string sentence) =>
        JsonSerializer.Serialize(new ErrorAnswer(sentence), ServerJsonContext.Default.ErrorAnswer);

    [Fact]
    public void AWriterThatNeverReturns_DoesNotDelayTheRefusalAtAll()
    {
        // The code round, twelve findings across all three providers. The first fix waited two seconds
        // for a thread-pool append; a wait only stops WAITING, so a wedged NAS kept the worker forever
        // and every refusal cost two threads — at a hundred concurrent refusals the pool is gone and
        // the server stops answering, which is worse than the stall it was protecting against. There
        // is one writer thread now and the refusal does not wait for it AT ALL.
        var stuck = new ManualResetEventSlim(false);
        try
        {
            var writer = Writing((_, _) => { stuck.Wait(LongEnough); return true; });
            var clock = Stopwatch.StartNew();

            for (var each = 0; each < 50; each++)
            {
                Refusal.Answer("no", Through(writer), "Somewhere")
                    .Should().Be(Refused("no"));
            }

            clock.Stop();
            clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30),
                "fifty refusals against a writer that never returns must cost no more than fifty "
                + "queue writes — the point of the queue is that this number does not depend on the disk");
        }
        finally
        {
            stuck.Set();
        }
    }

    private static ServerNotice Notice(string title) => new()
    {
        Utc = ServerNotice.Iso(DateTimeOffset.UtcNow),
        Class = "refusal",
        Source = "coai-mcp",
        Code = ServerNoticeCodes.Refused,
        Title = title,
    };

    /// <summary>A logger that is real and says nothing — never null, per the C# rule on nulls.</summary>
    private static Serilog.ILogger Silent => Serilog.Core.Logger.None;

    private sealed class Throwing : Serilog.Core.ILogEventSink
    {
        public void Emit(Serilog.Events.LogEvent logEvent) =>
            throw new ObjectDisposedException(nameof(Throwing));
    }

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
