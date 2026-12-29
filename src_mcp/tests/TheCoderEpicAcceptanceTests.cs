using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s6 t2 — the acceptance of the epic on the REAL <c>coai-mcp</c>, over real stdio, with the real detached runner, the real OS layer and the real gate: FakeCli is the only double (claude for the coder, codex and gemini for
/// the reviewers), so nothing is paid. One run tells the whole story of the epic: the feature's plan goes through the plan gate; <c>start_role</c> role <c>coder</c> runs the fixture task of that plan to green after ONE fix turn; then
/// <c>review_code</c> on <c>coder/&lt;jobId&gt;</c> answers a verdict with no plan round on that branch (it inherits the plan). d1 is that story; d2 is what the same run proves about the boundary and the record: the route held claude models
/// only, the fake saw <c>--resume</c> exactly once, nothing outside the worktree changed, and the envelope's <c>filesChanged</c> equals the git diff of base to head.
/// </summary>
/// <remarks>
/// How the fake is steered, and why the reviewers see it too: the model map is a file of the fixture repository (<c>.fake/model-map.json</c>, committed at the base, so it is in the coder's worktree), named by a path relative to the working
/// folder in the steering file beside the fake's binary; the reviewers' answers come from the plain <c>FAKECLI_STDOUT</c> / <c>FAKECLI_OUTFILE_TEXT</c> of the server's environment (a model with no map entry is steered by them). The runner is
/// started through <c>setsid</c>. Skipped on Windows and where there is no systemd user manager. The fix loop alone is <see cref="TheCoderFixLoopOverStdioTests"/>; the plan binding alone is <see cref="PlanBindingTests"/>.
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheCoderEpicAcceptanceTests
{

    private const string Clean = """{"findings": []}""";

    private const string PlanFile = "plan/PLAN.md";

    private const string PlanText = "# The plan\n\nGoal: src/thing.cs holds the state the fixture's checks accept, and a test names it. What must be true when it is done: the build and the test of .coai/toolchain.yaml are green.\n\nConstraints: no new dependency.\n";

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    private static string Verdict(JsonElement answer) => answer.TryGetProperty("verdict", out var verdict) ? verdict.GetString()! : "(" + answer + ")";

    private sealed class World : IAsyncDisposable
    {
        private readonly TempDir _temp = TempDir.For("coai-coder-epic-");
        private IDisposable _steering = FakeCliSteering.Unwritten;
        private string _job = string.Empty;

        private World(TempGitRepo repo, string baseSha)
        {
            Repo = repo;
            Base = baseSha;
            Data = TempDir.For("coai-coder-epic-data-");
            Root = TempDir.For("coai-coder-epic-root-");
            Home = TempDir.For("coai-coder-epic-home-");
            Jobs = TempDir.For("coai-coder-epic-jobs-");
            Directory.CreateDirectory(Path.Combine(Home.Path, ".claude"));
            File.WriteAllText(Path.Combine(Home.Path, ".claude", ".credentials.json"), CoderBed.SignInLine + "\n");
            _steering = FakeCliSteering.Write(new Dictionary<string, string> { ["FAKECLI_MODEL_MAP"] = ".fake/model-map.json", ["FAKECLI_STATE_DIR"] = CoaiMcp.Runners.Toolchain.BoundaryUnit.UnitTemp, ["FAKECLI_RECORD_DIR"] = "launches" });
        }

        internal TempGitRepo Repo { get; }

        internal string Base { get; }

        internal TempDir Data { get; }

        internal TempDir Root { get; }

        internal TempDir Home { get; }

        internal TempDir Jobs { get; }

        internal static async Task<World> CreateAsync(IReadOnlyList<CoderRig.Launch> launches)
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "the setsid road");
            Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);
            var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-coder-epic-repo-");
            var map = JsonSerializer.Serialize(new Dictionary<string, object> { ["sonnet"] = launches.Select(CoderRig.Entry).ToArray() });
            var baseSha = await CoderRig.LayFixtureAsync(repo, null, new Dictionary<string, string>
            {
                [PlanFile] = PlanText,
                [".fake/model-map.json"] = map,
                [".fake/launches/.gitkeep"] = string.Empty,
                [".gitignore"] = ".fake/*.count\n.fake/launches/*\n!.fake/launches/.gitkeep\n",
            });
            await repo.GitAsync("checkout", "-b", "feature");

            return new World(repo, baseSha);
        }

        /// <summary>A real server on this world's data folder: the coder's list names a claude model AND an agy one (the route holds both: agy is launchable since its flip, and the agy CLI is the fake too, so no real CLI is named here), the reviewers are codex and gemini, every CLI is the fake.</summary>
        internal System.Diagnostics.Process Server() => StdioServer.Start(
            Data.Path,
            logLevel: "information",
            alsoInTheEnvironment:
            [
                ("COAI_ROLE_LAUNCHER", "setsid"),
                ("COAI_ROLE_CLAUDE_PERSON_SIGN_IN", "1"),
                ("COAI_ROLES_MODELS", new JsonObject { ["coder"] = new JsonArray(new JsonObject { ["model"] = "gemini-4-argon-medium", ["vendor"] = "agy" }, new JsonObject { ["model"] = "sonnet", ["vendor"] = "claude" }) }.ToJsonString()),
                ("COAI_ROLE_CLAUDE_CLI", RoleJobWorld.FakeCli),
                ("COAI_ROLE_AGY_CLI", RoleJobWorld.FakeCli),
                ("COAI_PROVIDERS", "codex,gemini"),
                ("COAI_ROUND_WORKTREES", _temp.At("round-trees")),
                ("COAI_EXE_CODEX", RoleJobWorld.FakeCli),
                ("COAI_EXE_GEMINI", RoleJobWorld.FakeCli),
                (CoderWorktree.RootVariable, Root.Path),
                (CoderOsLayer.JobsVariable, Jobs.Path),
                (CoaiMcp.Runners.Slots.SlotDirectory.SettingKey, Path.Combine(Home.Path, "slots")),
                ("HOME", Home.Path),
                ("FAKECLI_MODE", "vendor"),
                ("FAKECLI_STDOUT", Clean),
                ("FAKECLI_OUTFILE_TEXT", Clean),
                ("FAKECLI_VERSION_STDOUT", "2.1.330 (Claude Code)\n"),
                ("FAKECLI_HELP_STDOUT", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", "help-2.1.330-wsl.txt"))),
            ]);

        internal async Task<JsonElement> CallAsync(System.Diagnostics.Process server, int id, string tool, string arguments) => await StdioServer.Call(server, id, tool, arguments, timeoutSeconds: 120);

        internal string Quoted => JsonSerializer.Serialize(Repo.Path);

        internal async Task<JsonElement> StartAsync(System.Diagnostics.Process server, int id)
        {
            var started = await StdioServer.Call(server, id, "start_role", $$"""{"role":"coder","repoPath":{{Quoted}},"taskFile":"{{CoderRig.TaskFile}}","timeoutMinutes":5}""");
            started.TryGetProperty("jobId", out var jobId).Should().BeTrue(started.ToString());
            _job = jobId.GetString()!;

            return started;
        }

        internal async Task<JsonElement> WaitEndAsync(System.Diagnostics.Process server, string jobId)
        {
            for (var id = 100; id < 130; id++)
            {
                var status = await StdioServer.Call(server, id, "role_status", $$"""{"jobId":"{{jobId}}","maxSeconds":20}""", timeoutSeconds: 60);
                if (status.GetProperty("state").GetString() is "succeeded" or "failed" or "cancelled" or "lost")
                {
                    return status;
                }
            }

            throw new TimeoutException($"job {jobId} did not end");
        }

        internal string WorktreeOf(string jobId) => Path.Combine(Root.Path, $"coai-coder-{jobId}");

        internal async Task<string> GitAsync(string folder, params string[] args)
        {
            var result = await new ProcessLauncher().RunAsync(new ProcessRequest("git", args, folder));

            return result.ExitCode == 0 ? result.StdOut.Trim() : $"git exited {result.ExitCode}: {result.StdErr.Trim()}";
        }

        public async ValueTask DisposeAsync()
        {
            var store = new RoleJobStore(Data.Path, TimeProvider.System, Serilog.Core.Logger.None);
            if (_job.Length > 0 && store.Read(_job) is { State: not (RoleJobStates.Succeeded or RoleJobStates.Failed or RoleJobStates.Cancelled or RoleJobStates.Lost) })
            {
                store.FolderOf(_job)?.RequestCancel();
                var until = DateTime.UtcNow.AddSeconds(30);
                while (store.Read(_job) is { State: not (RoleJobStates.Succeeded or RoleJobStates.Failed or RoleJobStates.Cancelled or RoleJobStates.Lost) } && DateTime.UtcNow < until)
                {
                    await Task.Delay(100);
                }
            }

            var left = _job.Length > 0 ? await CoderRig.UnitsOfJobAsync(_job, Root.Path) : [];
            foreach (var unit in left)
            {
                await new ProcessLauncher().RunAsync(new ProcessRequest("systemctl", ["--user", "stop", unit], Root.Path) { Timeout = TimeSpan.FromSeconds(20) });
            }

            _steering.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            await Repo.DisposeAsync();
            foreach (var folder in new[] { Data, Root, Home, Jobs })
            {
                folder.Dispose();
            }

            _temp.Dispose();
            left.Should().BeEmpty("a coder test must stop every unit it starts");
        }
    }
}
