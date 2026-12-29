using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The checks of a coder job come from <c>.coai/toolchain.yaml</c> AT THE BASE SHA, never from the worktree (epoch 3 E2 s1 t2, the plan gate's amendment): a coder that edits the file changes nothing for its own
/// job, and the change is reported. Real git, a real repository, the fake CLI as the step.
/// </summary>
[Collection("fakecli-env")]
public sealed class AChecksAtTheBaseShaTests : IAsyncLifetime
{

    private readonly TempDir _logs = TempDir.For("coai-checks-base-logs-");

    private TempGitRepo _repo = null!;

    private string _base = string.Empty;

    public async ValueTask InitializeAsync()
    {
        var launcher = new ProcessLauncher();
        _repo = await TempGitRepo.InitAsync(launcher, "coai-checks-base-");
        await _repo.GitAsync("config", "core.autocrlf", "false");
    }

    public async ValueTask DisposeAsync()
    {
        _logs.Dispose();
        await _repo.DisposeAsync();
    }

    /// <summary>A toolchain whose build says <paramref name="said"/> — the log shows which file ran.</summary>
    private static string Says(string said) => ToolchainFixture.File(["emit", said], ["emit", $"{said}-test"]);

    private Task<CheckResult> RunAsync(string baseSha = "")
    {
        var launcher = new ProcessLauncher();
        var checks = new ChecksAtBase(new GitHistory(launcher), new CheckRunner(launcher));

        return checks.RunAsync(new DiskWorkFolder(_repo.Path), baseSha.Length > 0 ? baseSha : _base, new CheckRequest(_repo.Path, _logs.At("run"), 4));
    }

    private static string LogOf(StepRecord step) => File.ReadAllText(step.LogPath);
}
