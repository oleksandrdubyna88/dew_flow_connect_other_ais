using System.Text.Json;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s4 t1 — after each coder turn coai formats, commits and checks THAT commit, and writes what it saw into the envelope (<c>checks</c>, <c>green</c>). The real runner, worktree, hardened git, OS layer and check boundary; FakeCli stands
/// in for claude and its edits flip a REAL tiny build and test (<see cref="CoderRig.DefaultToolchain"/>: <c>/bin/sh -c</c> steps the fixture repository's own <c>.coai/toolchain.yaml</c> names). No model is called.
/// d1: green with the steps recorded; no toolchain file is <c>not_configured</c>, never green, a failed job. d2: the heartbeat says <c>checks</c> while a step runs, and the step runs inside the boundary. d3: format, commit, then checks of that exact
/// commit; a worktree or a HEAD that moved through the checks is never green.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderChecksTests
{
    private static JsonElement Checks(JsonElement envelope) => envelope.GetProperty("checks");

    private static string[] StepsOf(JsonElement envelope) =>
        [.. Checks(envelope).EnumerateArray().Select(step => $"{step.GetProperty("step").GetString()}:{step.GetProperty("exitCode").GetInt32()}")];

    private static CoderRig.Launch Writes(string text, string file = CoderRig.StateFile) =>
        new(new Dictionary<string, string> { [file] = text + "\n" }, CoderRig.Report());

    // ---------- d1: the envelope's checks and green ----------

    [Fact]
    public async Task D1_ATurnWhoseWorkBuildsAndPasses_IsGreen_WithEveryStepRecorded()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", Writes(CoderRig.Green));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var envelope = rig.Envelope(job);
        envelope.GetProperty("green").GetBoolean().Should().BeTrue();
        envelope.GetProperty("checksState").GetString().Should().Be("green");
        StepsOf(envelope).Should().Equal("build:0", "test:0");
        foreach (var step in Checks(envelope).EnumerateArray())
        {
            step.GetProperty("argv").EnumerateArray().Select(arg => arg.GetString()).Should().StartWith(["/bin/sh", "-c"], "the argv as it was started, no shell added by coai");
            step.GetProperty("durationMs").GetInt64().Should().BeGreaterThanOrEqualTo(0);
            step.GetProperty("logRef").GetString().Should().NotBeNullOrEmpty();
        }

        var logs = Checks(envelope).EnumerateArray().Select(step => File.ReadAllText(Path.Combine(rig.World.Store.FolderOf(job.JobId)!.Location, step.GetProperty("logRef").GetString()!))).ToArray();
        logs[0].Should().Contain("built");
        logs[1].Should().Contain("tested");
        envelope.GetProperty("fixTurns").GetInt32().Should().Be(0);

        // The record of each check unit, beside its log, as the coder's own are kept.
        var round = Path.Combine(rig.World.Store.FolderOf(job.JobId)!.Location, "checks", "round-0");
        var records = new[] { "s1", "s2" }.Select(part => JsonDocument.Parse(File.ReadAllText(Path.Combine(round, $"unit-{part}.json"))).RootElement).ToArray();
        records.Select(record => record.GetProperty("unit").GetString()).Should().Equal($"coai-check-{job.JobId}-s1", $"coai-check-{job.JobId}-s2");
        records.Select(record => record.GetProperty("step").GetString()!.Split(' ')[^1]).Should().Equal("build", "test");
        records.Should().OnlyContain(record => record.GetProperty("started").GetBoolean() && record.GetProperty("boundary").GetString() == "systemd-run-user-unit");
        foreach (var record in records)
        {
            var properties = record.GetProperty("properties").EnumerateArray().Select(property => property.GetProperty("name").GetString() + "=" + property.GetProperty("value").GetString()).ToList();
            properties.Should().Contain(property => property.StartsWith("TemporaryFileSystem=", StringComparison.Ordinal), "the cover over the job folders is in the record");
            properties.Should().Contain(property => property.StartsWith("InaccessiblePaths=-", StringComparison.Ordinal) && property.Contains("keys", StringComparison.Ordinal), "the key folder is hidden from the check unit");
            record.GetProperty("preflight").EnumerateArray().Where(row => row.GetProperty("item").GetString() is "coder-folder-hidden" or "keys-folder-hidden" or "sign-in-not-in-unit").Select(row => row.GetProperty("held").GetBoolean()).Should().Equal(true, true, true);
        }

        records[1].GetProperty("network").GetString().Should().Be("none", "the test step has a private network");
    }

    [Fact]
    public async Task D1_AGreenThatTheCoderDidNotEarn_IsNotInTheReport_TheChecksDecide()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Red + "\n" }, CoderRig.Report(met: true)));
        rig.Rig.Setting("COAI_FIX_ROUNDS", "0");
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "not-green"), "every dod item said met: true, and the test step failed");
        var envelope = rig.Envelope(job);
        envelope.GetProperty("green").GetBoolean().Should().BeFalse();
        envelope.GetProperty("report").GetProperty("dod")[0].GetProperty("met").GetBoolean().Should().BeTrue("the claim stays what it is: a claim");
        StepsOf(envelope).Should().Equal("build:0", "test:1");
    }

    [Fact]
    public async Task D1_AToolchainFileThatIsWrong_IsRefused_NeverGreen_AndNothingIsRun()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: "version: 1\nprojects: not-a-list\n");
        rig.Says("sonnet", Writes(CoderRig.Green));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "toolchain-refused"));
        var envelope = rig.Envelope(job);
        envelope.TryGetProperty("green", out _).Should().BeFalse("the file at the base is refused before any model is launched (E3 s7 t3, security verify M2): there is no round of checks to be green");
        rig.Launches(job).Should().BeEmpty("a file the reader refuses may hide an instruction step, so no model is launched on it");
    }

    [Fact]
    public async Task D3_ACheckThatChangesATrackedFile_IsNeverGreen_EvenWhenEveryStepExitsZero()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: CoderRig.DefaultToolchain(testTail: "; echo extra >> src/thing.cs"));
        rig.Says("sonnet", Writes(CoderRig.Green));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "checks-changed-tree"));
        ended.Reason.Should().Contain(CoderRig.StateFile, "the sentence names what the checks changed");
        var envelope = rig.Envelope(job);
        envelope.GetProperty("green").GetBoolean().Should().BeFalse();
        StepsOf(envelope).Should().Equal("build:0", "test:0");
        envelope.GetProperty("headSha").GetString().Should().Be(await rig.GitAsync(rig.Repo, "rev-parse", $"refs/heads/coder/{job.JobId}"), "the commit stays; the changed file is left as it is, uncommitted");
    }

    [Fact]
    public async Task D3_AToolchainTheCoderEdited_IsTheOneThatRuns_AndTheEnvelopeSaysTheTestCommandChanged()
    {
        await using var rig = await CoderRig.CreateAsync();
        var skipEverything = ToolchainFixture.Shell("exit 0", "exit 0");
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Red + "\n", [".coai/toolchain.yaml"] = skipEverything }, CoderRig.Report()));
        rig.Rig.Setting("COAI_FIX_ROUNDS", "0");
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, "since the owner's decision of 2026-11-26 the head's own toolchain file is the file that runs: its test command passes, and that is the accepted risk — the envelope says so: " + ended.Reason);
        var envelope = rig.Envelope(job);
        envelope.GetProperty("green").GetBoolean().Should().BeTrue();
        envelope.GetProperty("definitionsChanged").GetBoolean().Should().BeTrue();
        envelope.GetProperty("definitionSummary").GetString().Should().Contain("the toolchain file was changed").And.Contain("the base's tests may have been changed");
        envelope.GetProperty("toolchain").GetProperty("changedTestCommands").EnumerateArray().Select(line => line.GetString()).Should().Contain("the worktree changed the test command of app");
        envelope.GetProperty("checksNote").GetString().Should().Contain("ran the head's file");
        StepsOf(envelope).Should().Equal("build:0", "test:0");
    }
}
