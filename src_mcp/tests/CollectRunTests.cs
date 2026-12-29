using CoaiMcp.Collecting;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Normalizer;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A collector run reaches the database, against a real repository and a real database.
/// </summary>
/// <remarks>
/// The end-to-end the plan round asked for by name: "the described pure classification logic and git
/// fixture can pass while no command or service loads candidates, creates a run id, and updates the
/// four columns, leaving every candidate unprocessed in the shipped product". So this drives the
/// shipped path — `BugsQuery` out, `Collector` through, `RecordCollect` in — and then reads the rows
/// back. (codex.)
/// </remarks>
[Collection("console-out")]
public sealed class CollectRunTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();

    /// <summary>A clock a test controls, per `.agents/conventions/common/utc-timestamps.md`.</summary>
    private static readonly TimeProvider Clock =
        new FixedClock(new DateTimeOffset(2026, 9, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly string _data = Path.Combine(TempDir.Root, "coai-run-" + Guid.NewGuid().ToString("N")[..8]);
    private string _repo = string.Empty;

    private const string Racy = """
        public sealed class Totals
        {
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

    private const string Fixed = """
        public sealed class Totals
        {
            public int GetOrAdd(string key, int value)
            {
                lock (_items)
                {
                    if (!_items.ContainsKey(key))
                    {
                        _items.Add(key, value);
                    }

                    return _items[key];
                }
            }
        }
        """;

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-runrepo-").Path;
        await Git("init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "Totals.cs"), Racy);
        await Commit("the defect");
    }

    public ValueTask DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var dir in (string[])[_repo, _data])
        {
            try { Directory.Delete(dir, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>A model that is not local is refused before anything is read.</summary>
    /// <remarks>
    /// Two reviewers of the plan round found this independently: narrowing the panel's picker narrows
    /// a PICKER. `--collect-bugs` can be run from a terminal and a stale webview posts what it last
    /// rendered, so the refusal has to live at the boundary every caller passes through. A finding's
    /// title, why and fix are the reviewers' own prose about somebody's code and are NOT anonymised.
    /// </remarks>
    [Fact]
    public async Task AModelThatIsNotLocalIsRefused_BeforeAnythingIsRead()
    {
        Seed(await Head(), "Totals.cs", 5);
        using var db = RoundsDb.Open(_data, Serilog.Core.Logger.None)!;
        var counted = new CountingCollector();
        var run = new CollectRun(counted, TimeProvider.System);

        var summary = await run.RunAsync(_data, db, 50, all: false, model: "gemini/pro");

        // A VALUE, not an exception: this is an expected answer to an ordinary request, and the C#
        // doctrine says nothing throws for control flow. (Code round, codex.)
        summary.Refusal.Should().Contain("not a local model");
        summary.Collected.Should().Be(0);
        counted.Asked.Should().Be(0, "it must refuse before it reads, not after");
        db.LastCollectRun().Any.Should().BeFalse("a refused run never started");
    }

    /// <summary>
    /// A second local instance runs the ranking pass: the allowlist matches the row's runtime, which the caller says,
    /// not the row id (research/PLAN_one_model_catalog.md, epic 2, story 1) — and a row merely CALLED local is not let through.
    /// </summary>
    [Fact]
    public async Task ASecondLocalInstance_IsAllowedByItsRuntime_AndARowCalledLocalOnACloudOneIsNot()
    {
        Seed(await Head(), "Totals.cs", 5);
        using var db = RoundsDb.Open(_data, Serilog.Core.Logger.None)!;
        var run = new CollectRun(new CountingCollector(), TimeProvider.System);

        var refused = await run.RunAsync(_data, db, 50, model: "local/gpt-5", runtime: "codex");
        var allowed = await run.RunAsync(_data, db, 50, model: "local-2/qwen3.5:35b", runtime: "local");

        refused.Refusal.Should().Contain("'codex'");
        allowed.Refusal.Should().BeEmpty("local-2 runs on this machine, whatever it is called");
    }

    private async Task<CollectSummary> Run(bool all = false)
    {
        using var db = RoundsDb.Open(_data, Serilog.Core.Logger.None)!;
        var run = new CollectRun(
            new Collector(new GitHistory(_launcher), new TreeSitterNormalizer()), TimeProvider.System);

        return await run.RunAsync(_data, db, 50, all);
    }

    /// <summary>One accepted, gating, runtime finding pointing at a real commit.</summary>
    private void Seed(string headSha, string file, int line)
    {
        using var db = RoundsDb.Open(_data, Serilog.Core.Logger.None)!;
        var state = new SessionState("s1", _repo, "main", new PanelConfig()) { Stage = Stage.CodeReview };
        var found = new Finding(
            Severity.Major, Category.Reliability, file, line, "a race", "it races", "hold the lock", ["codex"]);
        db.RecordRound(
            state,
            // A FIXED instant, not the machine's: this row is persisted, and the UTC convention
            // bans an ambient clock in anything a test will later need to pin.
            new RoundRecord("CodeReview", 1, "revise", 1, "all answered", Clock.GetUtcNow().UtcDateTime),
            [found],
            new RoundContext("SCOPE", headSha, "claude-code"));
        db.RecordDecisions("s1", "CodeReview", 1, [Decisions.Accept([found], 0)]);
    }

    /// <summary>The seeded finding's row id, which is what a collector run claims by.</summary>
    private long Id()
    {
        using var db = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={Path.Combine(_data, RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = "SELECT id FROM findings";

        return (long)read.ExecuteScalar()!;
    }

    private Dictionary<string, string> Row()
    {
        using var db = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={Path.Combine(_data, RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = "SELECT collect_state, collect_reason, collect_run_id, fix_sha FROM findings";
        using var rows = read.ExecuteReader();
        rows.Read().Should().BeTrue();
        var row = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < rows.FieldCount; i++)
        {
            row[rows.GetName(i)] = rows.IsDBNull(i) ? string.Empty : rows.GetString(i);
        }

        return row;
    }

    private async Task<string> Head()
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", "HEAD"], _repo));
        result.ExitCode.Should().Be(0, result.StdErr);

        return result.StdOut.Trim();
    }

    private async Task Commit(string message)
    {
        await Git("add", ".");
        await Git("-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-m", message);
    }

    private async Task Git(params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", args, _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
    }
}

/// <summary>A collector that only counts how often it was asked.</summary>
/// <remarks>
/// The assertion that matters for the allowlist is not that the call FAILED but that the work never
/// began: "refused after reading every finding" would pass a test that only checked for a throw.
/// </remarks>
internal sealed class CountingCollector : ICollector
{
    public int Asked { get; private set; }

    public Task<CollectOutcome> CollectAsync(Candidate candidate, CancellationToken ct = default)
    {
        Asked++;

        return Task.FromResult(CollectOutcome.Skip("never_reached"));
    }
}
