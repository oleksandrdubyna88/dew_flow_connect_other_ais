using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s6 t4 — the hardened fix loop with FakeCli, for claude and, through the vendor seam of E3 with an injected table, for every vendor the table ships (two TEST vendors stand in for codex and agy: a real one is never started). d1: on a fixture repository with real units — always red with a
/// NEW failure each turn gives exactly <c>COAI_FIX_ROUNDS</c> fix turns and not-green; the same failure gives <c>no-progress</c> after 2; a turn that writes nothing gives one repeat and no new round of checks; a test outside the job's files that fails once gives green with <c>flaky</c> and ONE notice; a file the fake wrote badly
/// formatted gives one format commit. d2: the recorded argv of a fix turn is the vendor's resume form with the session of turn 0, and a vendor the table refuses has zero launches. d3: nothing starts a real model; each run has a temporary data folder and a stand-in for the home, and the stand-in has the same bytes after the run.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheHardenedFixLoopTests
{
    private const string Session = "11111111-1111-1111-1111-111111111111";

    private const string Argon = "gemini-4-argon-medium";

    private const string Ignore = ".flaky/\nnode_modules/\n";

    /// <summary>The vendors the scenarios run as: claude (the product's own table) and each vendor a test table ships.</summary>
    public enum Kind
    {
        Claude,
        Codex,
        Agy,
    }

    public static TheoryData<Kind> Kinds => new() { Kind.Claude, Kind.Codex, Kind.Agy };

    // ---------- the table and the vendors ----------

    private const string OneMeasure = "\"measured\": [ { \"release\": \"1.0.0\", \"resultsHeading\": \"H\", \"judgementHeading\": \"J\", \"programs\": [ { \"file\": \"x\", \"sha256\": \"0000000000000000000000000000000000000000000000000000000000000000\" } ] } ]";

    private static string Row(string id, bool ships) =>
        $$"""{ "id": "{{id}}", "verdict": "{{(ships ? "ship" : "refuse")}}", "launchable": {{(ships ? "true" : "false")}}, "results": "r.md", {{(ships ? OneMeasure : "\"measured\": []")}}, "properties": [], "pending": [] }""";

    private static CoderVendorSet Table(bool codex, bool agy) =>
        CoderVendorSet.Of(CoderBoundaryTable.Parse($$"""{ "version": 1, "judgement": "j.md", "shared": [], "vendors": [ {{Row("codex", codex)}}, {{Row("agy", agy)}} ] }"""), new SeamVendor("codex"), new SeamVendor("agy"));

    /// <summary>The name a model is LAUNCHED with, and the route entry that asks for it.</summary>
    private static (string Model, string Route) Road(Kind kind) => kind switch
    {
        Kind.Codex => ("gpt-6.1-terra", "codex/terra"),
        Kind.Agy => (Argon, $"agy/{Argon}"),
        _ => ("sonnet", "claude/sonnet"),
    };

    private static async Task<CoderRig> RigAsync(string? toolchain = null, IReadOnlyDictionary<string, string>? extra = null)
    {
        var rig = await CoderRig.CreateAsync(toolchain: toolchain, extra: extra);
        rig.Vendors = Table(codex: true, agy: true);
        rig.Rig.Setting("COAI_ROLE_CODEX_CLI", RoleJobWorld.FakeCli).Setting("COAI_ROLE_AGY_CLI", RoleJobWorld.FakeCli);
        return rig;
    }

    private static CoderRig.Launch Writes(IReadOnlyDictionary<string, string>? edits) => new(edits, CoderRig.Report(), Session: Session);

    private static Dictionary<string, string> State(string text) => new() { [CoderRig.StateFile] = text + "\n" };

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    /// <summary>A test step whose failure says what <c>src/thing.cs</c> holds: a new text is a new failure.</summary>
    private static string ChangingFailure() =>
        ToolchainFixture.Shell("echo built", "if grep -rq 'state: red' src 2>/dev/null; then echo \"FAILED thing: $(head -n 1 src/thing.cs)\"; exit 1; fi; echo tested");

    // ---------- d3: the real home is never touched ----------

    private static string BytesOf(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return "absent";
        }

        var text = new StringBuilder();
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            text.Append(Path.GetRelativePath(folder, file)).Append(' ').Append(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)))).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>Runs one job and checks what every scenario promises: it ran on temporary folders, started no real model and left the stand-in for the home as it found it.</summary>
    private static async Task<(RoleJobRecord Ended, string[][] Launches)> RunAsync(CoderRig rig, RoleJobRecord job)
    {
        var home = rig.Host.RealHome;
        var before = BytesOf(home);
        before.Should().NotBe("absent", "CONTROL: the stand-in for the home has its sign-in line");
        using var probe = TempDir.For("coai-hardened-probe-");
        var temp = Path.GetFullPath(Path.GetDirectoryName(probe.Path)!);
        Path.GetFullPath(home).Should().StartWith(temp, "the home of a scenario is a temporary folder");
        Path.GetFullPath(rig.World.DataDir).Should().StartWith(temp, "the data folder of a scenario is a temporary folder");

        var (_, ended) = await rig.RunAsync(job);

        BytesOf(home).Should().Be(before, "the stand-in for the real home has the same bytes after the run");
        var launches = rig.Launches(job);

        return (ended, [.. launches]);
    }

    // ---------- the test vendor ----------

    /// <summary>A vendor that stands in for a real one: claude's argv, resume form and unit, its own id and prompt id, and a check of the stream that asks for the session of the handle.</summary>
    private sealed class SeamVendor(string id) : ICoderVendor
    {
        public string Id => id;

        public string PromptId => $"coder-hardened-{id}";

        public string PromptResource => CoderVendors.Claude.PromptResource;

        public CoderSignInRecipe SignIn => CoderVendors.Claude.SignIn;

        public IConsultantRuntime Runtime => new ClaudeConsultant(new ClaudeRuntime(), id);

        public string FixClause => "you run no command of your own; coai ran them";

        public bool PointsAtInstructionBlock => true;

        public CoderTurnVerdict CheckTurn(ProcessResult process, string expectedSession)
        {
            var said = Runtime.ReadHandle(process);

            return expectedSession.Length > 0 && said.Length > 0 && said != expectedSession
                ? new CoderTurnVerdict.Crash("the session of the turn is not the handle's")
                : new CoderTurnVerdict.Fine();
        }

        public Task<CoderCapability> ProbeAsync(IProcessLauncher launcher, string executable, string workingDirectory, CancellationToken ct) => CoderVendors.Claude.ProbeAsync(launcher, executable, workingDirectory, ct);

        public IReadOnlyList<string> FreshArgv(string model, string worktree) => CoderVendors.Claude.FreshArgv(model, worktree);

        public IReadOnlyList<string> ResumedArgv(string model, string worktree, string sessionId) => CoderVendors.Claude.ResumedArgv(model, worktree, sessionId);

        public IReadOnlyList<string> UnitProperties(CoaiMcp.Runners.Toolchain.BoundaryHost host, CoaiMcp.Runners.Toolchain.BoundaryJob job, CoaiMcp.Runners.Toolchain.CoderProgram program, TimeSpan runtimeMax) => CoaiMcp.Runners.Toolchain.CoderUnit.Properties(host, job, program, runtimeMax, id);

        public string WorkingDirectory(CoaiMcp.Runners.Toolchain.BoundaryJob job) => CoderVendors.Claude.WorkingDirectory(job);

        public IReadOnlyList<KeyValuePair<string, string>> Environment(CoaiMcp.Runners.Toolchain.BoundaryHost host, CoaiMcp.Runners.Toolchain.BoundaryJob job) => CoaiMcp.Runners.Toolchain.CoderUnit.Environment(host, job, id);

        public CoderHomeLayout Home(CoaiMcp.Runners.Toolchain.BoundaryJob job) => new(job.CoderHomeOf(id), job.CoderSignInFileOf(id), job.CoderFoldersOf(id));

        public CoaiMcp.Runners.Toolchain.CoderProgram Program(string executable, string path, CoaiMcp.Runners.Toolchain.BoundaryJob job) => CoderVendors.Claude.Program(executable, path, job);
    }
}
