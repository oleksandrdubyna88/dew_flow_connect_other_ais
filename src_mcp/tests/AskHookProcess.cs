using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace CoaiMcp.Tests;

/// <summary>What one run of <c>coai-mcp --ask-hook</c> as a process left: its exit code, both streams and how long it took.</summary>
internal sealed record AskHookOutcome(int Code, string Out, string Err, TimeSpan Took);

/// <summary>
/// The real binary started the way Claude Code starts the hook: the payload on stdin, the project folder as the working folder, an environment of this test's own.
/// </summary>
/// <remarks>
/// <para>The child's HOME is a temp folder, so no setting, transcript or sign-in of the real user is read (the rules of epoch 4). The consask rows are a JSON of rows that run the
/// FAKE CLI: no paid call. Every <c>COAI_*</c> variable of this process is removed first, then the test's own are set.</para>
/// </remarks>
internal static class AskHookProcess
{
    /// <summary>A stand-in answer of every fake row: the one JSON object the prompt asks for, one label for the first question.</summary>
    public static string AnswerFor(string label) => new JsonObject
    {
        ["answers"] = new JsonArray(new JsonObject { ["index"] = 1, ["labels"] = new JsonArray(label), ["why"] = "a stand-in answer" }),
    }.ToJsonString();

    public static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    /// <summary>Rows that run the fake CLI as a codex: <paramref name="count"/> of them, each its own id and model.</summary>
    public static string RowsJson(int count) => new JsonArray([.. Enumerable.Range(1, count).Select(n => (JsonNode)new JsonObject
    {
        ["id"] = $"fake{n}",
        ["vendor"] = "codex",
        ["runtime"] = "codex",
        ["model"] = $"gpt-fake-{n}",
        ["executablePath"] = FakeCliExe,
        ["prompt"] = "question-opinion",
    })]).ToJsonString();

    public static ProcessStartInfo StartInfo(string dataDir, string home, string workingDirectory, string? rowsJson = null, IReadOnlyDictionary<string, string>? more = null)
    {
        var info = new ProcessStartInfo(ServerBinary.Path, [CoaiMcp.Hooks.AskHookMode.Argument])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workingDirectory,
        };
        foreach (var name in info.Environment.Keys.Where(key => key.StartsWith("COAI_", StringComparison.Ordinal) || key.StartsWith("FAKECLI_", StringComparison.Ordinal)).ToList())
        {
            info.Environment.Remove(name);
        }

        info.Environment["COAI_DATA_DIR"] = dataDir;
        info.Environment["HOME"] = home;
        info.Environment["USERPROFILE"] = home;
        if (rowsJson is not null)
        {
            info.Environment["COAI_CONSASK_ROWS"] = rowsJson;
        }

        foreach (var (name, value) in more ?? new Dictionary<string, string>())
        {
            info.Environment[name] = value;
        }

        return info;
    }

    /// <summary>Starts the hook, writes <paramref name="stdin"/>, closes stdin unless told to keep it open, and waits.</summary>
    public static AskHookOutcome Run(ProcessStartInfo info, byte[] stdin, bool keepStdinOpen = false, TimeSpan? limit = null)
    {
        var started = Stopwatch.StartNew();
        using var process = Process.Start(info)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        // A thread of its own, not the pool: the hook gives up on a stdin that stays empty for its StdinLimit (5 s), and a write queued behind blocked pool threads
        // (ten of these runs wait here at once, on a runner with four cores) is delayed by the pool's one-new-thread-per-half-second growth until the hook has given up.
        var writing = Task.Factory.StartNew(() => Feed(process, stdin, keepStdinOpen), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        if (!process.WaitForExit(limit ?? TimeSpan.FromMinutes(2)))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(5_000);
            throw new TimeoutException("the hook did not end within its limit");
        }

        Task.WaitAll([stdout, stderr], 10_000);
        started.Stop();
        try
        {
            process.StandardInput.Dispose();
        }
        catch (IOException)
        {
            // The hook ended before it read everything: that is the case under test for a payload that is too big.
        }

        return new AskHookOutcome(process.ExitCode, stdout.Result, stderr.Result, started.Elapsed);
    }

    private static void Feed(Process process, byte[] stdin, bool keepOpen)
    {
        try
        {
            process.StandardInput.BaseStream.Write(stdin);
            process.StandardInput.BaseStream.Flush();
            if (!keepOpen)
            {
                process.StandardInput.Close();
            }
        }
        catch (IOException)
        {
            // A hook that stopped reading (too big, switched off) closes the pipe: the writer is not the subject of the test.
        }
    }

    /// <summary>A git repository with one commit, where the rows are asked.</summary>
    public static async Task<TempGitRepo> RepoAsync()
    {
        var repo = await TempGitRepo.InitAsync(new CoaiMcp.Runners.Processes.ProcessLauncher(), "coai-askhook-proc-repo-");
        await repo.WriteAsync("Parser.cs", "int Count() => 3;\n");
        await repo.CommitAsync("base");

        return repo;
    }

    public static byte[] Bytes(JsonNode node) => Encoding.UTF8.GetBytes(node.ToJsonString());
}
