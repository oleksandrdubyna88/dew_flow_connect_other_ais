using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s2 t2 — the judge run (spec A, scenarios S8, S9, S12). The real runner, launcher, classifier, tree check and evidence check; FakeCli says the judge's answer. A judge job ends <c>succeeded</c> with a verdict, a summary,
/// findings whose evidence is checked as the scout's is, and a decision when the brief asked to choose (d1); each rule of S8 goes back as a repair turn, 2 at most, then <c>output-invalid</c> (d1); the route is the <c>important</c>
/// list and a named model outside it is refused before any folder, naming <c>COAI_ROLES_MODELS</c> (d2); and the judge writes no file (d3).
/// </summary>
[Collection("fakecli-env")]
public sealed class AJudgeRunTests
{
    private static readonly string[] Route = ["claude/fable", "codex/astra"];

    private static async Task<RoleFailoverRig> RigAsync()
    {
        var rig = await RoleFailoverRig.CreateAsync();
        ReadOnlyScenario.Lay(rig.Repo);
        await rig.Git.CommitAsync("the files");

        return rig;
    }

    private static object Says(JsonObject answer) => FakeRoleAnswers.ClaudeSays(answer.ToJsonString());

    private static Task<(int Exit, RoleJobRecord Job)> RunAsync(RoleFailoverRig rig, string taskFile = "") =>
        rig.RunAsync(rig.NewBriefJob(RoleDescriptors.Judge, Route, "Is the router plan sound?", taskFile), [JudgeScenario.JudgeDescriptor()]);

    private static JsonElement Result(RoleFailoverRig rig, RoleJobRecord job) => JsonDocument.Parse(rig.World.Store.FolderOf(job.JobId)!.ReadResult()).RootElement.Clone();

    private static string LastPrompt(RoleFailoverRig rig, int launch) => rig.Launches()[launch][^1];

    private static JsonObject Finding(JsonObject answer, int index = 0) => answer["findings"]![index]!.AsObject();

    // ---------- d1: valid, the envelope ----------

    [Fact]
    public async Task D1_AValidJudge_Succeeds_WithVerdict_Summary_Findings_CheckedEvidence_AndTheDecision()
    {
        await using var rig = await RigAsync();
        rig.Says("fable", Says(JudgeScenario.Judge()));
        var before = BaScenario.Tree(rig.Repo);

        var (exit, job) = await RunAsync(rig, ReadOnlyScenario.Router);

        exit.Should().Be(RoleRunner.Done);
        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        rig.Models().Should().Equal("fable");
        var argv = rig.Launches().Should().ContainSingle().Subject;
        argv.Should().Contain("--permission-mode").And.Contain("plan").And.NotContain("acceptEdits").And.NotContain("--restricted");
        argv[Array.IndexOf(argv, "--tools") + 1].Should().Be("Read,Glob,Grep", "the judge reads and searches: no shell, no write tool");
        LastPrompt(rig, 0).Should().Contain("Is the router plan sound?").And.Contain($"`{ReadOnlyScenario.Router}`").And.Contain("You write NO file");
        var result = Result(rig, job);
        result.GetProperty("status").GetString().Should().Be("ok");
        result.GetProperty("verdict").GetString().Should().Be("revise");
        result.GetProperty("summary").GetString().Should().Contain("one rule is missing");
        var findings = result.GetProperty("findings").EnumerateArray().ToList();
        findings.Select(finding => (finding.GetProperty("id").GetString(), finding.GetProperty("severity").GetString())).Should().Equal(("f1", "major"), ("f2", "nit"));
        findings[0].GetProperty("evidence")[0].GetProperty("verified").GetBoolean().Should().BeTrue();
        findings[0].GetProperty("evidence")[0].GetProperty("why").GetString().Should().Contain("holds the text");
        findings[0].GetProperty("fix").GetString().Should().Be("check the role");
        findings[1].GetProperty("evidence").GetArrayLength().Should().Be(0);
        result.GetProperty("decision").GetProperty("chosen").GetString().Should().Be("keep one router");
        result.GetProperty("decision").GetProperty("rejected")[0].GetProperty("option").GetString().Should().Be("two routers");
        var counts = result.GetProperty("counts");
        (counts.GetProperty("findings").GetInt32(), counts.GetProperty("evidence").GetInt32(), counts.GetProperty("verified").GetInt32()).Should().Be((2, 1, 1));
        result.GetProperty("repairTurns").GetInt32().Should().Be(0);
        result.GetProperty("commit").GetString().Should().HaveLength(40);
        BaScenario.Tree(rig.Repo).Should().BeEquivalentTo(before, "the judge writes no file");
    }

    // ---------- d2 / S9: the route ----------

    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static RoleJobService ServiceFor(RoleJobWorld world, Dictionary<string, string?>? settings = null)
    {
        var values = settings ?? [];
        values.TryAdd("COAI_ROLE_LAUNCHER", "setsid");

        return new RoleJobService(world.DataDir, name => values.GetValueOrDefault(name), world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
        };
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static Task<string> Start(RoleJobService service, string repo, string? model = null, string? taskFile = null) =>
        service.StartAsync("judge", repo, taskFile, "Is the plan sound?", model, null, null, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("haiku")]
    [InlineData("sonnet")]
    [InlineData("opus")]
    [InlineData("claude-haiku-4-5-20251001")]
    [InlineData("mystery-9")]
    public async Task S9_ANamedModelOutsideTheImportantList_IsRefusedBeforeAnyFolder_NamingTheSetting(string named)
    {
        using var world = new RoleJobWorld();
        using var repo = TempDir.For("coai-judge-repo-");

        var answer = Parse(await Start(ServiceFor(world), repo, named));

        answer.GetProperty("error").GetString().Should().Contain(named).And.Contain("COAI_ROLES_MODELS");
        world.Store.JobIds().Should().BeEmpty();
        Directory.Exists(world.Store.JobsRoot).Should().BeFalse("no folder, no runner");
    }
}
