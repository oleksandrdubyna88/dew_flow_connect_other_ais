using System.Text.Json;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Opening a file at the revision the reviewers read — <c>--file-at</c> — and the guard in front of
/// git that decides what may be asked of it at all.
/// </summary>
/// <remarks>
/// <para><b>Real git and real SQLite</b>, for the reason <c>TheRealMethodTests</c> gives: the failures
/// this guards against are git's — a commit pruned, a file deleted, a branch squashed away — and a
/// fake of git would assert a belief about them. The one place a fake launcher IS used is where the
/// assertion is that NO process starts, which only a recording launcher can see.</para>
/// <para>The row this mode reads is the row the collector stored: the path is validated against the
/// STRING the row holds and never against today's filesystem, because the case this mode exists for
/// is a file that is not on disk any more — 99.6 % of orphaned blobs still read, and a canonicalised
/// path would refuse every one of them.</para>
/// </remarks>
[Collection("console-out")]
public sealed class TheFileAtRevisionTests : IAsyncLifetime
{
    private readonly string _dir =
        Path.Combine(TempDir.Root, "coai-fileat-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string? _was = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly ProcessLauncher _launcher = new();
    private TempGitRepo _git = null!;

    /// <summary>The file the reviewers read — the whole of it is what this mode answers.</summary>
    private const string Racy = """
        using System.Collections.Generic;

        public sealed class Totals
        {
            private readonly Dictionary<string, int> _items = new();

            public int GetOrAdd(string key, int value)
            {
                if (!_items.ContainsKey(key))
                {
                    _items.Add(key, value);
                }

                return _items[key];
            }
        }
        """;

    private static readonly CollectedPair Skeletons = new(
        "GetOrAdd", "CSharp", "public int method_1(string var_1, int var_2) { }", "public int method_1(string var_1, int var_2) { lock (var_3) { } }");
    /// <summary>A launcher that records every request and answers as if git had said yes.</summary>
    private sealed class Recording : IProcessLauncher
    {
        public List<ProcessRequest> Launched { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Launched.Add(request);

            return Task.FromResult(new ProcessResult(0, "text", string.Empty, false));
        }
    }

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_dir);
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dir);
        _git = await TempGitRepo.InitAsync(_launcher, "coai-fileat-git-");
        await _git.WriteAsync("Totals.cs", Racy);
        await _git.CommitAsync("the defect");
    }

    public async ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _was);
        SqliteConnection.ClearAllPools();
        await _git.DisposeAsync();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>
    /// A fix commit nothing here can read — DIFFERENT from the head on purpose, so a read that took
    /// the wrong column would answer <c>commit_unreachable</c> rather than pass by coincidence.
    /// </summary>
    private const string AFixNobodyReads = "ffffffffffffffffffffffffffffffffffffffff";

    /// <summary>One collected pair whose reviewers read <paramref name="file"/> at <paramref name="headSha"/>.</summary>
    private long Seed(string headSha, string file = "Totals.cs", string? repoPath = null) =>
        PairSeed.One(_dir, repoPath ?? _git.Path, headSha, AFixNobodyReads, file, 7, Skeletons);

    /// <summary>The mode's answer for one pair, typed — and always exit 0.</summary>
    private static async Task<FileAtRevision> AnswerAsync(long findingId)
    {
        var (json, code) = await Stdout.OfAsync(() => Program.FileAtAsync(["--file-at", "--id", findingId.ToString()]));
        code.Should().Be(0, "a domain outcome is data on stdout, never an exit code");

        return JsonSerializer.Deserialize(json, ServerJsonContext.Default.FileAtRevision)!;
    }

    /// <summary>Line endings folded, because git normalises what it stores and a text compare should not care.</summary>
    private static string Lines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
