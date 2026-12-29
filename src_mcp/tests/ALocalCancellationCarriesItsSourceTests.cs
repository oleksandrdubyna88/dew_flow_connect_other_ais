using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A LOCAL review line that ends <c>Cancelled</c> says which token killed it — E3.S2 of
/// the "round counter tail E3" plan. The cause is read from the tokens the engine holds (the host's stopping token, the
/// caller's, the round's own clock), never from the failure's sentence, and it sits on the turn's LAST line only.
/// </summary>
/// <remarks>
/// <para>Driven through the real <see cref="PanelService"/> and the real git; only the reviewer's process is played by the test
/// (<see cref="Reviewers"/>), so "blocks until its token fires" costs no child process and no sleep.</para>
/// <para>The cause is the FIRST source to fire (code round of 2026-10-21; <see cref="RoundCancellation"/>): a stopping host may cancel the
/// in-flight request too, and whichever token fired first is the one that ended the turn — the later one, even before the line was written, did
/// not. Only tokens already fired when the round began have no order, and those follow D5: <c>hostStopped</c> over <c>withdrawn</c> over
/// <c>roundClock</c>. <c>unknown</c> is a cancelled turn when none fired.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ALocalCancellationCarriesItsSourceTests : IAsyncLifetime
{
    private const string Clean = """{"findings": []}""";

    private readonly ProcessLauncher _git = new();
    private string _repo = string.Empty;
    private string _data = string.Empty;

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-cause-repo-").Path;
        _data = TempDir.For("coai-cause-data-").Path;
        await Git("init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "app.cs"), "v1\n");
        await Git("add", ".");
        await Git("commit", "-m", "base");
        await Git("checkout", "-b", "feature");
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
    }

    public ValueTask DisposeAsync()
    {
        foreach (var name in (string[])["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_OUTFILE_TEXT", "FAKECLI_EXIT", "FAKECLI_STDERR"])
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var dir in (string[])[_repo, _data])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }

        return ValueTask.CompletedTask;
    }

    private async Task Git(params string[] args)
    {
        var result = await _git.RunAsync(new ProcessRequest(
            "git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args], _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
    }

    /// <summary>How the played reviewer answers each launch.</summary>
    public enum Play
    {
        /// <summary>Holds until the token it was handed fires, then reports the kill as a caller's cancellation.</summary>
        BlockUntilCancelled,

        /// <summary>
        /// Holds until its token fires, then keeps the answer back until the test lets go — so a second token can fire while the
        /// reviewer is already dead, which is the order the cause has to be read in.
        /// </summary>
        BlockThenHoldTheAnswer,

        /// <summary>Reports a cancellation at once, with no token having fired — a remote row's server ended it.</summary>
        CancelledWithNoTokenFired,

        /// <summary>Reports its own budget ran out.</summary>
        TimedOut,

        /// <summary>The vendor refuses with a usage limit.</summary>
        RateLimited,

        /// <summary>The real fake CLI answers a clean review.</summary>
        Answer,

        /// <summary>The first launch of a reviewer answers something unreadable (so it is repaired), every later one blocks.</summary>
        MalformedThenBlock,
    }

    /// <summary>git through the real launcher; the codex row's launches played as <see cref="Play"/> says.</summary>
    private sealed class Reviewers(IProcessLauncher inner, Play play) : IProcessLauncher
    {
        /// <summary>Completed when the first reviewer launch is under way — the moment a test may cancel.</summary>
        public TaskCompletionSource Arrived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Completed when a held reviewer has seen its token fire (<see cref="Play.BlockThenHoldTheAnswer"/>).</summary>
        public TaskCompletionSource Killed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The test completes this to let a held reviewer report.</summary>
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            if (!string.Equals(request.Executable, FakeCliExe, StringComparison.OrdinalIgnoreCase))
            {
                return await inner.RunAsync(request, ct);
            }

            if (request.Arguments is ["--version"])
            {
                return new ProcessResult(0, "codex-cli 0.131.0\n", string.Empty, TimedOut: false);
            }

            // A repair is the executor's second launch of the same reviewer, told apart by the instruction it appends to the prompt.
            var isRepair = request.StdIn.Contains(RepairInstruction.Text, StringComparison.Ordinal);
            Arrived.TrySetResult();

            return play switch
            {
                Play.Answer => await inner.RunAsync(request, ct),
                Play.TimedOut => new ProcessResult(-1, string.Empty, string.Empty, TimedOut: true),
                Play.RateLimited => new ProcessResult(1, string.Empty, "You've hit your usage limit.", TimedOut: false),
                Play.CancelledWithNoTokenFired => new ProcessResult(-1, string.Empty, string.Empty, TimedOut: true, Cancelled: true),
                Play.MalformedThenBlock when !isRepair => await inner.RunAsync(request, ct),
                Play.BlockThenHoldTheAnswer => await HeldAsync(ct),
                _ => await BlockedAsync(ct),
            };
        }

        private async Task<ProcessResult> HeldAsync(CancellationToken ct)
        {
            var result = await BlockedAsync(ct);
            Killed.TrySetResult();
            await Release.Task;

            return result;
        }

        private static async Task<ProcessResult> BlockedAsync(CancellationToken ct)
        {
            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            catch (OperationCanceledException)
            {
                // The launcher's own answer for a kill the caller's token ordered.
            }

            return new ProcessResult(-1, string.Empty, string.Empty, TimedOut: true, Cancelled: true);
        }
    }

    private PanelService Service(IProcessLauncher launcher, TimeSpan roundTimeout = default, CancellationToken hostStopping = default) => new(
        new PanelSettings
        {
            Providers = [new("codex") { ExecutablePath = FakeCliExe }],
            Rounds = PanelConfig.Uniform(3, 2),
            DataDir = _data,
            ReviewerTimeout = TimeSpan.FromSeconds(30),
            RateLimitBackoff = TimeSpan.FromMilliseconds(5),
            RoundTimeout = roundTimeout,
        },
        VaultKeys.None("no vault in tests"), default, launcher, Logger.None, Noticing.None, hostStopping: hostStopping);

    private static void Script(string answer)
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
    }

    private async Task<string> RoundAsync(PanelService service, CancellationToken ct = default)
    {
        await service.OpenAsync(_repo, "feature");

        return await service.ReviewPlanAsync(_repo, "feature", Declared.Plan("a plan"), ct);
    }

    private static string Text(JsonElement line, string name) =>
        line.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    private List<JsonElement> Lines() =>
        [.. File.ReadAllLines(Path.Combine(_data, "usage.jsonl")).Select(l => JsonDocument.Parse(l).RootElement.Clone())];

    private static long Now() => Stopwatch.GetTimestamp();

    [Fact]
    public void TheHostStoppingAlone_EndsNoRound_SoItIsNotACause()
    {
        using var host = new CancellationTokenSource();
        using var round = new RoundCancellation(host.Token, CancellationToken.None, TimeSpan.FromMinutes(5));

        host.Cancel();

        round.Token.IsCancellationRequested.Should().BeFalse("the host's stop cancels nothing of the round: the round keeps running");
        round.CauseAt(Now()).Should().Be(EndCauses.Unknown, "a stop that ended nothing is not why anything ended");
    }
}
