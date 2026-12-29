using System.Text.Json;
using CoaiMcp.Collecting;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The two one-shot modes the review page reaches the pairs through.
/// </summary>
/// <remarks>
/// <para>The panel owns no SQLite. `PROJECT.md` sanctions exactly one shape for crossing that gap: a
/// mode chosen from `args[0]` before any transport opens, whose stdout is its entire interface — and
/// says that adding one means adding it to that list, which this change does.</para>
/// <para><b>Neither may exit 64.</b> 64 is how a caller detects a binary too old for a mode and falls
/// back; a request fault wearing that code would send it down the fallback and hide behind a
/// successful-looking answer. A bad decisions file is 65, as `--findings-many` answers an unreadable
/// keys file.</para>
/// </remarks>
[Collection("console-out")]
public sealed class ThePairModesTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(TempDir.Root, "coai-pairmode-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string? _was = Environment.GetEnvironmentVariable("COAI_DATA_DIR");

    private static readonly SessionState Session =
        new("s1", "D:/repo", "feat/x", new PanelConfig()) { Stage = Stage.CodeReview };

    public ThePairModesTests()
    {
        Directory.CreateDirectory(_dir);
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dir);
    }

    private long Seed()
    {
        using var db = RoundsDb.Open(_dir, Serilog.Core.Logger.None)!;
        var found = new Finding(
            Severity.Major, Category.Reliability, "src/Totals.cs", 5, "a race", "it races",
            "hold the lock", ["codex"]);
        db.RecordRound(
            Session,
            new RoundRecord("CodeReview", 1, "revise", 1, "all answered", new DateTime(2026, 9, 16)),
            [found],
            new RoundContext("SCOPE", "aaaa111", "claude-code"));
        db.RecordDecisions("s1", "CodeReview", 1, [Decisions.Accept([found], 0)]);

        using var read = new SqliteConnection(
            $"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False");
        read.Open();
        using var one = read.CreateCommand();
        one.CommandText = "SELECT id FROM findings";
        var id = (long)one.ExecuteScalar()!;

        db.RecordCollect(
            id, "", "collected", "", "bbbb222", "run-1",
            new CollectedPair("GetOrAdd", "CSharp", "method_1() { }", "method_1() { lock { } }"));

        return id;
    }

    /// <summary>Whatever the mode wrote to stdout — through the one capture, never a private copy.</summary>
    private static string Spoken(Func<int> mode, out int code)
    {
        var (spoken, exit) = Stdout.Of(mode);
        code = exit;

        return spoken;
    }

    /// <summary>A request fault is 65 — never 64, which means an old binary.</summary>
    /// <remarks>
    /// <para>The rule this repository states in both directions: a mode the binary does NOT have exits
    /// 64 so the caller falls back, and a mode it DOES have never does, whatever is wrong with the
    /// request. A fault wearing 64 hides behind the fallback.</para>
    /// <para>The cases are DATA rather than a switch, because the complexity limit is a rule about
    /// every method in this tree and a test is a method. (CodeRabbit.)</para>
    /// </remarks>
    public static TheoryData<string, string> BadRequests => new()
    {
        // A file that is not there at all — no `--in`.
        { "", "" },
        // `--in "   "` reaches File.ReadAllText as an ArgumentException the old filter did not catch.
        { "   ", "" },
        { "file", "{ this is not json" },
        { "file", """{"items":[{"findingId":1,"keep":7}]}""" },
        // `{}` deserialized to a null list, became an empty batch and exited 0 — so a misspelled
        // field looked successfully processed.
        { "file", "{}" },
    };

    /// <summary>What the mode wrote to stderr, and its exit code.</summary>
    private static (string Said, int Code) Refused(string[] args)
    {
        var stderr = new StringWriter();
        var was = Console.Error;
        try
        {
            Console.SetError(stderr);
            Spoken(() => PairsDecideMode.Run(args), out var code);

            return (stderr.ToString(), code);
        }
        finally
        {
            Console.SetError(was);
        }
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _was);
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
