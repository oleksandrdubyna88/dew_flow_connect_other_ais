using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Server;

/// <summary>What the supervisor hands the host to start: the run id, and the flags the supervisor itself was given (<c>--data-dir</c>, <c>--to</c>), which the worker must read the same way.</summary>
internal sealed record BackupWorkerLaunch(string RunId, IReadOnlyList<string> PassedFlags);

/// <summary>
/// How the supervisor runs its worker. The product starts <c>coai-mcp --backup --worker</c> as a child process through the one process launcher, whose timeout kills the whole
/// tree. A test hands a host that runs the worker in-process, or one that never returns. The host answers the worker's exit code; the worker's real answer is in its progress file.
/// </summary>
internal interface IBackupWorkerHost
{
    Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct);
}

/// <summary>The real host: a child <c>coai-mcp</c> process.</summary>
internal sealed class BackupProcessHost(IProcessLauncher launcher, string executable, IReadOnlyList<string> prefix, string workingDirectory, TimeSpan timeout) : IBackupWorkerHost
{
    public const string WorkerFlag = "--worker";

    public const string RunIdFlag = "--run-id";

    public async Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
    {
        var result = await launcher.RunAsync(
            new ProcessRequest(executable, [.. prefix, "--backup", WorkerFlag, RunIdFlag, launch.RunId, .. launch.PassedFlags], workingDirectory) { Timeout = timeout, MaxOutputChars = 64 * 1024 },
            ct);

        return result.TimedOut ? 124 : result.ExitCode;
    }
}
