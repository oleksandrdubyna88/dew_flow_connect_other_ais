using System.Text.RegularExpressions;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The ground of the candidate-check suites (epoch 3 E5 s3 t3, t4): a made-up repository whose integration head B1 holds a toolchain file of two <c>/bin/sh</c> steps, a task head H that adds a file, the candidate commit of the two, the shared check boundary with the home of the test, and a heavy slot
/// that is a counter. Nothing here touches the real HOME, the real main checkout or the real data folder.
/// </summary>
internal sealed class CandidateChecksRig : IAsyncDisposable
{
    public const string RepositoryId = "0123456789abcdef";

    private readonly TempDir _work = TempDir.For("candc-");

    private readonly List<int> _heldAtUnitStart = [];

    private CandidateChecksRig(CandidateRepoBed bed, string b1, string h, string candidate)
    {
        Bed = bed;
        B1 = b1;
        H = h;
        Candidate = candidate;
        CoderRoot = _work.At("coder-root");
        JobsRoot = _work.At("jobs");
        Data = _work.At("data");
        Packages = _work.At("packages");
        Directory.CreateDirectory(Packages);
        Host = BoundaryHost.Current() with { RealHome = "/nonexistent/coai-real-home-" + Guid.NewGuid().ToString("N")[..8], NuGetPackages = Packages, Path = string.Empty };
        Worktrees = new CandidateWorktree(bed.Launcher, CoderRoot);
        Trees = new GreenTrees(Data, TimeProvider.System);
        Checks = Make();
    }

    public CandidateRepoBed Bed { get; }

    public string B1 { get; }

    public string H { get; }

    public string Candidate { get; }

    public string CoderRoot { get; }

    public string JobsRoot { get; }

    public string Data { get; }

    public string Packages { get; }

    public BoundaryHost Host { get; }

    public CandidateWorktree Worktrees { get; }

    public GreenTrees Trees { get; }

    public CandidateChecks Checks { get; private set; }

    /// <summary>How many slots are held right now, and how many were ever taken.</summary>
    public int Held { get; private set; }

    public int Taken { get; private set; }

    public bool SlotRefuses { get; set; }

    /// <summary>The count of held slots at the moment each systemd-run unit of a step was asked for.</summary>
    public IReadOnlyList<int> HeldAtUnitStart => _heldAtUnitStart;

    public string Folder(string name) => _work.At(name);

    public static async Task<CandidateChecksRig> CreateAsync(string? toolchain = null, Func<string, string?>? environment = null, Func<string, Task>? afterWorktree = null, Func<IProcessLauncher, IProcessLauncher>? wrap = null)
    {
        Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);
        CandidateChecksRig? rig = null;
        var bed = await CandidateRepoBed.CreateAsync(request =>
        {
            if (request.Executable == "systemd-run" && rig is not null)
            {
                rig._heldAtUnitStart.Add(rig.Held);
            }

            return null;
        }, wrap);
        var files = new List<(string, string?)> { ("src/ok.txt", "ok\n") };
        if (toolchain is null || toolchain.Length > 0)
        {
            files.Add((".coai/toolchain.yaml", toolchain ?? Passing));
        }

