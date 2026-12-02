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

    private static async Task<JsonElement> StartCoder(RoleJobService service, string repo) =>
        Parse(await service.StartAsync("coder", repo, TaskFile, null, null, null, null, TestContext.Current.CancellationToken));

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
    public async Task D1_TheMemoryTestThatRefuses_AlsoEndsTheJobNoSlot_AfterTheWait()
    {
        NeedLinuxSlots();
        await using var rig = await CoderRig.CreateAsync(needsLayer: false);
        using var folder = TempDir.For("coai-coder-slots-");
        rig.Rig.Setting(SlotDirectory.SettingKey, folder.At("slots")).Setting(SlotMath.SettingKey, "2");
        rig.Rig.SlotWait = TimeSpan.FromSeconds(1);
        rig.Rig.SlotMemory = MemInfo.Fixed(5000);
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.Stop.Should().Be("no-slot");
        ended.Reason.Should().Contain("memory").And.Contain("capacity");
        Directory.Exists(rig.WorktreeOf(job)).Should().BeFalse();
        LedgerAt(folder.At("slots")).Entries.Should().BeEmpty();
        new SlotDirectoryProbe(folder.At("slots")).Free().Should().BeTrue("the slot file the failed try held was let go");
    }

    [Fact]
    public async Task D1_ASlotThatFreesInsideTheWait_IsTaken_AndTheJobGoesOn()
    {
        await using var rig = await CoderRig.CreateAsync();
        using var folder = TempDir.For("coai-coder-slots-");
        rig.Rig.Setting(SlotDirectory.SettingKey, folder.At("slots")).Setting(SlotMath.SettingKey, "1");
        rig.Rig.SlotWait = TimeSpan.FromSeconds(20);
        var held = Hold(BrokerAt(folder.At("slots"), 1));
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());
        var job = rig.NewJob();
        var running = rig.RunAsync(job);
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        running.IsCompleted.Should().BeFalse("the runner waits for the slot");

        held.Dispose();
        var (_, ended) = await running;

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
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
    public async Task D1_TheEstimate_IsTheLargestMemoryMbOfTheToolchainFileAtTheBase_AndTheDefaultWhenNoProjectSaysOne()
    {
        var two = CoderRig.DefaultToolchain().Replace("version: 1\nprojects:\n", "version: 1\nprojects:\n  - path: \"other\"\n    adapter: dotnet\n    memoryMb: 7000\n    build:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"echo other\"\n", StringComparison.Ordinal);
        two.Should().Contain("memoryMb: 7000", "the fixture holds a project that says its memory");
        await using var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-coder-estimate-");
        var withMemory = await CoderRig.LayFixtureAsync(repo, two.Replace("    adapter: dotnet\n    build:", "    adapter: dotnet\n    memoryMb: 5000\n    build:", StringComparison.Ordinal));
        await repo.GitAsync("rm", "-q", ".coai/toolchain.yaml");
        await repo.CommitAsync("the toolchain file goes");
        var without = await repo.HeadAsync();
        BaScenario.Write(repo.Path, ".coai/toolchain.yaml", CoderRig.DefaultToolchain());
        await repo.CommitAsync("the file is back, with no memoryMb");
        var later = await repo.HeadAsync();

        (await HeavyRoles.EstimateAsync(repo.Path, withMemory, TestContext.Current.CancellationToken)).Should().Be(7000 + SlotMath.CliReserveMb, "the largest memoryMb of its projects, plus the CLI's share");
        (await HeavyRoles.EstimateAsync(repo.Path, without, TestContext.Current.CancellationToken)).Should().Be(SlotMath.DefaultProjectMb + SlotMath.CliReserveMb, "no file at the base: the named default");
        (await HeavyRoles.EstimateAsync(repo.Path, later, TestContext.Current.CancellationToken)).Should().Be(SlotMath.DefaultProjectMb + SlotMath.CliReserveMb, "a file that names no memoryMb: the named default");
    }

    [Fact]
    public async Task D1_TheEstimateReadsTheBaseNotTheHead()
    {
        await using var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-coder-estimate-");
        var first = await CoderRig.LayFixtureAsync(repo, CoderRig.DefaultToolchain());
        BaScenario.Write(repo.Path, ".coai/toolchain.yaml", CoderRig.DefaultToolchain().Replace("    adapter: dotnet\n", "    adapter: dotnet\n    memoryMb: 9000\n", StringComparison.Ordinal));
        await repo.CommitAsync("a later toolchain file");

        (await HeavyRoles.EstimateAsync(repo.Path, first, TestContext.Current.CancellationToken)).Should().Be(SlotMath.DefaultProjectMb + SlotMath.CliReserveMb, "the job's base commit decides");
        (await HeavyRoles.EstimateAsync(repo.Path, await repo.HeadAsync(), TestContext.Current.CancellationToken)).Should().Be(9000 + SlotMath.CliReserveMb);
    }

    [Fact]
    public void D1_OnlyTheCoderHoldsASlot_AndTheCapCountsEveryRoleButCoderAndWork()
    {
        HeavyRoles.HoldsASlot("coder").Should().Be(OperatingSystem.IsLinux(), "a coder holds a slot where slots exist, and none elsewhere");
        foreach (var role in RoleDescriptors.Shipped.Select(descriptor => descriptor.Role).Where(role => role is not ("coder" or "work")))
        {
            HeavyRoles.HoldsASlot(role).Should().BeFalse(role);
            HeavyRoles.CountsForTheCap(role).Should().BeTrue(role);
        }

        HeavyRoles.CountsForTheCap("coder").Should().BeFalse();
        HeavyRoles.CountsForTheCap("work").Should().BeFalse();
        HeavyRoles.HoldsASlot("work").Should().BeFalse("a run holds none itself");
    }

    // ---------- d2: the start looks first ----------

    [Fact]
    public async Task D2_AStartForACoder_WithNoFreeSlot_IsARefusal_NamingTheHolders_AndNoJobFolderIsMade()
    {
        using var world = new RoleJobWorld();
        using var repo = await RepoAsync();
        using var folder = TempDir.For("coai-coder-slots-");
        using var held = Hold(BrokerAt(folder.At("slots"), 1));
        var service = ServiceFor(world, Slots(folder.At("slots")));

        var answer = await StartCoder(service, repo.Path);

        Error(answer).Should().Contain(Other).And.Contain("heavy-0").And.Contain("3000");
        world.Store.JobIds().Should().BeEmpty("a refused start makes no job");
        Directory.Exists(world.Store.JobsRoot).Should().BeFalse("and no folder");
        LedgerAt(folder.At("slots")).Entries.Should().ContainSingle("the look took nothing and wrote nothing");
    }

    [Fact]
    public async Task D2_AStartForACoder_WithASlotButNotTheMemory_IsARefusal_NamingTheHolders()
    {
        using var world = new RoleJobWorld();
        using var repo = await RepoAsync();
        using var folder = TempDir.For("coai-coder-slots-");
        using var held = Hold(BrokerAt(folder.At("slots"), 2, memoryMb: 12_000), mb: 5000);
        var service = ServiceFor(world, Slots(folder.At("slots"), "2"), MemInfo.Fixed(9000));

        var answer = await StartCoder(service, repo.Path);

        Error(answer).Should().Contain("memory").And.Contain(Other);
        Directory.Exists(world.Store.JobsRoot).Should().BeFalse();
    }

    [Fact]
    public async Task D2_AStartForACoder_WithRoom_Starts_AndTakesNothing_TheRunnerTakesTheSlot()
    {
        NeedLinuxSlots();
        using var world = new RoleJobWorld();
        using var repo = await RepoAsync();
        using var folder = TempDir.For("coai-coder-slots-");
        var service = ServiceFor(world, Slots(folder.At("slots")));

        var answer = await StartCoder(service, repo.Path);

        answer.TryGetProperty("jobId", out _).Should().BeTrue(answer.ToString());
        LedgerAt(folder.At("slots")).Entries.Should().BeEmpty("a peek takes nothing");
        new SlotDirectoryProbe(folder.At("slots")).Free().Should().BeTrue();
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

    [Fact]
    public async Task D2_ACoderStart_IsNotRefusedByTheCap_ItIsAdmittedBySlots()
    {
        NeedLinuxSlots();
        using var world = new RoleJobWorld();
        using var repo = await RepoAsync();
        using var folder = TempDir.For("coai-coder-slots-");
        var settings = Slots(folder.At("slots"), "2");
        settings["COAI_ROLE_JOBS_MAX"] = "1";
        var service = ServiceFor(world, settings);
        world.NewJob(role: "probe");

        var answer = await StartCoder(service, repo.Path);

        answer.TryGetProperty("jobId", out _).Should().BeTrue("the cap of 1 is full of a probe job and a coder is not counted by it: " + answer);
    }

    [Fact]
    public async Task D2_AStartOfAnotherRole_AtTheCap_IsRefusedAsBefore()
    {
        NeedLinuxSlots();
        using var world = new RoleJobWorld();
        using var folder = TempDir.For("coai-coder-slots-");
        var settings = Slots(folder.At("slots"));
        settings["COAI_ROLE_JOBS_MAX"] = "1";
        var service = ServiceFor(world, settings);
        world.NewJob(role: "probe");

        var answer = Parse(await service.StartAsync("probe", world.DataDir, null, "succeed", null, null, null, TestContext.Current.CancellationToken));

        Error(answer).Should().Contain("cap is 1").And.Contain("COAI_ROLE_JOBS_MAX").And.Contain("never queued");
        Directory.Exists(folder.At("slots")).Should().BeFalse("a role that holds no slot never opens the slot folder");
    }

    // ---------- d3: the settings road ----------

    [Theory]
    [InlineData(null, false, 14, 3)]
    [InlineData("auto", false, 14, 3)]
    [InlineData("auto", true, 14, 2)]
    [InlineData("2", true, 14, 2)]
    [InlineData("3", false, 14, 3)]
    [InlineData("1", false, 2, 1)]
    public void D3_TheHeavySlotsSetting_IsReadOnTheSettingsRoadOfTheRoleJobs(string? text, bool onWsl, int processors, int expected)
    {
        var (settings, refusal) = RoleJobSettings.Read(key => key == SlotMath.SettingKey ? text : null, onWsl, processors);

        refusal.Should().BeEmpty();
        settings!.HeavySlots.Should().Be(expected);
    }

    [Theory]
    [InlineData("3", true, "ceiling is 2")]
    [InlineData("4", false, "1 to 3")]
    [InlineData("0", false, "1 to 3")]
    [InlineData("many", false, "auto")]
    [InlineData("many", true, "1 to 2")]
    public void D3_S7_AnotherValue_IsRefused_WithTheLegalValuesAndTheWslCeiling(string text, bool onWsl, string legal)
    {
        var (settings, refusal) = RoleJobSettings.Read(key => key == SlotMath.SettingKey ? text : null, onWsl, 14);

        settings.Should().BeNull();
        refusal.Should().Contain("COAI_HEAVY_SLOTS").And.Contain(legal);
    }

    [Fact]
    public void D3_TheSlotFolderSetting_IsAnAbsolutePath_OrRefusedWithTheName()
    {
        NeedLinuxSlots();

        var (ok, _) = RoleJobSettings.Read(key => key == SlotDirectory.SettingKey ? "/var/lib/somewhere/slots" : null, false, 8);
        var (none, refusal) = RoleJobSettings.Read(key => key == SlotDirectory.SettingKey ? "relative/slots" : null, false, 8);

        ok!.SlotsDir.Should().Be("/var/lib/somewhere/slots");
        none.Should().BeNull();
        refusal.Should().Contain("COAI_SLOTS_DIR").And.Contain("absolute");
    }

    [Fact]
    public async Task D3_AStartWithAnUnusableSlotSetting_IsRefusedBeforeAnyFolderIsMade_ForEveryRole()
    {
        using var world = new RoleJobWorld();
        var service = ServiceFor(world, new Dictionary<string, string?> { [SlotMath.SettingKey] = "9" });

        var answer = Parse(await service.StartAsync("probe", world.DataDir, null, "succeed", null, null, null, TestContext.Current.CancellationToken));

        Error(answer).Should().Contain("COAI_HEAVY_SLOTS").And.Contain("1 to 3");
        Directory.Exists(world.Store.JobsRoot).Should().BeFalse();
    }

    [Fact]
    public void D3_TheRunnerSeesTheNames_TheStartSawThem_ThroughTheEnvironmentFileOfTheJob()
    {
        foreach (var name in new[] { SlotMath.SettingKey, SlotDirectory.SettingKey, "XDG_STATE_HOME" })
        {
            RoleRunEnvironment.Allowed(name).Should().BeTrue(name);
        }

        RoleRunEnvironment.Allowed("COAI_SLOTS_SECRET").Should().BeFalse("only the names that are read");
    }

    // ---------- d4: {jobs} ----------

    /// <summary>The argv the build step of the last round was started with, as the envelope records it — <c>{jobs}</c> already replaced.</summary>
    private static string ArgvOfTheBuild(CoderRig rig, RoleJobRecord job) =>
        string.Join(" ", rig.Envelope(job).GetProperty("checks").EnumerateArray().First(step => step.GetProperty("step").GetString() == "build").GetProperty("argv").EnumerateArray().Select(item => item.GetString()));

    [Fact]
    public async Task D4_S8_JobsOfARoundOfChecks_IsFourAlone_AndTwoWithAnotherHolder()
    {
        await using var alone = await CoderRig.CreateAsync(toolchain: CoderRig.DefaultToolchain(buildTail: " jobs={jobs}"));
        using var folder = TempDir.For("coai-coder-slots-");
        alone.Rig.Setting(SlotDirectory.SettingKey, folder.At("slots")).Setting(SlotMath.SettingKey, "2");
        alone.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());
        var first = alone.NewJob();

        var (_, endedAlone) = await alone.RunAsync(first);

        endedAlone.State.Should().Be(RoleJobStates.Succeeded, endedAlone.Reason);
        ArgvOfTheBuild(alone, first).Should().Contain("jobs=4", "this job's entry is the only live one");

        using var held = Hold(BrokerAt(folder.At("slots"), 2));
        var second = alone.NewJob();
        var (_, endedWith) = await alone.RunAsync(second);

        endedWith.State.Should().Be(RoleJobStates.Succeeded, endedWith.Reason);
        ArgvOfTheBuild(alone, second).Should().Contain("jobs=2", "another holder is live");
    }

    [Fact]
    public void D4_TheConstantOfCoderChecks_IsGone_AndNoOtherCodeUsesIt()
    {
        var source = Path.Combine(RepoPaths.Root(), "src_mcp", "src");
        var all = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories).Select(file => (File: file, Text: File.ReadAllText(file))).ToList();

        all.Where(file => System.Text.RegularExpressions.Regex.IsMatch(file.Text, @"CoderChecks\s*\.\s*Jobs\b")).Select(file => Path.GetFileName(file.File)).Should().BeEmpty("no code reads the constant");
        File.ReadAllText(Path.Combine(source, "Server", "RoleJobs", "CoderChecks.cs")).Should().NotContain("const int Jobs");
        // The companion: the scan reads the two files that used the constant, and they now ask the broker.
        File.ReadAllText(Path.Combine(source, "Server", "RoleJobs", "CoderChecks.cs")).Should().Contain("HeavyRoles.JobsFor(");
        File.ReadAllText(Path.Combine(source, "Server", "RoleJobs", "CoderFormat.cs")).Should().Contain("HeavyRoles.JobsFor(");
        all.Should().Contain(file => file.File.EndsWith("CoderChecks.cs", StringComparison.Ordinal), "the scan found the files it scans");
    }
}
