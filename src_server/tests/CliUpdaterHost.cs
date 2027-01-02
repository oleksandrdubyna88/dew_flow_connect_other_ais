using System.Diagnostics;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Tests;
using CoaiServer;

namespace CoaiServer.Tests;

/// <summary>
/// A machine on which a Team server can update its CLIs: the folders, the REAL <c>coai-cli-updater.sh</c> where systemd would start it, and
/// an installer that puts a small `claude` of the test's choice where the vendor's would. Nothing is downloaded.
/// </summary>
internal sealed class CliUpdaterHost : IDisposable
{
    public const string Cli = "claude";

    /// <summary>The line of a program that answers its review.</summary>
    public const string Answers = """printf '%s\n' '{"type":"result","subtype":"success","is_error":false,"result":"{\"findings\":[]}"}'""";

    private readonly string _root = TempDir.For("coai-clis-").Path;
    private readonly CancellationTokenSource _stop = new();
    private Task _serving = Task.CompletedTask;

    public CliUpdaterHost()
    {
        foreach (var folder in (string[])["clis/bin", "clis/previous", "clis/releases", "clis/status", "requests/new", "requests/taken", "requests/mine", "data"])
        {
            Directory.CreateDirectory(Path.Combine(_root, folder));
        }

        File.WriteAllText(Path.Combine(Data, "vendors.json"), """[{ "id": "claude", "runtime": "claude", "models": ["claude-haiku-5-5"], "slots": ["a"] }]""");
        Directory.CreateDirectory(Account);
        File.WriteAllText(Path.Combine(Account, "claude.token"), "not-a-real-token");
    }

    public string Clis => Path.Combine(_root, "clis");

    public string Requests => Path.Combine(_root, "requests");

    public string Data => Path.Combine(_root, "data");

    public string Account => new SlotRegistry(Data, new JsonFileStore()).DirectoryFor("claude", "a");

    public string SearchPath => $"{Path.Combine(Clis, "bin")}:/usr/bin:/bin";

    public CliMailbox Mailbox(TimeSpan? pickUp = null) => new(Clis, Requests, pickUp ?? TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(20));

    /// <summary>A server on this machine. Another call is the same machine after a restart.</summary>
    public CliUpdates Server(TimeSpan? pickUp = null, TimeSpan? quick = null, string? searchPath = null)
    {
        var files = new JsonFileStore();

        return new CliUpdates(
            Mailbox(pickUp),
            new CliTrial(new VendorCatalogHost(Data), new SlotRegistry(Data, files), new ProcessLauncher()),
            new CliUpdatesHost(Data, files, _stop.Token) { SearchPath = searchPath ?? SearchPath, ReviewsRunSinceBefore = _ => false },
            quick);
    }

    /// <summary>What the vendor publishes from now on. <paramref name="review"/> is what its program does when it is asked for a review.</summary>
    public void Publish(string version, string review = Answers)
    {
        File.WriteAllText(Path.Combine(_root, "published"), $"""
            #!/bin/sh
            case "$*" in *--version*) echo "{version} (Claude Code)"; exit 0 ;; esac
            {review}
            """.ReplaceLineEndings("\n") + "\n");
    }

    /// <summary>What the path unit does: whenever there is a request, the script runs once.</summary>
    public void SystemdStarts() => _serving = Task.Run(async () =>
    {
        while (!_stop.IsCancellationRequested)
        {
            if (Directory.EnumerateFileSystemEntries(Path.Combine(Requests, "new")).Any())
            {
                Updater("serve");
            }

            await Task.Delay(20);
        }
    });

    /// <summary>An installation by hand, as the set-up does it: no server and no request.</summary>
    public void Install(string version)
    {
        Publish(version);
        Updater($"install_by_hand {Cli}");
    }

    public void Updater(string call)
    {
        var start = new ProcessStartInfo("bash") { RedirectStandardError = true, RedirectStandardOutput = true };
        start.Environment["COAI_CLIS_DIR"] = Clis;
        start.Environment["COAI_CLI_REQUESTS_DIR"] = Requests;
        start.Environment["PUBLISHED"] = Path.Combine(_root, "published");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add($$"""
            . '{{Path.Combine(ShellScripts.RepoRoot(), "deploy", "cli-updater", "coai-cli-updater.sh")}}'
            free_kb() { echo 99999999; }
            install_cli() { mkdir -p "$HOME/.local/bin" && cp "$PUBLISHED" "$HOME/.local/bin/$CLI" && chmod +x "$HOME/.local/bin/$CLI"; }
            {{call}}
            """);
        using var process = Process.Start(start)!;
        Task.WaitAll(process.StandardError.ReadToEndAsync(), process.StandardOutput.ReadToEndAsync());
        process.WaitForExit();
    }

    public IReadOnlyList<string> Releases() => [.. Directory.EnumerateDirectories(Path.Combine(Clis, "releases")).Select(d => Path.GetFileName(d)!)];

    public void Dispose()
    {
        _stop.Cancel();
        _serving.Wait();
        _stop.Dispose();
    }
}
