using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s8 t2 — the acceptance of the epic on the REAL <c>coai-mcp</c>, over real stdio, with the real detached runner, the real unit and the real gate: FakeCli is the only double, and it answers as every CLI, so nothing is paid and no vendor is called.
/// <list type="bullet">
/// <item><b>d1</b>: a scout job and a judge job end <c>succeeded</c> with their strict JSON envelopes (<see cref="D1_AScoutJobAndAJudgeJob_EndSucceeded_WithTheirStrictJsonEnvelopes"/>).</item>
/// <item><b>d2</b>: for each vendor the TABLE of this repository ships (<see cref="CoderBoundaryTable.Shipped"/>, read here, never copied) and for claude, which is always launchable, a coder job goes red, then green after one fix turn; the recorded argv resumes the session of turn 0; the prompt the fake recorded on turn 0 is that
/// vendor's own and ends with the block of the instruction step of the fixture (V17, V20); a fixture whose declared step exits non-zero ends <c>instructions-failed</c> with no launch (V21) (<see cref="D2_ACoderOfEachShippedVendor_GoesRedThenGreenAfterOneFixTurn_AndResumesTheSessionOfTurnZero_WithItsOwnPromptAndTheInstructionBlock"/>). For each vendor the table
/// refuses — and for one that no row names — <c>start_role</c> with a model of that vendor is refused and the fake records no launch (<see cref="D2_ARefusedVendor_IsRefusedAtTheStart_AndTheFakeRecordsNoLaunchOfIt"/>).</item>
/// <item><b>d3</b>: <c>review_plan</c> with <c>featureFolder</c> on an invalid fixture is refused with zero reviewer launches; on a valid one the prompt the fake recorded holds the sections in topological order; the pack of the <c>v2</c> folder of this repository for this epic is under 256 KiB.</item>
/// <item><b>d4</b>: no test calls a vendor or reads a real sign-in: every server of this class is started by ONE door, with a temp <c>HOME</c>, a temp data folder and the fake as each CLI (<see cref="D4_EveryServerOfThisClass_RunsWithATempHomeATempDataFolderAndTheFakeAsEveryCli"/>).</item>
/// </list>
/// </summary>
/// <remarks>
/// <para><b>One server for each vendor.</b> The fake answers <c>--version</c> and <c>--help</c> from one steering, so a server that is told the CLI of claude cannot also be told the CLI of agy. Each vendor therefore has its own server, its own data folder and its own stand-in home; the table decides which vendors there are.
/// A vendor the table ships and this class has no kit for is a red test that says so, never a skipped one.</para>
/// <para><b>How the fake is steered.</b> The model map is a file of the fixture repository (<c>.fake/model-map.json</c>, committed at the base, so it is in the coder's worktree), named by a relative path in the steering file beside the fake's binary; the fake finds it in the worktree through <c>--add-dir</c> too, because an agy
/// coder starts in its read-only guard folder. The reviewers' answers come from the plain <c>FAKECLI_*</c> names of the server's environment. Skipped on Windows and where there is no systemd user manager.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheRolesCompleteEpicAcceptanceTests
{
    private const string Clean = """{"findings": []}""";

    private const string Gemini = "gemini";

    // ---------- the vendors: what the table ships, and one kit for each ----------

    /// <summary>The vendors a coder can be launched on by the table of THIS repository, plus claude, which is not in the table and is always launchable. The theory reads the table at discovery: a row that turns on or off changes the cases, and no copy of it is kept here.</summary>
    public static TheoryData<string> ShippedVendors => [.. ShippedIds];

    /// <summary>The vendors the table refuses (a row with the verdict refuse or the mark off) and one vendor that no row names: a coder is never launched on any of them.</summary>
    public static TheoryData<string> RefusedVendors => [.. RefusedIds];

    private static string[] ShippedIds => [CoderBoundaryTable.Claude, .. CoderBoundaryTable.Shipped.Vendors.Where(row => row.Ships).Select(row => row.Id)];

    private static string[] RefusedIds => [.. CoderBoundaryTable.Shipped.Vendors.Where(row => !row.Ships).Select(row => row.Id), Gemini];

    /// <summary>What a shipped vendor needs of a test: a model, its stand-in sign-in, the environment of the server for its CLI, one scripted turn, and how its recorded argv names the session.</summary>
    private sealed record Kit(string Id, string Model, string Session, IReadOnlyList<(string Name, string Value)> Environment, Action<string> LaySignIn, Func<string, object> Turn, Func<string[], string> ResumedFrom);

    private static string Jwt(DateTime expires) =>
        $"{B64("{\"alg\":\"none\"}")}.{B64($"{{\"exp\":{new DateTimeOffset(expires).ToUnixTimeSeconds()}}}")}.{B64("signature-made-up")}";

    private static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Step(string script) => CoderRig.DefaultToolchain() + $"instructions:\n  argv:\n    - \"/bin/sh\"\n    - \"-c\"\n    - {ToolchainFixture.Quote(script)}\n";

    // ---------- the world: the temp folders, the fixture repositories, the one door of a server ----------

    private sealed class World : IAsyncDisposable
    {
        private readonly TempDir _temp;
        private readonly List<string> _jobs = [];
        private readonly List<TempGitRepo> _repos = [];
        private IDisposable _steering = FakeCliSteering.Unwritten;

        internal World()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "the setsid road");
            Assert.SkipUnless(SystemdUser.Works(out var why), why);
            _temp = TempDir.For("coai-roles-epic-");
            Data = TempDir.For("coai-roles-epic-data-");
            Root = TempDir.For("coai-roles-epic-root-");
            Home = TempDir.For("coai-roles-epic-home-");
            Jobs = TempDir.For("coai-roles-epic-jobs-");
            Reviews = TempDir.For("coai-roles-epic-reviews-");
            Maps = TempDir.For("coai-roles-epic-maps-");
        }

        internal TempDir Data { get; }

        internal TempDir Root { get; }

        internal TempDir Home { get; }

        internal TempDir Jobs { get; }

        /// <summary>Where every REVIEWER launch of the server records its argv and prompt (the coder's fake records inside its worktree).</summary>
        internal TempDir Reviews { get; }

        /// <summary>The model map of the read-only roles: a plain file, read by a launch that is not in a unit.</summary>
        internal TempDir Maps { get; }

        /// <summary>The environment every server of this class is started with: the one place that names HOME, the data folder and the CLIs.</summary>
        internal IReadOnlyList<(string Name, string Value)> Environment(Kit? kit, string coderList, string scoutAndJudgeMap = "") =>
        [
            ("COAI_ROLE_LAUNCHER", "setsid"),
            ("COAI_ROLES_MODELS", coderList),
            ("COAI_ROLE_CLAUDE_CLI", RoleJobWorld.FakeCli),
            ("COAI_ROLE_CODEX_CLI", RoleJobWorld.FakeCli),
            ("COAI_ROLE_AGY_CLI", RoleJobWorld.FakeCli),
            ("COAI_PROVIDERS", "codex,gemini"),
            ("COAI_ROUND_WORKTREES", _temp.At("round-trees")),
            ("COAI_EXE_CODEX", RoleJobWorld.FakeCli),
            ("COAI_EXE_GEMINI", RoleJobWorld.FakeCli),
            (CoderWorktree.RootVariable, Root.Path),
            (CoderOsLayer.JobsVariable, Jobs.Path),
            ("HOME", Home.Path),
            ("FAKECLI_MODE", "vendor"),
            ("FAKECLI_STDOUT", Clean),
            ("FAKECLI_OUTFILE_TEXT", Clean),
            ("FAKECLI_EXIT", "0"),
            ("FAKECLI_RECORD_DIR", Reviews.Path),
            .. scoutAndJudgeMap.Length > 0 ? new[] { ("FAKECLI_MODEL_MAP", scoutAndJudgeMap), ("COAI_ROLE_CLAUDE_PERSON_SIGN_IN", "1") } : [],
            .. kit?.Environment ?? [],
        ];

        internal static string CoderList(params (string Model, string Vendor)[] models) =>
            new JsonObject { ["coder"] = new JsonArray([.. models.Select(entry => (JsonNode)new JsonObject { ["model"] = entry.Model, ["vendor"] = entry.Vendor })]) }.ToJsonString();

        /// <summary>A real server on this world's data folder; every CLI is the fake.</summary>
        internal System.Diagnostics.Process Server(Kit? kit, string coderList, string scoutAndJudgeMap = "") =>
            StdioServer.Start(Data.Path, logLevel: "information", alsoInTheEnvironment: [.. Environment(kit, coderList, scoutAndJudgeMap)]);

        private static void Lay(TempGitRepo repo, Dictionary<string, string> files)
        {
            foreach (var (path, text) in files)
            {
                var file = Path.Combine(repo.Path, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, text, new UTF8Encoding(false));
            }
        }

        internal static async Task<JsonElement> StartAsync(System.Diagnostics.Process server, int id, string role, TempGitRepo repo, params (string Name, object Value)[] rest)
        {
            var arguments = new JsonObject { ["role"] = role, ["repoPath"] = repo.Path };
            foreach (var (name, value) in rest)
            {
                arguments[name] = JsonSerializer.SerializeToNode(value);
            }

            return await StdioServer.Call(server, id, "start_role", arguments.ToJsonString());
        }

        internal static async Task<JsonElement> WaitEndAsync(System.Diagnostics.Process server, string jobId, int firstId)
        {
            for (var id = firstId; id < firstId + 30; id++)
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

        internal IReadOnlyList<string[]> CoderLaunches(string jobId)
        {
            var temp = Path.Combine(Jobs.Path, jobId, "coder-temp");
            var folder = new[] { Path.Combine(temp, "claude", "tmp", "launches"), Path.Combine(temp, "codex", "vartmp", "launches"), Path.Combine(temp, "agy", "tmp", "launches") }.FirstOrDefault(Directory.Exists);

            return folder is null ? [] : RoleFailoverRig.LaunchesIn(folder);
        }

        internal static async Task<string> GitAsync(string folder, params string[] args)
        {
            var result = await new ProcessLauncher().RunAsync(new ProcessRequest("git", args, folder));

            return result.ExitCode == 0 ? result.StdOut.Trim() : $"git exited {result.ExitCode}: {result.StdErr.Trim()}";
        }

        public async ValueTask DisposeAsync()
        {
            var store = new RoleJobStore(Data.Path, TimeProvider.System, Serilog.Core.Logger.None);
            var ended = new[] { RoleJobStates.Succeeded, RoleJobStates.Failed, RoleJobStates.Cancelled, RoleJobStates.Lost };
            foreach (var job in _jobs)
            {
                if (store.Read(job) is { } record && !ended.Contains(record.State))
                {
                    store.FolderOf(job)?.RequestCancel();
                    var until = DateTime.UtcNow.AddSeconds(30);
                    while (store.Read(job) is { } waiting && !ended.Contains(waiting.State) && DateTime.UtcNow < until)
                    {
                        await Task.Delay(100);
                    }
                }
            }

            var left = new List<string>();
            foreach (var job in _jobs)
            {
                left.AddRange(await CoderRig.UnitsOfJobAsync(job, Root.Path));
            }

            foreach (var unit in left)
            {
                await new ProcessLauncher().RunAsync(new ProcessRequest("systemctl", ["--user", "stop", unit], Root.Path) { Timeout = TimeSpan.FromSeconds(20) });
            }

            _steering.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var repo in _repos)
            {
                await repo.DisposeAsync();
            }

            foreach (var folder in new[] { Data, Root, Home, Jobs, Reviews, Maps })
            {
                folder.Dispose();
            }

            _temp.Dispose();
            left.Should().BeEmpty("a coder test must stop every unit it starts");
        }
    }

    /// <summary>The prompt a recorded launch was sent: the last field of the record, and for agy the content of its one stream-json message.</summary>
    private static string PromptOf(string[] argv)
    {
        var sent = argv[^1];

        return sent.StartsWith("{\"event\":\"user\"", StringComparison.Ordinal) ? JsonDocument.Parse(sent).RootElement.GetProperty("message").GetProperty("content").GetString()! : sent;
    }
}
