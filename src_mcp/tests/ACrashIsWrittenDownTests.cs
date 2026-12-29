using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// An exception nothing else caught is written down, said REDACTED, flushed, and the exit is non-zero.
/// </summary>
/// <remarks>
/// <para><b>What was broken.</b> <c>Main</c> had no <c>try</c> and <c>ServeAsync</c> caught two types,
/// so any third exception escaped the process and the runtime printed it, unredacted, to the stderr an
/// MCP client keeps as this server's log — and the page never heard of it. (Story 3.2; defect 4.)</para>
/// <para>Two layers, because there are two moments: inside <c>ServeAsync</c> there is a logger and a
/// data directory, so the crash is logged redacted and written as a notice; before them — a data
/// directory that cannot be resolved is exactly such a throw — there is only stderr, and <c>Main</c>'s
/// last-resort catch says it there, redacted, and exits 70 all the same.</para>
/// </remarks>
[Collection("fakecli-env")] // the server child inherits our env; keep FAKECLI_* quiet around it
public sealed class ACrashIsWrittenDownTests : IDisposable
{
    /// <summary>A vendor-key shape the redactor knows, whose TAIL must never be seen again.</summary>
    private const string Tail = "abcdefghijklmnopqrstuvwxyz0123456789ABCD";

    private const string Secret = "sk-ant-api03-" + Tail;

    private readonly TempDir _dir = TempDir.For("coai-crash-");

    public void Dispose() => _dir.Dispose();

    private sealed class Boom(string message) : Exception(message);

    private static Serilog.Core.Logger Watching(List<Serilog.Events.LogEvent> said) =>
        new Serilog.LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(new Collecting(said)).CreateLogger();

    private sealed class Collecting(List<Serilog.Events.LogEvent> said) : Serilog.Core.ILogEventSink
    {
        public void Emit(Serilog.Events.LogEvent logEvent)
        {
            lock (said)
            {
                said.Add(logEvent);
            }
        }
    }

    private static Exception Thrown()
    {
        try
        {
            throw new Boom($"the vendor refused Authorization: Bearer {Secret}");
        }
        catch (Boom caught)
        {
            return caught; // thrown for real, so it carries frames
        }
    }

    // ---------- before there is a logger: Main's last resort, through the real binary ----------

    [Fact]
    public async Task AThrowBeforeTheLogExists_IsSaidRedacted_AndExitsSeventy()
    {
        // An unusable side throws while the data directory is resolved — before the logger, which is
        // rooted in that very directory — and its message quotes the value it refused.
        var info = new ProcessStartInfo(ServerBinary.Path)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.Environment["COAI_DATA_DIR"] = _dir.Path;
        info.Environment["COAI_DATA_SIDE"] = $"token {Secret}";
        info.Environment["COAI_TRANSLATOR_PROVIDER"] = "none";

        using var server = Process.Start(info)!;
        var stderr = server.StandardError.ReadToEndAsync();
        var stdout = server.StandardOutput.ReadToEndAsync();
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await server.WaitForExitAsync(budget.Token);
        var said = await stderr;

        server.ExitCode.Should().Be(HostCrash.ExitCode, $"an unexpected exception is EX_SOFTWARE, not the runtime's own code; stderr: {said}");
        said.Should().NotContain(Tail, "stderr is the log an MCP client keeps, and a secret there is a secret in a file");
        said.Should().Contain(Runners.Reviewers.ShimNotes.Prefix).And.Contain("COAI_DATA_SIDE",
            "what went wrong is still said — only the secret is taken out of it");
        (await stdout).Should().BeEmpty("stdout is the protocol's, even on the way out");
    }

    // ---------- inside ServeAsync: logged redacted, as a string ----------

    [Fact]
    public void TheCrashIsLoggedRedacted_AndTheExceptionObjectNeverReachesTheLogger()
    {
        var said = new List<Serilog.Events.LogEvent>();
        using var log = Watching(said);

        var code = HostCrash.Handled(Thrown(), log);

        code.Should().Be(HostCrash.ExitCode);
        var line = said.Should().ContainSingle().Subject;
        line.Level.Should().Be(Serilog.Events.LogEventLevel.Error);
        line.Exception.Should().BeNull("a sink renders an exception OBJECT raw — the secret the notice took out");
        line.RenderMessage().Should().NotContain(Tail).And.Contain(nameof(Boom), "and still says what happened");
        line.RenderMessage().Should().Contain(nameof(Thrown), "with its frames");
    }
}
