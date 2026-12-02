using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A role job that names the claude alias <c>haiku</c> never launches the CLI with it, on any road a role job has, and what the CLI says answered is kept (epoch 3 E3, the port of PR #1065).
/// </summary>
/// <remarks>
/// <para><b>Measured 2026-11-27</b> (research/RESULTS_haiku_alias_in_plan_mode.md; the v2 paid proof s8 t3): claude CLI 2.1.332 in <c>--permission-mode plan</c> runs Sonnet for <c>--model haiku</c> and bills it; a full id is not
/// mapped. The scout, the judge, the BA and the consultants are plan-mode launches. The coder is an <c>acceptEdits</c> launch, where the alias was not measured to be mapped: it is sent as the full id all the same, for ONE rule —
/// the one place that builds a claude <c>--model</c> is <c>ClaudeModels</c>.</para>
/// <para>The second half is what ANSWERED: the CLI's own <c>modelUsage</c> keys are kept as <c>answeredModel</c> in the attempt record (<c>job.json</c>) and on the usage ledger line, and a family that is not the asked one is a
/// <c>model-mismatch</c> warning in the result envelope — the check for the next alias the CLI maps behind our back.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class AClaudeRoleJobNeverRunsTheHaikuAliasTests
{
    private const string FullHaiku = "claude-haiku-5-5";

    private static readonly string[] HaikuRoute = ["claude/haiku"];

    private static async Task<RoleFailoverRig> RigAsync()
    {
        var rig = await RoleFailoverRig.CreateAsync();
        ReadOnlyScenario.Lay(rig.Repo);
        await rig.Git.CommitAsync("the files");

        return rig;
    }

    /// <summary>Claude's recorded success envelope with <c>result</c> set and <c>modelUsage</c> naming the models that "answered".</summary>
    private static object ClaudeAnsweredBy(string result, params string[] answered)
    {
        var envelope = JsonNode.Parse(RoleStopFixtures.Load("claude-unknown-model-name-runs-on-the-default").StdOut)!.AsObject();
        envelope["result"] = result;
        var usage = new JsonObject();
        foreach (var id in answered)
        {
            usage[id] = new JsonObject { ["inputTokens"] = 10, ["outputTokens"] = 5, ["costUSD"] = 0.01 };
        }

        envelope["modelUsage"] = usage;

        return new { stdout = envelope.ToJsonString(), exit = 0 };
    }

    /// <summary>The roles that read through a plan-mode launch, each with the answer it accepts and the run of it.</summary>
    public sealed record Road(string Name)
    {
        public override string ToString() => Name;

        internal string Valid => Name switch
        {
            "scout" => ReadOnlyScenario.Scout().ToJsonString(),
            "judge" => JudgeScenario.Judge().ToJsonString(),
            _ => FakeRoleAnswers.Ok,
        };

        internal Task<(int Exit, RoleJobRecord Job)> RunAsync(RoleFailoverRig rig) => Name switch
        {
            "scout" => rig.RunAsync(rig.NewBriefJob(RoleDescriptors.Scout, HaikuRoute, ReadOnlyScenario.Brief), [ReadOnlyScenario.ScoutDescriptor()]),
            "judge" => rig.RunAsync(rig.NewBriefJob(RoleDescriptors.Judge, HaikuRoute, ReadOnlyScenario.Brief), [JudgeScenario.JudgeDescriptor()]),
            _ => rig.RunAsync(rig.NewJob(HaikuRoute)),
        };
    }

    public static TheoryData<Road> Roads => [.. new[] { new Road("scout"), new Road("judge"), new Road("failover (the BA's road)") }];

    private static string ModelOf(string[] argv) => argv[Array.IndexOf(argv, "--model") + 1];

    // ---------- what is sent ----------

    [Theory]
    [MemberData(nameof(Roads))]
    public async Task ARoleJobOnTheAliasHaiku_NeverHoldsPlanModeAndTheBareAlias_AndSendsTheFullId(Road road)
    {
        await using var rig = await RigAsync();
        rig.Says("*", ClaudeAnsweredBy(road.Valid, FullHaiku));

        var (_, job) = await road.RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        var argv = rig.Launches().Should().ContainSingle().Subject;
        argv.Should().Contain("--permission-mode").And.Contain("plan", "this road is a plan-mode launch, which is why the alias matters");
        argv.Should().NotContain("haiku", "the CLI runs Sonnet for the bare alias in plan mode");
        ModelOf(argv).Should().Be(FullHaiku);
    }

    [Theory]
    [InlineData("haiku")]
    [InlineData("Haiku")]
    [InlineData(" haiku ")]
    public void TheClaudeCoder_NeverSendsTheBareAlias_FreshOrResumed(string model)
    {
        var worktree = Path.GetFullPath("coder-worktree");

        foreach (var argv in (IReadOnlyList<string>[])[CoderVendors.Claude.FreshArgv(model, worktree), CoderVendors.Claude.ResumedArgv(model, worktree, "9f2c6d1e-0000-4000-8000-000000000001")])
        {
            argv.Should().NotContain(model).And.NotContain("haiku");
            ModelOf([.. argv]).Should().Be(FullHaiku);
        }
    }

    [Theory]
    [InlineData("sonnet")]
    [InlineData("opus")]
    [InlineData("fable")]
    [InlineData("opusplan")]
    [InlineData("claude-sonnet-5-5")]
    public void TheClaudeCoder_SendsAnyOtherModelAsWritten(string model) =>
        ModelOf([.. CoderVendors.Claude.FreshArgv(model, Path.GetFullPath("coder-worktree"))]).Should().Be(model);

    [Fact]
    public void TheClaudeCoder_WithNoModel_SendsNoModelFlag() =>
        CoderVendors.Claude.FreshArgv(string.Empty, Path.GetFullPath("coder-worktree")).Should().NotContain("--model");

    [Fact]
    public void TheConsultantThatBuildsTheCodersLaunch_SendsTheFullId()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a systemd unit is given Linux paths: a Windows path (a drive colon, a backslash) cannot be one, and /w/... is not absolute there");
        // The worktree of a coder job is named for the job; the launch refuses any other folder.
        var worktree = "/w/coai-coder-job-a";
        var coder = new LaunchConfinement.Coder("job-a", worktree);
        var launch = new ConsultantLaunch(Path.GetFullPath("main"), "make the change", string.Empty, Path.GetFullPath("answers"), new ReviewerSettings("claude") { Model = "haiku", ClaudeCli = ClaudeCapability.WithRestricted }) { Confinement = coder };

        var argv = new ClaudeConsultant(new ClaudeRuntime()).Build(launch).Request.Arguments;

        argv.Should().NotContain("haiku");
        ModelOf([.. argv]).Should().Be(FullHaiku);
        argv.Should().Equal(CoderVendors.Claude.FreshArgv("haiku", worktree), "the coder's argv is the seam's, and the seam sends the full id");
    }

    // ---------- what answered ----------

    private static string JobJson(RoleFailoverRig rig, RoleJobRecord job) => File.ReadAllText(Path.Combine(rig.World.Store.FolderOf(job.JobId)!.Location, "job.json"));

    private static JsonElement Result(RoleFailoverRig rig, RoleJobRecord job) => JsonDocument.Parse(rig.World.Store.FolderOf(job.JobId)!.ReadResult()).RootElement.Clone();

    [Fact]
    public async Task TheModelsTheCliSaysAnswered_AreKeptInTheAttemptRecord_AndOnTheLedgerLine()
    {
        await using var rig = await RigAsync();
        rig.Says("*", ClaudeAnsweredBy(ReadOnlyScenario.Scout().ToJsonString(), FullHaiku));

        var (_, job) = await new Road("scout").RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        using var record = JsonDocument.Parse(JobJson(rig, job));
        record.RootElement.GetProperty("attempts")[0].GetProperty("answeredModel").GetString().Should().Be(FullHaiku);
        rig.LedgerLines().Should().ContainSingle().Which.GetProperty("answeredModel").GetString().Should().Be(FullHaiku);
        Result(rig, job).TryGetProperty("warnings", out _).Should().BeFalse("the asked family answered");
    }

    [Fact]
    public async Task SeveralAnsweringModels_AreKeptTogether_InTheOrderTheCliNamedThem()
    {
        await using var rig = await RigAsync();
        rig.Says("*", ClaudeAnsweredBy(ReadOnlyScenario.Scout().ToJsonString(), FullHaiku, "claude-sonnet-5-5"));

        var (_, job) = await new Road("scout").RunAsync(rig);

        rig.LedgerLines().Should().ContainSingle().Which.GetProperty("answeredModel").GetString().Should().Be($"{FullHaiku},claude-sonnet-5-5");
        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        Result(rig, job).TryGetProperty("warnings", out _).Should().BeFalse("the asked family is among the answers");
    }

    /// <summary>The 2026-11-27 proof, as a role job meets it: asked for haiku, the CLI's own result says Sonnet ran.</summary>
    [Theory]
    [MemberData(nameof(Roads))]
    public async Task AnAnswerOfAnotherFamily_IsAModelMismatchWarning_InTheEnvelope_AndStillTheJobsAnswer(Road road)
    {
        await using var rig = await RigAsync();
        rig.Says("*", ClaudeAnsweredBy(road.Valid, "claude-sonnet-5-5"));

        var (_, job) = await road.RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, "a warning is not a stop: the answer is valid and was paid for");
        var warning = Result(rig, job).GetProperty("warnings").EnumerateArray().Should().ContainSingle().Subject;
        warning.GetProperty("code").GetString().Should().Be("model-mismatch");
        warning.GetProperty("text").GetString().Should().Contain("haiku").And.Contain("claude-sonnet-5-5");
        rig.LedgerLines().Should().ContainSingle().Which.GetProperty("answeredModel").GetString().Should().Be("claude-sonnet-5-5");
        using var record = JsonDocument.Parse(JobJson(rig, job));
        record.RootElement.GetProperty("attempts")[0].GetProperty("answeredModel").GetString().Should().Be("claude-sonnet-5-5");
    }

    /// <summary>A gateway's own id beside a known helper says nothing about the family: never a guess, so no warning.</summary>
    [Fact]
    public async Task AGatewayIdBesideAKnownHelper_IsNotAModelMismatch()
    {
        await using var rig = await RigAsync();
        rig.Says("*", ClaudeAnsweredBy(ReadOnlyScenario.Scout().ToJsonString(), "claude-sonnet-5-5", "my-gateway-model"));

        var (_, job) = await new Road("scout").RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        Result(rig, job).TryGetProperty("warnings", out _).Should().BeFalse();
        rig.LedgerLines().Should().ContainSingle().Which.GetProperty("answeredModel").GetString().Should().Be("claude-sonnet-5-5,my-gateway-model", "kept as the CLI named them, flagged or not");
    }

    /// <summary>An attempt that failed over leaves its own mismatch on ITS record and no warning on the envelope of the model that answered.</summary>
    [Fact]
    public async Task AMismatchOfAnAttemptThatFailedOver_IsNotOnTheEnvelopeOfTheNextModel()
    {
        await using var rig = await RigAsync();
        rig.Says("claude-haiku-5-5", ClaudeAnsweredBy(FakeRoleAnswers.Refusal, "claude-sonnet-5-5"));
        rig.Says("sonnet", ClaudeAnsweredBy(ReadOnlyScenario.Scout().ToJsonString(), "claude-sonnet-5-5"));

        var (_, job) = await rig.RunAsync(rig.NewBriefJob(RoleDescriptors.Scout, ["claude/haiku", "claude/sonnet"], ReadOnlyScenario.Brief), [ReadOnlyScenario.ScoutDescriptor()]);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        Result(rig, job).TryGetProperty("warnings", out _).Should().BeFalse("the model that answered is the asked one");
        using var record = JsonDocument.Parse(JobJson(rig, job));
        var attempts = record.RootElement.GetProperty("attempts");
        attempts[0].GetProperty("answeredModel").GetString().Should().Be("claude-sonnet-5-5");
        attempts[1].GetProperty("answeredModel").GetString().Should().Be("claude-sonnet-5-5");
    }
}
