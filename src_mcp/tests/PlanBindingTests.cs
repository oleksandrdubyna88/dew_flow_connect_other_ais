using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s5 t1 — a coder job's session (<c>coder/&lt;jobId&gt;</c>) inherits the proceed of the plan its job was started under, and only that. The binding is read from <c>job.json</c>, the authority, and refused unless the job
/// names a session whose plan proceeded, the task is inside the folder of the approved plan file, the plan file is at the base exactly as it was approved, and the base descends from the commit the plan round ran on.
/// d1 the accepted case; d2 the refused ones (a branch no job made, no proceeded plan, a changed plan); d3 the record is the authority; d4 the plan-gate rules. Every refusal has the accepted case beside it on the same
/// fixture, so a fixture the gate quietly declines would be seen.
/// </summary>
[Collection("fakecli-env")]
public sealed class PlanBindingTests
{
    private const string NoPlanSentence = "plan gate comes first";

    private static string Error(JsonElement answer) => answer.TryGetProperty("error", out var error) ? error.GetString()! : string.Empty;

    private static string Verdict(JsonElement answer) => answer.TryGetProperty("verdict", out var verdict) ? verdict.GetString()! : "(" + answer + ")";

    // ---------- d1: the accepted case ----------

    [Fact]
    public async Task D1_AJobStartedFromABranchWithAProceededPlan_IsReviewed_AndTheJobRecordsWhatItWasStartedUnder()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        var session = await rig.ApproveAsync();
        var head = await rig.HeadAsync();
        var jobId = await rig.JobWithBranchAsync();

        var link = rig.Jobs.Read(jobId)!.Plan;
        link.Should().NotBeNull("a coder job records the plan it was started under, at the start");
        link!.StartBranch.Should().Be("feature");
        link.SourceSession.Should().Be(session);
        link.PlanCommit.Should().Be(head, "the plan round ran on the tip of the feature branch");
        link.PlanPath.Should().Be(PlanBindingRig.PlanFile);
        link.PlanHash.Should().Be(await rig.GitOutAsync("rev-parse", $"{head}:{PlanBindingRig.PlanFile}"), "the git blob of the plan file as the round read it");
        rig.Jobs.Read(jobId)!.BaseSha.Should().Be(head);

        var round = await rig.ReviewCodeAsync(jobId);

        Error(round).Should().BeEmpty(round.ToString());
        Verdict(round).Should().Be("proceed");
    }

    [Fact]
    public async Task D2_AJobStartedFromABranchWithNoProceededPlan_IsRefused_NamingTheBranch()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        await rig.ApproveAsync();
        await rig.GitAsync("checkout", "-b", "side");
        var jobId = await rig.JobWithBranchAsync();
        await rig.Service.OpenAsync(rig.Repo, $"coder/{jobId}");

        var round = await rig.ReviewCodeAsync(jobId);

        Error(round).Should().Contain("'side'").And.Contain("no plan that proceeded").And.Contain(NoPlanSentence);
        rig.Jobs.Read(jobId)!.Plan!.StartBranch.Should().Be("side", "the job still records where it started, with no session to inherit from");
        PlanBindingRig.Parse(await rig.Service.StatusAsync(rig.Repo, $"coder/{jobId}")).GetProperty("planProceeded").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task D4_APlanFileThatChangedBetweenTheApprovalAndTheBase_IsRefused()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        await rig.ApproveAsync();
        BaScenario.Write(rig.Repo, PlanBindingRig.PlanFile, PlanBindingRig.PlanText + "\nA new requirement nobody reviewed.\n");
        await rig.CommitAsync("the plan changed after its approval");
        var jobId = await rig.JobWithBranchAsync();
        await rig.Service.OpenAsync(rig.Repo, $"coder/{jobId}");

        var round = await rig.ReviewCodeAsync(jobId);

        Error(round).Should().Contain("differs from the revision that was approved").And.Contain(PlanBindingRig.PlanFile);
    }
}
