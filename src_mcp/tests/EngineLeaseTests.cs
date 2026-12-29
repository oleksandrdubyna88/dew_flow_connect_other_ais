using System.Diagnostics;
using Xunit;
using FluentAssertions;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Tests;

/// <summary>
/// One local engine, one caller — across processes, which is the half the scheduler cannot do.
/// </summary>
/// <remarks>
/// <para>The in-process cap shipped in 0.12.4 and its own record says what it does not cover: two
/// MCP clients each running their own <c>coai-mcp</c>. This machine does that all day.</para>
/// <para><b>The lock is the operating system's.</b> A file held with <see cref="FileShare.None"/> is
/// exclusive between .NET processes and is released by the kernel when the holder dies — so the
/// tests below can kill a holder rather than simulate one, and there is no heartbeat, no pid and no
/// stealing rule to test because there is none to get wrong.</para>
/// </remarks>
/// <remarks>
/// In the <c>fakecli-env</c> collection because it LAUNCHES the fake CLI, whose behaviour is
/// steered by process-wide environment variables that other classes set and clear. A verb this
/// class passes in argv is only read when <c>FAKECLI_MODE</c> is unset, so running beside a class
/// that sets it is a race with nothing holding it off.
/// </remarks>
[Collection("fakecli-env")]
public sealed class EngineLeaseTests : IDisposable
{
    private readonly string _dir = TempDir.For("coai-lease-").Path;
    private readonly string _previous = EngineLease.Directory;

    public EngineLeaseTests() => EngineLease.Directory = _dir;

    public void Dispose()
    {
        EngineLease.Directory = _previous;
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static DateTime In(int seconds) => DateTime.UtcNow.AddSeconds(seconds);

    /// <summary>
    /// The cross-PROCESS claim, made with real processes rather than with two objects in one.
    /// </summary>
    /// <remarks>
    /// Five of them, because five is what the person asking for this runs: several Claude windows,
    /// each with its own server. Every one must finish — slower is the point, failing is not.
    /// </remarks>
    [Fact]
    public async Task FiveProcesses_TakeTheCardOneAtATime_AndAllOfThemFinish()
    {
        var runs = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => HoldFor(600, i)));

        runs.Should().OnlyContain(r => r.ExitCode == 0, "a queue is not a failure");
        var overlaps = runs.SelectMany(a => runs.Where(b => a != b && a.Start < b.End && b.Start < a.End));
        overlaps.Should().BeEmpty("two processes on one card is the defect this exists to prevent");
    }

    private sealed record Held(DateTime Start, DateTime End, int ExitCode);

    /// <summary>One child process that takes the lease, holds it briefly, and prints its window.</summary>
    private async Task<Held> HoldFor(int millis, int index)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");
        var process = Process.Start(new ProcessStartInfo(exe, ["lease", _dir, millis.ToString(), index.ToString()])
        {
            RedirectStandardOutput = true,
        })!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        var parts = output.Trim().Split(' ');

        return new Held(DateTime.Parse(parts[0], null, System.Globalization.DateTimeStyles.RoundtripKind),
            DateTime.Parse(parts[1], null, System.Globalization.DateTimeStyles.RoundtripKind),
            process.ExitCode);
    }
}
