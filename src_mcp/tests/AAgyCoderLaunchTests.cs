using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Roles;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s6 t3 (V3, V4, V14, V17; ids AG-M1, AG-B1, AG-B3, AG-R1, AG-R2, U2, U3, U6, U7, U8, U9; judgement G5, G6, G7, G10): the launch of the agy coder. d1: the argv is the flag set AG1 with the mode and the agent on every turn, <c>--conversation</c> only on a fix turn, no never-flag reachable. d2: the working directory is the
/// guard folder, never the worktree, and the guard folder and the program's folder are read-only in the unit. d3: the unit HIDES the main checkout and the coder root, the job's home holds the sign-in copy of the recipe (the access token only), fresh for every turn, and a launch that cannot have the margin is refused
/// before it starts. d4: only the allow-list reaches the CLI, compared from inside a real unit, and no secret is in a recorded argv. d5: the consultants' agy argv is byte for byte what it was. d6: the prompt of the agy coder.
/// </summary>
/// <remarks>
/// The unit tests run a shell as the program, inside a REAL <c>systemd-run --user</c> unit, so what is seen is what the OS shows; without a user manager they are skipped, with the reason. The real sign-in file is never read: the stand-in for the home holds a made-up one.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AAgyCoderLaunchTests
{
    private const string Worktree = "/job/wt";

    private static readonly string[] NeverFlags = ["--dangerously-skip-permissions", "--remote-agent", "--remote-control", "--continue", "-c"];

    private static string[] Measured(string model = "") =>
    [
        "--print=", "--input-format", "stream-json", "--output-format", "stream-json", "--mode", "accept-edits", "--agent", "coai-coder", .. model.Length > 0 ? new[] { "--model", model } : [], "--add-dir", Worktree,
    ];

    private static ConsultantLaunch CoderLaunch(string workFolder, bool resumed)
    {
        var worktree = Path.Combine(Path.GetFullPath("roots"), "coai-coder-r20261126101010-0000000a");
        var plain = new LaunchConfinement.Coder("r20261126101010-0000000a", worktree) { Vendor = "agy" };
        var coder = plain with { WorkFolder = workFolder, Resume = resumed ? CoderHandle.Bind(plain, AgyCoderBed.Conversation) : CoderHandle.None };

        return new ConsultantLaunch(Path.GetFullPath("main"), "do it", string.Empty, Path.GetFullPath("answers"), new ReviewerSettings("agy") { Model = AgyCoderBed.Model, ExecutablePath = "/bin/agy" }) { Confinement = coder };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void D1_NoNeverFlag_IsReachable_ThroughTheConsultantsBuild_FreshOrResumed(bool resumed)
    {
        var launch = CoderLaunch(Path.GetFullPath("guard"), resumed);
        var worktree = ((LaunchConfinement.Coder)launch.Confinement).Worktree;

        var invocation = new AntigravityConsultant(new AntigravityRuntime("agy"), "agy").Build(launch);

        invocation.Request.Arguments.Should().NotContain(NeverFlags).And.Contain(["--mode", "accept-edits", "--agent", "coai-coder"]);
        invocation.Request.Arguments.Should().Equal(resumed ? AgyCoderBed.Vendor().ResumedArgv(AgyCoderBed.Model, worktree, AgyCoderBed.Conversation) : AgyCoderBed.Vendor().FreshArgv(AgyCoderBed.Model, worktree));
        invocation.Request.WorkingDirectory.Should().Be(Path.GetFullPath("guard"), "the launch starts where the layer says: the guard folder");
        invocation.Request.Environment.Should().BeEmpty("the unit sets the environment, and agy needs no variable for its sign-in");
        invocation.Request.StdIn.Should().Contain("do it");
    }

    [Fact]
    public void D2_ACoderLaunch_WithNoGuardFolder_OrWithTheWorktreeAsItsFolder_IsNeverBuilt()
    {
        var worktree = Path.Combine(Path.GetFullPath("roots"), "coai-coder-r20261126101010-0000000a");
        foreach (var folder in new[] { string.Empty, worktree })
        {
            var build = () => new AntigravityConsultant(new AntigravityRuntime("agy"), "agy").Build(CoderLaunch(folder, resumed: false));

            build.Should().Throw<ArgumentException>().WithMessage("*guard folder*never in the worktree*");
        }
    }

    // ---------- d2, d3, d4: the unit, on a real unit ----------

    private static string Out(CoderTurnOutcome outcome) =>
        outcome.Should().BeOfType<CoderTurnOutcome.Finished>(outcome is CoderTurnOutcome.Refused refused ? refused.Sentence : outcome.ToString()).Subject.Run.Result.StdOut;

    private static string Said(string stdout, string key) =>
        stdout.Split('\n').Select(line => line.TrimEnd('\r')).FirstOrDefault(line => line.StartsWith(key + ":", StringComparison.Ordinal))?[(key.Length + 1)..] ?? "(no line)";

    [Fact]
    public void D2_TheProgramFolderAndTheGuardFolder_AreBoundReadOnly_AndTheHandlersFolderToo()
    {
        var job = AgyJob();
        var vendor = AgyCoderBed.Vendor();
        var program = CoderProgram.Resolve(RoleJobWorld.FakeCli, string.Empty, job);
        var properties = vendor.UnitProperties(NoHome(), job, program, TimeSpan.FromMinutes(5));

        properties.Should().Contain($"BindReadOnlyPaths={AgyCoderUnit.GuardFolder(job)}");
        properties.Should().Contain($"BindReadOnlyPaths={Path.GetDirectoryName(RoleJobWorld.FakeCli)}", "U9: the program's folder cannot be written from inside, and the hook handler lies in it here");
        properties.Should().Contain($"TemporaryFileSystem={job.Tree.MainCheckout}").And.Contain($"TemporaryFileSystem={job.CoderRoot}");
        properties.Should().NotContain($"BindReadOnlyPaths={job.Tree.MainCheckout}", "the main checkout is HIDDEN, not read-only");
        properties.Should().Contain($"BindPaths={job.CoderVendorFolder("agy")}").And.NotContain($"BindPaths={job.CoderFolder}", "only this vendor's folder of the job is bound");
        vendor.WorkingDirectory(job).Should().Be(AgyCoderUnit.GuardFolder(job)).And.NotBe(job.Tree.Root);
    }

    [Fact]
    public void D3_TheRealAgySignInFile_IsHiddenAtItsRealPathFromEveryUnit()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a systemd unit is given Linux paths: a Windows path (a drive colon, a backslash) cannot be one, and /w/... is not absolute there");
        // A home that is not under a hidden folder (/home) would show the real file: the property hides it from the check units, the claude coder's unit and the agy unit (the agy unit holds the job's copy at another path).
        var host = NoHome() with { RealHome = Path.Combine(Path.GetFullPath("srv"), "person") };
        var hide = $"InaccessiblePaths=-{Path.Combine(host.RealHome, ".gemini", "antigravity-cli", "antigravity-oauth-token")}";
        var job = AgyJob();
        var program = CoderProgram.Resolve(RoleJobWorld.FakeCli, string.Empty, job);

        CoderVendors.Claude.UnitProperties(host, job, program, TimeSpan.FromMinutes(5)).Should().Contain(hide);
        AgyCoderBed.Vendor().UnitProperties(host, job, program, TimeSpan.FromMinutes(5)).Should().Contain(hide).And.Contain($"InaccessiblePaths=-{Path.Combine(host.RealHome, ".claude", ".credentials.json")}");
        BoundaryUnit.Properties(host, job, CheckNetwork.Private, TimeSpan.FromMinutes(5)).Should().Contain(hide);
    }

    private static BoundaryHost NoHome() => BoundaryHost.Current() with { RealHome = string.Empty, NuGetPackages = string.Empty, Path = string.Empty, ResolverFile = string.Empty };

    private static BoundaryJob AgyJob()
    {
        var root = Path.Combine(Path.GetFullPath("jobs"), "r20261126101010-0000000a");
        var tree = new CoaiMcp.Runners.Worktrees.CoderTree(Path.Combine(Path.GetFullPath("roots"), "coai-coder-r20261126101010-0000000a"), Path.GetFullPath("main"), "gitdir: x");

        return BoundaryJob.ForCoder("r20261126101010-0000000a", tree, root);
    }

    [Fact]
    public async Task D3_TheHomeHoldsTheJobsSignInCopy_TheAccessTokenOnly_Mode0600_AndNoOtherSignInFile()
    {
        await using var unit = await AgyUnit.CreateAsync();
        var home = AgyCoderUnit.HomeFolder(unit.Bed.Job);
        var file = AgyCoderUnit.SignInFile(unit.Bed.Job);

        var stdout = Out(await unit.RunAsync($"""
            echo "home:$HOME"
            echo "mode:$(stat -c %a '{file}')"
            echo "refresh:$(grep -c refresh '{file}')"
            echo "access:$(grep -c '{AgyCoderBed.Access}' '{file}')"
            echo "email:$(grep -c someone '{file}')"
            echo "gemini:$(find "$HOME/.gemini" -type f | grep -Eic 'token|oauth|credential')"
            echo "real:$( [ -e '{unit.Real}' ] && echo visible || echo hidden)"
            """));

        Said(stdout, "home").Should().Be(home);
        Said(stdout, "mode").Should().Be("600", "AG-R1");
        Said(stdout, "refresh").Should().Be("0", "AG-R2: the copy holds no refresh token");
        Said(stdout, "access").Should().Be("1");
        Said(stdout, "email").Should().Be("0", "only the fields of the recipe are kept");
        Said(stdout, "gemini").Should().Be("1", "the only sign-in file there");
        Said(stdout, "real").Should().Be("hidden", "the real file is not in the unit");
        File.ReadAllText(unit.Real).Should().Contain(AgyCoderBed.Refresh, "the real file is read, never written: it still holds its refresh token");
    }

    [Fact]
    public async Task M14_ARealTokenThatIsNotExpired_IsRefreshedThroughAScratchCopyMadeStale_TheRealFileIsNeverTouched()
    {
        // Three minutes left: less than the unit's end and the margin (a minute of turn, a minute of backstop, five of margin). agy refreshes only a token that is EXPIRED (measured), so coai makes the token of its OWN scratch copy stale before the unit runs.
        await using var unit = await AgyUnit.CreateAsync(realExpiry: DateTime.UtcNow.AddMinutes(3));
        unit.Bed.Inner.UseJobsFolderWithAnotherJob();
        var realBytes = File.ReadAllBytes(unit.Real);
        var realTime = File.GetLastWriteTimeUtc(unit.Real);

        var outcome = await unit.RunAsync("unused", asked: unit.Bed.Request(RoleJobWorld.FakeCli, "emit", "started"));

        outcome.Should().BeOfType<CoderTurnOutcome.Finished>(outcome is CoderTurnOutcome.Refused refused ? refused.Sentence : string.Empty);
        var copy = File.ReadAllText(AgyCoderUnit.SignInFile(unit.Bed.Job));
        copy.Should().Contain("made-up-agy-access-token-refreshed", "the coder's copy was cut from the file the refresh unit rewrote").And.NotContain("refresh_token");
        File.ReadAllBytes(unit.Real).Should().Equal(realBytes, "the real file is read, never written");
        File.GetLastWriteTimeUtc(unit.Real).Should().Be(realTime);
        unit.SignIns.All().Single().Refreshes.Should().Be(1, "the refresh is counted");
        Directory.Exists(unit.Bed.Job.RefreshFolder).Should().BeFalse("the scratch copy, with the full file in it, is deleted before the coder starts");
    }

    [Fact]
    public async Task D4_TheEnvironmentInsideTheUnit_IsExactlyTheAllowList_ByName_AndNoSecretIsInAnyRecordedArgv()
    {
        Environment.SetEnvironmentVariable("COAI_AGY_CANARY", "canary-value-of-the-parent");
        try
        {
            await using var unit = await AgyUnit.CreateAsync();
            var allowed = AgyCoderBed.Vendor().Environment(unit.Bed.Host, unit.Bed.Job).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToList();

            var stdout = Out(await unit.RunAsync("""env | sed -n 's/^\([A-Za-z_][A-Za-z0-9_]*\)=.*/\1/p' | grep -vxE 'PWD|OLDPWD|SHLVL|_' | sort | tr '\n' ' '; echo; env | grep -c canary; true"""));

            stdout.Split('\n')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Should().Equal(allowed, "compared name by name, from inside a real unit");
            allowed.Should().NotContain(name => name.Contains("TOKEN", StringComparison.Ordinal) || name.Contains("KEY", StringComparison.Ordinal) || name.Contains("OAUTH", StringComparison.Ordinal) || name.Contains("GEMINI", StringComparison.Ordinal) || name.Contains("ANTIGRAVITY", StringComparison.Ordinal), "agy gets no variable for its sign-in");
            stdout.Split('\n')[1].Trim().Should().Be("0");
            var argv = string.Join('\n', unit.Bed.Launcher.Requests.SelectMany(request => request.Arguments));
            argv.Should().NotContain("canary-value-of-the-parent").And.NotContain(AgyCoderBed.Access).And.NotContain(AgyCoderBed.Refresh);
        }
        finally
        {
            Environment.SetEnvironmentVariable("COAI_AGY_CANARY", null);
        }
    }

    // ---------- d6: the prompt ----------

    private static string Repo(params string[] parts) => Path.Combine([RepoPaths.Root(), "src_mcp", "src", "Roles", "prompts", .. parts]);

    private static BoundaryJob JobOf(CoderRig rig, RoleJobRecord job)
    {
        var tree = new CoaiMcp.Runners.Worktrees.CoderTree(rig.WorktreeOf(job), rig.Repo, string.Empty);

        return BoundaryJob.ForCoder(job.JobId, tree, rig.JobFolder(job));
    }

    [Fact]
    public async Task TheSignInInTheShapeOfTheRealFile_NineFractionDigitsAndAPlusOffset_PassesTheCopyRowAndTheLaunchIsAdmitted()
    {
        // The first real run found it: the copy is written as JSON, which spells the plus of the offset as \u002B, and the row inside the unit read the time with date(1).
        await using var unit = await AgyUnit.CreateAsync(realExpiry: DateTime.UtcNow.AddHours(2), realShape: true);

        var outcome = await unit.RunAsync("echo ran");

        outcome.Should().BeOfType<CoderTurnOutcome.Finished>(outcome.ToString());
    }
}
