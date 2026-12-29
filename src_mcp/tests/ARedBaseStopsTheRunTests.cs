using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t5 (<c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t5-base-check/task.yaml</c>; R7): before the first coder job a run looks for a green record of the check id of its START commit (the base of the id is the commit itself); with one, no check runs; a record of the same tree under another check id does not stand (plan gate F0).
/// With none, the run checks the start commit one time through the checks of a candidate; green writes the record with the source <c>base</c>. Red ends the run with the stop <c>base-red</c>, <c>not_configured</c> and <c>toolchain_refused</c> with their own words, and one notice says so.
/// </summary>
public sealed class ARedBaseStopsTheRunTests
{
    private sealed class Checker(IntegratorRig rig) : ICandidateChecker
    {
        public List<CandidateCheckRequest> Requests { get; } = [];

        public Func<CandidateCheckRequest, CandidateChecksResult>? Answer { get; set; }

        public Task<string?> CheckIdOfAsync(string repoPath, string candidate, string baseCommit, CancellationToken ct = default) => rig.Ids.CheckIdOfAsync(repoPath, candidate, baseCommit, ct);

        public async Task<CandidateChecksResult> RunAsync(CandidateCheckRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);
            if (Answer is not null)
            {
                return Answer(request);
            }

            var inputs = await rig.Ids.InputsOfAsync(request.RepoPath, request.Candidate, request.BaseCommit, ct);
            rig.Trees.Record(request.RepositoryId, inputs!, request.Candidate, request.Source);

            return new CandidateChecksResult(CandidateChecksResult.Green, string.Empty, [], [], "passed", CheckId.Hash(inputs!));
        }
    }

    private static BaseCheck Make(IntegratorRig rig, Checker checker) => new(rig.Bed.Git, checker, rig.Trees);

    private static Task<BaseCheckAnswer> RunAsync(IntegratorRig rig, BaseCheck check, string start) =>
        check.RunAsync(rig.Bed.Repo.Path, IntegratorRig.RepositoryId, "r1", start, "/logs", TestContext.Current.CancellationToken);

    private static CandidateChecksResult Stopped(string state, string stop, params DigestItem[] digest) => new(state, stop, [], digest, $"the round said {state}", string.Empty);

    [Fact]
    public async Task D1_F0_ARecordOfTheSameTreeUnderAnotherCheckId_DoesNotStand_AndTheStartCommitIsChecked()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var checker = new Checker(rig);
        var inputs = await rig.Ids.InputsOfAsync(rig.Bed.Repo.Path, rig.B0, rig.B0, TestContext.Current.CancellationToken);
        // the same commit tree, but other checks (another digest of the resolved step plan): a record of another id
        var other = inputs! with { PlanDigest = new string('9', 64) };
        rig.Trees.Record(IntegratorRig.RepositoryId, other, rig.B0, GreenTrees.SourceBase).Should().BeOfType<GreenWrite.Written>();

        var answer = await RunAsync(rig, Make(rig, checker), rig.B0);

        answer.Should().BeOfType<BaseCheckAnswer.CheckedGreen>();
        checker.Requests.Should().ContainSingle("the record of the other checks does not stand");
    }

    // ---------- the run: zero coders, the digest in result.json, the notice (wired by the loop of t3) ----------

    private static WorkRunPlan Two() => WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));

    [Fact]
    public async Task D3_ARedBase_EndsTheRunFailed_WithTheStopBaseRed_ZeroCoderJobs_TheDigestInResultJson_AndOneNotice()
    {
        await using var rig = await WorkRunRig.CreateAsync(Two());
        var checker = new Checker(rig.Integration) { Answer = _ => Stopped(CandidateChecksResult.Red, "candidate-red", new DigestItem("build", "src/a.cs", 3, "CS0103", "the name x does not exist")) };
        var loop = new WorkRunLoop(rig.Parts with { BaseCheck = new BaseCheck(rig.Integration.Bed.Git, checker, rig.Integration.Trees) });

        var outcome = await loop.RunAsync(TestContext.Current.CancellationToken);

        var failed = outcome.Should().BeOfType<CoaiMcp.Server.RoleJobs.RoleWorkOutcome.Failed>().Subject;
        failed.Stop.Should().Be("base-red");
        rig.Coders.Starts.Should().BeEmpty("zero coder jobs");
        var result = System.Text.Json.JsonDocument.Parse(failed.ResultJson!).RootElement;
        result.GetProperty("baseCheck").GetProperty("stop").GetString().Should().Be("base-red");
        result.GetProperty("baseCheck").GetProperty("digest").EnumerateArray().Should().ContainSingle().Which.GetProperty("code").GetString().Should().Be("CS0103");
        System.IO.File.ReadAllText(System.IO.Path.Combine(rig.Folder, "result.json")).Should().Contain("CS0103");
        rig.Notices.Where(notice => notice.Code == ServerNoticeCodes.WorkRunBaseRed).Should().ContainSingle();
        rig.Read().Tasks.Should().OnlyContain(task => task.State == "not-started" && task.Reason.Contains("base-red", StringComparison.Ordinal));
        rig.Read().Run.Stop.Should().Be("base-red");
        rig.Claim.Read(IntegratorRig.Branch).Should().BeOfType<ClaimRead.Absent>();
        checker.Requests.Should().ContainSingle();
    }
}
