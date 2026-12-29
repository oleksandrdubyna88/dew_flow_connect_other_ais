using System.Diagnostics;
using CoaiMcp.Tests;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The exclusion that keeps two launches off one account, and the state that survives a restart.
/// </summary>
public sealed class SlotRegistryTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-slots-");

    public void Dispose() => _dir.Dispose();

    private SlotRegistry New() => new(_dir, new JsonFileStore());

    /// <summary>The lease an acquisition handed out — asserted, since story 6.1a made the answer a closed set.</summary>
    internal static SlotLease Taken(Acquisition acquisition, string because = "")
    {
        acquisition.Should().BeOfType<Acquisition.Taken>(because);

        return ((Acquisition.Taken)acquisition).Lease;
    }

    /// <summary>
    /// The whole reason the lock is a file: the other holder is a DIFFERENT PROCESS.
    /// </summary>
    /// <remarks>
    /// <c>login</c> arrives as <c>docker compose exec coai-server login codex a</c> — an in-memory
    /// flag cannot see it, and an in-process test of the lock would prove the wrong thing entirely.
    /// So this holds the account here and runs the real <c>coai-server login</c> binary, asserting it
    /// refuses with its own busy exit code rather than proceeding to rewrite the credentials.
    /// </remarks>
    [Fact]
    public async Task ASecondPROCESSIsRefusedTheSameAccount()
    {
        File.WriteAllText(
            Path.Combine(_dir, "vendors.json"),
            """[{ "id": "codex", "runtime": "codex", "models": ["m"], "slots": ["a"] }]""");

        var registry = New();
        using var held = Taken(await registry.AcquireAsync(registry.Read("codex", "a"), TimeSpan.Zero));

        var (exitCode, output) = await RunLoginAsync("codex", "a");

        exitCode.Should().Be(VendorLogin.BusyExitCode,
            "a sign-in while a review holds the account is the two-writers race that produces invalid_grant");
        output.Should().Contain("busy");
    }

    /// <summary>Runs the real server executable as <c>login</c>, the way `docker compose exec` does.</summary>
    private async Task<(int ExitCode, string Output)> RunLoginAsync(string vendor, string slot)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "coai-server" + (OperatingSystem.IsWindows() ? ".exe" : ""));
        File.Exists(exe).Should().BeTrue($"the test needs the server binary beside it, at {exe}");

        var start = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("login");
        start.ArgumentList.Add(vendor);
        start.ArgumentList.Add(slot);
        start.Environment["Coai__DataDir"] = _dir;
        // Otherwise the busy case waits the two-minute default and this test takes two minutes.
        start.Environment["Coai__LoginWaitSeconds"] = "1";
        // And a short sign-in timeout, so the free-slot case does not sit on a real device flow.
        start.Environment["Coai__LoginTimeoutSeconds"] = "2";

        using var process = Process.Start(start)!;
        var stdout = await process.StandardOutput.ReadToEndAsync();
        var stderr = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        return (process.ExitCode, stdout + stderr);
    }
}