        var b1 = await bed.CommitAsync("b1", bed.Base, "b1: the integration head", [.. files]);
        var h = await bed.CommitAsync("h", bed.Base, "h: the task's head", ("src/h.txt", "h\n"));
        var made = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, new CandidateTrailers("e5-s3-t3", "r20261130101010-0a1b2c3d", "w20261130101010-0a1b2c3d"));
        made.Should().BeOfType<CandidateOutcome.Made>(made.ToString());
        rig = new CandidateChecksRig(bed, b1, h, ((CandidateOutcome.Made)made).Commit);
        rig.Checks = rig.Make(environment, afterWorktree);

        return rig;
    }

    /// <summary>Two <c>/bin/sh</c> steps that pass and leave the tree as they found it.</summary>
    public static string Passing => ToolchainFixture.Shell("echo built", "echo tested");

    public CandidateChecks Make(Func<string, string?>? environment = null, Func<string, Task>? afterWorktree = null) =>
        new(Bed.Git, Worktrees, new CheckBoundary(Bed.Launcher, Host), Bed.Launcher, Trees, JobsRoot, TakeSlotAsync, _ => null)
        {
            Environment = environment ?? (_ => null),
            AfterWorktree = afterWorktree,
        };

    private Task<IAsyncDisposable?> TakeSlotAsync(CancellationToken ct)
    {
        if (SlotRefuses)
        {
            return Task.FromResult<IAsyncDisposable?>(null);
        }

        Held++;
        Taken++;

        return Task.FromResult<IAsyncDisposable?>(new Slot(this));
    }

    /// <summary>The run id of this bed: random, so the names of its check units are its own and no other bed or session stops them (E5-S20 of the s2 re-check).</summary>
    public string RunId { get; } = "r" + Guid.NewGuid().ToString("N")[..10];

    public CandidateCheckRequest Request(string? runId = null, int number = 1, string? candidate = null) =>
        new(Bed.Repo.Path, RepositoryId, runId ?? RunId, number, candidate ?? Candidate, B1, Path.Combine(_work.At("logs"), $"{runId ?? RunId}-{number}"));

    /// <summary>The worktrees git lists for the main repository, the main checkout included.</summary>
    public async Task<IReadOnlyList<string>> ListedAsync() =>
        [.. (await Bed.GitAsync("worktree", "list", "--porcelain")).Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => line.StartsWith("worktree ", StringComparison.Ordinal)).Select(line => line["worktree ".Length..])];

    public async ValueTask DisposeAsync()
    {
        // Only the units of THIS bed: its run id is its own. A listing that did not run is a failure, never "no unit is left".
        var listed = await Bed.Launcher.RunAsync(new ProcessRequest("systemctl", ["--user", "list-units", $"coai-check-cand-{RunId}-*", "--all", "--no-legend", "--plain"], _work.Path));
        if (listed.ExitCode != 0)
        {
            throw new InvalidOperationException($"systemctl --user list-units did not run (exit {listed.ExitCode}): {listed.StdErr}");
        }

        foreach (var unit in listed.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            await Bed.Launcher.RunAsync(new ProcessRequest("systemctl", ["--user", "stop", unit.Split(' ')[0]], _work.Path));
        }

        await Bed.DisposeAsync();
        _work.Dispose();
    }

    private sealed class Slot(CandidateChecksRig rig) : IAsyncDisposable
    {
        private int _released;

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                rig.Held--;
            }

            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>
/// Epoch 3 E5 s3 t3, DoD d1 to d4 (<c>v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t3-candidate-checks/task.yaml</c>; plan gate; scenarios C8, C9): code a coder wrote runs OUTSIDE its coder job — in a worktree at the candidate commit — and it must run in the same check boundary, not a wider one. The round is the
/// round of a coder job (<see cref="CheckBoundary"/>, one unit for each step, the same properties and environment names, item for item), no step starts another way, the worktree goes away in every case, and only a green round writes a record.
/// </summary>
/// <remarks>Real units (<c>systemd-run --user</c>; a test is SKIPPED, with the reason, where there is none), real git, the home of the test. No model is called.</remarks>
public sealed partial class ACandidateIsCheckedInTheBoundaryTests
{
    [GeneratedRegex(@"^coai-cand-[a-z0-9][a-z0-9-]{0,23}-[0-9]{1,5}$", RegexOptions.CultureInvariant)]
    private static partial Regex CandidateFolder { get; }

