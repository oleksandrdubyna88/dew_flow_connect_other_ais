using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s1 t1, DoD d2 to d4 (scenarios M1 and M2): the RECORDED measure of the gate — two real coder jobs through <c>start_role</c> on the built <c>coai-mcp</c>, in series and in parallel, on a scratch clone of this repository with its own toolchain file,
/// FakeCli the only model, no paid call. The decision itself is <see cref="ParallelGateRule"/>; the numbers go to <c>v2/epoch-3/e5-work-scheduler/RESULTS_s1_two_parallel.md</c>.
/// </summary>
/// <remarks>
/// <para>Skipped unless <c>COAI_RECORD_PARALLEL_RUN</c> names a NEW folder outside <c>/tmp</c>, on a real disk with a short path. <c>COAI_RECORD_PARALLEL_LOCK</c> names the developers' lock file of the machine and the run must be started under it
/// (<c>flock -o &lt;lock&gt; …</c>): the run asks the kernel whether the file is held and refuses when it is not, because a build beside a leg spoils the numbers. <c>COAI_RECORD_PARALLEL_TRIAL=1</c> runs ONE serial job and decides nothing: it shows that a job
/// is green on this machine before the hour-long measure is started; <c>quick</c> does the same with a toolchain file that builds and tests nothing, needs no lock and measures nothing — it only proves the pieces round the checks.</para>
/// <para>The legs: serial (job A to its end, then job B) and parallel (A and B started inside one second); <c>T</c> is the wall time from the first <c>start_role</c> to the end of the last job. The first pair is S1 then P1; when the rule asks for a second pair it runs
/// in the OTHER order (P2 then S2), so that a warm disk cache does not favour the same arm twice. A void leg (<see cref="ParallelGateRule.VoidReason"/>) is run again, at most twice more.</para>
/// <para>The server's home is a folder of the run with a sign-in line made up for the test; <c>.nvm</c> and <c>.nuget</c> of the real home are links in it, which the check units get back READ-ONLY (<see cref="BoundaryHost.ReadOnlyCaches"/>), as they do on the person's own machine. The real
/// data folder is never named and the real home is never written.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ATwoTasksInParallelAreMeasuredTests
{
    private const string RecordVariable = "COAI_RECORD_PARALLEL_RUN";

    private const string LockVariable = "COAI_RECORD_PARALLEL_LOCK";

    private const string TrialVariable = "COAI_RECORD_PARALLEL_TRIAL";

    private const string Stories = "v2/epoch-3/e4-adapters-coder-hardening/stories/s6-fix-loop-hardening/tasks";

    private static readonly string[] TaskFiles = [$"{Stories}/t1-turn-order/task.yaml", $"{Stories}/t2-no-progress-stop/task.yaml"];

    private static readonly string[] DodIds = ["d1", "d2", "d3"];

    private const string ProbeFile = "src_mcp/core/E5MeasureProbe.cs";

    private const string ProbeText = "namespace CoaiMcp.Core;\n\n/// <summary>Written by the fake coder of the E5 s1 measure: one small source file that is not a test file, so the selected run finds no test and the full command runs.</summary>\ninternal static class E5MeasureProbe\n{\n    /// <summary>The name of the measure.</summary>\n    internal const string Name = \"e5-s1\";\n}\n";

    private static readonly TimeSpan Cooling = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan MemoryWait = TimeSpan.FromMinutes(15);

    /// <summary>The programs whose busy copies outside the run's own units are another heavy build beside a leg.</summary>
    private static readonly HashSet<string> HeavyNames = new(StringComparer.Ordinal) { "dotnet", "MSBuild", "CoaiMcp.Tests", "testhost", "VBCSCompiler", "csc" };

    private static string Setting(string name) => Environment.GetEnvironmentVariable(name) ?? string.Empty;

    private static async Task<string> RunAsync(string folder, string verb, params string[] args)
    {
        var done = await new ProcessLauncher().RunAsync(new ProcessRequest(verb, args, folder) { Timeout = TimeSpan.FromMinutes(10) });
        done.ExitCode.Should().Be(0, $"{verb} {string.Join(' ', args)}: {done.StdErr}");

        return done.StdOut.Trim();
    }

    /// <summary>Whether another process holds the lock file now: <c>flock -n</c> on it fails exactly when somebody does.</summary>
    private static async Task<bool> LockIsHeldAsync(string lockFile) =>
        (await new ProcessLauncher().RunAsync(new ProcessRequest("flock", ["-n", "-o", lockFile, "true"], Path.GetDirectoryName(lockFile)!) { Timeout = TimeSpan.FromSeconds(20) })).ExitCode != 0;

    private static string Mib(long kib) => (kib / 1024.0).ToString("F0", CultureInfo.InvariantCulture);

    /// <summary>The one report the fake coder answers with: every dod id of the two tasks (they share d1 to d3) met.</summary>
    private static string Report() =>
        JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["status"] = "ok",
            ["dod"] = DodIds.Select(id => new Dictionary<string, object> { ["id"] = id, ["met"] = true, ["evidence"] = $"{id} is shown by a test" }).ToArray(),
            ["notes"] = "done",
        });

    /// <summary>What the sampler saw during one leg.</summary>
    private sealed record Sampled(long StartAvailableKiB, long LowestAvailableKiB, long StartSwapFreeKiB, long LowestSwapFreeKiB, int Samples, bool OtherHeavyBuild, string OtherHeavyWhat);

    /// <summary>
    /// Reads <c>/proc/meminfo</c> each second while a leg runs, and every fifth second looks for another heavy build: a process of <see cref="HeavyNames"/> that is in none of this run's units and used two CPU seconds or more since the last look.
    /// Every sample goes to a file of the run, so the minimum can be checked by eye.
    /// </summary>
    private sealed class Sampler(string samplesFile, ConcurrentDictionary<string, byte> jobIds)
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly Dictionary<int, long> _ticks = [];
        private Task _loop = Task.CompletedTask;
        private long _startAvailable;
        private long _lowestAvailable = long.MaxValue;
        private long _startSwap;
        private long _lowestSwap = long.MaxValue;
        private int _samples;
        private string _other = string.Empty;

        /// <summary>Takes the first reading before the leg's first start and goes on in the background.</summary>
        public void Begin()
        {
            File.WriteAllText(samplesFile, "seconds,memAvailableKiB,swapFreeKiB\n");
            var clock = Stopwatch.StartNew();
            Read(clock);
            _startAvailable = _lowestAvailable;
            _startSwap = _lowestSwap;
            _loop = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
                try
                {
                    while (await timer.WaitForNextTickAsync(_stop.Token))
                    {
                        Read(clock);
                        if (_samples % 5 == 0)
                        {
                            Look();
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // The leg ended: this is the loop's normal exit.
                }
            });
        }

        public async Task<Sampled> EndAsync()
        {
            await _stop.CancelAsync();
            await _loop;

            return new Sampled(_startAvailable, _lowestAvailable, _startSwap, _lowestSwap, _samples, _other.Length > 0, _other);
        }

        private void Read(Stopwatch clock)
        {
            var meminfo = File.ReadAllText("/proc/meminfo");
            ParallelGateRule.TryMemAvailableKiB(meminfo, out var available).Should().BeTrue("/proc/meminfo has MemAvailable");
            ParallelGateRule.TrySwapFreeKiB(meminfo, out var swap).Should().BeTrue("/proc/meminfo has SwapFree");
            _lowestAvailable = Math.Min(_lowestAvailable, available);
            _lowestSwap = Math.Min(_lowestSwap, swap);
            _samples++;
            File.AppendAllText(samplesFile, string.Create(CultureInfo.InvariantCulture, $"{clock.Elapsed.TotalSeconds:F0},{available},{swap}\n"));
        }

        private void Look()
        {
            foreach (var directory in Directory.EnumerateDirectories("/proc").Where(path => int.TryParse(Path.GetFileName(path), out _)))
            {
                var pid = int.Parse(Path.GetFileName(directory), CultureInfo.InvariantCulture);
                if (BusyForeign(directory, pid) is { Length: > 0 } what && _other.Length == 0)
                {
                    _other = what;
                }
            }
        }

        /// <summary>Names the process when it is a heavy program, not in this run's units, that used two CPU seconds or more since the last look; empty otherwise (a process that went away between two reads is not one).</summary>
        private string BusyForeign(string directory, int pid)
        {
            try
            {
                var name = File.ReadAllText(Path.Combine(directory, "comm")).Trim();
                if (!HeavyNames.Contains(name) || File.ReadAllText(Path.Combine(directory, "cgroup")) is var cgroup && jobIds.Keys.Any(id => cgroup.Contains(id, StringComparison.Ordinal)))
                {
                    return string.Empty;
                }

                var stat = File.ReadAllText(Path.Combine(directory, "stat"));
                var fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
                var ticks = long.Parse(fields[11], CultureInfo.InvariantCulture) + long.Parse(fields[12], CultureInfo.InvariantCulture);
                var busy = _ticks.TryGetValue(pid, out var before) && ticks - before >= 200;
                _ticks[pid] = ticks;

                return busy ? $"{name} pid {pid}" : string.Empty;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException)
            {
                return string.Empty;
            }
        }
    }

    /// <summary>One job as its own record tells it.</summary>
    private sealed record JobFacts(string JobId, string Task, string State, bool Green, int FixTurns, string StartedUtc, string EndedUtc, string BaseSha, string HeadSha, string ChecksState, IReadOnlyList<StepFacts> Steps, int Launches);

    private sealed record StepFacts(string Project, string Step, int ExitCode, long DurationMs, string Scope);

    /// <summary>One leg as it ran: the rule's own record, the sampler's, the jobs and where the clock stood.</summary>
    private sealed record LegRun(string Name, LegMeasure Measure, string VoidReason, Sampled Sampled, long OomBefore, long OomAfter, string StartedUtc, long GapBetweenStartsMs, IReadOnlyList<JobFacts> Jobs);

    private sealed class World : IAsyncDisposable
    {
        private IDisposable _steering = FakeCliSteering.Unwritten;

        private World(string folder)
        {
            Folder = folder;
            Clone = Path.Combine(folder, "m");
            Data = Path.Combine(folder, "data");
            Home = Path.Combine(folder, "home");
            Root = Path.Combine(folder, "root");
            Jobs = Path.Combine(folder, "jobs");
        }

        internal string Folder { get; }

        internal string Clone { get; }

        internal string Data { get; }

        internal string Home { get; }

        internal string Root { get; }

        internal string Jobs { get; }

        internal string BaseSha { get; private set; } = string.Empty;

        internal string SourceSha { get; private set; } = string.Empty;

        internal ConcurrentDictionary<string, byte> JobIds { get; } = new();

        internal static async Task<World> CreateAsync(string folder, bool quick)
        {
            var world = new World(folder);
            Directory.CreateDirectory(folder);
            foreach (var path in new[] { world.Data, world.Home, world.Root, world.Jobs, Path.Combine(folder, "round-trees"), Path.Combine(folder, "legs") })
            {
                Directory.CreateDirectory(path);
            }

            await world.CloneAsync(quick);
            world.MakeHome();
            world._steering = FakeCliSteering.Write(new Dictionary<string, string> { ["FAKECLI_MODEL_MAP"] = ".fake/model-map.json", ["FAKECLI_STATE_DIR"] = BoundaryUnit.UnitTemp, ["FAKECLI_RECORD_DIR"] = "launches" });

            return world;
        }

        /// <summary>A clean clone of this checkout's HEAD, its rules mount, a local identity, and ONE commit on top that holds the fake's model map: each turn of the fake writes the probe file. <c>.coai/toolchain.yaml</c> is the clone's own, not changed.</summary>
        private async Task CloneAsync(bool quick)
        {
            SourceSha = await RunAsync(RepoPaths.Root(), "git", "rev-parse", "HEAD");
            await RunAsync(Folder, "git", "clone", "--no-hardlinks", "--quiet", RepoPaths.Root(), Clone);
            await RunAsync(Clone, "git", "submodule", "update", "--init", "--depth", "1", ".agents/conventions");
            foreach (var (key, value) in new[] { ("user.email", "t@t"), ("user.name", "t"), ("commit.gpgsign", "false") })
            {
                await RunAsync(Clone, "git", "config", key, value);
            }

            var entry = CoderRig.Entry(new CoderRig.Launch(new Dictionary<string, string> { [ProbeFile] = ProbeText }, Report()));
            Directory.CreateDirectory(Path.Combine(Clone, ".fake"));
            await File.WriteAllTextAsync(Path.Combine(Clone, ".fake", "model-map.json"), JsonSerializer.Serialize(new Dictionary<string, object> { ["sonnet"] = new[] { entry } }));
            if (quick)
            {
                // Only the harness trial of the pieces round the checks: a toolchain that builds and tests nothing. A measure never has this.
                await File.WriteAllTextAsync(Path.Combine(Clone, ".coai", "toolchain.yaml"), ToolchainFixture.Shell("echo built", "echo tested", path: "src_mcp"));
            }

            await RunAsync(Clone, "git", "add", ".fake/model-map.json", ".coai/toolchain.yaml");
            await RunAsync(Clone, "git", "commit", "--quiet", "-m", "the fake coder's model map");
            BaseSha = await RunAsync(Clone, "git", "rev-parse", "HEAD");
        }

        /// <summary>The server's home: a sign-in line made up for the test, and the two caches the units get back read-only, as links to the real ones.</summary>
        private void MakeHome()
        {
            Directory.CreateDirectory(Path.Combine(Home, ".claude"));
            File.WriteAllText(Path.Combine(Home, ".claude", ".credentials.json"), CoderBed.SignInLine + "\n");
            var real = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Directory.CreateSymbolicLink(Path.Combine(Home, ".nvm"), Path.Combine(real, ".nvm"));
            Directory.CreateDirectory(Path.Combine(Home, ".nuget"));
            Directory.CreateSymbolicLink(Path.Combine(Home, ".nuget", "packages"), Path.Combine(real, ".nuget", "packages"));
        }

        /// <summary>The server's PATH: the person's own, with the entries under the real <c>~/.nvm</c> moved to the links of the run's home (the unit takes only those from it).</summary>
        private string ServerPath()
        {
            var realNvm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nvm") + "/";

            return string.Join(':', (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(':').Select(entry => entry.StartsWith(realNvm, StringComparison.Ordinal) ? Path.Combine(Home, ".nvm", entry[realNvm.Length..]) : entry));
        }

        /// <summary>A real server on the run's own data folder; the coder's list names one claude model, every CLI is the fake, and what is not varied is pinned: two jobs at once, no fix round.</summary>
        internal Process Server() => StdioServer.Start(
            Data,
            logLevel: "information",
            alsoInTheEnvironment:
            [
                ("COAI_ROLE_LAUNCHER", "setsid"),
                ("COAI_ROLE_CLAUDE_PERSON_SIGN_IN", "1"),
                ("COAI_ROLES_MODELS", new JsonObject { ["coder"] = new JsonArray(new JsonObject { ["model"] = "sonnet", ["vendor"] = "claude" }) }.ToJsonString()),
                ("COAI_ROLE_CLAUDE_CLI", RoleJobWorld.FakeCli),
                ("COAI_ROLE_AGY_CLI", RoleJobWorld.FakeCli),
                ("COAI_ROLE_JOBS_MAX", "2"),
                ("COAI_FIX_ROUNDS", "0"),
                ("COAI_PROVIDERS", "codex,gemini"),
                ("COAI_ROUND_WORKTREES", Path.Combine(Folder, "round-trees")),
                ("COAI_EXE_CODEX", RoleJobWorld.FakeCli),
                ("COAI_EXE_GEMINI", RoleJobWorld.FakeCli),
                (CoderWorktree.RootVariable, Root),
                (CoderOsLayer.JobsVariable, Jobs),
                ("HOME", Home),
                ("PATH", ServerPath()),
                ("FAKECLI_MODE", "vendor"),
                ("FAKECLI_VERSION_STDOUT", "2.1.330 (Claude Code)\n"),
                ("FAKECLI_HELP_STDOUT", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", "help-2.1.330-wsl.txt"))),
            ]);

        internal async Task<JsonElement> StartAsync(Process server, int id, string taskFile) =>
            await StdioServer.Call(server, id, "start_role", $$"""{"role":"coder","repoPath":{{JsonSerializer.Serialize(Clone)}},"taskFile":"{{taskFile}}","timeoutMinutes":60}""", timeoutSeconds: 120);

        internal async Task<JsonElement> WaitEndAsync(Process server, int firstId, string jobId)
        {
            var until = DateTime.UtcNow.AddMinutes(75);
            for (var id = firstId; DateTime.UtcNow < until; id++)
            {
                var status = await StdioServer.Call(server, id, "role_status", $$"""{"jobId":"{{jobId}}","maxSeconds":20}""", timeoutSeconds: 60);
                if (status.GetProperty("state").GetString() is "succeeded" or "failed" or "cancelled" or "lost")
                {
                    return status;
                }
            }

            throw new TimeoutException($"job {jobId} did not end in 75 minutes");
        }

        internal async Task<IReadOnlyList<string>> UnitsLeftAsync() =>
            [.. (await Task.WhenAll(JobIds.Keys.Select(job => CoderRig.UnitsOfJobAsync(job, Root)))).SelectMany(units => units)];

        public async ValueTask DisposeAsync()
        {
            foreach (var unit in await UnitsLeftAsync())
            {
                await new ProcessLauncher().RunAsync(new ProcessRequest("systemctl", ["--user", "stop", unit], Root) { Timeout = TimeSpan.FromSeconds(20) });
            }

            _steering.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static JobFacts FactsOf(World world, string jobId, string task, JsonElement status)
    {
        var result = status.GetProperty("result");
        var steps = result.TryGetProperty("checks", out var checks)
            ? checks.EnumerateArray().Select(step => new StepFacts(step.GetProperty("project").GetString()!, step.GetProperty("step").GetString()!, step.GetProperty("exitCode").GetInt32(), step.GetProperty("durationMs").GetInt64(), step.GetProperty("scope").GetString()!)).ToArray()
            : [];
        var launches = Path.Combine(world.Jobs, jobId, "coder-temp", "claude", "tmp", "launches");

        return new JobFacts(
            jobId,
            task,
            status.GetProperty("state").GetString()!,
            result.TryGetProperty("green", out var green) && green.GetBoolean(),
            result.TryGetProperty("fixTurns", out var fix) ? fix.GetInt32() : -1,
            status.TryGetProperty("startedUtc", out var started) ? started.ToString() : string.Empty,
            status.TryGetProperty("endedUtc", out var ended) ? ended.ToString() : string.Empty,
            result.TryGetProperty("baseSha", out var baseSha) ? baseSha.GetString()! : string.Empty,
            result.TryGetProperty("headSha", out var headSha) ? headSha.GetString()! : string.Empty,
            result.TryGetProperty("checksState", out var state) ? state.GetString()! : string.Empty,
            steps,
            Directory.Exists(launches) ? RoleFailoverRig.LaunchesIn(launches).Count : 0);
    }

    private static long OomKill()
    {
        ParallelGateRule.TryOomKill(File.ReadAllText("/proc/vmstat"), out var count).Should().BeTrue("/proc/vmstat has oom_kill");

        return count;
    }

    /// <summary>Waits until MemAvailable is 8 GiB or more (the start condition of a leg), at most <see cref="MemoryWait"/>; a leg that starts under it is void and says so.</summary>
    private static async Task WaitForRoomAsync()
    {
        var until = DateTime.UtcNow + MemoryWait;
        while (DateTime.UtcNow < until && ParallelGateRule.TryMemAvailableKiB(File.ReadAllText("/proc/meminfo"), out var available) && available < 8L * 1024 * 1024)
        {
            await Task.Delay(TimeSpan.FromSeconds(10));
        }
    }

    private static async Task<LegRun> RunLegAsync(World world, string name, LegKind kind, int jobCount)
    {
        await WaitForRoomAsync();
        await Task.Delay(Cooling);
        var server = world.Server();
        var sampler = new Sampler(Path.Combine(world.Folder, "legs", name + ".samples.csv"), world.JobIds);
        var statuses = new List<(string JobId, string Task, JsonElement Status)>();
        long gap = 0;
        try
        {
            await StdioServer.InitializeAsync(server);
            var oomBefore = OomKill();
            var startedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            sampler.Begin();
            var clock = Stopwatch.StartNew();
            var rpc = 10;
            if (kind == LegKind.Serial)
            {
                for (var index = 0; index < jobCount; index++)
                {
                    var jobId = await StartedAsync(world, server, rpc++, TaskFiles[index]);
                    statuses.Add((jobId, TaskFiles[index], await world.WaitEndAsync(server, rpc += 100, jobId)));
                }
            }
            else
            {
                var firstStart = clock.ElapsedMilliseconds;
                var ids = new List<string>();
                for (var index = 0; index < jobCount; index++)
                {
                    ids.Add(await StartedAsync(world, server, rpc++, TaskFiles[index]));
                }

                gap = clock.ElapsedMilliseconds - firstStart;
                for (var index = 0; index < jobCount; index++)
                {
                    statuses.Add((ids[index], TaskFiles[index], await world.WaitEndAsync(server, rpc += 100, ids[index])));
                }
            }

            var wallMs = clock.ElapsedMilliseconds;
            var oomAfter = OomKill();
            var sampled = await sampler.EndAsync();

            return Recorded(world, name, kind, wallMs, startedUtc, gap, oomBefore, oomAfter, sampled, statuses);
        }
        finally
        {
            await StdioServer.StopAsync(server);
        }
    }

    private static async Task<string> StartedAsync(World world, Process server, int rpc, string taskFile)
    {
        var started = await world.StartAsync(server, rpc, taskFile);
        started.TryGetProperty("jobId", out var jobId).Should().BeTrue(started.ToString());
        world.JobIds[jobId.GetString()!] = 0;

        return jobId.GetString()!;
    }

    private static LegRun Recorded(World world, string name, LegKind kind, long wallMs, string startedUtc, long gap, long oomBefore, long oomAfter, Sampled sampled, List<(string JobId, string Task, JsonElement Status)> statuses)
    {
        var jobs = statuses.Select(item => FactsOf(world, item.JobId, item.Task, item.Status)).ToArray();
        var green = jobs.All(job => job.State == "succeeded" && job.Green);
        var ceiling = jobs.SelectMany(job => job.Steps).Any(step => ParallelGateRule.EndedByMemoryCeiling(step.ExitCode));
        var measure = new LegMeasure(kind, wallMs, sampled.StartAvailableKiB, sampled.LowestAvailableKiB, sampled.StartSwapFreeKiB, sampled.LowestSwapFreeKiB, oomAfter - oomBefore, ceiling, green, sampled.OtherHeavyBuild);
        var voidReason = ParallelGateRule.VoidReason(measure);
        if (kind == LegKind.Parallel && gap >= 1000)
        {
            voidReason = (voidReason + $" the two jobs were not started inside one second ({gap} ms)").Trim();
        }

        return new LegRun(name, measure, voidReason, sampled, oomBefore, oomAfter, startedUtc, gap, jobs);
    }

    /// <summary>One leg of the slot, run again while it is void, at most twice more.</summary>
    private static async Task<(LegRun Counted, List<LegRun> Voided)> UntilNotVoidAsync(World world, string slot, LegKind kind, int jobCount, int attempts = 3)
    {
        var voided = new List<LegRun>();
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            var run = await RunLegAsync(world, attempt == 1 ? slot : $"{slot}-again{attempt - 1}", kind, jobCount);
            Say($"leg {run.Name}: T {run.Measure.WallMs} ms, lowest MemAvailable {Mib(run.Measure.LowestAvailableKiB)} MiB, void: '{run.VoidReason}'");
            if (run.VoidReason.Length == 0)
            {
                return (run, voided);
            }

            voided.Add(run);
        }

        throw new InvalidOperationException($"leg {slot} was void {attempts} time(s): {string.Join(" | ", voided.Select(run => run.VoidReason))}");
    }

    private static void Say(string line) => Console.Error.WriteLine(line);

    [Fact]
    public async Task ARecordedMeasureOfTwoCoderJobsInSeriesAndInParallel()
    {
        var folder = Setting(RecordVariable);
        Assert.SkipWhen(folder.Length == 0, $"set {RecordVariable} to a new folder on a real disk with a short path, under the person's home and outside any temp folder, to record the two coder jobs in series and in parallel (it builds and runs the whole suite of this repository four to eight times)");
        Assert.SkipUnless(OperatingSystem.IsLinux(), "systemd units and /proc");
        Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);
        Path.GetFullPath(folder).Should().StartWith(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "/", "the run must be on the real disk of the person's home, never in a temp folder");
        Directory.Exists(folder).Should().BeFalse($"{folder} must not exist: the run makes it");
        var quick = Setting(TrialVariable) == "quick";
        var lockFile = Setting(LockVariable);
        if (!quick)
        {
            lockFile.Should().NotBeEmpty($"{LockVariable} names the developers' lock file of this machine");
            (await LockIsHeldAsync(lockFile)).Should().BeTrue($"the run holds {lockFile}: start it as `flock -o {lockFile} <test executable> …`");
        }

        await using var world = await World.CreateAsync(folder, quick);
        var trial = Setting(TrialVariable) is "1" or "quick";
        var legs = new List<LegRun>();
        var voided = new List<LegRun>();
        var pairs = new List<LegPair>();
        GateDecision decision;
        if (trial)
        {
            var (leg, again) = await UntilNotVoidAsync(world, "trial-serial", LegKind.Serial, 1, attempts: 1);
            legs.Add(leg);
            voided.AddRange(again);
            decision = new GateDecision(GateAnswer.Void, "trial", "one serial job: it decides nothing");
        }
        else
        {
            var (s1, v1) = await UntilNotVoidAsync(world, "S1", LegKind.Serial, 2);
            var (p1, v2) = await UntilNotVoidAsync(world, "P1", LegKind.Parallel, 2);
            legs.AddRange([s1, p1]);
            voided.AddRange([.. v1, .. v2]);
            pairs.Add(new LegPair(s1.Measure, p1.Measure));
            decision = ParallelGateRule.Decide(pairs);
            if (decision.Answer == GateAnswer.SecondPair)
            {
                var (p2, v3) = await UntilNotVoidAsync(world, "P2", LegKind.Parallel, 2);
                var (s2, v4) = await UntilNotVoidAsync(world, "S2", LegKind.Serial, 2);
                legs.AddRange([p2, s2]);
                voided.AddRange([.. v3, .. v4]);
                pairs.Add(new LegPair(s2.Measure, p2.Measure));
                decision = ParallelGateRule.Decide(pairs);
            }
        }

        var lines = Lines(world, legs, voided, decision, trial);
        await File.WriteAllLinesAsync(Path.Combine(folder, "RESULT.txt"), lines);
        await File.WriteAllTextAsync(Path.Combine(folder, "RESULT.json"), JsonSerializer.Serialize(new { world.SourceSha, world.BaseSha, decision, legs, voided }, new JsonSerializerOptions { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }));
        lines.ForEach(Say);

        (await world.UnitsLeftAsync()).Should().BeEmpty("the run must stop every unit it starts");
        decision.Answer.Should().NotBe(GateAnswer.SecondPair, "a second pair was asked for and its decision is the run's answer");
    }

    private static List<string> Lines(World world, List<LegRun> legs, List<LegRun> voided, GateDecision decision, bool trial)
    {
        var lines = new List<string> { $"source {world.SourceSha}, clone base {world.BaseSha} (one commit of the fake's model map on top), trial {trial}" };
        foreach (var leg in legs.Concat(voided))
        {
            var m = leg.Measure;
            lines.Add($"leg {leg.Name} ({m.Kind}): started {leg.StartedUtc}, T {m.WallMs} ms, gap between starts {leg.GapBetweenStartsMs} ms, MemAvailable start {Mib(m.StartAvailableKiB)} MiB lowest {Mib(m.LowestAvailableKiB)} MiB, SwapFree start {Mib(m.StartSwapFreeKiB)} MiB lowest {Mib(m.LowestSwapFreeKiB)} MiB, oom_kill {leg.OomBefore} -> {leg.OomAfter}, memory-ceiling step {m.StepEndedByMemoryCeiling}, samples {leg.Sampled.Samples}, other heavy '{leg.Sampled.OtherHeavyWhat}', void '{leg.VoidReason}'");
            foreach (var job in leg.Jobs)
            {
                lines.Add($"  job {job.JobId} {job.Task}: {job.State}, green {job.Green}, fixTurns {job.FixTurns}, launches {job.Launches}, {job.StartedUtc} -> {job.EndedUtc}, checks {job.ChecksState}, base {job.BaseSha}, head {job.HeadSha}");
                lines.AddRange(job.Steps.Select(step => $"    {step.Project} {step.Step}: exit {step.ExitCode}, {step.DurationMs} ms, scope {step.Scope}"));
            }
        }

        lines.Add($"decision {decision.Answer}: {decision.Row}: {decision.Reason}");

        return lines;
    }
}
