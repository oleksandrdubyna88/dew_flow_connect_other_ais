using System.Diagnostics;
using System.Text;
using CoaiMcp.Tests.Leftovers;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The pull-request image job RUNS the image and uses the server — and the half of that which can run without a docker
/// daemon runs here.
/// </summary>
/// <remarks>
/// <para><c>src_server/smoke-image.sh</c> starts the built image with a throwaway data directory and the contract
/// runner's Local sign-in configuration (<c>http/run-contracts.mjs</c>: a per-run random HMAC key, domain
/// <c>example.com</c>, admin <c>boss@example.com</c>, the same seeded <c>vendors.json</c> and <c>usage.jsonl</c>), waits
/// for <c>/api/health</c>, mints a token, reads <c>/api/usage</c> and checks the seeded launch came back, then runs each
/// CLI's <c>--version</c> inside the running container. The container itself needs docker, which this machine's suite
/// does not have; what is checked here is everything around it: the key, the token, the seed and the body check — against
/// the REAL server in-process — and that the key never reaches an argument list, that a failed start shows the
/// container's log, and that the container is stopped (a <c>docker</c> stub on PATH records what it was asked).</para>
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class TheImageSmokeUsesTheServerTests : IDisposable
{
    private readonly string _dir = CoaiMcp.Tests.TempDir.For("coai-smoke-").Path;

    public TheImageSmokeUsesTheServerTests() => Directory.CreateDirectory(_dir);

    private static string Script => ShellScripts.Posix(Path.Combine(ShellScripts.RepoRoot(), "src_server", "smoke-image.sh"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temp directory a stray handle still holds is the OS's to clean.
        }
    }

    /// <summary>bash -c, stdout and stderr together; skipped where there is no bash.</summary>
    private static (int Code, string Output) Bash(string command, IDictionary<string, string>? env = null)
    {
        var bash = ShellScripts.Bash();
        Assert.SkipWhen(bash.Length == 0, "no bash on this machine — the script's behaviour runs on CI's Linux and macOS legs");
        var start = new ProcessStartInfo(bash)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(command);
        foreach (var (name, value) in env ?? new Dictionary<string, string>())
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start)!;
        var stderr = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit(TimeSpan.FromSeconds(60)).Should().BeTrue("the script must not hang");

        return (process.ExitCode, stdout + stderr.Result);
    }
}