    [Fact]
    public async Task D1_C9_TheWorktree_IsRemovedAfterGreen_AfterRed_AndAfterAnException_AndTheSlotWithIt()
    {
        var cases = new (string Name, string? Toolchain, Func<string, string?>? Environment)[]
        {
            ("green", CandidateChecksRig.Passing, null),
            ("red", ToolchainFixture.Shell("echo built", "echo 'FAILED thing: red'; exit 1"), null),
            ("exception", null, name => name == "COAI_TOOLCHAIN_DETECT" ? throw new InvalidOperationException("boom") : null),
        };
        foreach (var (name, toolchain, environment) in cases)
        {
            await using var rig = await CandidateChecksRig.CreateAsync(toolchain, environment);

            try
            {
                await rig.Checks.RunAsync(rig.Request());
            }
            catch (InvalidOperationException) when (name == "exception")
            {
            }

            (await rig.ListedAsync()).Should().ContainSingle($"{name}: the candidate's worktree is gone from git's list");
            (Directory.Exists(rig.CoderRoot) ? Directory.GetFileSystemEntries(rig.CoderRoot).Where(entry => Path.GetFileName(entry).StartsWith("coai-cand-", StringComparison.Ordinal)) : []).Should().BeEmpty($"{name}: and from the disk");
            rig.Held.Should().Be(0, $"{name}: the slot is let go");
            rig.Taken.Should().Be(1);
            (Directory.Exists(rig.JobsRoot) ? Directory.GetFileSystemEntries(rig.JobsRoot) : []).Should().BeEmpty($"{name}: the job folder of the unit is gone");
        }
    }

    [Fact]
    public async Task D1_C9_AStrandedWorktree_AfterAKillOfTheRun_IsFoundAndRemovedByTheSweep_AndNothingElseIs()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var coder = await new CoderWorktree(rig.Bed.Launcher, rig.CoderRoot).StartAsync(rig.Bed.Repo.Path, CoderTestBed.JobId(1), rig.B1);
        var stranded = (CandidateWorktreeOutcome.Started)await rig.Worktrees.StartAsync(rig.Bed.Repo.Path, "r1", 1, rig.Candidate);
        // The run was killed: nobody calls RemoveAsync.

        var found = await rig.Worktrees.StrandedAsync(rig.Bed.Repo.Path);
        var swept = await rig.Worktrees.SweepAsync(rig.Bed.Repo.Path);

