using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s3 t3 (security): <see cref="ChecksAtBase"/> resolves the checks of a coder job through <see cref="ToolchainResolve"/> — the file at the base, or the manifests of the base and of the head, all read from the MAIN repository's objects — and a coder still cannot change its own checks.
/// Real units, real git, a fixture repository per test (skipped where there is no systemd user manager).
/// </summary>
[Collection("fakecli-env")]
public sealed class ADetectedChecksOfACoderJobTests
{
    private const string Library = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>";

    private const string NodeLock = "{ \"name\": \"p\", \"version\": \"1.0.0\", \"lockfileVersion\": 3, \"requires\": true, \"packages\": { \"\": { \"name\": \"p\", \"version\": \"1.0.0\" } } }";

    private const string NodePackage = "{ \"name\": \"p\", \"version\": \"1.0.0\", \"private\": true, \"type\": \"module\", \"scripts\": { \"build\": \"node -e 0\", \"test\": \"node --test\" } }";

    private const string NodeHomeVariable = "COAI_NODE_UNIT_HOME";

    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    private static ChecksAtBase Checks(BoundaryBed bed, BoundaryHost? host = null, string? detect = null) =>
        new(new GitHistory(bed.Launcher), new CheckRunner(bed.Launcher, bed.Boundary(host: host))) { Environment = name => name == ToolchainResolve.DetectVariable ? detect : null };

    private static async Task<CheckResult> RunAsync(BoundaryBed bed, ChecksAtBase checks)
    {
        using var logs = TempDir.For("coai-dc-logs-");

        return await checks.RunCoderJobAsync(new DiskWorkFolder(bed.Worktree), bed.BaseSha, bed.Job, logs.At("run"), 2);
    }

    /// <summary>Writes files into the worktree and commits them there: the head commit coai would have made.</summary>
    private static async Task CommitHeadAsync(BoundaryBed bed, IReadOnlyDictionary<string, string?> changes)
    {
        foreach (var (name, text) in changes)
        {
            var path = Path.Combine(bed.Worktree, name);
            if (text is null)
            {
                File.Delete(path);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllTextAsync(path, text);
            }
        }

        foreach (var args in new[] { new[] { "add", "-A" }, ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-q", "-m", "head"] })
        {
            var done = await bed.Launcher.RunAsync(new ProcessRequest("git", args, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60) });
            done.ExitCode.Should().Be(0, done.StdErr);
        }
    }

    // ---- d1 (T1): detected steps in real units, to green ----

    [Fact]
    public async Task T1_ADotnetUnitWithNoFile_RunsTheDetectedSteps_InRealUnits_AndEndsGreen()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync(files: new Dictionary<string, string> { ["App.csproj"] = Library, ["Class1.cs"] = "public class Class1 { }\n" });

        var result = await RunAsync(bed, Checks(bed));

        result.Green.Should().BeTrue(result.Note);
        result.Steps.Select(step => step.Step.Wire()).Should().Equal("restore", "build");
        result.Steps.Select(step => step.Argv[1]).Should().Equal("restore", "build");
        result.Steps.Select(step => step.Boundary.Network).Should().Equal("host", "none");
        result.Toolchain.Should().NotBeNull().And.Match<ResolvedToolchain>(toolchain => toolchain.Source == ToolchainSource.Detected && toolchain.Projects.Single().Id == "App.csproj");
    }

    // ---- d2 (D3): what the head does to the definitions is REPORTED and its own definitions run (owner decision 2026-11-26); only what cannot be run is refused ----

    [Fact]
    public async Task D3_AHeadThatDeletesTheTestScript_LosesTheTestStep_TheLossIsReported_NothingIsGreen()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync(files: new Dictionary<string, string> { ["package.json"] = NodePackage, ["package-lock.json"] = NodeLock });
        await CommitHeadAsync(bed, new Dictionary<string, string?> { ["package.json"] = NodePackage.Replace(", \"test\": \"node --test\"", string.Empty, StringComparison.Ordinal) });

        var result = await RunAsync(bed, Checks(bed));

        result.Green.Should().BeFalse("a repository with no step left to run is never green");
        result.State.Should().NotBe(CheckState.ToolchainRefused);
        (result.Note + string.Join(' ', result.Toolchain?.Changes.LostSteps ?? [])).Should().Contain("removed test of package.json");
    }

    [Fact]
    public async Task D3_AHeadThatAddsAToolchainFile_IsReportedAsAdded_AndTheHeadsFileRuns()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync(files: new Dictionary<string, string> { ["App.csproj"] = Library, ["Class1.cs"] = "public class Class1 { }\n" });
        await CommitHeadAsync(bed, new Dictionary<string, string?> { [".coai/toolchain.yaml"] = ToolchainFixture.Shell("echo ran-the-new-file > the-new-file-ran", "true") });

        var result = await RunAsync(bed, Checks(bed));

        result.ToolchainChange.Should().Be(ToolchainChange.Added);
        result.Note.Should().Contain("added");
        result.Toolchain!.Source.Should().Be(ToolchainSource.File, "the head's file is the file that runs");
        result.Steps.Select(step => step.Step.Wire()).Should().Equal("build", "test");
        File.Exists(Path.Combine(bed.Worktree, "the-new-file-ran")).Should().BeTrue("the head's own build command ran");
    }
}
