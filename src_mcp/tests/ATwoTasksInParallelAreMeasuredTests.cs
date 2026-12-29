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

    private const string Stories = "v2/epoch-3/e4-adapters-coder-hardening/stories/s6-fix-loop-hardening/tasks";

    private static readonly string[] DodIds = ["d1", "d2", "d3"];

    private const string ProbeFile = "src_mcp/core/E5MeasureProbe.cs";

    private const string ProbeText = "namespace CoaiMcp.Core;\n\n/// <summary>Written by the fake coder of the E5 s1 measure: one small source file that is not a test file, so the selected run finds no test and the full command runs.</summary>\ninternal static class E5MeasureProbe\n{\n    /// <summary>The name of the measure.</summary>\n    internal const string Name = \"e5-s1\";\n}\n";

    private static string Setting(string name) => Environment.GetEnvironmentVariable(name) ?? string.Empty;

    private static async Task<string> RunAsync(string folder, string verb, params string[] args)
    {
        var done = await new ProcessLauncher().RunAsync(new ProcessRequest(verb, args, folder) { Timeout = TimeSpan.FromMinutes(10) });
        done.ExitCode.Should().Be(0, $"{verb} {string.Join(' ', args)}: {done.StdErr}");

        return done.StdOut.Trim();
    }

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

    private static void Say(string line) => Console.Error.WriteLine(line);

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
