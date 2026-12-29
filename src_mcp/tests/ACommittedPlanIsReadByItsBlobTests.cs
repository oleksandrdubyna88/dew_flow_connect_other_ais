using System.Text;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A committed file is read as the plan only when the text handed on re-encodes to the blob git names — real git, a
/// repository built once for the class, and a launcher that notes every <c>git</c> it was asked to run so "no blob was
/// fetched" is an observation and not a hope.
/// </summary>
public sealed class ACommittedPlanIsReadByItsBlobTests(ACommittedPlanIsReadByItsBlobTests.Repository fixture)
    : IClassFixture<ACommittedPlanIsReadByItsBlobTests.Repository>
{
    private const string PlanOid = "707279fd268816a6390d22d1db277a907635e45f";

    private const string Pointer =
        "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a214614ab2935c943f9e0ff69d22eadbb8f32b1258daaa5e2ca24d17e2393\nsize 130\n";

    /// <summary>One repository for every test: building it costs a few dozen git processes.</summary>
    public sealed class Repository : IAsyncLifetime
    {
        public ProcessLauncher Launcher { get; } = new();

        private TempGitRepo _git = null!;

        public string Path => _git.Path;

        public string Sha { get; private set; } = string.Empty;

        public async ValueTask InitializeAsync()
        {
            _git = await TempGitRepo.InitAsync(Launcher, "coai-blob-");
            // The machine's autocrlf must not turn "hello plan\n" into twelve bytes; --no-filters guards the blobs below.
            await _git.GitAsync("config", "core.autocrlf", "false");
            await _git.StageBlobAsync("plan.md", "hello plan\n"u8.ToArray());
            await _git.StageBlobAsync("bom.md", [0xEF, 0xBB, 0xBF, .. "bom text\n"u8]);
            await _git.StageBlobAsync("bad.md", [.. "abc "u8, 0xFF, 0xFE, .. " def\n"u8]);
            await _git.StageBlobAsync("empty.md", []);
            // FF FE + UTF-16LE "plan\n": the launcher's decoder detects the BOM and decodes it WITHOUT a U+FFFD.
            await _git.StageBlobAsync("utf16.md", [0xFF, 0xFE, .. "plan\n"u8.ToArray().SelectMany(b => new byte[] { b, 0 })]);
            await _git.StageBlobAsync("blank.md", "  \n\t\n"u8.ToArray());
            await _git.StageBlobAsync("big.md", Encoding.ASCII.GetBytes(new string('x', DocumentRules.MaxBytes) + "\n"));
            await _git.StageBlobAsync("lfs.md", Encoding.ASCII.GetBytes(Pointer));
            await _git.StageBlobAsync("replacement.md", Encoding.UTF8.GetBytes("caf\u00e9 \uFFFD end\n"));
            await _git.StageBlobAsync("todo/PLAN x.md", "a plan\n"u8.ToArray());
            await _git.StageBlobAsync("d/a.md", "a\n"u8.ToArray());
            await _git.StageBlobAsync("d/b.md", "b\n"u8.ToArray());
            var target = await _git.StageBlobAsync("target.md", "target\n"u8.ToArray());
            await _git.StageEntryAsync("link.md", "120000", target);
            await _git.StageEntryAsync("sub", "160000", "0123456789012345678901234567890123456789");
            await _git.CommitIndexAsync("the plans");
            Sha = await _git.HeadAsync();
            // Written, never committed: the working tree has a file the commit does not.
            await _git.WriteAsync("uncommitted.md", "not in the commit\n");
        }

        public ValueTask DisposeAsync() => _git.DisposeAsync();
    }

    private Task<PlanRead> ReadAsync(IProcessLauncher launcher, string path) =>
        CommittedPlanReader.ReadAsync(new GitHistory(launcher), fixture.Path, fixture.Sha, path, TestContext.Current.CancellationToken);

    private static string RefusedBy(PlanRead read) => read.Should().BeOfType<PlanRead.Refused>().Subject.Sentence;

    /// <summary>Real git (or a stand-in answer for one request), and a note of every command it was asked.</summary>
    private sealed class Watching(IProcessLauncher real, Func<ProcessRequest, ProcessResult?>? instead = null) : IProcessLauncher
    {
        public List<string> Ran { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Ran.Add($"{request.Executable} {string.Join(' ', request.Arguments)}");

            return instead?.Invoke(request) is { } answer ? Task.FromResult(answer) : real.RunAsync(request, ct);
        }
    }
}
