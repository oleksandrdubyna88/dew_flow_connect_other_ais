using System.Collections;
using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What <c>start_role</c>, <c>role_status</c> and <c>role_cancel</c> do (epoch 3 E1 s1, scenarios A6 and A15 of <c>v2/epoch-3/e1-role-jobs-ba/SPEC.md</c>, and spec section E.3), through the service the tools call
/// — over the real store, the real launcher and the built <c>coai-mcp</c> as the runner, running the <c>probe</c> role. The tools over a real stdio server are <see cref="ARoleToolsOverStdioTests"/>.
/// </summary>
/// <remarks>In the serial <c>fakecli-env</c> collection: FakeCli verbs, and a runner that reads the environment the tests set.</remarks>
[Collection("fakecli-env")]
public sealed class ARoleToolsTests
{
    private sealed class Rig : IDisposable
    {
        private readonly RoleJobWorld _world;
        internal Rig(Dictionary<string, string?>? settings = null, TimeProvider? clock = null, DetachedLauncher? launcher = null, bool onWsl = false, TimeSpan? grace = null, IDictionary? environment = null)
        {
            _world = new RoleJobWorld(clock);
            Settings = settings ?? new Dictionary<string, string?> { ["COAI_ROLE_LAUNCHER"] = "setsid" };
            Service = new RoleJobService(_world.DataDir, name => Settings.GetValueOrDefault(name), _world.Log, notice => { _world.Notices.Enqueue(notice); return true; })
            {
                Clock = _world.Clock,
                Runner = (ServerBinary.Path, []),
                Launcher = launcher ?? new DetachedLauncher(new ProcessLauncher()),
                OnWsl = onWsl,
                CancelGrace = grace ?? TimeSpan.FromSeconds(10),
                EnvironmentSource = environment ?? Environment.GetEnvironmentVariables(),
            };
        }

        internal Dictionary<string, string?> Settings { get; }

        internal RoleJobService Service { get; }

        internal RoleJobWorld World => _world;

        internal async Task<JsonElement> Start(string brief, string role = "probe", int? timeout = null, string? taskFile = null, string? model = null, string? workItem = null, string? repo = null) =>
            Parse(await Service.StartAsync(role, repo ?? _world.DataDir, taskFile, brief, model, timeout, workItem, TestContext.Current.CancellationToken));

        internal async Task<JsonElement> Status(string id, int wait = 0) => Parse(await Service.StatusAsync(id, wait, TestContext.Current.CancellationToken));

        internal async Task<JsonElement> Cancel(string id) => Parse(await Service.CancelAsync(id, TestContext.Current.CancellationToken));

        public void Dispose() => _world.Dispose();
    }

