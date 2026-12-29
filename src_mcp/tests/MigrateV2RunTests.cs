using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using CoaiMcp.Server.Migrations;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The migration as a whole run (E1.S4, scenarios 8–14, 17 and 18): killed at every boundary, run twice, run dry, run by two processes, run on a folder that cannot
/// be written, over a corrupt file, over a session somebody holds, over a store that comes back, and gated by version.
/// </summary>
public sealed class MigrateV2RunTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("coai-migrate-v2-");

    private int _folders;

    public void Dispose() => _root.Dispose();

    /// <summary>A new folder of the mixed data every run test starts from.</summary>
    private string Folder(bool mixed = true)
    {
        var dir = Path.Combine(_root.Path, "data" + _folders++);
        Directory.CreateDirectory(dir);
        if (mixed)
        {
            MigrateV2Data.Mixed(dir);
        }

        return dir;
    }

    // ---------- scenario 8 ----------

    [Fact]
    public void S8_AKillAtEveryBoundary_ThenOneCleanRun_LeavesTheTreeOfOneCleanRun()
    {
        var reference = Folder();
        var boundaries = 0;
        var clean = MigrateV2Data.Migration(reference, atBoundary: _ => boundaries++).Apply();
        clean.Status.Should().Be("done");
        clean.Counts.Should().BeEquivalentTo(new MigrateV2Counts(3, 4, 2, 3, 0, 0, 0));
        var expected = MigrateV2Data.Tree(reference, withFolders: true);
        boundaries.Should().BeGreaterThan(40, "four boundaries around every object, and one before the marker");

        for (var k = 0; k < boundaries; k++)
        {
            var dir = Folder();
            var killed = () => MigrateV2Data.Migration(dir, atBoundary: n => { if (n == k) { throw new SimulatedKill(k); } }).Apply();
            killed.Should().Throw<SimulatedKill>($"boundary {k} of {boundaries}");

            var resumed = MigrateV2Data.Apply(dir);

            resumed.Status.Should().Be("done", $"after a kill at boundary {k}");
            MigrateV2Data.Tree(dir, withFolders: true).Should().Equal(expected, $"a kill at boundary {k} then a clean run equals one clean run");
            File.Exists(MigrationV2.MarkerFile(dir)).Should().BeTrue($"the marker is written by the run that finished, after a kill at {k}");
        }
    }

    // ---------- scenario 11 ----------

    [Fact]
    public async Task S11_WhileAnotherMigrationHoldsTheLease_TheRealBinaryAnswers75Busy_AndChangesNothing()
    {
        var dir = Folder();
        var reference = Folder();
        MigrateV2Data.Apply(reference);
        var before = MigrateV2Data.Tree(dir, withFolders: true);
        Directory.CreateDirectory(Path.Combine(dir, "claims"));
        var other = HeldFile.TryHold(MigrationV2Lease.FileFor(dir));
        other.Should().NotBeNull("this test is the other migration");
        try
        {
            var (code, output, _) = await MigrateV2Data.Binary(dir, "--migrate-v2", "--apply");

            code.Should().Be(75);
            MigrateV2Data.Report(output).GetProperty("status").GetString().Should().Be("busy");
            MigrateV2Data.Tree(dir, withFolders: true).Should().Equal(before, "the loser touched nothing");
            File.Exists(MigrationV2.MarkerFile(dir)).Should().BeFalse("no marker from a run that did not run");
        }
        finally
        {
            other!.Dispose();
        }

        var (second, _, err) = await MigrateV2Data.Binary(dir, "--migrate-v2", "--apply");

        second.Should().Be(0, err);
        MigrateV2Data.Tree(dir, withFolders: true).Should().Equal(MigrateV2Data.Tree(reference, withFolders: true), "the result equals one run");
    }

    [Theory]
    [InlineData("session")]
    [InlineData("card")]
    [InlineData("settings")]
    public void S13_AnUnreadableObjectOfAnyKind_MakesTheApplyPartial_Exit75_AndWritesNoMarker(string kind)
    {
        var dir = Folder();
        var file = kind switch
        {
            "session" => Path.Combine(dir, "sessions", "session-eeeeeeeeeeeeeeee.json"),
            "card" => Path.Combine(dir, "escalations", "zzzzzzzzzzzz.json"),
            _ => Path.Combine(dir, "settings.json"),
        };
        File.WriteAllText(file, "{ this is not json");

        var (code, output, err) = MigrateV2Data.Mode(dir, "--apply");

        code.Should().Be(75, err);
        MigrateV2Data.Report(output).GetProperty("status").GetString().Should().Be("partial");
        MigrateV2Data.Report(output).GetProperty("counts").GetProperty("unreadable").GetInt32().Should().Be(1);
        File.ReadAllText(file).Should().Be("{ this is not json");
        File.Exists(MigrationV2.MarkerFile(dir)).Should().BeFalse();
    }

    // ---------- scenario 14 ----------

    [Fact]
    public void S14_ASessionWhoseClaimIsHeld_IsDeferred_Exit75_NoMarker_AndTheNextRunCompletes()
    {
        var dir = Folder(mixed: false);
        MigrateV2Data.Plant("f3", "plan-pending", dir);
        var file = MigrateV2Data.SessionFile(dir, "plan");
        var state = MigrateV2Data.Load(dir, file).State;
        var bytes = File.ReadAllBytes(file);
        var claim = SessionClaim.TryTake(dir, MigrateV2Data.Repo, state.Branch);
        claim.Should().NotBeNull("this test is the call that is changing the session");
        try
        {
            var (code, output, _) = MigrateV2Data.Mode(dir, "--apply");

            code.Should().Be(75);
            var report = MigrateV2Data.Report(output);
            report.GetProperty("status").GetString().Should().Be("partial");
            report.GetProperty("counts").GetProperty("deferred").GetInt32().Should().Be(1);
            File.ReadAllBytes(file).Should().Equal(bytes, "a session somebody is changing is not touched");
            File.Exists(MigrationV2.MarkerFile(dir)).Should().BeFalse("no marker: the next start retries");
        }
        finally
        {
            claim!.Dispose();
        }

        var (second, secondOut, err) = MigrateV2Data.Mode(dir, "--apply");

        second.Should().Be(0, err);
        MigrateV2Data.Report(secondOut).GetProperty("counts").GetProperty("sessions").GetInt32().Should().Be(1);
        LegacyHold.Stands(MigrateV2Data.Load(dir, file).State).Should().BeFalse();
        File.Exists(MigrationV2.MarkerFile(dir)).Should().BeTrue();
    }

    [Fact]
    public void S18_AMarkerOfTheseTables_StopsTheAutomaticRun_AndOneOfOtherTablesLetsItRunAgain()
    {
        var hash = MigrationV2Tables.Default.Hash;
        MigrationV2.ShouldRunAutomatically(new Version(2, 0, 0), hash, hash).Should().BeFalse("migrated by these tables already");

        var dir = Folder(mixed: false);
        MigrateV2Data.Plant("f3", "plan-pending", dir);
        var file = MigrateV2Data.SessionFile(dir, "plan");
        var said = new List<string>();

        MigrateV2Mode.RunAutomatic(dir, new Version(0, 89, 2), said.Add, MigrateV2Data.Sink(dir));
        LegacyHold.Stands(MigrateV2Data.Load(dir, file).State).Should().BeTrue("a v1 build never migrates by itself");
        Directory.Exists(MigrationV2.MigrationsDir(dir)).Should().BeFalse();

        MigrateV2Mode.RunAutomatic(dir, new Version(2, 0, 0), said.Add, MigrateV2Data.Sink(dir));
        LegacyHold.Stands(MigrateV2Data.Load(dir, file).State).Should().BeFalse("a v2 build migrates before it serves");
        MigrationV2.MarkerHash(dir).Should().Be(hash);

        // A second held session appears (a v1 server still alive wrote it) — the marker keeps the automatic run away from it …
        MigrateV2Data.Plant("f3", "plan-pending", dir);
        MigrateV2Mode.RunAutomatic(dir, new Version(2, 0, 0), said.Add, MigrateV2Data.Sink(dir));
        LegacyHold.Stands(MigrateV2Data.Load(dir, file).State).Should().BeTrue("the marker gates the automatic run; only the one-shot mode scans again");

        // … until the tables of this build are not the marker's.
        File.WriteAllText(MigrationV2.MarkerFile(dir), """{"schema":1,"tablesHash":"an-older-build","finishedUtc":"2026-01-01T00:00:00Z","version":"2.0.0"}""");
        MigrateV2Mode.RunAutomatic(dir, new Version(2, 0, 0), said.Add, MigrateV2Data.Sink(dir));
        LegacyHold.Stands(MigrateV2Data.Load(dir, file).State).Should().BeFalse("a marker made by other tables runs the migration again");
        MigrationV2.MarkerHash(dir).Should().Be(hash);
    }
}
