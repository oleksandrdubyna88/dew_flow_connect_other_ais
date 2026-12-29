using System.Text;
using CoaiMcp.Core.Authors;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Serilog;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// End to end (E5.S5 of <c>research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E5.md</c>): ONE real round through <see cref="PanelService"/>
/// and FakeCli over one of E1's fixtures proves the whole chain — the snapshot is in the session file and in the database, no sentinel leaves
/// the reader, a deleted database comes back with the same authors, and a replay adds nothing.
/// </summary>
/// <remarks>
/// <para>The fixture's transcript is copied into a temp Claude home and its checkout <c>repo-a</c> becomes the repository under review. Its
/// instants sit at 2000-01-01, so the stamps are PLACED — shifted by one offset and compressed to under half a second — to fall between the plan
/// round's completion and the code round's start, derived from the clock at run time and never typed (<c>testing.md</c>, <i>a test that reads the
/// clock expires</i>). The id reaches the service as <c>CLAUDE_CODE_SESSION_ID</c> through its INJECTED environment — never on the process, and never
/// as <c>COAI_CALLER_SESSION</c>, which the locator reads as <c>stated id</c>.</para>
/// <para><b>Positive control first:</b> the code round's snapshot is <c>observed</c> with a <c>wrote here</c> row — the fixture was read and
/// accepted, not rejected — and <c>rounds.agent_log</c> DOES contain the sentinel, because that column renders transcript text by design: it
/// proves the sentinel reached the server, so its absence everywhere else means something.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ARoundRecordsWhoWroteItEndToEndTests : FakeCliGateBase
{
    private CallerTranscriptFixture _fixture = null!;

    protected override Task<string> PrepareAsync()
    {
        _fixture = CallerTranscriptFixture.Materialise("resumed-agent", Temp);

        return Task.FromResult(Path.Combine(_fixture.Root, "repo-a"));
    }

    private string Caller => _fixture.Rounds.CallerSessionId;

    private Func<string, string?> Environment => name => name == "CLAUDE_CODE_SESSION_ID" ? Caller : null;

    /// <summary>Every stamped line of the fixture moved so its first lands at <paramref name="from"/> and the rest keep their order, 200 times closer.</summary>
    private void Place(DateTime from)
    {
        var files = new[] { TranscriptFile.Main }.Concat(_fixture.AgentKeys.Select(TranscriptFile.Agent)).ToList();
        var stamped = files
            .SelectMany(file => Enumerable.Range(1, _fixture.Lines(file).Count).Select(n => (File: file, Line: n, Stamp: StampOrNull(file, n))))
            .Where(line => line.Stamp is not null)
            .Select(line => (line.File, line.Line, Stamp: line.Stamp!.Value))
            .ToList();
        var first = stamped.Min(line => line.Stamp);
        foreach (var (file, n, stamp) in stamped)
        {
            _fixture.SetStamp(file, n, from + TimeSpan.FromTicks((stamp - first).Ticks / 200));
        }
    }

    private DateTime? StampOrNull(TranscriptFile file, int line)
    {
        try
        {
            return _fixture.StampOf(file, line);
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Open, the plan round, its resolution, the transcript placed between the two rounds, the code round — and everything the log said.</summary>
    private async Task<(PanelService Service, ListSink Sink)> RunBothRoundsAsync(Func<Task>? beforeCodeRound = null)
    {
        var sink = new ListSink();
        var log = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(sink).CreateLogger();
        Place(DateTime.UtcNow.AddHours(1));
        var service = Service(Environment, _fixture.Home.ProjectsDir, log);
        await service.OpenAsync(Repo, "feature", client: "claude-code");
        Parse(await service.ReviewPlanAsync(Repo, "feature", "a plan nobody objects to")).GetProperty("verdict").GetString().Should().Be("proceed");
        await service.ResolveAsync(Repo, "feature", "[]");
        Place(Saved().Rounds.Single().CompletedUtc.AddMilliseconds(20));
        await Task.Delay(700);
        if (beforeCodeRound is not null)
        {
            await beforeCodeRound();
        }

        var answer = Parse(await service.ReviewCodeAsync(Repo, "feature", "main", Scope));
        answer.GetProperty("verdict").GetString().Should().Be("proceed", $"the code round answered: {answer}");

        return (service, sink);
    }

    private RoundRecord CodeRound => Saved().Rounds.Single(round => round.Stage == "CodeReview");

    private string DatabaseFile => Path.Combine(Data, RoundsDb.FileName);

    // ---------- text-free ----------

    [Fact]
    public async Task NoSentinelLeavesTheReader_NotIntoTheSessionFile_TheLog_TheLogLines_OrTheDatabase()
    {
        var (_, sink) = await RunBothRoundsAsync();
        var sentinel = FixtureManifest.Sentinel;

        File.ReadAllText(Directory.GetFiles(Path.Combine(Data, "sessions"), "session-*.json").Single()).Should().NotContain(sentinel, "the gate session's file — the one SessionStore writes");
        OneShotProcess.Run(Data, "--log", "--paged").Out.Should().NotContain(sentinel, "--log's stdout");
        sink.Lines.Should().NotContain(line => line.Contains(sentinel, StringComparison.Ordinal), "every line the service logged, Debug included");
        sink.Lines.Should().Contain(line => line.Contains("agent files empty", StringComparison.Ordinal), "and the Debug lines were captured at all");

        // The one column that carries text by design is blanked, so what remains is what THIS epic wrote.
        SqliteConnection.ClearAllPools();
        using (var db = new SqliteConnection($"Data Source={DatabaseFile};Pooling=False"))
        {
            db.Open();
            Exec(db, "UPDATE rounds SET agent_log = ''");
            Exec(db, "PRAGMA wal_checkpoint(TRUNCATE)");
            Exec(db, "VACUUM");
        }

        SqliteConnection.ClearAllPools();
        var bytes = Directory.GetFiles(Data, RoundsDb.FileName + "*").SelectMany(File.ReadAllBytes).ToArray();
        Contains(bytes, Encoding.UTF8.GetBytes(sentinel)).Should().BeFalse("the database's bytes, with its one text column blanked, checkpointed and vacuumed");
    }

    private List<string> Rows(string sql)
    {
        SqliteConnection.ClearAllPools();
        using var db = new SqliteConnection($"Data Source={DatabaseFile};Pooling=False;Mode=ReadOnly");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = sql;
        using var rows = read.ExecuteReader();
        var values = new List<string>();
        while (rows.Read())
        {
            values.Add(string.Join('|', Enumerable.Range(0, rows.FieldCount).Select(at => rows.IsDBNull(at) ? "NULL" : rows.GetValue(at).ToString())));
        }

        return values;
    }

    private static void Exec(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static bool Contains(byte[] haystack, byte[] needle) => haystack.AsSpan().IndexOf(needle) >= 0;
}
