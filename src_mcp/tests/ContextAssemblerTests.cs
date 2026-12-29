using Xunit;
using CoaiMcp.Core.Context;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>Real git: the exclusions and binary handling only mean anything against the real diff.</summary>
public sealed class ContextAssemblerTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private readonly ContextAssembler _assembler;
    private string _repo = string.Empty;

    public ContextAssemblerTests() => _assembler = new ContextAssembler(_launcher);

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-ctx-").Path;
        await Git("init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "app.cs"), "v1\n");
        await File.WriteAllTextAsync(Path.Combine(_repo, ".gitignore"), "ignored/\n");
        await Git("add", ".");
        await Git("commit", "-m", "base");
        await Git("checkout", "-b", "feature");

        // The branch changes real code, a lock file, a dist artefact, a binary, and an ignored file.
        await File.WriteAllTextAsync(Path.Combine(_repo, "app.cs"), "v2 with a real change\n");
        await File.WriteAllTextAsync(Path.Combine(_repo, "package-lock.json"), "{\"locked\": true}\n");
        Directory.CreateDirectory(Path.Combine(_repo, "dist"));
        await File.WriteAllTextAsync(Path.Combine(_repo, "dist", "bundle.js"), "minified noise\n");
        await File.WriteAllBytesAsync(Path.Combine(_repo, "logo.png"), [0, 1, 2, 0, 255, 0, 7]);
        Directory.CreateDirectory(Path.Combine(_repo, "ignored"));
        await File.WriteAllTextAsync(Path.Combine(_repo, "ignored", "scratch.txt"), "never committed\n");
        await Git("add", ".");
        await Git("commit", "-m", "feature work");
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            Directory.Delete(_repo, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return ValueTask.CompletedTask;
    }

    private async Task Git(params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest(
            "git",
            ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args],
            _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
    }

    private async Task<IReadOnlyList<FileDiff>> Collect() =>
        (await _assembler.CollectAsync(_repo, "main", "feature", ct: TestContext.Current.CancellationToken)).Files;

    /// <summary>Move `main` on, the way another session merging its own pull request does.</summary>
    private async Task MoveTheBase()
    {
        await Git("checkout", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "somebody-elses.cs"), "merged while you worked\n");
        await File.WriteAllBytesAsync(Path.Combine(_repo, "theirs.png"), [9, 9, 9, 0, 255, 0, 1, 2, 3]);
        await Git("add", ".");
        await Git("commit", "-m", "another session merged its own PR");
        await Git("checkout", "feature");
    }

    /// <remarks>
    /// 2026-09-08, measured: a round reported three Blocking findings from two vendors saying the
    /// branch had deleted three files and reverted a version. It had not — `main` had moved under
    /// it, and `A..B` shows the commits the base has and the branch does not as DELETIONS the branch
    /// performed. 17 files and 1616 deletions were sent where the branch's own change was 9 files
    /// and 12. It has happened three times.
    /// </remarks>
    [Fact]
    public async Task AChangeIsDiffedAgainstTheMergeBase_NotTheTipOfMain()
    {
        await MoveTheBase();

        var collected = await _assembler.CollectAsync(_repo, "main", "feature", ct: TestContext.Current.CancellationToken);

        collected.Files.Select(f => f.Path).Should().NotContain("somebody-elses.cs",
            "a file another session merged into the base is not something this branch did");
        collected.Files.Select(f => f.Path).Should().Contain("app.cs", "the branch's own change is still there");
        collected.Kind.Should().Be(DiffBase.MergeBase);
        collected.ComparedAgainst.Should().NotBe("main", "the round can only be re-checked if it names the commit");
    }

    [Fact]
    public async Task ABaseThatNamesNoCommit_IsRefusedRatherThanHandedToGit()
    {
        // The one place a caller's own string would have reached a command line. A "ref" beginning
        // with a dash is an OPTION to git, and `--output=` is one that writes a file; every value
        // that reaches a range or a `rev:path` argument is an object id by the time it gets there.
        // (gemini, the code round.)
        var refused = async () => await _assembler.CollectAsync(
            _repo, "--output=owned.txt", "feature", ct: TestContext.Current.CancellationToken);

        await refused.Should().ThrowAsync<ContextException>().WithMessage("*names no commit*");
        File.Exists(Path.Combine(_repo, "owned.txt")).Should().BeFalse("git was never asked to write it");
    }

    /// <summary>Real git, except one subcommand, which fails the way a held index lock does.</summary>
    private sealed class FailsOn(string argument, IProcessLauncher real) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            request.Arguments.Contains(argument, StringComparer.Ordinal)
                ? Task.FromResult(new ProcessResult(128, string.Empty, "fatal: Unable to create '.git/index.lock': File exists.", false))
                : real.RunAsync(request, ct);
    }
}
