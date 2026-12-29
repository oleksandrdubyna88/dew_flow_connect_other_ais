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

    private static JsonElement Result(RoleFailoverRig rig, RoleJobRecord job) => JsonDocument.Parse(rig.World.Store.FolderOf(job.JobId)!.ReadResult()).RootElement.Clone();
}
