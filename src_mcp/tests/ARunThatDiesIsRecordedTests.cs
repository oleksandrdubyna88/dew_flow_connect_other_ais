using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The death, end to end: a real server killed with no chance to say anything, and the next real
/// server writing it down — once.
/// </summary>
/// <remarks>
/// <para><see cref="TheRunsAreAccountedForTests"/> holds the planner and the order of the disk
/// operations. What only a real process can show is that the HOST does it: that <c>ServeAsync</c>
/// writes a marker at all, sweeps on start, and clears its own on a clean exit. Every piece being
/// right and the host never calling them is the defect a unit test cannot see. (Story 3.1.)</para>
/// <para>The heartbeat is backdated by hand rather than waited for. Thirty minutes of silence is the
/// rule, and the rule is the planner's, tested there; this asks only whether the host applies it.</para>
/// </remarks>
[Collection("fakecli-env")] // the server child inherits our env; keep FAKECLI_* quiet around it
public sealed class ARunThatDiesIsRecordedTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly string _data = TempDir.For("coai-deaths-").Path;

    /// <summary>What every child said on stderr — which road a signalled stop took is only visible there.</summary>
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _said = new();

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temp directory that outlives one run is litter, not a failed test.
        }
    }

    private string Runs => Path.Combine(_data, RunMarkers.Folder);

    private string NoticesFile => Path.Combine(_data, ServerNotices.Name);

    private string[] Markers() =>
        Directory.Exists(Runs) ? Directory.GetFiles(Runs, "*.json") : [];

    private Process Start()
    {
        // A child inherits the signals its parent ignores, and the runtime keeps a signal ignored when it was ignored at the start: with SIGHUP ignored (nohup, a detached unit)
        // the server would never end on 'kill -HUP'. 'env' sets SIGHUP back to its default and then becomes the server (same pid), so the test does not depend on how it was started (S87). That is GNU env: the BSD env of macOS has no --default-signal, so there (and on Windows) the server is started directly.
        var info = !OperatingSystem.IsLinux()
            ? new ProcessStartInfo(ServerBinary.Path)
            : new ProcessStartInfo("env") { ArgumentList = { "--default-signal=HUP", ServerBinary.Path } };
        info.RedirectStandardInput = true;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        info.UseShellExecute = false;
        info.Environment["COAI_DATA_DIR"] = _data;
        info.Environment.Remove("COAI_DATA_SIDE"); // the data dir is exactly this folder
        info.Environment["COAI_TRANSLATOR_PROVIDER"] = "none";

        var process = Process.Start(info)!;
        // Drained, so a chatty stderr can never fill its pipe and stall the child.
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, line) =>
        {
            if (line.Data is { } said)
            {
                _said.Enqueue(said);
            }
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        return process;
    }

    private static Task<bool> Eventually(Func<bool> condition) => Polls.Until(condition, Patience);

    private string[] Notices(string code) => NoticeLines.Of(NoticesFile, code);

    private static async Task Said(Process server, string request)
    {
        await server.StandardInput.WriteLineAsync(request);
        await server.StandardInput.FlushAsync();
    }
}
