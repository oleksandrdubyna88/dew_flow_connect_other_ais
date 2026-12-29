using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The four git reads the committed-plan reader stands on — an entry, a blob, the root and HEAD, a path's status — and
/// the flag that says a capture was cut short.
/// </summary>
/// <remarks>
/// Real git through <see cref="TempGitRepo"/>: every fact asserted here is git's own output shape, and a fake would
/// assert a belief about it. The two places a fake launcher IS used are the ones a real git cannot produce — a capture
/// the launcher cut (exit 0, <c>Truncated</c> set) and "no process was started at all".
/// </remarks>
public sealed class GitHistoryReadsByEntryTests : IAsyncLifetime
{
    private const string PlanOid = "707279fd268816a6390d22d1db277a907635e45f";

    private readonly ProcessLauncher _launcher = new();
    private TempGitRepo _repo = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_launcher, "coai-entry-");
        // The machine's autocrlf would turn "hello plan\n" into 12 bytes and move the id these tests pin.
        await _repo.GitAsync("config", "core.autocrlf", "false");
        await _repo.WriteAsync("plan.md", "hello plan\n");
        await _repo.CommitAsync("a plan");
    }

    public async ValueTask DisposeAsync() => await _repo.DisposeAsync();

    [Fact]
    public async Task AValueThatIsNotAnOid_StartsNoProcess()
    {
        var watching = new Counting();
        var git = new GitHistory(watching);
        var ct = TestContext.Current.CancellationToken;

        var answers = new[]
        {
            await git.EntryAtAsync(_repo.Path, "--upload-pack=x", "plan.md", ct),
            await git.EntryAtAsync(_repo.Path, new string('a', 40), "../outside.md", ct),
            await git.BlobAsync(_repo.Path, "--help", ct),
            await git.BlobAsync(_repo.Path, new string('a', 64), ct),
            await git.PathStatusAsync(_repo.Path, "/etc/x", ct),
        };

        watching.Launched.Should().Be(0, "a value that could be an option never reaches git");
        answers.Should().AllSatisfy(a =>
        {
            a.Ran.Should().BeTrue("nothing broke — the guard answered");
            a.Ok.Should().BeFalse();
            a.Out.Should().BeEmpty();
        });
    }

    /// <summary>Counts launches and answers a fixed result — or exit 0 with nothing.</summary>
    private sealed class Counting(ProcessResult? answer = null) : IProcessLauncher
    {
        public int Launched { get; private set; }

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Launched++;

            return Task.FromResult(answer ?? new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
        }
    }
}