    private static bool LockIsFree(RoleJobFolder folder)
    {
        using var held = HeldFile.TryHold(folder.LockFile);

        return held is not null;
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Id(JsonElement answer) => answer.GetProperty("jobId").GetString()!;

    private static void WaitForState(Rig rig, string id, Func<RoleJobRecord, bool> reached, string what, int seconds = 30) =>
        RoleJobWorld.WaitFor(() => rig.World.Store.Read(id) is { } job && reached(job), what, seconds);

    private static DetachedLauncher LauncherThatStartsNothing(int exit = 0) => new(new NothingStarted(exit), NoRunnerStarted.For(exit));

    private sealed class NothingStarted(int exit) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(exit, string.Empty, exit == 0 ? string.Empty : "no runner could be started in this test", TimedOut: false));
    }

    public static TheoryData<string, string> Refusals => new()
    {
        { "neither", "exactly one of taskFile" },
        { "both", "exactly one of taskFile" },
        { "absolute", "taskFile must be a path inside the repository" },
        { "dotdot", "no `..` segment" },
        { "drive", "taskFile must be a path inside the repository" },
        { "timeout0", "timeoutMinutes must be from 1 to 1440" },
        { "timeout1441", "timeoutMinutes must be from 1 to 1440" },
        { "modelspace", "model must be one model name" },
        { "workitem", "workItem" },
        { "norepo", "is not a folder" },
        { "hugebrief", "exactly one of taskFile" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task ABadArgument_IsRefusedWithTheCure_BeforeAnyFolderIsMade(string which, string sentence)
    {
        using var rig = new Rig(launcher: LauncherThatStartsNothing());

        var answer = which switch
        {
            "neither" => await rig.Start(string.Empty),
            "both" => await rig.Start("succeed", taskFile: "v2/e1/task.yaml"),
            "absolute" => await rig.Start(string.Empty, taskFile: "/etc/passwd"),
            "dotdot" => await rig.Start(string.Empty, taskFile: "v2/../../outside/task.yaml"),
            "drive" => await rig.Start(string.Empty, taskFile: "C:\\x\\task.yaml"),
            "timeout0" => await rig.Start("succeed", timeout: 0),
            "timeout1441" => await rig.Start("succeed", timeout: 1441),
            "modelspace" => await rig.Start("succeed", model: "two words"),
            "workitem" => await rig.Start("succeed", workItem: "../x"),
            "norepo" => await rig.Start("succeed", repo: Path.Combine(rig.World.DataDir, "no-such-folder")),
            _ => await rig.Start(new string('x', 65_537)),
        };

        answer.GetProperty("error").GetString().Should().Contain(sentence);
        Directory.Exists(rig.World.Store.JobsRoot).Should().BeFalse();
    }

    [Fact]
    public async Task TheEnvironmentFile_HoldsAllowListedNamesOnly_AndIsOwnerOnly()
    {
        var environment = new Hashtable { ["PATH"] = "/usr/bin", ["HOME"] = "/home/x", ["COAI_DATA_DIR"] = "/d", ["ANTHROPIC_API_KEY"] = "sk-secret", ["COAI_BUGS_KEY"] = "secret" };
        using var rig = new Rig(launcher: LauncherThatStartsNothing(), environment: environment);

        var answer = await rig.Start("succeed");

        var folder = rig.World.Store.FolderOf(Id(answer))!;
        var text = File.ReadAllText(folder.EnvFile);
        text.Should().Contain("/usr/bin").And.NotContain("sk-secret").And.NotContain("COAI_BUGS_KEY");
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(folder.EnvFile).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Fact]
    public async Task TwoStartsAtTheCap_CannotBothPass()
    {
        using var rig = new Rig(new Dictionary<string, string?> { ["COAI_ROLE_JOBS_MAX"] = "1" }, launcher: LauncherThatStartsNothing());

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => rig.Start("succeed")));

        answers.Count(answer => answer.TryGetProperty("jobId", out _)).Should().Be(1, "the count and the creation are one step under a lock file");
        rig.World.Store.JobIds().Should().HaveCount(1);
    }

    // ---- A6 and E.3: role_cancel ----

    [Fact]
    public async Task A6_ACancelOfALiveJob_StopsTheRunnerAndItsChild_AndTheJobIsCancelled()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the child form starts `sleep`");
        using var rig = new Rig();
        var id = Id(await rig.Start("child 120"));
        WaitForState(rig, id, job => job.Child is not null, "the runner to start its child");
        var runner = rig.World.Store.Read(id)!.Runner!;
        var child = rig.World.Store.Read(id)!.Child!;
        var clock = Stopwatch.StartNew();

        var answer = await rig.Cancel(id);

        answer.GetProperty("state").GetString().Should().Be(RoleJobStates.Cancelled);
        answer.GetProperty("alreadyOver").GetBoolean().Should().BeFalse();
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10), "a runner that is listening stops by itself, well inside the grace");
        RoleJobWorld.WaitFor(() => !RoleJobWorld.IsAlive(child), "the CLI child to be gone");
        RoleJobWorld.WaitFor(() => !RoleJobWorld.IsAlive(runner), "the runner to be gone");
        rig.World.Store.Read(id)!.Child.Should().BeNull();
    }

    [Fact]
    public async Task E3_ACancelOfAStalledRunner_KillsItsTreeInTheGrace_RaisesTheGeneration_AndTheJobIsCancelled()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "SIGSTOP is a POSIX signal");
        using var rig = new Rig(grace: TimeSpan.FromSeconds(2));
        var id = Id(await rig.Start("child 120"));
        WaitForState(rig, id, job => job.Child is not null, "the runner to start its child");
        var before = rig.World.Store.Read(id)!;
        using var runnerProcess = Process.GetProcessById(before.Runner!.Pid);
        // The runner records its child under job.lock, and the test sees that record the moment it is moved into place — while the runner may still hold the lock for an instant (CI, 2026-12-14: the stop
        // landed there, the frozen runner held job.lock, the cancel's fence waited the 3 s of RoleJobFolder.LockWait for it and took the lease only after the kill: one raise of the generation, not two).
        // The runner writes the job again only when its child ends, so a stop after the lock is seen free freezes it holding nothing.
        RoleJobWorld.WaitFor(() => LockIsFree(rig.World.Store.FolderOf(id)!), "the runner to let go of job.lock after recording its child");
        RoleJobWorld.Signal("STOP", runnerProcess);
        var clock = Stopwatch.StartNew();

        var answer = await rig.Cancel(id);

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10), "grace, then the kill: a stopped runner cannot hold a cancel for ever");
        answer.GetProperty("state").GetString().Should().Be(RoleJobStates.Cancelled);
        RoleJobWorld.WaitFor(() => !RoleJobWorld.IsAlive(before.Runner), "the stopped runner to be killed by identity");
        RoleJobWorld.WaitFor(() => !RoleJobWorld.IsAlive(before.Child!), "and its CLI child");
        rig.World.Store.Read(id)!.Generation.Should().BeGreaterThan(before.Generation + 1, "the generation was raised to fence the runner, and the cancel took the lease after it");
        File.Exists(rig.World.Store.FolderOf(id)!.ResultFile).Should().BeFalse("nothing was published");
    }
}
