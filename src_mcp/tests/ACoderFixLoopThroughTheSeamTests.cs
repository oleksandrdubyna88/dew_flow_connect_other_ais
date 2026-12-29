using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s7 t2 — the fix loop, the repair turn and the failover go through the vendor seam, proved with a TEST vendor in an injected table (<see cref="SeamVendor"/>): a vendor that has its own prompt, its own check of the stream and its own words in the fix prompt, and
/// whose CLI is FakeCli. d1: red, then green after two fix turns in the session of turn 0, and one repair turn. d2: a lost session is a crash and the next model starts from the last coai commit. d3: the check of the turn's own stream runs after every turn, before the commit.
/// d4: nothing here names a real vendor. d5: the prompts, byte for byte for claude, and the vendor's own for another. d6: the one block coai writes after the turn-0 prompt.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderFixLoopThroughTheSeamTests
{
    private const string Session = "11111111-1111-1111-1111-111111111111";
    private const string Other = "22222222-2222-2222-2222-222222222222";
    private const string Bad = "PLANTED-BAD-ITEM";

    /// <summary>The test vendor's id: a name the route and the model lists know, so the route is an ordinary one. It is the table in the test that makes it ship.</summary>
    private const string VendorId = "codex";

    private static readonly string[] Two = ["codex/terra", "codex/astra"];

    private static CoderVendorSet Set() => CoderVendorSet.Of(CoderBoundaryTable.Parse("""
        { "version": 1, "judgement": "j.md", "shared": [],
          "vendors": [ { "id": "codex", "verdict": "ship", "results": "r.md",
            "launchable": true, "measured": [ { "release": "1.0.0", "resultsHeading": "H", "judgementHeading": "J", "programs": [ { "file": "x", "sha256": "0000000000000000000000000000000000000000000000000000000000000000" } ] } ],
            "properties": [], "pending": [] } ] }
        """), new SeamVendor());

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    private static CoderRig.Launch Writes(string text, string session = Session, string answer = "") =>
        new(new Dictionary<string, string> { [CoderRig.StateFile] = text + "\n" }, answer.Length > 0 ? answer : CoderRig.Report(), Session: session);

    private static async Task<CoderRig> RigAsync(string? toolchain = null)
    {
        var rig = await CoderRig.CreateAsync(toolchain: toolchain);
        rig.Vendors = Set();
        rig.Rig.Setting("COAI_ROLE_CODEX_CLI", RoleJobWorld.FakeCli);

        return rig;
    }

    // ---------- d3: the check of the turn's own stream ----------

    [Fact]
    public async Task D3_ABadItemOnTurnZero_EndsTheJobCoderBoundary_AndNothingOfThatTurnIsCommitted()
    {
        await using var rig = await RigAsync();
        rig.Says("gpt-6.1-terra", Writes(CoderRig.Green, Session, CoderRig.Report(notes: Bad)));
        var job = rig.NewJob(route: ["codex/terra"]);

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, RoleStopWords.CoderBoundary), ended.Reason);
        (await rig.GitAsync(rig.Repo, "rev-list", "--count", $"{rig.Base}..coder/{job.JobId}")).Should().Be("0", "the worktree holds no commit of the turn the check refused");
        rig.Launches(job).Should().ContainSingle("a stop of the boundary never fails over");
    }

    [Fact]
    public async Task D3_ABadItemOnAFixTurn_EndsTheJobCoderBoundary_BeforeThatTurnIsCommitted()
    {
        await using var rig = await RigAsync();
        rig.Says("gpt-6.1-terra", Writes(CoderRig.Red + " a"), Writes(CoderRig.Green, Session, CoderRig.Report(notes: Bad)));
        var job = rig.NewJob(route: ["codex/terra"]);

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, RoleStopWords.CoderBoundary), ended.Reason);
        (await rig.GitAsync(rig.Repo, "rev-list", "--count", $"{rig.Base}..coder/{job.JobId}")).Should().Be("1", "turn 0's commit only: the fix turn's work was not committed");
    }

    // ---------- d5: the prompts ----------

    private static CoderPromptInputs Inputs() => new("plan/epoch-1/e1-core/stories/s1-first/tasks/t1-a/task.yaml", "t1-a", "Write the thing", "code", ["src/thing.cs"], [new WorkDod("d1", "the thing works"), new WorkDod("d2", "the thing is tested")]);

    private static readonly DigestItem[] Digest = [new("test", "src/thing.cs", 3, "T1", "the state is red")];

    private static string Recorded(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "coder-prompts", name));

    // ---------- d6: the block ----------

    private static string Step(string script) => CoderRig.DefaultToolchain() + $"instructions:\n  argv:\n    - \"/bin/sh\"\n    - \"-c\"\n    - {ToolchainFixture.Quote(script)}\n";

    /// <summary>A vendor that stands in for a real one: claude's argv and unit, its own prompt id, its own words in the fix prompt, a block-aware prompt and a check of its stream — a planted item is a boundary fault, a session that is not the handle's or a lost one is a crash.</summary>
    private sealed class SeamVendor : ICoderVendor
    {
        public string Id => VendorId;

        public string PromptId => "coder-seamprobe";

        public string PromptResource => CoderVendors.Claude.PromptResource;

        public CoderSignInRecipe SignIn => CoderVendors.Claude.SignIn;

        public IConsultantRuntime Runtime => new ClaudeConsultant(new ClaudeRuntime(), VendorId);

        public string FixClause => "you run no command of your own; coai ran them";

        public bool PointsAtInstructionBlock => true;

        public CoderTurnVerdict CheckTurn(ProcessResult process, string expectedSession)
        {
            if (process.StdOut.Contains(Bad, StringComparison.Ordinal))
            {
                return new CoderTurnVerdict.Boundary("the stream of the turn holds an item outside the measured list");
            }

            if (process.StdErr.Contains("no rollout found", StringComparison.Ordinal))
            {
                return new CoderTurnVerdict.Crash("the session of the job was lost: no rollout found");
            }

            var said = Runtime.ReadHandle(process);

            return expectedSession.Length > 0 && said.Length > 0 && said != expectedSession
                ? new CoderTurnVerdict.Crash($"the session of the turn is not the handle's")
                : new CoderTurnVerdict.Fine();
        }

        public Task<CoderCapability> ProbeAsync(IProcessLauncher launcher, string executable, string workingDirectory, CancellationToken ct) => CoderVendors.Claude.ProbeAsync(launcher, executable, workingDirectory, ct);

        public IReadOnlyList<string> FreshArgv(string model, string worktree) => CoderVendors.Claude.FreshArgv(model, worktree);

        public IReadOnlyList<string> ResumedArgv(string model, string worktree, string sessionId) => CoderVendors.Claude.ResumedArgv(model, worktree, sessionId);

        public IReadOnlyList<string> UnitProperties(CoaiMcp.Runners.Toolchain.BoundaryHost host, CoaiMcp.Runners.Toolchain.BoundaryJob job, CoaiMcp.Runners.Toolchain.CoderProgram program, TimeSpan runtimeMax) => CoaiMcp.Runners.Toolchain.CoderUnit.Properties(host, job, program, runtimeMax, VendorId);

        public string WorkingDirectory(CoaiMcp.Runners.Toolchain.BoundaryJob job) => CoderVendors.Claude.WorkingDirectory(job);

        public IReadOnlyList<KeyValuePair<string, string>> Environment(CoaiMcp.Runners.Toolchain.BoundaryHost host, CoaiMcp.Runners.Toolchain.BoundaryJob job) => CoaiMcp.Runners.Toolchain.CoderUnit.Environment(host, job, VendorId);

        public CoderHomeLayout Home(CoaiMcp.Runners.Toolchain.BoundaryJob job) => new(job.CoderHomeOf(VendorId), job.CoderSignInFileOf(VendorId), job.CoderFoldersOf(VendorId));

        public CoaiMcp.Runners.Toolchain.CoderProgram Program(string executable, string path, CoaiMcp.Runners.Toolchain.BoundaryJob job) => CoderVendors.Claude.Program(executable, path, job);
    }
}
