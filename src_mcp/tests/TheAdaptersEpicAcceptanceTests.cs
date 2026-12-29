using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s7 t2 — the acceptance of the epic on the REAL <c>coai-mcp</c>, over real stdio, with the real detached runner, the real OS layer (a <c>systemd-run --user</c> unit for the coder and one for every check step) and FakeCli as the coder (claude) and as the reviewers
/// (codex, gemini): nothing is paid. d1 a node repository with NO <c>.coai/toolchain.yaml</c> runs to green on detection alone, every test run a FULL run, one fix turn, a format commit; d2 a repository whose file AT THE BASE names <c>testFor</c> and <c>testFiles</c> runs the selected
/// run first and the full run after it, and detection decides nothing; d3 the head's state of the toolchain file wins for each transition (added, changed, deleted), a head that replaces the test script with <c>echo passed</c> is reported and not refused (D12), a repository with a <c>Cargo.toml</c>
/// and no file ends <c>toolchain-refused</c> with no step, a repository with no manifest ends <c>not-configured</c>; d4 the MCP server is killed while the full run is going, a new one reads the same job to its end, and <c>review_code</c> on <c>coder/&lt;jobId&gt;</c> goes through the plan
/// the branch inherits.
/// </summary>
/// <remarks>
/// <para><b>The one double besides the CLIs: <c>npm</c> and <c>npx</c>.</b> The units find node through <c>~/.nvm</c> of the HOME of the server (the one place under the home a check may find a tool). The real home is never read: HOME is a temp folder, and in it <c>.nvm/versions/node/v0.0.0/bin</c>
/// holds two shell scripts that stand in for the real programs, so no package is fetched and no node install is copied. <c>npm ci</c> makes <c>node_modules</c> (which the fixture ignores), <c>npm test</c> runs the <c>scripts.test</c> line of the package.json it finds in its
/// working folder — so a head that changes the script changes what runs. <b>The four scenarios that need them</b> (d1, the deleted file of d3, D12, d4) are SKIPPED, with the reason, unless <c>COAI_NODE_STANDIN_HOME</c> names an existing folder under /home (each scenario makes its own home in it and removes it): a home that holds a bind lies outside /tmp, because below /tmp the unit's own /tmp is writable and the
/// preflight row <c>home-is-the-jobs</c> would find the home writable (the same reason as the node step of <see cref="ADetectedChecksOfACoderJobTests"/>, which names its own folder, one that does not exist yet, in <c>COAI_NODE_UNIT_HOME</c>: the two variables are two folders, so that neither test makes the other one fail). The other five run everywhere. <c>npx --no-install prettier --write --ignore-unknown &lt;files&gt;</c> changes <c>BAD</c> to <c>GOOD</c> in the files it is given. What is measured is coai: the order of resolution, the steps and their network
/// states, the working folder, the format commit, the fix loop, the envelope. The real npm and the real console readers are measured by story s1 and by the one paid run (RESULTS_e4_proof.md).</para>
/// <para>How the fake coder is steered: as in <see cref="TheCoderEpicAcceptanceTests"/> (a model map committed at the base, a steering file beside the fake's binary, the runner started through <c>setsid</c>). Skipped on Windows and where there is no systemd user manager.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheAdaptersEpicAcceptanceTests
{
    private const string Session = "44444444-4444-4444-4444-444444444444";

    private const string Clean = """{"findings": []}""";

    private const string PlanFile = "plan/PLAN.md";

    private const string PlanText = "# The plan\n\nGoal: src/thing.cs holds the state the checks of the fixture repository accept, so that a node project with no toolchain file goes from a red test to a green one. What must be true when it is done: the test of the project is green on the commit coai made, and nothing outside the worktree changed.\n\nConstraints: no new dependency; the checks are the ones coai detects.\n";

    private const string UnitBoundary = "systemd-run-user-unit";

    private const string NodeHomeVariable = "COAI_NODE_STANDIN_HOME";

    private static string Verdict(JsonElement answer) => answer.TryGetProperty("verdict", out var verdict) ? verdict.GetString()! : "(" + answer + ")";

    // ---------- the fixture: a node repository, and the stand-ins for npm and npx ----------

    /// <summary>The test script of the fixture: red while a file below <c>src</c> holds <c>state: red</c>, and the failure says what <c>src/thing.cs</c> holds. No double quote and no backslash, because it sits in a JSON string that the fake npm reads back with sed.</summary>
    private const string TestScript = "if grep -rq 'state: red' src 2>/dev/null; then echo FAILED thing: the state is red: $(head -n 1 src/thing.cs | tr 0-9 a-j); exit 1; fi; echo tested";

    private static string Package(string testScript = TestScript, bool prettier = true) =>
        "{\n  \"name\": \"adapters-fixture\",\n  \"version\": \"1.0.0\",\n  \"private\": true,\n  \"scripts\": {\n    \"test\": \"" + testScript + "\"\n  },\n  \"devDependencies\": {\n    \"jest\": \"^30.0.0\""
        + (prettier ? ",\n    \"prettier\": \"^3.0.0\"" : string.Empty) + "\n  }\n}\n";

    private const string Lock = "{\n  \"name\": \"adapters-fixture\",\n  \"version\": \"1.0.0\",\n  \"lockfileVersion\": 3,\n  \"requires\": true,\n  \"packages\": {}\n}\n";

    private const string Ignore = "node_modules/\n.fake/*.count\n.fake/launches/*\n!.fake/launches/.gitkeep\n";

    private const string FakeNpm = """
        #!/bin/sh
        # The stand-in for npm: ci makes node_modules; test runs the scripts.test line of the package.json of the working folder.
        case "$1" in
          ci)
            mkdir -p node_modules
            echo "added 0 packages"
            ;;
          test)
            cmd=$(sed -n 's/^ *"test": *"\(.*\)" *$/\1/p' package.json | head -n 1)
            exec /bin/sh -c "$cmd"
            ;;
          *)
            echo "fake npm: no such command $1" >&2
            exit 2
            ;;
        esac
        """;

    private const string FakeNpx = """
        #!/bin/sh
        # The stand-in for npx --no-install prettier --write --ignore-unknown <files>: BAD becomes GOOD in each file.
        while [ $# -gt 0 ]; do
          case "$1" in
            --*) shift ;;
            *) break ;;
          esac
        done
        [ "$1" = "prettier" ] || { echo "fake npx: only prettier is here" >&2; exit 127; }
        shift
        for f in "$@"; do
          case "$f" in
            --*) ;;
            *) sed -i 's/BAD/GOOD/g' "$f" ;;
          esac
        done
        """;

    /// <summary>The line a turn of the fake coder says it did.</summary>
    private static CoderRig.Launch Writes(IReadOnlyDictionary<string, string> edits, string session = "") => new(edits, CoderRig.Report(), Session: session);

    private static Dictionary<string, string> State(string text) => new() { [CoderRig.StateFile] = text + "\n" };

    /// <summary>One turn: what the fake writes, and the files it deletes (a command of the model in its working folder).</summary>
    private sealed record Turn(CoderRig.Launch Launch, string[]? Delete = null);

    private static string[] Argv(JsonElement step) => [.. step.GetProperty("argv").EnumerateArray().Select(item => item.GetString()!)];

    private sealed class World : IAsyncDisposable
    {
        private readonly TempDir _temp = TempDir.For("coai-adapters-");
        private readonly List<string> _jobs = [];
        private IDisposable _steering = FakeCliSteering.Unwritten;

        private World(TempGitRepo repo, string baseSha, string? nodeParent)
        {
            Repo = repo;
            Base = baseSha;
            Data = TempDir.For("coai-adapters-data-");
            Root = TempDir.For("coai-adapters-root-");
            Jobs = TempDir.For("coai-adapters-jobs-");
            // A home that holds a bind (the stand-ins for npm and npx under .nvm) must lie under /home: below /tmp the unit's own /tmp is writable, so the preflight row home-is-the-jobs would find the home writable and refuse the job.
            HomePath = nodeParent is null ? TempDir.For("coai-adapters-home-").Path : Path.Combine(nodeParent, "coai-adapters-home-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(Path.Combine(HomePath, ".claude"));
            File.WriteAllText(Path.Combine(HomePath, ".claude", ".credentials.json"), CoderBed.SignInLine + "\n");
            if (nodeParent is not null)
            {
                NodeBin = Path.Combine(HomePath, ".nvm", "versions", "node", "v0.0.0", "bin");
                Directory.CreateDirectory(NodeBin);
                foreach (var (name, text) in new[] { ("npm", FakeNpm), ("npx", FakeNpx) })
                {
                    var path = Path.Combine(NodeBin, name);
                    File.WriteAllText(path, text.Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
                    if (!OperatingSystem.IsWindows())
                    {
                        File.SetUnixFileMode(path, UnixFileMode.UserRead | UserWriteExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                    }
                }
            }

            _steering = FakeCliSteering.Write(new Dictionary<string, string> { ["FAKECLI_MODEL_MAP"] = ".fake/model-map.json", ["FAKECLI_STATE_DIR"] = CoaiMcp.Runners.Toolchain.BoundaryUnit.UnitTemp, ["FAKECLI_RECORD_DIR"] = "launches" });
        }

        private const UnixFileMode UserWriteExecute = UnixFileMode.UserWrite | UnixFileMode.UserExecute;

        internal TempGitRepo Repo { get; }

        internal string Base { get; }

        internal TempDir Data { get; }

        internal TempDir Root { get; }

        internal string HomePath { get; }

        internal TempDir Jobs { get; }

        /// <summary>The folder of the stand-ins for npm and npx, in the stand-in home's <c>.nvm</c>; empty when the world has none.</summary>
        internal string NodeBin { get; } = string.Empty;

        /// <param name="turns">What the fake coder does for each launch of <c>sonnet</c>, in order (the last repeats).</param>
        /// <param name="files">The files of the BASE commit besides the plan and the model map.</param>
        /// <param name="toolchain">The text of <c>.coai/toolchain.yaml</c> at the base; null is the E2 default and empty is no file.</param>
        /// <param name="node">Whether the checks need npm: the world then holds the stand-ins for npm and npx under a stand-in home below the folder <c>COAI_NODE_STANDIN_HOME</c> names (an existing folder under /home); the scenario is skipped without it.</param>
        /// <param name="feature">Whether the repository is on a branch named <c>feature</c> that holds a plan file.</param>
        internal static async Task<World> CreateAsync(IReadOnlyList<Turn> turns, IReadOnlyDictionary<string, string> files, string toolchain = "", bool feature = false, bool node = false)
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "the setsid road");
            Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);
            var nodeParent = Environment.GetEnvironmentVariable(NodeHomeVariable) ?? string.Empty;
            Assert.SkipWhen(node && nodeParent.Length == 0, $"set {NodeHomeVariable} to an existing folder under /home to run the detected node steps in real units (the stand-ins for npm and npx are made there)");
            var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-adapters-repo-");
            var map = JsonSerializer.Serialize(new Dictionary<string, object> { ["sonnet"] = turns.Select(turn => { var entry = CoderRig.Entry(turn.Launch); if (turn.Delete is not null) { entry["cwdDelete"] = turn.Delete; } return entry; }).ToArray() });
            var extra = new Dictionary<string, string>(files) { [".fake/model-map.json"] = map, [".fake/launches/.gitkeep"] = string.Empty };
            if (feature)
            {
                extra[PlanFile] = PlanText;
            }

            var baseSha = await CoderRig.LayFixtureAsync(repo, toolchain, extra);
            if (feature)
            {
                await repo.GitAsync("checkout", "-b", "feature");
            }

            return new World(repo, baseSha, node ? nodeParent : null);
        }

        /// <summary>A real server on this world's data folder: the coder's route is claude/sonnet, the reviewers are codex and gemini, every CLI is the fake, and the PATH names the stand-in folder of npm and npx under the stand-in home.</summary>
        internal System.Diagnostics.Process Server() => StdioServer.Start(
            Data.Path,
            logLevel: "information",
            alsoInTheEnvironment:
            [
                ("COAI_ROLE_LAUNCHER", "setsid"),
                ("COAI_ROLE_CLAUDE_PERSON_SIGN_IN", "1"),
                ("COAI_ROLES_MODELS", new JsonObject { ["coder"] = new JsonArray(new JsonObject { ["model"] = "sonnet", ["vendor"] = "claude" }) }.ToJsonString()),
                ("COAI_ROLE_CLAUDE_CLI", RoleJobWorld.FakeCli),
                ("COAI_PROVIDERS", "codex,gemini"),
                ("COAI_ROUND_WORKTREES", _temp.At("round-trees")),
                ("COAI_EXE_CODEX", RoleJobWorld.FakeCli),
                ("COAI_EXE_GEMINI", RoleJobWorld.FakeCli),
                (CoderWorktree.RootVariable, Root.Path),
                (CoderOsLayer.JobsVariable, Jobs.Path),
                ("HOME", HomePath),
                ("PATH", (NodeBin.Length > 0 ? NodeBin + Path.PathSeparator : string.Empty) + Environment.GetEnvironmentVariable("PATH")),
                ("FAKECLI_MODE", "vendor"),
                ("FAKECLI_STDOUT", Clean),
                ("FAKECLI_OUTFILE_TEXT", Clean),
                ("FAKECLI_VERSION_STDOUT", "2.1.330 (Claude Code)\n"),
                ("FAKECLI_HELP_STDOUT", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", "help-2.1.330-wsl.txt"))),
            ]);

        internal string Quoted => JsonSerializer.Serialize(Repo.Path);

        internal async Task<string> StartAsync(System.Diagnostics.Process server, int id)
        {
            var started = await StdioServer.Call(server, id, "start_role", $$"""{"role":"coder","repoPath":{{Quoted}},"taskFile":"{{CoderRig.TaskFile}}","timeoutMinutes":5}""");
            started.TryGetProperty("jobId", out var jobId).Should().BeTrue(started.ToString());
            _jobs.Add(jobId.GetString()!);

            return jobId.GetString()!;
        }

        internal static async Task<JsonElement> WaitEndAsync(System.Diagnostics.Process server, string jobId)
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

        /// <summary>The whole story of one job on a fresh server: start, wait for the end, stop the server. The status is what <c>role_status</c> said last.</summary>
        internal async Task<JsonElement> RunAsync()
        {
            var server = Server();
            try
            {
                await StdioServer.InitializeAsync(server);
                var jobId = await StartAsync(server, 2);

                return await WaitEndAsync(server, jobId);
            }
            finally
            {
                await StdioServer.StopAsync(server);
            }
        }

        internal string JobFolder(string jobId) => new RoleJobStore(Data.Path, TimeProvider.System, Serilog.Core.Logger.None).FolderOf(jobId)!.Location;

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
            foreach (var folder in new[] { Data, Root, Jobs })
            {
                folder.Dispose();
            }

            CoaiMcp.Runners.Files.GitScratch.DeleteEvenIfReadOnly(HomePath);

            _temp.Dispose();
            left.Should().BeEmpty("a coder test must stop every unit it starts");
        }
    }
}
