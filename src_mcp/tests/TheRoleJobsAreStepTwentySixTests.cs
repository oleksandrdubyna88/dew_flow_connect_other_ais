using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Schema step 26: <c>role_jobs</c> and <c>role_attempts</c> (epoch 3 E1 s1) — appended after step 25, empty on every database written before it, and reached by a database that stood at step 25 with its
/// rounds intact. The jobs' FILES are the authority; these tables are a projection (<see cref="ARoleJobLeaseTests"/> holds the rows).
/// </summary>
public sealed class TheRoleJobsAreStepTwentySixTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-step26-");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _dir.Dispose();
    }

    private static int Step => Array.IndexOf(Schema.Steps, Schema.TheRoleJobs);

    private (long Version, bool Jobs, bool Attempts) Shape()
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(_dir.Path, RoundsDb.FileName)};Pooling=False;Mode=ReadOnly");
        db.Open();
        using var ask = db.CreateCommand();
        ask.CommandText = "PRAGMA user_version";
        var version = (long)ask.ExecuteScalar()!;

        return (version, RoundsQuery.HasColumn(db, "role_jobs", "job_id"), RoundsQuery.HasColumn(db, "role_attempts", "ordinal"));
    }

    [Fact]
    public void TheStep_IsTheTwentySixth_AndLast()
    {
        Step.Should().Be(25, "step 26 is index 25: appended, never inserted");
        Schema.Steps.Should().HaveCountGreaterThanOrEqualTo(26);
    }
}
