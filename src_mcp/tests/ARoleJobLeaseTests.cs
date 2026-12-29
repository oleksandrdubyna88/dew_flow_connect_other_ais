using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The lease, the generation and the sweep of a role job (epoch 3 E1 s1, scenarios A2 to A5 and A16 of <c>v2/epoch-3/e1-role-jobs-ba/SPEC.md</c>). The job FILES are the authority; a job is <c>lost</c> only
/// when its OS lock is free, and a stale heartbeat is <c>stalled</c>, never <c>lost</c>.
/// </summary>
/// <remarks>
/// <para><b>The holder is a real process.</b> The kernel frees a lock when its holder dies, and that — not a pid, not a timestamp — is what these tests stand on, so a test kills a real holder (A4) and stops a
/// real one (A5) instead of simulating either. They run FakeCli's <c>lease-hold</c> verb, which takes the product's own <c>HeldFile.TryHold</c>.</para>
/// <para>In the serial <c>fakecli-env</c> collection for the reason <see cref="EngineLeaseTests"/> gives: FakeCli reads its argv verbs only while <c>FAKECLI_MODE</c> is unset.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ARoleJobLeaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 23, 9, 0, 0, TimeSpan.Zero);

    private static RoleJobRecord Terminal(RoleJobRecord job, string state, DateTime endedUtc) => job with { State = state, EndedUtc = endedUtc };

    // ---- A2: two takers race — one wins, the generation moves once ----

    [Fact]
    public async Task A2_TwoTakersRace_OneWins_AndTheGenerationMovesOnce()
    {
        using var world = new RoleJobWorld();
        var job = world.NewJob();
        using var gate = new Barrier(8);

        var takers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            gate.SignalAndWait();

            return world.Store.TryTake(job.JobId);
        })).ToArray();
        var taken = await Task.WhenAll(takers);

        try
        {
            taken.Where(lease => lease is not null).Should().ContainSingle("the lease is one file held exclusively: of eight takers, one gets it");
            world.Store.Read(job.JobId)!.Generation.Should().Be(1, "the winner added one to the generation, once");
            taken.Single(lease => lease is not null)!.Generation.Should().Be(1);
        }
        finally
        {
            foreach (var lease in taken)
            {
                lease?.Dispose();
            }
        }

        using var next = world.Store.TryTake(job.JobId);
        next.Should().NotBeNull("the winner let go");
        next!.Generation.Should().Be(2, "a taker after a release is one more taking");
    }

    [Fact]
    public void A2_ATerminalJobCannotBeTakenAgain()
    {
        using var world = new RoleJobWorld();
        var job = world.NewJob();
        using (var lease = world.Store.TryTake(job.JobId)!)
        {
            lease.Write(current => Terminal(current, RoleJobStates.Succeeded, DateTime.UtcNow)).Should().BeOfType<RoleJobWrite.Written>();
        }

        world.Store.TryTake(job.JobId).Should().BeNull("a terminal state is final");
        world.Store.Read(job.JobId)!.Generation.Should().Be(1);
    }

    // ---- A3: a stale generation is refused — and the file is unchanged ----

    [Fact]
    public void A3_AStaleHolder_IsRefusedEveryWrite_AndNothingOnDiskChanges()
    {
        using var world = new RoleJobWorld();
        var job = world.NewJob();
        using var lease = world.Store.TryTake(job.JobId)!;
        var folder = world.Store.FolderOf(job.JobId)!;
        world.Store.BumpGeneration(job.JobId).Should().Be(2, "a cancel fences the holder without taking the lease");
        var before = File.ReadAllText(folder.JobFile);

        lease.Write(current => current with { State = RoleJobStates.Running }).Should().BeEquivalentTo(new RoleJobWrite.Stale(2));
        lease.Publish("""{"late":true}""", current => Terminal(current, RoleJobStates.Succeeded, DateTime.UtcNow)).Should().BeEquivalentTo(new RoleJobWrite.Stale(2));
        lease.Beat("running", 1, 0).Should().BeFalse("the heartbeat compares too");
        lease.IsCurrent().Should().BeFalse();

        File.ReadAllText(folder.JobFile).Should().Be(before, "a refused write leaves the file byte for byte as it was");
        File.Exists(folder.ResultFile).Should().BeFalse("a stale holder publishes nothing");
        File.Exists(folder.HeartbeatFile).Should().BeFalse();
    }

    // ---- A4: the holder is killed — lost, the child killed, one notice ----

    [Fact]
    public async Task A4_AHolderKilled_IsLost_ItsChildIsKilled_AndOneNoticeIsWritten()
    {
        var clock = new ManualClock(T0);
        using var world = new RoleJobWorld(clock);
        var job = world.NewJob();
        using var holder = world.HoldLease(job.JobId);
        using var sleeper = world.Sleeper();
        var child = RoleJobWorld.Identity(sleeper);
        world.Store.Change(job.JobId, current => current with { State = RoleJobStates.Running, Runner = RoleJobWorld.Identity(holder), Child = child });

        RoleJobWorld.Kill9(holder);
        world.Store.Observe(job.JobId)!.Dead.Should().BeFalse("the lease is free but the grace has not passed: a runner still starting is not taken for dead");
        clock.Advance(RoleJobLimits.LostGrace + TimeSpan.FromSeconds(1));
        world.Store.Observe(job.JobId)!.Dead.Should().BeTrue("a free lease on a job that is not over, past the grace, is a dead runner");

        await world.Keeper.InspectAsync(job.JobId);

        var after = world.Store.Read(job.JobId)!;
        after.State.Should().Be(RoleJobStates.Lost);
        after.Stop.Should().Be("lost");
        after.Child.Should().BeNull();
        after.Generation.Should().Be(1, "the keeper took the lease through the one door");
        RoleJobWorld.WaitFor(() => !RoleJobWorld.IsAlive(child), "the recorded child to be killed");
        world.NoticeCodes.Should().Equal(ServerNoticeCodes.RoleJobLost);
        world.Notices.Single().Subject.Should().Be(job.JobId);

        await world.Keeper.InspectAsync(job.JobId);
        world.NoticeCodes.Should().Equal([ServerNoticeCodes.RoleJobLost], "a job is lost once");
    }

    [Fact]
    public async Task A4_AChildThatIsNotTheRecordedOne_IsNeverTouched()
    {
        // The identity is the pid AND the start time: a record whose start time does not match is a stranger that inherited the number.
        var clock = new ManualClock(T0);
        using var world = new RoleJobWorld(clock);
        var job = world.NewJob();
        using var sleeper = world.Sleeper();
        var wrong = RoleJobWorld.Identity(sleeper) with { StartedUtc = DateTime.UtcNow.AddDays(-3) };
        world.Store.Change(job.JobId, current => current with { State = RoleJobStates.Running, Child = wrong });
        clock.Advance(TimeSpan.FromMinutes(5));

        await world.Keeper.InspectAsync(job.JobId);

        world.Store.Read(job.JobId)!.State.Should().Be(RoleJobStates.Lost);
        RoleJobWorld.IsAlive(RoleJobWorld.Identity(sleeper)).Should().BeTrue("a process whose start time is not the recorded one is not ours to kill");
    }

    [Theory]
    [InlineData(true, 119, false, false)]
    [InlineData(true, 121, true, false)]
    [InlineData(true, 3600, true, false)]
    [InlineData(false, 20, false, false)]
    [InlineData(false, 31, false, true)]
    [InlineData(false, 3600, false, true)]
    public void A5_TheJudgement_IsAPureFunctionOfTheLeaseAndTheSilence(bool leaseHeld, int silentSeconds, bool stalled, bool dead)
    {
        var now = T0.UtcDateTime;
        var job = new RoleJobRecord { JobId = "r20261123090000-00000000", State = RoleJobStates.Running, UpdatedUtc = now.AddSeconds(-silentSeconds) };

        var seen = RoleJobLiveness.Judge(job, heartbeat: null, leaseHeld, now);

        (seen.Stalled, seen.Dead).Should().Be((stalled, dead));
    }

    // ---- A16: retention ----

    [Fact]
    public void A16_ATerminalFolderGoesAfterThirtyDays_AndOneThatIsNotOverNever()
    {
        var clock = new ManualClock(T0);
        using var world = new RoleJobWorld(clock);
        var old = Finished(world, T0.UtcDateTime);
        var young = Finished(world, T0.UtcDateTime.AddDays(20));
        var queued = world.NewJob();
        clock.Advance(TimeSpan.FromDays(40));

        var removed = RoleJobRetention.Apply(world.Store, Serilog.Core.Logger.None);

        removed.Should().Equal(old);
        world.Store.Read(old).Should().BeNull();
        world.Store.Read(young).Should().NotBeNull("20 days old is inside the 30");
        world.Store.Read(queued.JobId).Should().NotBeNull("a job that is not over is never removed, however old");
        RoleJobLimits.RetainFor.Should().Be(TimeSpan.FromDays(30));
        RoleJobLimits.RetainAtMost.Should().Be(200);
    }

    private static string Finished(RoleJobWorld world, DateTime endedUtc)
    {
        var job = world.NewJob();
        using var lease = world.Store.TryTake(job.JobId)!;
        lease.Write(current => Terminal(current, RoleJobStates.Succeeded, endedUtc)).Should().BeOfType<RoleJobWrite.Written>();

        return job.JobId;
    }

    private static (string State, int Generation)? RowOf(RoleJobWorld world, string jobId)
    {
        try
        {
            using var db = new SqliteConnection($"Data Source={Path.Combine(world.DataDir, "coai.db")};Pooling=False;Mode=ReadOnly");
            db.Open();
            using var ask = db.CreateCommand();
            ask.CommandText = "SELECT state, generation FROM role_jobs WHERE job_id = $id";
            ask.Parameters.AddWithValue("$id", jobId);
            using var reader = ask.ExecuteReader();

            return reader.Read() ? (reader.GetString(0), reader.GetInt32(1)) : null;
        }
        catch (SqliteException e)
        {
            throw new InvalidOperationException($"the rounds database has no row to read ({e.Message}); the log said: {world.LogText}", e);
        }
    }

    [Fact]
    public void AnUnwritableDatabase_ChangesNoJobResult()
    {
        using var world = new RoleJobWorld();
        // A folder where the database file should be: the database cannot be opened, whatever anybody does.
        Directory.CreateDirectory(Path.Combine(world.DataDir, "coai.db"));
        var store = world.ProjectedStore();
        var job = store.Create(new RoleJobRequest { JobId = RoleJobIds.New(world.Clock), Role = "probe", RepoPath = world.DataDir, Brief = "succeed", TimeoutMinutes = 30 });

        using var lease = store.TryTake(job.JobId)!;
        lease.Publish("""{"ok":true}""", current => Terminal(current, RoleJobStates.Succeeded, DateTime.UtcNow)).Should().BeOfType<RoleJobWrite.Written>("a view that cannot be written is never a failed job");

        store.Read(job.JobId)!.State.Should().Be(RoleJobStates.Succeeded);
        store.FolderOf(job.JobId)!.ReadResult().Should().Be("""{"ok":true}""");
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("r20261123090000-0000000/")]
    [InlineData("/etc/passwd")]
    [InlineData("r20261123090000-0000000g")]
    [InlineData("R20261123090000-00000000")]
    [InlineData("r20261123090000-00000000 ")]
    [InlineData("")]
    public void AnId_ThatIsNotTheExactShape_NamesNoFolder(string id)
    {
        using var world = new RoleJobWorld();

        RoleJobIds.IsValid(id).Should().BeFalse();
        world.Store.FolderOf(id).Should().BeNull();
        world.Store.Read(id).Should().BeNull();
        world.Store.TryTake(id).Should().BeNull();
        world.Store.BumpGeneration(id).Should().Be(0);
    }
}
