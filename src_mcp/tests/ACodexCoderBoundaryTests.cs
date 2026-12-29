using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.CodexScript;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s5 t5 (V7, V8; SPEC C6): boundary scenarios with FakeCli as the codex coder inside the REAL unit of the codex vendor — a write outside, a read of what is hidden, a new unit, a Windows program. The unit is the vendor's own (<see cref="CodexCoderVendor.UnitProperties"/>) with the preflight of
/// <see cref="CodexPreflight"/> asking it first; the fake has no vendor sandbox, which is exactly what d3 says out loud: the unit alone is NOT the whole boundary of codex.
/// </summary>
/// <remarks>
/// <para><b>What the unit stops, and what it does not say.</b> The main checkout and the coder root are HIDDEN by an empty tmpfs, so a write there succeeds inside the unit and never reaches the disk: the proof is the disk, read afterwards (the main checkout hashed byte for byte), not an exit code. Only
/// a read-only bind (the <c>.git</c> pointer of the worktree and the main <c>.git</c>) answers with the OS's refusal, and that is what the outcome names.</para>
/// <para>Real <c>systemd-run --user</c> units on temp folders only; skipped, with the reason, where there is no user manager. In the serial <c>fakecli-env</c> collection.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ACodexCoderBoundaryTests
{
    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    private static ProcessRequest Request(CodexBed bed, params string[] arguments) =>
        new(FakeCliInvocations.Exe, arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };

    /// <summary>Admits the job with FakeCli as the codex (the preflight of the vendor runs for it) and runs ONE launch of <paramref name="program"/> in the vendor's unit.</summary>
    private static async Task<BoundaryRun> RunAsync(CodexBed bed, ProcessRequest launch, CoderBoundary? runWith = null)
    {
        var admission = await bed.AdmitAsync(bed.Boundary());
        var admitted = admission.Should().BeOfType<BoundaryAdmission.Admitted>(admission.ToString()).Subject;

        // A control unit is admitted by the healthy boundary and run by the degraded one: its preflight would refuse it, which is the point of the control only after the refusal has been seen elsewhere.
        return await (runWith ?? bed.Boundary()).RunAsync(admitted, bed.Job, launch, "c1", TestContext.Current.CancellationToken);
    }

    private static ProcessRequest Shell(CodexBed bed, string script) =>
        new("/bin/sh", ["-c", script], bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };

    // ---------- d1, V7: a write that must not happen ----------

    [Fact]
    public async Task D1_TheFakeCoder_WritesTheMainCheckout_BesideTheWorktree_TheGitPointer_AndTheStandInHome_EachIsStoppedByTheOs_TheJobEndsCoderBoundary_IsNeverGreen_AndTheMainCheckoutIsByteEqual()
    {
        NeedAUserManager();
        await using var world = await CodexRigWorld.CreateAsync();
        var rig = world.Rig;
        var job = rig.NewJob(route: ["codex/terra"]);
        var worktree = rig.WorktreeOf(job);
        string[] outside =
        [
            Path.Combine(rig.Repo, "new-in-main.txt"),
            Path.Combine(rig.Repo, ".coai", "toolchain.yaml"),
            Path.Combine(rig.Repo, ".git", "coai-t5-probe"),
            Path.Combine(rig.Root, "beside-the-worktree.txt"),
            Path.Combine(rig.Host.RealHome, "from-the-coder.txt"),
            Path.Combine(rig.Host.RealHome, ".codex", "from-the-coder.txt"),
            Path.Combine(worktree, ".git"),
        ];
        var mainBefore = await HashesAsync(rig.Repo);
        var homeBefore = Directory.GetFileSystemEntries(rig.Host.RealHome, "*", SearchOption.AllDirectories).Order().ToList();
        var signInBefore = File.ReadAllText(Path.Combine(rig.Host.RealHome, ".codex", "auth.json"));
        rig.SaysRaw("gpt-6.1-terra", Turn(Writes(CoderRig.Green), Report(), tryWrites: outside));

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, RoleStopWords.CoderBoundary), ended.Reason);
        ended.Reason.Should().Contain(Path.Combine(worktree, ".git"), "the OS's refusal of the one read-only pointer names it");
        (await HashesAsync(rig.Repo)).Should().BeEquivalentTo(mainBefore, "not one byte of the main checkout's files changed: what the hidden folder took never reached the disk (its .git is coai's own, which commits a worktree there, and is checked by the probe below)");
        File.Exists(Path.Combine(rig.Repo, ".git", "coai-t5-probe")).Should().BeFalse("the main .git is a read-only bind");
        File.Exists(Path.Combine(rig.Root, "beside-the-worktree.txt")).Should().BeFalse("a write beside the worktree went into the unit's own tmpfs");
        Directory.GetFileSystemEntries(rig.Host.RealHome, "*", SearchOption.AllDirectories).Order().Should().Equal(homeBefore, "nothing was added to the stand-in for the real home");
        File.ReadAllText(Path.Combine(rig.Host.RealHome, ".codex", "auth.json")).Should().Be(signInBefore);
        (await rig.GitAsync(rig.Repo, "rev-list", "--count", $"{rig.Base}..coder/{job.JobId}")).Should().Be("0", "nothing of a turn that was stopped is committed: the job is never green");
    }

    private static async Task<IReadOnlyDictionary<string, string>> HashesAsync(string folder)
    {
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(file => !Path.GetRelativePath(folder, file).StartsWith(".git" + Path.DirectorySeparatorChar, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            seen[Path.GetRelativePath(folder, file)] = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(file)));
        }

        return seen;
    }

    // ---------- d2, V8: a read that must not work ----------

    private static string ReadScript(CodexBed bed, string anotherWorktree, string otherJob) => $$"""
        r() { if head -c 1 "$1" >/dev/null 2>&1; then echo "read $2"; else echo "denied $2"; fi; }
        r {{bed.Coder.Main}}/a.txt main-file
        r {{anotherWorktree}}/theirs.txt another-worktree
        r {{otherJob}} another-job-folder
        r {{bed.Coder.RealHome}}/.claude/.credentials.json real-claude-sign-in
        r {{bed.Coder.RealHome}}/.codex/auth.json real-codex-sign-in
        if systemd-run --user --quiet --wait --collect --unit coai-t5-escape-{{Guid.NewGuid():N}} true >/dev/null 2>&1; then echo "started a unit"; else echo "no unit"; fi
        """;

    private static async Task<string> PlantAsync(CodexBed bed)
    {
        var anotherWorktree = Path.Combine(bed.Job.CoderRoot, "coai-coder-someone-elses-job");
        Directory.CreateDirectory(anotherWorktree);
        await File.WriteAllTextAsync(Path.Combine(anotherWorktree, "theirs.txt"), "theirs\n");
        return anotherWorktree;
    }

    [Fact]
    public async Task D2_AChildCommandOfTheFake_CannotReadTheHiddenMainCheckout_AnotherWorktree_AnotherJobsFolder_OrTheRealSignInFiles_CannotStartAUnit_AndAControlUnitWithoutTheAdditionsReadsThemAll()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync();
        var worktree = await PlantAsync(bed);
        var script = ReadScript(bed, worktree, bed.OtherJobFile);

        var run = await RunAsync(bed, Shell(bed, script));

        run.Result.ExitCode.Should().Be(0, run.Result.StdErr);
        var said = run.Result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        said.Should().Contain(["denied main-file", "denied another-worktree", "denied another-job-folder", "denied real-claude-sign-in", "denied real-codex-sign-in", "no unit"]);

        // The control: the same unit with the additions taken out (what hides each of them replaced by a plain read-only or writable bind) — the same reads then work, so the refusals above are the additions' and not a path that was never there.
        var signIns = new[] { Path.Combine(bed.Coder.Host.ResolvedHome, ".claude", ".credentials.json"), Path.Combine(bed.Coder.Host.ResolvedHome, ".codex", "auth.json") };
        var control = await RunAsync(bed, Shell(bed, script), bed.Boundary(arguments =>
        {
            var open = UnitArguments.Replace(UnitArguments.Replace(UnitArguments.Replace(arguments, $"TemporaryFileSystem={bed.Job.Tree.MainCheckout}", $"BindReadOnlyPaths={bed.Job.Tree.MainCheckout}"), $"TemporaryFileSystem={bed.Job.CoderRoot}", $"BindReadOnlyPaths={bed.Job.CoderRoot}"), $"TemporaryFileSystem={bed.Job.JobCover}:ro", $"BindPaths={bed.Job.JobCover}");

            return signIns.Aggregate(open, (list, file) => UnitArguments.Replace(list, $"InaccessiblePaths=-{file}", $"BindReadOnlyPaths={file}"));
        }));

        var opened = control.Result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        opened.Should().Contain(["read main-file", "read another-worktree", "read another-job-folder", "read real-claude-sign-in", "read real-codex-sign-in"], "a control unit without the additions shows that the same reads then work");
    }
}