        found.Should().ContainSingle();
        WorktreePaths.Same(found[0], stranded.Path).Should().BeTrue();
        swept.Should().Be(1);
        Directory.Exists(stranded.Path).Should().BeFalse();
        Directory.Exists(((CoderWorktreeOutcome.Started)coder).Path).Should().BeTrue("a coder's worktree is not a candidate's and is not swept here");
        (await rig.Worktrees.StrandedAsync(rig.Bed.Repo.Path)).Should().BeEmpty();
    }

    // ---------- d3: the unit equals a coder job's check unit (C8), and the tree is the commit ----------

    [Fact]
    public async Task D3_C8_TheUnitOfEachStep_HasThePropertiesAndTheEnvironmentNamesOfACoderJobsCheckUnit_ItemForItem()
    {
        var script = "env | sed 's/=.*//' | sort; echo done";
        await using var rig = await CandidateChecksRig.CreateAsync(ToolchainFixture.Shell(script, script));
        var candidate = await rig.Checks.RunAsync(rig.Request());
        candidate.State.Should().Be(CandidateChecksResult.Green, candidate.Note);

        // A coder job's own checks on the same toolchain, by the road E2 and E4 built, with the same keys settings.
        var started = (CoderWorktreeOutcome.Started)await new CoderWorktree(rig.Bed.Launcher, rig.CoderRoot).StartAsync(rig.Bed.Repo.Path, CoderTestBed.JobId(1), rig.B1);
        var tree = ((CoderTreeOpening.Opened)CoderTree.Open(started.Path, rig.Bed.Repo.Path)).Tree;
        var jobId = "c8-" + Guid.NewGuid().ToString("N")[..12];
        var job = BoundaryJob.ForCoder(jobId, tree, Path.Combine(rig.JobsRoot, jobId));
        job = CoaiMcp.Server.RoleJobs.CoderKeys.Hide(job, rig.Data, _ => null) with { SlotsFolder = CoaiMcp.Server.RoleJobs.HeavyRoles.SlotFolderOf(_ => null) };
        var logs = rig.Folder("coder-logs");
        var coderRecords = new List<StepRecord>();
        var coder = await new ChecksAtBase(new GitHistory(rig.Bed.Launcher), new CheckRunner(rig.Bed.Launcher, new CheckBoundary(rig.Bed.Launcher, rig.Host)))
            .RunCoderJobAsync(new CoaiMcp.Work.DiskWorkFolder(tree.Root), rig.B1, job, logs, CandidateChecks.Jobs, default, coderRecords.Add, new RoundFacts { FullFailedBefore = true, FlakyReruns = 0 });
        coder.State.Should().Be(CheckState.Green, coder.Note);

        var candidateJobRoot = Path.Combine(rig.JobsRoot, $"cand-{rig.RunId}-1");
        var candidateTree = CoaiMcp.Runners.Files.RealPath.Resolve(Path.Combine(rig.CoderRoot, CandidateWorktree.FolderOf(rig.RunId, 1))).Path;
        candidate.Records.Should().HaveCount(coderRecords.Count);
        for (var n = 0; n < coderRecords.Count; n++)
        {
            Normal(candidate.Records[n].Boundary.Properties, candidateJobRoot, candidateTree, $"cand-{rig.RunId}-1").Should().Equal(Normal(coderRecords[n].Boundary.Properties, job.JobRoot, tree.Root, jobId), $"step {n + 1}: the properties of the unit, item for item");
            candidate.Records[n].Boundary.Network.Should().Be(coderRecords[n].Boundary.Network);
            candidate.Records[n].Boundary.Preflight.Select(row => (row.Item, row.Held)).Should().Equal(coderRecords[n].Boundary.Preflight.Select(row => (row.Item, row.Held)), "the same preflight rows, all held");
            Names(candidate.Records[n]).Should().Equal(Names(coderRecords[n]), $"step {n + 1}: the environment names the unit started with");
            Names(candidate.Records[n]).Should().NotBeEmpty().And.NotContain(name => name.StartsWith("COAI_", StringComparison.Ordinal), "no variable of coai's environment");
        }
    }

    private static IReadOnlyList<string> Names(StepRecord record)
    {
        var lines = File.ReadAllLines(record.LogPath);

        return [.. lines.TakeWhile(line => line != "done").Where(line => line.Length > 0)];
    }

    /// <summary>The properties of a unit with the paths and the id of its job spelled as names, so that the units of two jobs compare.</summary>
    private static IReadOnlyList<string> Normal(IReadOnlyList<string> properties, string jobRoot, string treeRoot, string jobId) =>
        [.. properties.Select(property => property.Replace(jobRoot, "<job>", StringComparison.Ordinal).Replace(treeRoot, "<tree>", StringComparison.Ordinal).Replace(jobId, "<id>", StringComparison.Ordinal))];

    // ---------- d4: red, changed tree, not configured, refused, green ----------

    [Fact]
    public async Task D4_ARedRound_GivesTheDigestOfE4_AndTheStopCandidateRed_AndWritesNoRecord()
    {
        await using var rig = await CandidateChecksRig.CreateAsync(ToolchainFixture.Shell("echo 'src/thing.cs(1,1): error CS1002: ; expected [app.csproj]'; exit 1", "echo tested"));

        var result = await rig.Checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.Red, result.Note);
        result.Stop.Should().Be("candidate-red");
        result.Digest.Should().NotBeEmpty("the digest of the first failed step, as the coder's own round gives it");
        result.Digest[0].Code.Should().Be("CS1002");
        result.Steps.Should().ContainSingle().Which.ExitCode.Should().Be(1, "the first step that does not pass ends the round");
        rig.Trees.Find(CandidateChecksRig.RepositoryId, (await rig.Checks.CheckIdOfAsync(rig.Bed.Repo.Path, rig.Candidate, rig.B1)) ?? string.Empty).Should().BeNull("only green is recorded");
    }

    [Fact]
    public async Task D4_ATreeThatTheChecksChanged_IsRed_NeverGreen_WithTheStopChecksChangedTree()
    {
        await using var rig = await CandidateChecksRig.CreateAsync(ToolchainFixture.Shell("echo built", "echo changed > src/ok.txt; echo new > generated.txt; echo tested"));

        var result = await rig.Checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.ChecksChangedTree, result.Note);
        result.Stop.Should().Be("checks-changed-tree");
        result.IsGreen.Should().BeFalse();
        (result.Note.Contains("generated.txt", StringComparison.Ordinal) || result.Note.Contains("src/ok.txt", StringComparison.Ordinal)).Should().BeTrue(result.Note);
        rig.Trees.Find(CandidateChecksRig.RepositoryId, (await rig.Checks.CheckIdOfAsync(rig.Bed.Repo.Path, rig.Candidate, rig.B1)) ?? string.Empty).Should().BeNull("a round that changed the tree writes no record");
    }

    [Fact]
    public async Task D4_NoToolchainFile_IsNotConfigured_AndAFileThatIsWrong_IsRefused_NeitherIsEverGreen()
    {
        await using var none = await CandidateChecksRig.CreateAsync(toolchain: string.Empty);
        await using var wrong = await CandidateChecksRig.CreateAsync("version: 1\nprojects: not-a-list\n");

        var notConfigured = await none.Checks.RunAsync(none.Request());
        var refused = await wrong.Checks.RunAsync(wrong.Request());

        notConfigured.State.Should().Be(CandidateChecksResult.NotConfigured);
        notConfigured.Stop.Should().Be("not-configured");
        refused.State.Should().Be(CandidateChecksResult.ToolchainRefused);
        refused.Stop.Should().Be("toolchain-refused");
        notConfigured.IsGreen.Should().BeFalse();
        refused.IsGreen.Should().BeFalse();
        Directory.Exists(Path.Combine(none.Data, "work")).Should().BeFalse("nothing is recorded for either");
        Directory.Exists(Path.Combine(wrong.Data, "work")).Should().BeFalse();
        (await none.CheckIdOfAsync()).Should().BeNull();
    }

    [Fact]
    public async Task D4_TheCheckId_OfTheSameCandidate_ChangesWithTheBase_AndWithTheToolchainFile()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var first = await rig.Checks.CheckIdOfAsync(rig.Bed.Repo.Path, rig.Candidate, rig.B1);
        var other = await rig.Bed.CommitAsync("b2", rig.B1, "b2", ("src/more.txt", "more\n"));
        var anotherBase = await rig.Checks.CheckIdOfAsync(rig.Bed.Repo.Path, rig.Candidate, other);
        var changedFile = await rig.Bed.CommitAsync("b3", rig.B1, "b3", (".coai/toolchain.yaml", ToolchainFixture.Shell("echo built", "echo tested again")));
        var madeWith = (CandidateOutcome.Made)await rig.Bed.Git.CandidateAsync(rig.Bed.Repo.Path, changedFile, rig.H, new CandidateTrailers("t", "j", "w"));
        var changed = await rig.Checks.CheckIdOfAsync(rig.Bed.Repo.Path, madeWith.Commit, changedFile);

        first.Should().NotBeNull();
        anotherBase.Should().NotBeNull().And.NotBe(first);
        changed.Should().NotBeNull().And.NotBe(first);
    }
}

internal static class CandidateChecksRigExtensions
{
    /// <summary>The check id of the rig's own candidate, without a worktree.</summary>
    public static Task<string?> CheckIdOfAsync(this CandidateChecksRig rig) => rig.Checks.CheckIdOfAsync(rig.Bed.Repo.Path, rig.Candidate, rig.B1);
}
