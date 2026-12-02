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
    public async Task D1_R7_AGreenRecordForTheCheckIdOfTheStartCommit_MeansNoCheckRuns()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var checker = new Checker(rig);
        var inputs = await rig.Ids.InputsOfAsync(rig.Bed.Repo.Path, rig.B0, rig.B0, TestContext.Current.CancellationToken);
        rig.Trees.Record(IntegratorRig.RepositoryId, inputs!, rig.B0, GreenTrees.SourceBase).Should().BeOfType<GreenWrite.Written>();

        var answer = await RunAsync(rig, Make(rig, checker), rig.B0);

        answer.Should().BeOfType<BaseCheckAnswer.GreenAlready>().Which.CheckId.Should().Be(CheckId.Hash(inputs!));
        checker.Requests.Should().BeEmpty("a green record stands: nothing is checked");
    }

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

    [Fact]
    public async Task D1_TheBaseOfTheIdIsTheCommitItself_ARecordThatTookAnotherBaseDoesNotStandForTheStart()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var checker = new Checker(rig);
        var elsewhere = await rig.Bed.CommitAsync("elsewhere", rig.B0, "another base", ("src/other.txt", "func Other\n"));
        // B0 checked as a candidate on ANOTHER base: its check id is not the id of B0 checked on itself
        var inputs = await rig.Ids.InputsOfAsync(rig.Bed.Repo.Path, rig.B0, elsewhere, TestContext.Current.CancellationToken);
        rig.Trees.Record(IntegratorRig.RepositoryId, inputs!, rig.B0, GreenTrees.SourceCandidate).Should().BeOfType<GreenWrite.Written>();

        var answer = await RunAsync(rig, Make(rig, checker), rig.B0);

        answer.Should().BeOfType<BaseCheckAnswer.CheckedGreen>();
        checker.Requests.Should().ContainSingle().Which.BaseCommit.Should().Be(rig.B0, "the base of the id is the commit itself");
    }

    [Fact]
    public async Task D2_WithNoRecord_TheRunChecksTheStartCommitOneTime_GreenWritesTheRecordWithTheSourceBase_AndALaterRunNeedsNoCheck()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var checker = new Checker(rig);

        var answer = await RunAsync(rig, Make(rig, checker), rig.B0);

        var green = answer.Should().BeOfType<BaseCheckAnswer.CheckedGreen>().Subject;
        var request = checker.Requests.Should().ContainSingle("the start commit is checked one time").Subject;
        request.Candidate.Should().Be(rig.B0);
        request.BaseCommit.Should().Be(rig.B0);
        request.Source.Should().Be(GreenTrees.SourceBase);
        request.Number.Should().Be(BaseCheck.Number);
        request.RunId.Should().Be("r1");
        request.LogFolder.Should().Be("/logs");
        rig.Trees.Find(IntegratorRig.RepositoryId, green.CheckId)!.Source.Should().Be(GreenTrees.SourceBase);

        (await RunAsync(rig, Make(rig, checker), rig.B0)).Should().BeOfType<BaseCheckAnswer.GreenAlready>();
        checker.Requests.Should().HaveCount(1, "the second run finds the record");
    }

    [Fact]
    public async Task D3_ARedStartCommit_EndsTheRun_WithTheStopBaseRed_AndTheDigest()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var checker = new Checker(rig) { Answer = _ => Stopped(CandidateChecksResult.Red, "candidate-red", new DigestItem("build", "src/a.cs", 3, "CS0103", "the name 'x' does not exist")) };

        var answer = await RunAsync(rig, Make(rig, checker), rig.B0);

        var ended = answer.Should().BeOfType<BaseCheckAnswer.Ended>().Subject;
        ended.Stop.Should().Be("base-red");
        ended.Digest.Should().ContainSingle().Which.Code.Should().Be("CS0103");
        ended.Sentence.Should().Contain("red");
        rig.Trees.Find(IntegratorRig.RepositoryId, (await rig.Ids.CheckIdOfAsync(rig.Bed.Repo.Path, rig.B0, rig.B0))!).Should().BeNull("only green is recorded");
    }

    [Theory]
    [InlineData(CandidateChecksResult.NotConfigured, "not-configured", "not-configured")]
    [InlineData(CandidateChecksResult.ToolchainRefused, "toolchain-refused", "toolchain-refused")]
    [InlineData(CandidateChecksResult.BoundaryRefused, "coder-boundary", "coder-boundary")]
    [InlineData(CandidateChecksResult.NoSlot, "no-slot", "no-slot")]
    [InlineData(CandidateChecksResult.ChecksChangedTree, "checks-changed-tree", "checks-changed-tree")]
    public async Task D3_NotConfigured_ToolchainRefused_AndTheOtherStatesThatAreNotGreen_EndTheRunToo_WithTheirOwnWords(string state, string stop, string expected)
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var checker = new Checker(rig) { Answer = _ => Stopped(state, stop) };

        var answer = await RunAsync(rig, Make(rig, checker), rig.B0);

        answer.Should().BeOfType<BaseCheckAnswer.Ended>().Which.Stop.Should().Be(expected);
    }

    [Fact]
    public void D3_TheNoticeWorkRunBaseRed_IsOneForARun_NamesTheStopAndTheFirstFailures_AndHoldsNoSecret()
    {
        var digest = new[] { new DigestItem("build", "src/a.cs", 3, "CS0103", "token ghp_0123456789abcdefghijklmnopqrstuvwxyz0123 leaked") };

        var notice = WorkNotices.BaseRed("r20261201100000-0a0b0c0d", "base-red", "the round said red", digest, new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc));

        notice.Code.Should().Be(ServerNoticeCodes.WorkRunBaseRed).And.Be("work-run-base-red");
        notice.Subject.Should().Be("r20261201100000-0a0b0c0d");
        notice.Title.Should().Contain("base-red").And.Contain("no task was started");
        notice.Detail.Should().Contain("CS0103").And.Contain("the round said red").And.NotContain("ghp_0123456789");
        ServerNoticeCodes.All.Should().Contain(ServerNoticeCodes.WorkRunBaseRed);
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

    [Theory]
    [InlineData(CandidateChecksResult.NotConfigured, "not-configured")]
    [InlineData(CandidateChecksResult.ToolchainRefused, "toolchain-refused")]
    public async Task D3_NotConfigured_AndToolchainRefused_EndTheRunTheSameWay_WithTheirOwnWords(string state, string stop)
    {
        await using var rig = await WorkRunRig.CreateAsync(Two());
        var checker = new Checker(rig.Integration) { Answer = _ => Stopped(state, stop) };
        var loop = new WorkRunLoop(rig.Parts with { BaseCheck = new BaseCheck(rig.Integration.Bed.Git, checker, rig.Integration.Trees) });

        var outcome = await loop.RunAsync(TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<CoaiMcp.Server.RoleJobs.RoleWorkOutcome.Failed>().Which.Stop.Should().Be(stop);
        rig.Coders.Starts.Should().BeEmpty();
        rig.Notices.Should().ContainSingle(notice => notice.Code == ServerNoticeCodes.WorkRunBaseRed);
    }

    [Fact]
    public async Task D1_R7_WithAGreenRecordForTheStartCommit_NoCheckRuns_AndTheCodersStart()
    {
        await using var rig = await WorkRunRig.CreateAsync(Two());
        var checker = new Checker(rig.Integration);
        var inputs = await rig.Integration.Ids.InputsOfAsync(rig.Repo, rig.Integration.B0, rig.Integration.B0, TestContext.Current.CancellationToken);
        rig.Integration.Trees.Record(IntegratorRig.RepositoryId, inputs!, rig.Integration.B0, GreenTrees.SourceBase);
        var loop = new WorkRunLoop(rig.Parts with { BaseCheck = new BaseCheck(rig.Integration.Bed.Git, checker, rig.Integration.Trees) });

        var outcome = await loop.RunAsync(TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<CoaiMcp.Server.RoleJobs.RoleWorkOutcome.Succeeded>();
        checker.Requests.Should().BeEmpty("a green record stands for the check id of the start commit");
        rig.Coders.Starts.Should().HaveCount(2);
    }

    [Fact]
    public async Task D2_AGreenBase_IsCheckedOneTime_BeforeTheFirstCoder_AndTheRunGoesOn()
    {
        await using var rig = await WorkRunRig.CreateAsync(Two());
        var checker = new Checker(rig.Integration);
        checker.Requests.Clear();
        var loop = new WorkRunLoop(rig.Parts with { BaseCheck = new BaseCheck(rig.Integration.Bed.Git, checker, rig.Integration.Trees) });
        DateTime? firstCoder = null;
        rig.Coders.OnStart = (_, _) =>
        {
            firstCoder ??= DateTime.UtcNow;
            checker.Requests.Should().ContainSingle("the base was checked before the first coder started");

            return Task.CompletedTask;
        };

        var outcome = await loop.RunAsync(TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<CoaiMcp.Server.RoleJobs.RoleWorkOutcome.Succeeded>();
        checker.Requests.Should().ContainSingle("one time");
        checker.Requests[0].Source.Should().Be(GreenTrees.SourceBase);
        firstCoder.Should().NotBeNull();
    }
}
