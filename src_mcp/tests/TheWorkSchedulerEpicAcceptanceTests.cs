using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s6 t1 (<c>v2/epoch-3/e5-work-scheduler/stories/s6-proof/tasks/t1-epic-acceptance/task.yaml</c>) — the acceptance of the epic on the REAL <c>coai-mcp</c>, over real stdio, with the real detached runner, the real OS layer,
/// the real slot folder, the real gate and the real lane: FakeCli is the only double, and it is the coder, the two reviewers and the resolver, so nothing is paid. This is the first test that runs <see cref="WorkRunWork"/> — the product
/// composition of the real gate factory, the slot broker, the candidate checks and <see cref="RoleJobService"/> — from end to end; the loop's own scenarios (<see cref="AWorkRunTests"/>) run it over fakes.
/// </summary>
/// <remarks>
/// <para><b>One world:</b> a repository with a small plan of four tasks (the fake's model is chosen by the task's COMPLEXITY, through the bands of <c>COAI_ROLES_BANDS</c>, so each task's coder has its own map entry and writes its own file),
/// a toolchain file whose build and test are two <c>/bin/sh</c> scripts of a unit, the plan taken through the plan gate (<c>open</c>, <c>review_plan</c>, <c>resolve</c> on a first server, FakeCli answering a clean review), a slot folder, a
/// coder root and a home, all in temp folders. The run is started by the second server; the coder child reads only the steering file beside the fake's binary (it has no <c>FAKECLI_*</c> name), the reviewers and the resolver read the
/// variables and one model map of the server's environment. The runner is started through <c>setsid</c>, so it and every job it starts inherit the server's environment — the settings of the clock of the resolver reach them so.</para>
/// <para>What is checked after each test: nothing outside the worktrees, the coder root, the data folders and the slot folder of the test changed (the main checkout has the same head, status and branches but the branches coai makes), no
/// <c>systemd</c> unit of a job is left, and no process that was started from one of the test's folders. Skipped on Windows and where there is no systemd user manager. In the serial <c>fakecli-env</c> collection: the steering file is one.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheWorkSchedulerEpicAcceptanceTests
{
    private const string PlanFile = "plan/PLAN.md";

    private const string PlanText = "# The plan\n\nGoal: src/a.txt, src/b.txt, src/c.txt and src/d.txt hold what the fixture's checks accept. What must be true when it is done: the build and the test of .coai/toolchain.yaml are green.\n\nConstraints: no new dependency.\n" + "\n" + Declared.Lines + "\n";

    private const string Feature = "plan";

    private const string ScopeEpic = "plan/epoch-1/e1-core/epic.yaml";

    private const string Branch = "work/demo/epoch-1";

    private const string Clean = """{"findings": []}""";

    private const string OneMajor = """{"findings": [{"severity": "major", "category": "reliability", "file": "src/a.txt", "line": 1, "title": "the retry is missing", "why": "the call has no retry at all", "fix": "retry once"}]}""";

    private const string ResolverModel = "claude-opus-4-1";

    /// <summary>The model of each complexity band of this test: a task's coder is the model of its band, and the map has one entry for each, so each task writes its own file.</summary>
    private const string Bands = """[{"min":0,"max":2,"model":"haiku","vendor":"claude"},{"min":3,"max":6,"model":"sonnet","vendor":"claude"},{"min":7,"max":8,"model":"opus","vendor":"claude"},{"min":9,"max":10,"model":"fable","vendor":"claude"}]""";

    // The map is keyed by the model the CLI is SENT: E4 sends the alias haiku as its full id (ClaudeModels.Sent), so the band of complexity 0 to 2 needs that key.
    private static string ModelOf(int complexity) => complexity switch { <= 2 => "haiku", <= 6 => "sonnet", <= 8 => "opus", _ => "fable" };

    /// <summary>One story of the plan (a story is the unit of work, issue #1161): its id, what it waits for, whether it is parallel and its complexity. Its file is <c>src/&lt;id&gt;.txt</c>. The first one replaces the story the coder fixture lays.</summary>
    private sealed record PlanTask(string Id, string[] DependsOn, bool Parallel, int Complexity)
    {
        public string File => $"src/{Id}.txt";

        public string Node => $"epoch-1/e1-core/{Id}";
    }

    private static readonly PlanTask A = new("s1-first", [], true, 4);

    private static readonly PlanTask B = new("s2-b", [], true, 7);

    private static readonly PlanTask C = new("s3-c", ["s1-first"], false, 9);

    private static readonly PlanTask D = new("s4-d", [], false, 2);

    private static readonly PlanTask[] Four = [A, B, C, D];

    /// <summary>A build and a test as two shell scripts of a unit: green unless a file below <c>src</c> says otherwise, and with a small memory estimate, so that two coder jobs fit the host's memory test.</summary>
    private static string Toolchain(string testBody = "") =>
        ToolchainFixture.Shell(
            "if grep -rq BUILD_BREAK src 2>/dev/null; then echo 'src/x(1,1): error CS1002: ; expected [app.csproj]'; exit 1; fi; echo built",
            testBody + "echo tested",
            tail: "    memoryMb: 256\n");

    private const string Red = "echo 'FAILED base: the start commit is red'; exit 1; ";

    private sealed class World : IAsyncDisposable
    {
        private readonly TempDir _temp = TempDir.For("coai-work-epic-");
        private readonly List<Process> _servers = [];
        private readonly List<string> _dataFolders = [];
        private readonly string[] _guarded;
        private IDisposable _steering = FakeCliSteering.Unwritten;
        private int _next = 10;

        private World(TempGitRepo repo, string baseSha)
        {
            Repo = repo;
            Base = baseSha;
            Data = TempDir.For("coai-work-epic-data-");
            Root = TempDir.For("coai-work-epic-root-");
            Home = TempDir.For("coai-work-epic-home-");
            Jobs = TempDir.For("coai-work-epic-jobs-");
            _dataFolders.Add(Data.Path);
            Directory.CreateDirectory(Path.Combine(Home.Path, ".claude"));
            File.WriteAllText(Path.Combine(Home.Path, ".claude", ".credentials.json"), CoderBed.SignInLine + "\n");
            Directory.CreateDirectory(Records);
            _guarded = [Data.Path, Root.Path, Home.Path, Jobs.Path, _temp.Path];
        }

        internal TempGitRepo Repo { get; }

        internal string Base { get; }

        internal TempDir Data { get; }

        internal TempDir Root { get; }

        internal TempDir Home { get; }

        internal TempDir Jobs { get; }

        internal string Slots => _temp.At("slots");

        internal string Records => _temp.At("records");

        internal string EnvMap => _temp.At("env-map.json");

        internal string Quoted => JsonSerializer.Serialize(Repo.Path);

        private readonly List<TempDir> _extra = [];

        /// <summary>The coder's map (committed in the repository, read by the unit through the steering file) has an entry for each model of the plan: it writes the task's own file and answers the coder's report.</summary>
        internal static async Task<World> CreateAsync(PlanTask[] plan, string toolchain, int coderSleepMs = 0)
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "the setsid road");
            Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);
            var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-work-epic-repo-");
            var map = new Dictionary<string, object?>();
            foreach (var task in plan)
            {
                map[CoaiMcp.Runners.Reviewers.ClaudeModels.Sent(ModelOf(task.Complexity))] = CoderRig.Entry(new CoderRig.Launch(new Dictionary<string, string> { [task.File] = $"{task.Id} was written by its coder\n" }, CoderRig.Report(), SleepMs: coderSleepMs));
            }

            var extra = new Dictionary<string, string>
            {
                [PlanFile] = PlanText,
                [".fake/model-map.json"] = JsonSerializer.Serialize(map),
                [".fake/launches/.gitkeep"] = string.Empty,
                [".gitignore"] = ".fake/*.count\n.fake/launches/*\n!.fake/launches/.gitkeep\n",
            };
            foreach (var task in plan)
            {
                extra[$"plan/epoch-1/e1-core/stories/{task.Id}/story.yaml"] = CoaiMcp.Core.Work.WorkPlanYaml.Story(new CoaiMcp.Core.Work.BaStory(
                    task.Id, $"Write {task.Id}", [.. task.DependsOn], "code", task.Complexity, task.Parallel, [task.File],
                    [new CoaiMcp.Core.Work.BaDod("d1", $"{task.Id} works"), new CoaiMcp.Core.Work.BaDod("d2", $"{task.Id} is tested")]));
            }

            var baseSha = await CoderRig.LayFixtureAsync(repo, toolchain, extra);
            await repo.GitAsync("checkout", "-b", "feature");
            var world = new World(repo, baseSha);
            world._steering = FakeCliSteering.Write(new Dictionary<string, string> { ["FAKECLI_MODEL_MAP"] = ".fake/model-map.json", ["FAKECLI_STATE_DIR"] = CoaiMcp.Runners.Toolchain.BoundaryUnit.UnitTemp, ["FAKECLI_RECORD_DIR"] = "launches" });
            Directory.CreateDirectory(world.Slots);
            // The resolver has NO answer by default: a clean round (the rounds of this world, unless a test says otherwise) starts no resolver (S6-R5), and a launch of one would find no entry in the map and fail the run.
            world.ResolverSays();

            return world;
        }

        /// <summary>What the resolver (a read-only claude launch of the model <see cref="ResolverModel"/>) answers, launch by launch: the server's environment map.</summary>
        internal void ResolverSays(params string[] answers) =>
            File.WriteAllText(EnvMap, JsonSerializer.Serialize(new Dictionary<string, object?> { [ResolverModel] = answers.Select(answer => (object)CoderRig.Entry(new CoderRig.Launch(null, answer))).ToArray() }));

        /// <summary>A real server on a data folder: every CLI is the fake, the slots are one folder, the settings of the clock of the resolver and the reviewers' answer are the caller's.</summary>
        internal Process Server(string reviewers = Clean, string? data = null, params (string Name, string Value)[] more)
        {
            var settings = new List<(string, string)>
            {
                ("COAI_ROLE_LAUNCHER", "setsid"),
                ("COAI_CONS_MANDATORY", "0"), // the consultations of a plan have tests of their own
                ("COAI_ROLE_CLAUDE_PERSON_SIGN_IN", "1"),
                ("COAI_ROLES_MODELS", new JsonObject
                {
                    ["coder"] = new JsonArray(new JsonObject { ["model"] = "sonnet", ["vendor"] = "claude" }),
                    ["orchestrator"] = new JsonArray(new JsonObject { ["model"] = ResolverModel, ["vendor"] = "claude" }),
                }.ToJsonString()),
                ("COAI_ROLES_BANDS", Bands),
                ("COAI_ROLE_CLAUDE_CLI", RoleJobWorld.FakeCli),
                ("COAI_PROVIDERS", "codex,gemini"),
                ("COAI_ROUND_WORKTREES", _temp.At("round-trees")),
                ("COAI_EXE_CODEX", RoleJobWorld.FakeCli),
                ("COAI_EXE_GEMINI", RoleJobWorld.FakeCli),
                (CoaiMcp.Runners.Worktrees.CoderWorktree.RootVariable, Root.Path),
                (CoderOsLayer.JobsVariable, Jobs.Path),
                (CoaiMcp.Runners.Slots.SlotDirectory.SettingKey, Slots),
                (CoaiMcp.Core.Work.SlotMath.SettingKey, "2"),
                ("COAI_THRESHOLD_CODE", "0"),
                ("HOME", Home.Path),
                ("FAKECLI_MODE", "vendor"),
                ("FAKECLI_STDOUT", reviewers),
                ("FAKECLI_OUTFILE_TEXT", reviewers),
                ("FAKECLI_VERSION_STDOUT", "2.1.330 (Claude Code)\n"),
                ("FAKECLI_HELP_STDOUT", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", "help-2.1.330-wsl.txt"))),
                ("FAKECLI_MODEL_MAP", EnvMap),
                ("FAKECLI_RECORD_DIR", Records),
            };
            settings.Add((CoaiMcp.Core.Work.ResolutionSettings.ClockKey, "120"));
            settings.AddRange(more);
            var server = StdioServer.Start(data ?? Data.Path, logLevel: "information", alsoInTheEnvironment: [.. settings]);
            _servers.Add(server);

            return server;
        }

        internal async Task<JsonElement> CallAsync(Process server, string tool, string arguments, int timeoutSeconds = 120) =>
            await StdioServer.Call(server, Interlocked.Increment(ref _next), tool, arguments, timeoutSeconds);

        internal async Task StopAsync(Process server)
        {
            await StdioServer.StopAsync(server);
            _servers.Remove(server);
        }

        /// <summary>The plan taken through the plan gate by the feature's own session, on a server with a clean review: the precondition of a start.</summary>
        internal async Task ApproveAsync(string? data = null)
        {
            var server = Server(Clean, data);
            try
            {
                await StdioServer.InitializeAsync(server);
                await CallAsync(server, "open", $$"""{"repoPath":{{Quoted}},"branch":"feature"}""");
                var planned = await CallAsync(server, "review_plan", $$"""{"repoPath":{{Quoted}},"branch":"feature","committedPlan":"{{PlanFile}}"}""");
                planned.GetProperty("verdict").GetString().Should().Be("proceed", planned.ToString());
                (await CallAsync(server, "resolve", $$"""{"repoPath":{{Quoted}},"branch":"feature","decisions":"[]"}""")).GetProperty("stage").GetString().Should().Be("CodeReview");
            }
            finally
            {
                await StopAsync(server);
            }
        }

        internal async Task<JsonElement> StartWorkAsync(Process server, string scope = ScopeEpic) =>
            await CallAsync(server, "start_work", $$"""{"repoPath":{{Quoted}},"scopeFile":"{{scope}}"}""");

        private static bool Over(string state) => state is "succeeded" or "failed" or "cancelled" or "lost";

        /// <summary>The run's status when its job is over — polled by <c>work_status</c>, 20 seconds at a time, for at most <paramref name="seconds"/>.</summary>
        internal async Task<JsonElement> WaitRunAsync(Process server, string workId, int seconds = 420)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            JsonElement status;
            do
            {
                status = await CallAsync(server, "work_status", $$"""{"workId":"{{workId}}","maxSeconds":20}""", timeoutSeconds: 60);
            }
            while (!Over(status.GetProperty("state").GetString()!) && DateTime.UtcNow < until);

            Over(status.GetProperty("state").GetString()!).Should().BeTrue($"the run must end inside {seconds} seconds: {status}");

            return status;
        }

        internal RoleJobStore StoreOf(string data) => new(data, TimeProvider.System, Serilog.Core.Logger.None);

        internal async Task<string> GitAsync(params string[] args)
        {
            var result = await new ProcessLauncher().RunAsync(new ProcessRequest("git", args, Repo.Path));

            return result.ExitCode == 0 ? result.StdOut.Trim() : $"git exited {result.ExitCode}: {result.StdErr.Trim()}";
        }

        /// <summary>What the main checkout is: its head, its status with the ignored files, and its branches.</summary>
        internal async Task<(string Head, string Status, string Branches)> MainCheckoutAsync() =>
            (await GitAsync("rev-parse", "HEAD"), await GitAsync("status", "--porcelain=v1", "--ignored"), await GitAsync("branch", "--format=%(refname)"));

        internal IReadOnlyList<JsonElement> Notices(string code, string? data = null)
        {
            var file = Path.Combine(data ?? Data.Path, "server-notices.jsonl");

            return File.Exists(file)
                ? [.. File.ReadAllLines(file).Where(line => line.Length > 0).Select(line => JsonDocument.Parse(line).RootElement.Clone()).Where(line => line.GetProperty("code").GetString() == code)]
                : [];
        }

        /// <summary>Every job of the data folders, by id, as the store has it.</summary>
        internal IEnumerable<RoleJobRecord> AllJobs() =>
            _dataFolders.SelectMany(data => Directory.Exists(Path.Combine(data, "roles", "jobs")) ? Directory.GetDirectories(Path.Combine(data, "roles", "jobs")) : [])
                .Select(folder => (Path.GetFileName(folder), Data: Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(folder)))!))
                .Select(job => StoreOf(job.Data).Read(job.Item1)).OfType<RoleJobRecord>();

        /// <summary>Processes that were started from one of the test's folders and are still there (a runner, a unit's child, a fake).</summary>
        internal IReadOnlyList<string> LiveProcesses()
        {
            var folders = _guarded.Concat(_dataFolders).Append(Slots).Distinct().ToArray();
            var found = new List<string>();
            foreach (var dir in Directory.EnumerateDirectories("/proc").Where(dir => int.TryParse(Path.GetFileName(dir), NumberStyles.None, CultureInfo.InvariantCulture, out _)))
            {
                try
                {
                    if (int.Parse(Path.GetFileName(dir), CultureInfo.InvariantCulture) == Environment.ProcessId || File.ReadAllText(Path.Combine(dir, "stat")).Contains(") Z ", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var command = File.ReadAllText(Path.Combine(dir, "cmdline")).Replace('\0', ' ');
                    var cwd = new FileInfo(Path.Combine(dir, "cwd")).LinkTarget ?? string.Empty;
                    if (folders.Any(folder => command.Contains(folder, StringComparison.Ordinal) || cwd.StartsWith(folder, StringComparison.Ordinal)))
                    {
                        found.Add($"{Path.GetFileName(dir)}: {(command.Length > 160 ? command[..160] : command)}");
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // the process ended while it was read
                }
            }

            return found;
        }

        internal async Task<IReadOnlyList<string>> UnitsLeftAsync()
        {
            var left = new List<string>();
            foreach (var job in AllJobs())
            {
                left.AddRange(await CoderRig.UnitsOfJobAsync(job.JobId, Root.Path));
            }

            return left;
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var server in _servers.ToList())
            {
                await StdioServer.StopAsync(server);
            }

            foreach (var data in _dataFolders)
            {
                var store = StoreOf(data);
                foreach (var job in AllJobs().Where(job => !job.Terminal))
                {
                    store.FolderOf(job.JobId)?.RequestCancel();
                }
            }

            var until = DateTime.UtcNow.AddSeconds(40);
            while (AllJobs().Any(job => !job.Terminal) && DateTime.UtcNow < until)
            {
                await Task.Delay(200);
            }

            var left = await UnitsLeftAsync();
            foreach (var unit in left)
            {
                await new ProcessLauncher().RunAsync(new ProcessRequest("systemctl", ["--user", "stop", unit], Root.Path) { Timeout = TimeSpan.FromSeconds(20) });
            }

            var processes = LiveProcesses();
            until = DateTime.UtcNow.AddSeconds(20);
            while (processes.Count > 0 && DateTime.UtcNow < until)
            {
                await Task.Delay(200);
                processes = LiveProcesses();
            }

            _steering.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            await Repo.DisposeAsync();
            foreach (var folder in new[] { Data, Root, Home, Jobs }.Concat(_extra))
            {
                folder.Dispose();
            }

            _temp.Dispose();
            left.Should().BeEmpty("a test must stop every unit it starts");
            processes.Should().BeEmpty("no process of the test is left");
        }
    }

    // ---------- what a status says ----------

    private static JsonElement TaskIn(JsonElement status, PlanTask task) =>
        status.GetProperty("tasks").EnumerateArray().Single(entry => entry.GetProperty("node").GetString() == task.Node);

    private static string StateOf(JsonElement status, PlanTask task) => TaskIn(status, task).GetProperty("state").GetString()!;

    private static IEnumerable<string> NotesOf(JsonElement status, PlanTask task) => TaskIn(status, task).GetProperty("notes").EnumerateArray().Select(note => note.GetString()!);

    /// <summary>The merge commits of the integration branch, oldest first: id, parent count and the three trailers.</summary>
    private sealed record Merge(string Commit, int Parents, string Task, string Job, string Work);

    private static async Task<IReadOnlyList<Merge>> MergesAsync(World world, string branch = Branch)
    {
        var log = await world.GitAsync("log", "--first-parent", "--reverse", "--format=%H%x1f%P%x1f%(trailers:key=Coai-Task,valueonly,unfold)%x1f%(trailers:key=Coai-Job,valueonly,unfold)%x1f%(trailers:key=Coai-Work,valueonly,unfold)%x1e", $"refs/heads/{branch}");

        return
        [
            .. log.Split('\u001e', StringSplitOptions.RemoveEmptyEntries).Select(entry => entry.Trim('\n').Split('\u001f'))
                .Where(fields => fields.Length == 5 && fields[2].Trim().Length > 0)
                .Select(fields => new Merge(fields[0], fields[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length, fields[2].Trim(), fields[3].Trim(), fields[4].Trim())),
        ];
    }

    /// <summary>The most jobs of the list that were live at the same moment, by their records.</summary>
    private static int MostLive(IEnumerable<RoleJobRecord> jobs)
    {
        var edges = jobs.Where(job => job.StartedUtc is not null).SelectMany(job => new[] { (At: job.StartedUtc!.Value, Delta: 1), (At: job.EndedUtc ?? DateTime.UtcNow, Delta: -1) }).OrderBy(edge => edge.At).ThenBy(edge => edge.Delta).ToList();
        int live = 0, most = 0;
        foreach (var edge in edges)
        {
            live += edge.Delta;
            most = Math.Max(most, live);
        }

        return most;
    }

    private static bool Overlap(RoleJobRecord one, RoleJobRecord other) => one.StartedUtc < (other.EndedUtc ?? DateTime.UtcNow) && other.StartedUtc < (one.EndedUtc ?? DateTime.UtcNow);

    // ---------- d1, and the merges of d2: R1, C2 and C3 ----------

    [Fact]
    public async Task D1_R1_FourTasks_NeverMoreThanTwoLiveCoderJobs_TheNotParallelTaskAlone_EveryTaskMerged_TheOutcomeDone_EachMergeWithItsTrailer_AndD2_C2C3_TheFirstMergeHasNoCheckAndNoSecondRound_TheSecondHasBoth()
    {
        await using var world = await World.CreateAsync(Four, Toolchain());
        await world.ApproveAsync();
        var mainBefore = await world.MainCheckoutAsync();
        var server = world.Server();
        string workId;
        JsonElement status;
        try
        {
            await StdioServer.InitializeAsync(server);
            var started = await world.StartWorkAsync(server);
            started.TryGetProperty("workId", out var id).Should().BeTrue(started.ToString());
            workId = id.GetString()!;
            started.GetProperty("branch").GetString().Should().Be($"refs/heads/{Branch}");
            started.GetProperty("tasks").EnumerateArray().Select(task => task.GetProperty("state").GetString()).Should().OnlyContain(state => state == "waiting", "four tasks are waiting at the start");
            started.GetProperty("tasks").GetArrayLength().Should().Be(4);

            status = await world.WaitRunAsync(server, workId);
        }
        finally
        {
            await world.StopAsync(server);
        }

        status.GetProperty("state").GetString().Should().Be("succeeded", status.ToString());
        status.GetProperty("outcome").GetString().Should().Be("done", status.ToString());
        Four.Select(task => StateOf(status, task)).Should().OnlyContain(state => state == "merged", status.ToString());

        // R1: the live coder jobs, by their records.
        var jobs = Four.ToDictionary(task => task, task => world.StoreOf(world.Data.Path).Read(TaskIn(status, task).GetProperty("childJobId").GetString()!)!);
        jobs.Values.Should().OnlyContain(job => job.Role == "coder" && job.State == "succeeded", "four coder jobs, each green");
        var roundsSeen = string.Join(" | ", jobs.Select(pair => pair.Key.Id + ": " + string.Join(", ", (new SessionStore(world.Data.Path).Load(world.Repo.Path, $"coder/{pair.Value.JobId}")?.Rounds ?? []).Select(round => $"{round.Stage}#{round.Number} {round.Verdict} reviewers={round.Reviewers} note={round.Note}"))));
        Four.SelectMany(task => NotesOf(status, task)).Should().NotContain(note => note.Contains("good enough", StringComparison.Ordinal), "no finding was raised, so no task is good enough; the rounds: " + roundsSeen);
        MostLive(jobs.Values).Should().BeLessThanOrEqualTo(2, "never more than two live coder jobs");
        Overlap(jobs[A], jobs[B]).Should().BeTrue("CONTROL: a and b are parallel, so they were live together. rounds: " + roundsSeen + " ; jobs: " + string.Join("; ", jobs.Select(pair => $"{pair.Key.Id} {pair.Value.JobId} {pair.Value.StartedUtc:HH:mm:ss.fff}..{pair.Value.EndedUtc:HH:mm:ss.fff} created {pair.Value.CreatedUtc:HH:mm:ss.fff}")) + " " + status);
        jobs.Where(pair => pair.Key != D).Should().OnlyContain(pair => !Overlap(pair.Value, jobs[D]), "d is not parallel: it is alone between its start and its end");
        jobs[C].StartedUtc.Should().BeOnOrAfter(jobs[A].EndedUtc!.Value, "c waits for a");

        // The merge commits: a merge of two parents with the three trailers, the task node with a dot for each slash.
        var merges = await MergesAsync(world);
        merges.Select(merge => merge.Task).Should().BeEquivalentTo(Four.Select(task => task.Node.Replace('/', '.')), "one merge commit for each task");
        merges.Should().OnlyContain(merge => merge.Parents == 2 && merge.Work == workId);
        foreach (var task in Four)
        {
            merges.Single(merge => merge.Task == task.Node.Replace('/', '.')).Job.Should().Be(TaskIn(status, task).GetProperty("childJobId").GetString(), "Coai-Job is the task's coder job");
        }

        merges.Select(merge => merge.Task).ToList().IndexOf(C.Node.Replace('/', '.')).Should().BeGreaterThan(merges.Select(merge => merge.Task).ToList().IndexOf(A.Node.Replace('/', '.')), "c is merged after a");
        (await world.GitAsync("ls-tree", "-r", "--name-only", $"refs/heads/{Branch}")).Split('\n').Should().Contain(Four.Select(task => task.File), "the integration branch holds every task's file");
        status.GetProperty("head").GetString().Should().Be(await world.GitAsync("rev-parse", $"refs/heads/{Branch}"), "the run's head is the branch's");

        // C2 and C3: of the two parallel tasks the first merge costs no check and no second code round; the second one is checked on its candidate and gets a second round on it.
        var firstOfTwo = merges.First(merge => merge.Task == A.Node.Replace('/', '.') || merge.Task == B.Node.Replace('/', '.'));
        var first = new[] { A, B }.Single(task => task.Node.Replace('/', '.') == firstOfTwo.Task);
        var second = new[] { A, B }.Single(task => task != first);
        NotesOf(status, first).Should().NotContain("the checks ran on the candidate", "C2: the first merge after a start has the checks of its job and no second round");
        NotesOf(status, second).Should().Contain("the checks ran on the candidate", "C3: the second merge runs the checks on its candidate");
        var sessions = new SessionStore(world.Data.Path);
        sessions.Load(world.Repo.Path, $"coder/{jobs[first].JobId}")!.Rounds.Should().HaveCount(1, "C2: one code round");
        sessions.Load(world.Repo.Path, $"coder/{jobs[second].JobId}")!.Rounds.Should().HaveCount(2, "C3: a second round on the candidate (again)");
        NotesOf(status, C).Should().NotContain("the checks ran on the candidate", "c started from the head the merges made: its first merge costs nothing");

        // d5: the main checkout is as it was, but for the branches coai makes; nothing of the run is left.
        var mainAfter = await world.MainCheckoutAsync();
        mainAfter.Head.Should().Be(mainBefore.Head);
        mainAfter.Status.Should().Be(mainBefore.Status, "no file of the main checkout was written, not even an ignored one");
        mainAfter.Branches.Split('\n').Except(mainBefore.Branches.Split('\n')).Should().BeEquivalentTo([$"refs/heads/{Branch}", .. jobs.Values.Select(job => $"refs/heads/coder/{job.JobId}")], "only the branches coai makes are new");
        (await world.UnitsLeftAsync()).Should().BeEmpty("no unit of the run is left");
        world.LiveProcesses().Should().BeEmpty("no process of the run is left");
    }
}
