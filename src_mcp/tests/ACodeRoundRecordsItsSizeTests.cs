using System.Text.Json;
using CoaiMcp.Core.Context;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A live code round measures itself (E2.S4 of <c>research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E2.md</c>): its
/// <see cref="RoundSize"/> is computed from the diff the round built and shaped, rides out of <c>MakeWork</c> beside the resolved
/// base, and finishes on the record — the session file and <c>round_changes</c> — while a size that cannot be measured never
/// touches the round.
/// </summary>
/// <remarks>
/// <para>Driven through the real <see cref="PanelService"/> with FakeCli and real git, as
/// <see cref="ARoundIsMintedAKeyTests"/> is, because the size is assembled in the call site, carried by the work, set on the
/// record by the engine and written by the projection — no unit of the four can prove the four agree. The failure paths drive
/// <see cref="RoundSizer"/> directly with a launcher that sabotages ONE git call, and then the whole round with the same one.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ACodeRoundRecordsItsSizeTests : IAsyncLifetime
{
    private const string Scope = """
        # SCOPE

        The reviewer's own words must survive a failure. A reviewer that falls over is recorded with
        an outcome and nothing else, so the round summary says "unparseable" without the text that
        would not parse, and the same answer replayed by hand goes through cleanly.

        When it is done: the raw answer is kept beside the session, the refusal names the file, and
        a failed reviewer still reports what it consumed. Constraint: no new dependency, and the
        launcher stays the one in v2.Shared.
        """;

    private const string Clean = """{"findings": []}""";

    private const string OneMajor = """
        {"findings": [
          {"severity": "major", "category": "reliability", "file": "app.cs", "line": 10,
           "title": "the retry is missing", "why": "the call has no retry at all", "fix": "retry once"}
        ]}
        """;

    private const string Branch = "feature";
    private const string Code = nameof(Stage.CodeReview);

    private readonly ProcessLauncher _launcher = new();
    private readonly List<string> _scratch = [];
    private string _repo = string.Empty;
    private string _data = string.Empty;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string FakeCliExe => Path.Combine(
        AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-size-repo-").Path;
        _data = TempDir.For("coai-size-data-").Path;
        await Git("init", "-b", "main");
        await Write("app.cs", "v1\n");
        await Git("add", ".");
        await Git("commit", "-m", "base");
        await Git("checkout", "-b", Branch);
        await Write("app.cs", string.Concat(Enumerable.Repeat("line\n", 100)));
        await Git("add", ".");
        await Git("commit", "-m", "the feature");
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
    }

    public ValueTask DisposeAsync()
    {
        foreach (var name in (string[])["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_OUTFILE_TEXT", "FAKECLI_EXIT", "FAKECLI_STDERR"])
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        SqliteConnection.ClearAllPools();
        foreach (var dir in (string[])[_repo, _data, .. _scratch])
        {
            Remove(dir);
        }

        return ValueTask.CompletedTask;
    }

    private static void Remove(string dir)
    {
        try
        {
            Directory.Delete(dir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A leftover temp directory is not a failing test (git objects are read-only on Windows).
        }
    }

    // ---------- the scaffolding: git, files, the service ----------

    private static void Script(string answer)
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
    }

    private async Task<string> GitIn(string dir, params string[] args)
    {
        var result = await _launcher.RunAsync(
            new ProcessRequest(
                "git",
                ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "-c", "protocol.file.allow=always", .. args],
                dir),
            Ct);
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");

        return result.StdOut.Trim();
    }

    private Task<string> Git(params string[] args) => GitIn(_repo, args);

    private Task Write(string path, string text) => File.WriteAllTextAsync(Path.Combine(_repo, path), text, Ct);

    private PanelService Service(IProcessLauncher? launcher = null, string? data = null) =>
        new(
            new PanelSettings
            {
                Providers = [new("codex") { ExecutablePath = FakeCliExe }],
                Rounds = PanelConfig.Uniform(3, 2),
                DataDir = data ?? _data,
                ReviewerTimeout = TimeSpan.FromSeconds(30),
                RateLimitBackoff = TimeSpan.FromMilliseconds(5),
            },
            VaultKeys.None("no vault in tests"),
            default,
            launcher ?? _launcher,
            Logger.None, Noticing.None);

    private async Task<PanelService> Opened(string branch = Branch, IProcessLauncher? launcher = null)
    {
        var service = Service(launcher);
        await service.OpenAsync(_repo, branch);
        Script(Clean);
        await service.ReviewPlanAsync(_repo, branch, "a plan nobody objects to");
        await service.ResolveAsync(_repo, branch, "[]");

        return service;
    }

    private async Task<JsonElement> CodeRound(PanelService service, string branch = Branch, bool again = false, string answer = Clean)
    {
        Script(answer);
        var reply = JsonDocument.Parse(await service.ReviewCodeAsync(_repo, branch, "main", Scope, again)).RootElement;
        reply.TryGetProperty("error", out var error).Should().BeFalse($"the round ran: {error}");

        return reply;
    }

    /// <summary>The newest code round in the session file — the record the engine finished.</summary>
    private RoundRecord Latest(string branch = Branch) =>
        new SessionStore(_data).Load(_repo, branch)!.Rounds.Last(r => r.Stage == Code);

    private string Database(string? data = null) => Path.Combine(data ?? _data, Store.RoundsDb.FileName);

    private List<string> Query(string sql, string? data = null)
    {
        using var db = new SqliteConnection($"Data Source={Database(data)};Pooling=False;Mode=ReadOnly");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = sql;
        using var rows = read.ExecuteReader();
        var found = new List<string>();
        while (rows.Read())
        {
            found.Add(string.Join('|', Enumerable.Range(0, rows.FieldCount).Select(i => rows.IsDBNull(i) ? "NULL" : Convert.ToString(rows.GetValue(i), System.Globalization.CultureInfo.InvariantCulture))));
        }

        return found;
    }

    private async Task<(CollectedDiff Collected, ShapedDiff Shaped, string Sha)> TheDiffOfHead()
    {
        var sha = await Git("rev-parse", "HEAD");
        var collected = await new ContextAssembler(_launcher).CollectAsync(_repo, "main", sha, ct: Ct);

        return (collected, DiffShaper.Shape(collected.Files), sha);
    }

    private static RoundSize Sized(RoundSize? size)
    {
        size.Should().NotBeNull("the round measured the diff it built — the record must carry it");

        return size!;
    }

    private static SizeCell Cell(string coverage, string kind, int files, int? added, int? removed) =>
        new(coverage, kind, files, added, removed);

    // ---------- a size that cannot be measured never touches the round ----------

    [Fact]
    public async Task ASizeThatCannotBeMeasured_DoesNotTouchTheRound()
    {
        var (collected, shaped, sha) = await TheDiffOfHead();

        var failed = await Measure(Sabotage(Unfiltered, () => new ProcessResult(128, string.Empty, "fatal: bad object", TimedOut: false)), collected, shaped, sha);
        var thrown = await Measure(Sabotage(Unfiltered, () => throw new InvalidOperationException("the process could not start")), collected, shaped, sha);

        var failedSize = Sized(failed.Size);
        failedSize.Whole.State.Should().Be(ScopeState.GitFailed, "the unfiltered numstat exited 128");
        failedSize.Whole.From.Should().Be(collected.ComparedAgainst, "the base was chosen before the failure");
        failedSize.Whole.Cells.Should().BeEmpty();
        failedSize.Delta.State.Should().Be(ScopeState.FirstRound, "the other scope is measured on its own");
        Sized(thrown.Size).Whole.State.Should().Be(ScopeState.GitFailed, "an exception from a size call becomes a state — it never reaches the round");

        var control = await RunTheFirstRound(Branch, OneMajor);
        var sabotaged = await RunTheFirstRound(Branch, OneMajor, Sabotage(Unfiltered, () => throw new InvalidOperationException("the process could not start")));
        sabotaged.Verdict.Should().Be(control.Verdict, "a size that could not be taken is not a reason for a different verdict");
        sabotaged.Findings.Should().Be(control.Findings);
        Sized(sabotaged.Latest.Size).Whole.State.Should().Be(ScopeState.GitFailed, "and the record says why there is no size");
    }

    // ---------- helpers for the failure paths ----------

    private static bool Unfiltered(IReadOnlyList<string> args) => args.Contains("--numstat") && !args.Contains("--");

    private static bool Raw(IReadOnlyList<string> args) => args.Contains("--raw");

    private Sabotaged Sabotage(Func<IReadOnlyList<string>, bool> hits, Func<ProcessResult> answer) => new(_launcher, hits, answer);

    private Task<MeasuredSize> Measure(
        IProcessLauncher launcher, CollectedDiff collected, ShapedDiff shaped, string sha, Serilog.ILogger? log = null) =>
        RoundSizer.MeasureAsync(new ContextAssembler(launcher), _repo, sha, collected, shaped, [], log ?? Logger.None, Ct);

    /// <summary>What a first code round answers and records, under a launcher (or the real one), in a data directory of its own.</summary>
    private async Task<(string Verdict, string Findings, RoundRecord Latest)> RunTheFirstRound(
        string branch, string answer, IProcessLauncher? launcher = null)
    {
        var data = TempDir.For("coai-size-run-").Path;
        _scratch.Add(data);
        var service = Service(launcher, data);
        await service.OpenAsync(_repo, branch);
        Script(Clean);
        await service.ReviewPlanAsync(_repo, branch, "a plan nobody objects to");
        await service.ResolveAsync(_repo, branch, "[]");
        Script(answer);
        var reply = JsonDocument.Parse(await service.ReviewCodeAsync(_repo, branch, "main", Scope)).RootElement;
        SqliteConnection.ClearAllPools();

        return (
            reply.GetProperty("verdict").GetString()!,
            reply.GetProperty("findings").GetRawText(),
            new SessionStore(data).Load(_repo, branch)!.Rounds.Last(r => r.Stage == Code));
    }

    /// <summary>The real launcher, except that the git call <paramref name="hits"/> picks is answered by <paramref name="answer"/>.</summary>
    private sealed class Sabotaged(IProcessLauncher inner, Func<IReadOnlyList<string>, bool> hits, Func<ProcessResult> answer) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            request.Executable == "git" && hits(request.Arguments)
                ? Task.FromResult(answer())
                : inner.RunAsync(request, ct);
    }
}
