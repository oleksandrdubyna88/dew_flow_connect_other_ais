using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s4 t4 — the fix loop on the REAL <c>coai-mcp</c>, over real stdio, with the real detached runner, the real OS layer (a <c>systemd-run --user</c> unit for the coder and one for every check step) and a fixture repository with its own
/// <c>.coai/toolchain.yaml</c> (a real small build and test, <c>/bin/sh</c> scripts): FakeCli is the only double and stands in for claude, so no model is called. The four scenarios of the story: d1 green at turn 0, green after two fix turns, never green (the cap,
/// then <c>not-green</c> with the last digest); d2 the MCP server killed while a check runs, a NEW server reads the same job and it ends <c>succeeded</c> and green, with the generation unchanged and no <c>role-job-lost</c> notice.
/// </summary>
/// <remarks>
/// <para><b>How the fake is steered inside the coder's unit.</b> The unit replaces <c>/tmp</c> and sees the worktree as the one writable folder, so the model map is a file of the FIXTURE repository (<c>.fake/model-map.json</c>, committed at the base, so
/// it is in the worktree) and the steering file beside the fake's binary names it by a path relative to the working folder; the launch counter and the record of every launch are ignored files below <c>.fake/</c>, so they never reach a commit. The real
/// home is never read: <c>HOME</c> of the server is a temp folder holding the one made-up sign-in line the layer binds. The runner is started through <c>setsid</c> (the road a machine without a user manager uses), so it outlives the server that started it.</para>
/// <para>The in-process scenarios of the same loop are <see cref="ACoderFixTurnsTests"/> and <see cref="ACoderFailoverTests"/>; this suite adds the wire, the second process and the real publish. Skipped on Windows (the setsid road) and where there is no user manager.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheCoderFixLoopOverStdioTests
{

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    private static CoderRig.Launch Writes(string text, string session = "") =>
        new(new Dictionary<string, string> { [CoderRig.StateFile] = text + "\n" }, CoderRig.Report(), Session: session);

    private static string[] States(JsonElement envelope) =>
        [.. envelope.GetProperty("rounds").EnumerateArray().Select(round => $"{round.GetProperty("turn").GetInt32()}:{round.GetProperty("state").GetString()}")];

    private sealed class World : IAsyncDisposable
    {
        private readonly TempDir _temp = TempDir.For("coai-coder-stdio-");
        private readonly List<string> _jobs = [];
        private IDisposable _steering = FakeCliSteering.Unwritten;

        private World(TempGitRepo repo, string baseSha)
        {
            Repo = repo;
            Base = baseSha;
            Data = TempDir.For("coai-coder-stdio-data-");
            Root = TempDir.For("coai-coder-stdio-root-");
            Home = TempDir.For("coai-coder-stdio-home-");
            Jobs = TempDir.For("coai-coder-stdio-jobs-");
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

        /// <summary>
        /// The world: a repository that holds the plan with its one task, the toolchain file the BASE commit reads, and the model map of the fake — claude's answer for each launch of <c>sonnet</c>, in order (the last repeats).
        /// </summary>
        internal static async Task<World> CreateAsync(IReadOnlyList<CoderRig.Launch> launches, string? toolchain = null)
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "the setsid road");
            Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);
            var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-coder-stdio-repo-");
            var map = JsonSerializer.Serialize(new Dictionary<string, object> { ["sonnet"] = launches.Select(CoderRig.Entry).ToArray() });
            var baseSha = await CoderRig.LayFixtureAsync(repo, toolchain, new Dictionary<string, string>
            {
                [".fake/model-map.json"] = map,
                [".fake/launches/.gitkeep"] = string.Empty,
                [".gitignore"] = ".fake/*.count\n.fake/launches/*\n!.fake/launches/.gitkeep\n",
            });

            return new World(repo, baseSha);
        }

        /// <summary>A real server on this world's data folder: the coder's route is claude/sonnet, every folder it makes is a temp folder of this world, the CLI is the fake.</summary>
        internal System.Diagnostics.Process Server() => StdioServer.Start(
            Data.Path,
            logLevel: "information",
            alsoInTheEnvironment:
            [
                ("COAI_ROLE_LAUNCHER", "setsid"),
                ("COAI_ROLE_CLAUDE_PERSON_SIGN_IN", "1"),
                ("COAI_ROLES_MODELS", new JsonObject { ["coder"] = new JsonArray(new JsonObject { ["model"] = "sonnet", ["vendor"] = "claude" }) }.ToJsonString()),
                ("COAI_ROLE_CLAUDE_CLI", RoleJobWorld.FakeCli),
                (CoderWorktree.RootVariable, Root.Path),
                (CoderOsLayer.JobsVariable, Jobs.Path),
                ("HOME", Home.Path),
                ("FAKECLI_MODE", "vendor"),
                ("FAKECLI_VERSION_STDOUT", "2.1.330 (Claude Code)\n"),
                ("FAKECLI_HELP_STDOUT", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", "help-2.1.330-wsl.txt"))),
            ]);

        internal async Task<string> StartAsync(System.Diagnostics.Process server)
        {
            var started = await StdioServer.Call(server, 2, "start_role", $$"""{"role":"coder","repoPath":{{JsonSerializer.Serialize(Repo.Path)}},"taskFile":"{{CoderRig.TaskFile}}","timeoutMinutes":5}""");
            started.TryGetProperty("jobId", out var id).Should().BeTrue(started.ToString());
            _jobs.Add(id.GetString()!);

            return id.GetString()!;
        }

        internal static async Task<JsonElement> WaitEndAsync(System.Diagnostics.Process server, string jobId)
        {
            for (var id = 10; id < 40; id++)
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

        /// <summary>The argv of every launch of the fake, in order — recorded below <c>launches</c> of the claude coder unit's own /tmp (<c>coder-temp/claude/tmp</c> of the job): a file of the worktree is cleaned away before every round of checks.</summary>
        internal IReadOnlyList<string[]> Launches(string jobId) => RoleFailoverRig.LaunchesIn(Path.Combine(Jobs.Path, jobId, "coder-temp", "claude", "tmp", "launches"));

        internal async Task<string> GitAsync(string folder, params string[] args)
        {
            var result = await new ProcessLauncher().RunAsync(new ProcessRequest("git", args, folder));

            return result.ExitCode == 0 ? result.StdOut.Trim() : $"git exited {result.ExitCode}: {result.StdErr.Trim()}";
        }

        internal IReadOnlyList<JsonElement> Notices(string code)
        {
            var file = Path.Combine(Data.Path, "server-notices.jsonl");

            return File.Exists(file)
                ? [.. File.ReadAllLines(file).Where(line => line.Length > 0).Select(line => JsonDocument.Parse(line).RootElement.Clone()).Where(line => line.GetProperty("code").GetString() == code)]
                : [];
        }

        public async ValueTask DisposeAsync()
        {
            // A scenario that failed halfway must not leave a runner or a unit: cancel what is not over, then stop whatever unit is still loaded.
            var store = new RoleJobStore(Data.Path, TimeProvider.System, Serilog.Core.Logger.None);
            foreach (var id in _jobs)
            {
                if (store.Read(id) is { State: not (RoleJobStates.Succeeded or RoleJobStates.Failed or RoleJobStates.Cancelled or RoleJobStates.Lost) })
                {
                    store.FolderOf(id)?.RequestCancel();
                    var until = DateTime.UtcNow.AddSeconds(30);
                    while (store.Read(id) is { State: not (RoleJobStates.Succeeded or RoleJobStates.Failed or RoleJobStates.Cancelled or RoleJobStates.Lost) } && DateTime.UtcNow < until)
                    {
                        await Task.Delay(100);
                    }
                }
            }

            var left = new List<string>();
            foreach (var id in _jobs)
            {
                left.AddRange(await CoderRig.UnitsOfJobAsync(id, Root.Path));
            }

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
