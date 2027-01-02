using System.Text.Json;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Critical (issue #1274): <c>--gate-counts</c> is what the map of the gates says about its use. A miss tells the person that a gate never runs when it
/// does, or counts a gate that was skipped. Real process, real database file, fixed clock.
/// </summary>
public sealed class HowOftenEachGateRanTests : IDisposable
{
    private const string Now = "2026-10-31T12:00:00.0000000Z";
    private const string FirstOfTheWindow = "2026-10-01T12:00:00.0000000Z";
    private const string JustBefore = "2026-10-01T11:59:59.9999999Z";
    private const string LastYear = "2025-10-30T08:00:00.0000000Z";

    private readonly TempDir _dir = TempDir.For("gatecounts-");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    [Fact]
    public void The_window_is_thirty_days_the_last_time_is_of_all_time_and_a_skip_is_not_a_round()
    {
        Made();
        Round(1, "CodeReview", "proceed", FirstOfTheWindow);
        Round(2, "CodeReview", "revise", "2026-10-30T12:00:00.0000000Z");
        Round(3, "CodeReview", "proceed", JustBefore);
        Round(4, "CodeReview", "proceed", Now);
        Round(1, "TestsReview", "proceed", LastYear);
        Round(1, "FeatureReview", "skipped", "2026-10-20T12:00:00.0000000Z");

        var stops = Stops();

        stops["CodeReview"].Should().Be((2, 0, Now), "the first instant is in the window and the last is not");
        stops["TestsReview"].Should().Be((0, 0, LastYear), "not used lately is not the same as never");
        stops["FeatureReview"].Should().Be((0, 1, null), "nobody was asked");
        stops["PlanReview"].Should().Be((0, 0, null));
    }

    [Fact]
    public void Several_models_asked_at_once_are_one_call()
    {
        Made();
        foreach (var (id, caller, at) in new[] { ("a", "one", 1), ("b", "one", 1), ("c", "two", 1), ("d", "one", 2) })
        {
            Execute($"INSERT INTO consultations (id, caller, started_utc) VALUES ('{id}', '{caller}', '2026-10-2{at}T12:00:00.0000000Z')");
        }

        Execute("INSERT INTO question_consults (id, started_utc) VALUES ('q', '2026-10-21T12:00:00.0000000Z')");
        Execute("INSERT INTO manual_rounds (file_id, record, session_id, round, kind, shown_utc, state) VALUES "
            + "('a', 'r', 's', 1, 'before', '2026-10-21T12:00:00.000Z', 'answered'), ('b', 'r', 's', 2, 'before', '2025-10-21T12:00:00.000Z', 'answered')");

        var stops = Stops();

        stops["cons"].Count.Should().Be(3);
        stops["consask"].Count.Should().Be(1);
        stops["ManualTests"].Count.Should().Be(1, "a round of manual tests counts from when the person was shown it");
    }

    [Fact]
    public void An_older_database_says_what_it_does_not_track_and_no_database_is_noughts()
    {
        Stops().Values.Should().OnlyContain(stop => stop.Count == 0 && stop.Last == null);
        File.Exists(_dir.At(RoundsDb.FileName)).Should().BeFalse("a reader makes nothing");

        Made();
        Execute("DROP TABLE question_consults");

        Stops()["consask"].Count.Should().BeNull("a nought would say that nobody asked");
    }

    [Fact]
    public void A_database_that_will_not_read_is_74_and_no_numbers()
    {
        File.WriteAllText(_dir.At(RoundsDb.FileName), new string('x', 4096));

        var (code, output, _) = OneShotProcess.Run(_dir, "--gate-counts");

        code.Should().Be(74);
        output.Trim().Should().BeEmpty("a nought would say that nothing ran");

        File.Delete(_dir.At(RoundsDb.FileName));
        Directory.CreateDirectory(_dir.At(RoundsDb.FileName));
        OneShotProcess.Run(_dir, "--gate-counts").Code.Should().Be(74, "something is there, and it is no database");
    }

    [Theory]
    [InlineData(65, "--now", "yesterday")]
    [InlineData(65, "--now", "0001-01-01T00:00:00Z")]
    [InlineData(65, "--now")]
    [InlineData(65, "--what")]
    [InlineData(65, "--claude-folder", "--given-folder")]
    [InlineData(65, "--store", "x")]
    [InlineData(75, "--given-folder", "--store", "another")]
    [InlineData(75, "--given-folder", "--store", "--now")]
    public void A_wrong_request_is_refused_and_never_64(int code, params string[] args)
    {
        Made();

        var (exit, output, _) = OneShotProcess.Run(_dir, ["--gate-counts", .. args]);

        exit.Should().Be(code);
        output.Trim().Should().BeEmpty();
    }

    private Dictionary<string, (int? Count, int? Skipped, string? Last)> Stops()
    {
        var (code, output, error) = OneShotProcess.Run(_dir, "--gate-counts", "--now", "2026-10-31T12:00:00Z");
        code.Should().Be(0, error);
        using var answer = JsonDocument.Parse(output);

        return answer.RootElement.GetProperty("stops").EnumerateArray().ToDictionary(
            one => one.GetProperty("key").GetString()!, one => (Number(one, "count"), Number(one, "skipped"), one.TryGetProperty("lastUtc", out var last) ? last.GetString() : null));
    }

    private static int? Number(JsonElement one, string name) => one.TryGetProperty(name, out var value) ? value.GetInt32() : null;

    private void Made() => RoundsDb.Open(_dir, Serilog.Core.Logger.None)!.Dispose();

    private void Round(int number, string stage, string verdict, string startedUtc) => Execute(
        "INSERT OR IGNORE INTO sessions (id, repo_path, branch, opened_utc) VALUES ('s', '/r', 'b', '');"
        + "INSERT INTO rounds (session_id, stage, number, status, verdict, started_utc, completed_utc) "
        + $"VALUES ('s', '{stage}', {number}, 'done', '{verdict}', '{startedUtc}', '{startedUtc}')");

    private void Execute(string sql)
    {
        using var db = new SqliteConnection($"Data Source={_dir.At(RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var write = db.CreateCommand();
        write.CommandText = sql;
        write.ExecuteNonQuery();
    }
}
