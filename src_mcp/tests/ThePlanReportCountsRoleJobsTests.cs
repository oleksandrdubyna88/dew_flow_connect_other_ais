using System.Text.Json;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 4 E5 s1 t2: <c>--plan-report</c> counts the role jobs of an item and gives the sizes in and out of its rounds where the database holds them; the numbers of a parent are computed over the
/// real events of the parent and of every item below it (never a sum of the children's numbers), and the wall time of every item is the union of the intervals of its events.
/// </summary>
public sealed class ThePlanReportCountsRoleJobsTests : IDisposable
{
    private readonly PlanTreeRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private JsonElement Item(string path)
    {
        var (code, answer, err) = _rig.Report();
        code.Should().Be(0, err);

        return PlanTreeRig.Item(answer, path);
    }

    private static (int Count, int Succeeded) Jobs(JsonElement numbers) => (numbers.GetProperty("roleJobs").GetProperty("count").GetInt32(), numbers.GetProperty("roleJobs").GetProperty("succeeded").GetInt32());

    [Fact]
    public void AnItem_CountsItsRoleJobs_AndTheOnesThatSucceeded_AndTheirTimeIsInsideTheUnionWallSecondsAlreadyIs()
    {
        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(10));
        _rig.Job(PlanTreeRig.TaskOne, "failed", PlanTreeRig.Stamp(20), PlanTreeRig.Stamp(30));
        _rig.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(5), PlanTreeRig.Stamp(15));

        var one = Item(PlanTreeRig.TaskOne);

        Jobs(one).Should().Be((2, 1));
        one.GetProperty("rounds").GetInt32().Should().Be(1, "the old keys keep their name and meaning");
        one.GetProperty("gates").GetInt32().Should().Be(1);
        one.GetProperty("wallSeconds").GetDouble().Should().Be(15 * 60 + 10 * 60, "ten minutes of a job and a round that overlaps it by five are fifteen, then another job of ten");
        one.GetProperty("firstUtc").GetString().Should().Be(PlanTreeRig.Stamp(0));
        one.GetProperty("lastUtc").GetString().Should().Be(PlanTreeRig.Stamp(30));
        Jobs(Item(PlanTreeRig.TaskTwo)).Should().Be((1, 1));
        Jobs(Item(PlanTreeRig.TaskThree)).Should().Be((0, 0), "an item with no job has none");
    }

    [Fact]
    public void TheSizes_AreKnownOnlyWhereARoundRecordedThem_AndNoRecordIsNoNumberNotAZero()
    {
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), tokensIn: 100, tokensOut: 50);
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(7), tokensIn: 40, tokensOut: 10);
        _rig.Round(PlanTreeRig.TaskTwo, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));

        var one = Item(PlanTreeRig.TaskOne);
        var two = Item(PlanTreeRig.TaskTwo);
        var three = Item(PlanTreeRig.TaskThree);

        one.GetProperty("sizeIn").GetProperty("known").GetBoolean().Should().BeTrue();
        one.GetProperty("sizeIn").GetProperty("tokens").GetInt64().Should().Be(140);
        one.GetProperty("sizeOut").GetProperty("tokens").GetInt64().Should().Be(60);
        one.GetProperty("sizeIn").GetProperty("partial").GetBoolean().Should().BeFalse();
        foreach (var unknown in new[] { two, three })
        {
            unknown.GetProperty("sizeIn").GetProperty("known").GetBoolean().Should().BeFalse();
            unknown.GetProperty("sizeIn").GetProperty("tokens").ValueKind.Should().Be(JsonValueKind.Null, "a round that recorded no size, or no round, has no number: it is not a zero");
            unknown.GetProperty("sizeOut").GetProperty("known").GetBoolean().Should().BeFalse();
        }
    }

    [Fact]
    public void AParent_IsComputedOverTheRealEventsOfItselfAndEveryItemBelow_AndItsWallTimeIsAUnion_NotASum()
    {
        // child A: 10:00-10:10 (600 s); child B, a coder job that overlaps A by five minutes: 10:05-10:15 (600 s); an event that names the PARENT itself: 10:14-10:30 (960 s).
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(10));
        _rig.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(5), PlanTreeRig.Stamp(15));
        _rig.Round(PlanTreeRig.Story, "CodeReview", "proceed", PlanTreeRig.Stamp(14), PlanTreeRig.Stamp(30), session: "other");

        var (code, answer, err) = _rig.Report();

        code.Should().Be(0, err);
        PlanTreeRig.Item(answer, PlanTreeRig.TaskOne).GetProperty("wallSeconds").GetDouble().Should().Be(600, "child A");
        PlanTreeRig.Item(answer, PlanTreeRig.TaskTwo).GetProperty("wallSeconds").GetDouble().Should().Be(600, "child B");
        var story = PlanTreeRig.Item(answer, PlanTreeRig.Story);
        story.GetProperty("wallSeconds").GetDouble().Should().Be(960, "the old keys of a parent count the parent's own events: that is their meaning");
        var rollup = story.GetProperty("rollup");
        rollup.GetProperty("wallSeconds").GetDouble().Should().Be(30 * 60, "the union of 10:00-10:10, 10:05-10:15 and 10:14-10:30; the sum of the three would be 2160 and the sum of the children 1200");
        rollup.GetProperty("rounds").GetInt32().Should().Be(2, "the round of the child and the round that names the parent itself");
        rollup.GetProperty("gates").GetInt32().Should().Be(2);
        Jobs(rollup).Should().Be((1, 1));
        rollup.GetProperty("firstUtc").GetString().Should().Be(PlanTreeRig.Stamp(0));
        rollup.GetProperty("lastUtc").GetString().Should().Be(PlanTreeRig.Stamp(30));
        foreach (var above in new[] { PlanTreeRig.Epic, PlanTreeRig.Epoch, PlanTreeRig.Feature })
        {
            var item = PlanTreeRig.Item(answer, above);
            item.GetProperty("rollup").GetProperty("wallSeconds").GetDouble().Should().Be(30 * 60, above);
            item.GetProperty("rollup").GetProperty("rounds").GetInt32().Should().Be(2, above);
            item.GetProperty("rounds").GetInt32().Should().Be(0, $"{above} has no event of its own: the old keys do not add the children up");
        }

        PlanTreeRig.Item(answer, PlanTreeRig.StoryTwo).GetProperty("rollup").GetProperty("wallSeconds").GetDouble().Should().Be(0, "a sibling story takes nothing of the story beside it");
    }

    [Fact]
    public void TheGateSpans_AreTheUnionOfTheGateRounds_SoAnOverlapIsOneSpan_AndAJobIsNoGate()
    {
        // two gate rounds that overlap (10:00-10:10 and 10:05-10:15), one apart (10:20-10:25), and a coder job inside the gap, which is no gate.
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(10));
        _rig.Round(PlanTreeRig.TaskTwo, "CodeReview", "proceed", PlanTreeRig.Stamp(5), PlanTreeRig.Stamp(15), session: "other");
        _rig.Round(PlanTreeRig.Story, "PlanReview", "proceed", PlanTreeRig.Stamp(20), PlanTreeRig.Stamp(25), session: "third");
        _rig.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(16), PlanTreeRig.Stamp(19));

        var (code, answer, err) = _rig.Report();

        code.Should().Be(0, err);
        var rollup = PlanTreeRig.Item(answer, PlanTreeRig.Story).GetProperty("rollup");
        var spans = rollup.GetProperty("gateSpans").EnumerateArray().Select(span => (span.GetProperty("from").GetString(), span.GetProperty("to").GetString())).ToList();
        spans.Should().Equal([(PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(15)), (PlanTreeRig.Stamp(20), PlanTreeRig.Stamp(25))], "two overlapping rounds are one span; a job is not a gate");
        rollup.GetProperty("gateSeconds").GetDouble().Should().Be(20 * 60, "the gate time is the length of the spans");
        PlanTreeRig.Item(answer, PlanTreeRig.TaskThree).GetProperty("gateSpans").GetArrayLength().Should().Be(0, "an item with no gate has no span");
    }

    [Fact]
    public void ACons_OnAChild_IsInTheParentsRollup_AndNotInItsOwnKeys()
    {
        _rig.Cons(PlanTreeRig.TaskOne, PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(2));

        var epic = Item(PlanTreeRig.Epic);

        epic.GetProperty("cons").GetInt32().Should().Be(0);
        epic.GetProperty("rollup").GetProperty("cons").GetInt32().Should().Be(1);
    }

    [Fact]
    public void AParentIsPartial_WhenANumberOfAnEventBelowIsNotKnown_AndNotOtherwise()
    {
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), tokensIn: 100, tokensOut: 50);
        _rig.Round(PlanTreeRig.TaskTwo, "CodeReview", "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(7));
        _rig.Round(PlanTreeRig.TaskThree, "CodeReview", "proceed", PlanTreeRig.Stamp(8), PlanTreeRig.Stamp(9), tokensIn: 7, tokensOut: 3);

        var (code, answer, err) = _rig.Report();

        code.Should().Be(0, err);
        var story = PlanTreeRig.Item(answer, PlanTreeRig.Story).GetProperty("rollup");
        story.GetProperty("sizeIn").GetProperty("known").GetBoolean().Should().BeTrue("one round below has a size");
        story.GetProperty("sizeIn").GetProperty("tokens").GetInt64().Should().Be(100, "the total skips the round whose size is not known; it does not count it as nothing");
        story.GetProperty("sizeIn").GetProperty("partial").GetBoolean().Should().BeTrue();
        story.GetProperty("partial").GetBoolean().Should().BeTrue();
        PlanTreeRig.Item(answer, PlanTreeRig.Epic).GetProperty("rollup").GetProperty("partial").GetBoolean().Should().BeTrue("the flag climbs with the events");
        PlanTreeRig.Item(answer, PlanTreeRig.Feature).GetProperty("rollup").GetProperty("sizeIn").GetProperty("tokens").GetInt64().Should().Be(107);
        var whole = PlanTreeRig.Item(answer, PlanTreeRig.StoryTwo).GetProperty("rollup");
        whole.GetProperty("partial").GetBoolean().Should().BeFalse("the control: a story whose every round has its size is not partial");
        whole.GetProperty("sizeIn").GetProperty("tokens").GetInt64().Should().Be(7);
        PlanTreeRig.Item(answer, PlanTreeRig.TaskOne).GetProperty("partial").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void AnEventThatHasNotEnded_MakesTheWallTimePartial_AndAddsNothingToIt()
    {
        // The open job starts AFTER the other ended, so a minute wrongly added for it would show in the union.
        _rig.Job(PlanTreeRig.TaskOne, "running", PlanTreeRig.Stamp(5), string.Empty);
        _rig.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(4));

        var story = Item(PlanTreeRig.Story).GetProperty("rollup");

        story.GetProperty("wallSeconds").GetDouble().Should().Be(240);
        story.GetProperty("wallPartial").GetBoolean().Should().BeTrue("a job that is still running has a length nobody knows yet");
        story.GetProperty("partial").GetBoolean().Should().BeTrue();
        Jobs(story).Should().Be((2, 1));
    }

    [Fact]
    public void ADatabaseAnOlderServerWrote_WithNoRoleJobsTable_AnswersZerosForTheJobs_AndTheSizesTheRoundsHold()
    {
        var older = TempDir.For("coai-plan-report-old-").Path;
        var steps = Schema.Steps[..Array.IndexOf(Schema.Steps, Schema.TheRoleJobs)];
        using (var db = new SqliteConnection($"Data Source={Path.Combine(older, RoundsDb.FileName)};Pooling=False"))
        {
            db.Open();
            using var make = db.CreateCommand();
            make.CommandText = string.Join(";\n", steps) + $"; PRAGMA user_version={steps.Length};"
                + $"INSERT INTO sessions (id, repo_path, branch, opened_utc) VALUES ('s', $repo, 'b', '2026-12-02T10:00:00.000Z');"
                + $"INSERT INTO rounds (session_id, stage, number, status, verdict, started_utc, completed_utc, tokens_in, tokens_out, accepted, work_item) VALUES ('s', 'CodeReview', 1, 'done', 'proceed', '{PlanTreeRig.Stamp(0)}', '{PlanTreeRig.Stamp(1)}', 0, 0, 0, '{PlanTreeRig.TaskOne}');"
                + $"INSERT INTO rounds (session_id, stage, number, status, verdict, started_utc, completed_utc, tokens_in, tokens_out, accepted, work_item) VALUES ('s', 'CodeReview', 2, 'done', 'proceed', '{PlanTreeRig.Stamp(2)}', '{PlanTreeRig.Stamp(3)}', 9, 4, 0, '{PlanTreeRig.TaskTwo}');";
            make.Parameters.AddWithValue("$repo", _rig.Root);
            make.ExecuteNonQuery();
        }

        SqliteConnection.ClearAllPools();
        var output = new StringWriter();
        var env = new Dictionary<string, string> { ["COAI_DATA_DIR"] = older };

        var code = PlanReportMode.Run(["--plan-report", _rig.FeatureFolder, "--json"], name => env.GetValueOrDefault(name), _rig.Root, output, _ => { });

        code.Should().Be(0);
        using var json = JsonDocument.Parse(output.ToString());
        var one = PlanTreeRig.Item(json.RootElement, PlanTreeRig.TaskOne);
        var two = PlanTreeRig.Item(json.RootElement, PlanTreeRig.TaskTwo);
        Jobs(one).Should().Be((0, 0));
        Jobs(two).Should().Be((0, 0));
        one.GetProperty("rounds").GetInt32().Should().Be(1, "as before");
        one.GetProperty("sizeIn").GetProperty("known").GetBoolean().Should().BeFalse("a round that recorded no size has none");
        two.GetProperty("sizeIn").GetProperty("tokens").GetInt64().Should().Be(9);
        File.Exists(Path.Combine(older, RoundsDb.FileName)).Should().BeTrue();
        using var after = new SqliteConnection($"Data Source={Path.Combine(older, RoundsDb.FileName)};Pooling=False;Mode=ReadOnly");
        after.Open();
        RoundsQuery.HasColumn(after, "role_jobs", "job_id").Should().BeFalse("a reader runs no migration step: it leaves the older file as it was");
    }
}
