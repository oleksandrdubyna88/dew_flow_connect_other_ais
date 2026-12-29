using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Slots;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t5 — a coder job holds ONE heavy slot for its whole life. d1: the runner takes the slot before the worktree is made, with the estimate of <see cref="SlotMath"/> from the toolchain file at the job's base, tries for its wait and then ends the job
/// failed with the stop <c>no-slot</c> — no model call, no failover, no worktree. d2: <c>start_role</c> for a coder looks first (a peek) and refuses naming the holders, with no job folder made; the cap of E1 counts the live jobs of every role but <c>coder</c> and <c>work</c>.
/// d3: <c>COAI_HEAVY_SLOTS</c> and <c>COAI_SLOTS_DIR</c> are read on the settings road of the role jobs (S7 passes there). d4: <c>{jobs}</c> of a round of checks comes from the broker (S8), and the constant is gone.
/// </summary>
/// <remarks>
/// Made-up folders only: each test names its slot folder through <c>COAI_SLOTS_DIR</c> in its own settings, and the memory is a fake reading. The runner scenarios use the real <see cref="RoleRunner"/> and the real <see cref="CoderWork"/> over FakeCli (the layer needs a
/// user manager; without one a test that launches a coder is skipped, with the reason). In the serial <c>fakecli-env</c> collection, like every class that runs a coder.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ACoderJobHoldsAHeavySlotTests
{
    private const string Other = "r20261130110000-0123abcd";

    private const string Story = "plan/epoch-1/e1-core/stories/s1-first";

    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static readonly RoleDescriptor TestCoder = new("coder", "a test-only coder: the real check and route, a work that is never run", () => new FailoverProbeWork(TimeSpan.FromSeconds(1), []), RouteAs: "coder", Check: CoderTask.Refusal);

    // ---------- helpers ----------

    private static void NeedLinuxSlots() => Assert.SkipUnless(OperatingSystem.IsLinux(), "the host-level slots are flock files and exist on Linux only; a coder holds none elsewhere");

    private static SlotBroker BrokerAt(string folder, int slots, long memoryMb = 100_000)
    {
        NeedLinuxSlots();

        return BrokerOf(folder, slots, memoryMb);
    }

    private static SlotBroker BrokerOf(string folder, int slots, long memoryMb) =>
        new(SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? folder : null, "/nonexistent-home").Should().BeOfType<SlotOpened.Ready>().Subject.Directory, slots, MemInfo.Fixed(memoryMb), TimeProvider.System, HostKind.Linux);

    private static SlotLease Hold(SlotBroker broker, string holder = Other, long mb = 3000) =>
        broker.Take(mb, holder).Should().BeOfType<SlotAnswer.Taken>().Subject.Lease;

    private static SlotBook LedgerAt(string folder)
    {
        NeedLinuxSlots();

        return LedgerOf(folder);
    }

    private static SlotBook LedgerOf(string folder) =>
        new SlotLedger(SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? folder : null, "/nonexistent-home").Should().BeOfType<SlotOpened.Ready>().Subject.Directory).Read().Should().BeOfType<LedgerRead.Book>().Subject.Value;

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Error(JsonElement answer) => answer.GetProperty("error").GetString()!;

    private static async Task<TempDir> RepoAsync()
    {
        var repo = TempDir.For("coai-coder-slot-");
        BaScenario.Lay(repo);
        BaScenario.Write(repo, $"{Story}/story.yaml", WorkPlanYaml.Story(new BaStory("s1-first", "A story", [], [])));
        BaScenario.Write(repo, $"{Story}/tasks/t1-a/task.yaml", WorkPlanYaml.Task(new BaTask("t1-a", "Write the thing", "code", 4, [], false, ["src/thing.cs"], [new BaDod("d1", "the thing works")], null)));
        foreach (var args in new string[][] { ["init", "-b", "main"], ["add", "-A"], ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-m", "the plan"] })
        {
            var ran = await new ProcessLauncher().RunAsync(new ProcessRequest("git", args, repo.Path));
            ran.ExitCode.Should().Be(0, ran.StdErr);
        }

        return repo;
    }

    private const string TaskFile = $"{Story}/tasks/t1-a/task.yaml";

    private static RoleJobService ServiceFor(RoleJobWorld world, Dictionary<string, string?> settings, MemInfo? memory = null)
    {
        settings.TryAdd("COAI_ROLE_LAUNCHER", "setsid");

        return new RoleJobService(world.DataDir, name => name == "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" ? settings.GetValueOrDefault(name) ?? "1" : settings.GetValueOrDefault(name), world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new DetachedLauncher(new NothingStarted()),
            Descriptors = [TestCoder, .. RoleDescriptors.Shipped],
            SlotMemory = memory ?? MemInfo.Fixed(100_000),
            OnWsl = false,
        };
    }

    private static Dictionary<string, string?> Slots(string folder, string count = "1") =>
        new() { [SlotDirectory.SettingKey] = folder, [SlotMath.SettingKey] = count };

    // ---------- d1: the runner takes the slot ----------

    [Fact]
    public async Task D1_NoSlotAfterTheWait_EndsTheJobFailed_WithTheStopNoSlot_NoModelNoFailoverNoWorktree()
    {
        await using var rig = await CoderRig.CreateAsync(needsLayer: false);
        using var folder = TempDir.For("coai-coder-slots-");
        rig.Rig.Setting(SlotDirectory.SettingKey, folder.At("slots")).Setting(SlotMath.SettingKey, "1");
        rig.Rig.SlotWait = TimeSpan.FromSeconds(1);
        using var held = Hold(BrokerAt(folder.At("slots"), 1));
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());
        var job = rig.NewJob();

        var (exit, ended) = await rig.RunAsync(job);

        exit.Should().Be(RoleRunner.Done, "the runner took the job to a terminal state");
        ended.State.Should().Be(RoleJobStates.Failed);
        ended.Stop.Should().Be("no-slot").And.Be(RoleStopWords.NoSlot);
        ended.Reason.Should().Contain(Other).And.Contain("heavy-0").And.Contain("no worktree was made and no model was called");
        ended.Attempts.Should().BeEmpty("no model was called, and so nothing failed over");
        Directory.Exists(rig.WorktreeOf(job)).Should().BeFalse("no worktree was made");
        rig.Launches(job).Should().BeEmpty();
        LedgerAt(folder.At("slots")).Entries.Should().ContainSingle().Which.Holder.Should().Be(Other, "the job wrote no entry");
        (await rig.GitAsync(rig.Repo, "branch", "--list", $"coder/{job.JobId}")).Should().BeEmpty("no branch was made");
    }

    [Fact]
    public async Task D1_ACoderJob_HoldsOneSlot_ForItsWholeLife_AndLetsGoAtTheEnd()
    {
        await using var rig = await CoderRig.CreateAsync();
        using var folder = TempDir.For("coai-coder-slots-");
        var path = folder.At("slots");
        rig.Rig.Setting(SlotDirectory.SettingKey, path).Setting(SlotMath.SettingKey, "2");
        rig.Says("sonnet", new CoderRig.Launch(CoderRig.Edits("src/thing.cs"), CoderRig.Report(), SleepMs: 4000));
        var job = rig.NewJob();

        var running = rig.RunAsync(job);
        var until = DateTime.UtcNow.AddSeconds(60);
        while (!Directory.Exists(path) || LedgerAt(path).Entries.All(entry => entry.Holder != job.JobId))
        {
            DateTime.UtcNow.Should().BeBefore(until, "the runner takes its slot");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        var entry = LedgerAt(path).Entries.Single(row => row.Holder == job.JobId);
        entry.Mb.Should().Be(SlotMath.DefaultProjectMb + SlotMath.CliReserveMb, "the toolchain file of the fixture names no memoryMb: the named default and the CLI's share");
        new SlotDirectoryProbe(path).Held(entry.Slot).Should().BeTrue("the runner holds the file while the coder works");
        running.IsCompleted.Should().BeFalse();

        var (_, ended) = await running;

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        LedgerAt(path).Entries.Should().BeEmpty("the entry went with the job");
        new SlotDirectoryProbe(path).Held(entry.Slot).Should().BeFalse("and so did the file");
    }

    private sealed class SlotDirectoryProbe(string folder)
    {
        private SlotDirectory Directory => SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? folder : null, "/nonexistent-home").Should().BeOfType<SlotOpened.Ready>().Subject.Directory;

        public bool Held(string slot) => Directory.Probe(slot) == CoaiMcp.Runners.Files.LockProbe.Held;

        public bool Free() => SlotDirectory.SlotNames.All(slot => Directory.Probe(slot) == CoaiMcp.Runners.Files.LockProbe.Free);
    }

    [Fact]
    public async Task D2_TheCap_CountsTheLiveJobsOfEveryRoleButCoderAndWork_AndSaysSo()
    {
        NeedLinuxSlots();
        using var world = new RoleJobWorld();
        using var folder = TempDir.For("coai-coder-slots-");
        var settings = Slots(folder.At("slots"), "2");
        settings["COAI_ROLE_JOBS_MAX"] = "1";
        var service = ServiceFor(world, settings);
        world.NewJob(role: "coder");
        world.NewJob(role: "work");

        var started = Parse(await service.StartAsync("probe", world.DataDir, null, "succeed", null, null, null, TestContext.Current.CancellationToken));
        started.TryGetProperty("jobId", out _).Should().BeTrue("a live coder job and a live work job are not counted: " + started);

        var refused = Parse(await service.StartAsync("probe", world.DataDir, null, "succeed", null, null, null, TestContext.Current.CancellationToken));
        Error(refused).Should().Contain("cap is 1").And.Contain("every role but coder and work");
    }
}
