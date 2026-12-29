using System.Text.Json;
using CoaiMcp.Core.Context;
using CoaiMcp.Runners.Context;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A REAL <see cref="PanelService"/> over real git with FakeCli, after two live code rounds: what the size tests of E7 start from (S2 reconstructs the sizes,
/// S3 writes them). The repository and the data directory are temp folders.
/// </summary>
public abstract class LiveSizedGateBase : FakeCliGateBase
{
    protected const string Code = "CodeReview";

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected string DatabaseFile => Path.Combine(Data, RoundsDb.FileName);

    /// <summary>Open, a plan round, a code round, one more commit, a second code round: the live path records both sizes.</summary>
    protected async Task RecordTwoCodeRoundsLiveAsync()
    {
        var service = Service(_ => null, Temp.At("home"));
        await service.OpenAsync(Repo, "feature");
        await service.ReviewPlanAsync(Repo, "feature", Declared.Plan("a plan nobody objects to"));
        await service.ResolveAsync(Repo, "feature", "[]");
        Parse(await service.ReviewCodeAsync(Repo, "feature", "main", Scope)).TryGetProperty("error", out _).Should().BeFalse();
        await service.ResolveAsync(Repo, "feature", "[]");
        await File.AppendAllTextAsync(Path.Combine(Repo, "app.cs"), "one more\nand another\n", Ct);
        await Git("add", ".");
        await Git("commit", "-m", "the fix");
        Parse(await service.ReviewCodeAsync(Repo, "feature", "main", Scope, true)).TryGetProperty("error", out _).Should().BeFalse();
    }

    protected static string Shape(RoundSize size) => JsonSerializer.Serialize(new { size.Whole, size.Delta });

    protected void StripSizes()
    {
        SqliteConnection.ClearAllPools();
        using (var db = new SqliteConnection($"Data Source={DatabaseFile};Pooling=False"))
        {
            db.Open();
            BackfillWorld.Run(db, "UPDATE rounds SET size_state = '', delta_state = '', delta_from = '', size_origin = '', size_gitlinks = -1; DELETE FROM round_changes;");
        }

        var store = new SessionStore(Data);
        var file = store.Load(Repo, "feature")!;
        store.Save(file with { Rounds = [.. file.Rounds.Select(round => round with { Size = null, Gitlinks = null })] });
        SqliteConnection.ClearAllPools();
    }

}
