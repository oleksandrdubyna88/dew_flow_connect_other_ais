using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.Keys;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s7 t6 (judgement S3 and S4, SPEC C2 item 3, risks A11 and A12): the sign-in of a vendor that signs in with a file is a COPY made for the job. The copy holds the recipe's fields and a placeholder where the refresh token was (codex) or nothing of it (agy), is mode 0600 in a
/// folder of mode 0700, and is gated before every launch on the access token's expiry; a refresh runs in a unit of its own, on a scratch home that holds the full copy and that no other unit sees, only when the real file lacks the margin; the real file is opened for reading only and
/// its hash and time go into the envelope; and the token texts of EVERY copy of the job are searched for in what the coder commits.
/// </summary>
/// <remarks>
/// Every token here is made up. Nothing touches the real home: the stand-in is a temp folder (<see cref="CoderBed"/>), and a real vendor's CLI is never started — the program of a refresh is the fake CLI.
/// </remarks>
public sealed class ASignInCopyTests
{
    private const string Access = "made-up-access-token-one";

    private const string IdToken = "made-up-id-token-one";

    private const string Refresh = "made-up-refresh-token-one";

    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);

    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.Works(out var why), why);

    /// <summary>The cases that start a unit with a mount namespace: a CI runner whose kernel refuses one (exit 226) refuses the preflight of every such unit, so they are skipped there, with the reason.</summary>
    private static void NeedASandbox() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    /// <summary>What a codex-shaped recipe is: the access and id tokens kept, the refresh token a placeholder, the gate on the access token's <c>exp</c> with a margin of an hour, no refresh step.</summary>
    private static CoderSignInRecipe.CopyForJob CodexLike() =>
        new(".probe/auth.json", ["tokens/access_token", "tokens/id_token"], new Dictionary<string, string> { ["tokens/refresh_token"] = SignInCopy.Placeholder }, string.Empty, "CX-R1")
        {
            ExpiryField = "tokens/access_token",
            ExpiryIsJwt = true,
            Margin = TimeSpan.FromMinutes(60),
            TokenFields = ["tokens/access_token", "tokens/id_token"],
        };

    /// <summary>What an agy-shaped recipe is: the access token and its expiry kept, no refresh token at all, a margin of five minutes, a refresh step that needs no model, a fresh copy for every turn.</summary>
    private static CoderSignInRecipe.CopyForJob AgyLike(params string[] refreshArgv) =>
        new(".probe/auth.json", ["token/access_token", "token/expiry"], new Dictionary<string, string>(), "models", "AG-R2")
        {
            ExpiryField = "token/expiry",
            Margin = TimeSpan.FromMinutes(5),
            TokenFields = ["token/access_token"],
            RefreshArgv = refreshArgv,
            FreshForEveryTurn = true,
        };

    private static string Jwt(DateTime expires) =>
        $"{B64("{\"alg\":\"none\"}")}.{B64($"{{\"exp\":{new DateTimeOffset(expires).ToUnixTimeSeconds()}}}")}.{B64("sig")}";

    private static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string CodexFile(DateTime expires, string access = "") =>
        new JsonObject
        {
            ["OPENAI_API_KEY"] = "made-up-api-key-must-not-be-copied",
            ["account"] = "someone",
            ["tokens"] = new JsonObject { ["access_token"] = access.Length > 0 ? access : Jwt(expires), ["id_token"] = IdToken, ["refresh_token"] = Refresh },
        }.ToJsonString();

    private static string AgyFile(DateTime expires, string access = Access) =>
        new JsonObject
        {
            ["token"] = new JsonObject { ["access_token"] = access, ["refresh_token"] = Refresh, ["expiry"] = expires.ToString("O"), ["token_type"] = "Bearer" },
            ["extra"] = "must not be copied",
        }.ToJsonString();

    // ---------- the copy ----------

    [Fact]
    [SupportedOSPlatform("linux")]
    public void TheCopy_HoldsOnlyWhatTheRecipeKeeps_ThePlaceholderStandsWhereTheRefreshTokenWas_AndTheModesAre0600In0700()
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "the temp root of macOS is behind a link (/var is /private/var), and the product refuses a home that is not at its own real path; the coder runs on Linux only");
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Unix file modes do not exist on Windows");
        using var dir = TempDir.For("sic-");
        var real = Path.Combine(dir.Path, "real.json");
        File.WriteAllText(real, CodexFile(Now.AddHours(3)));
        var copy = Path.Combine(dir.Path, "home", ".probe", "auth.json");

        Directory.CreateDirectory(Path.Combine(dir.Path, "home"));
        var made = SignInCopy.Make(CodexLike(), real, copy, Path.Combine(dir.Path, "home"));

        made.Should().BeOfType<SignInCopyResult.Made>();
        var text = File.ReadAllText(copy);
        text.Should().NotContain(Refresh, "the refresh token never reaches the coder's home").And.NotContain("made-up-api-key").And.NotContain("someone");
        var root = JsonNode.Parse(text)!.AsObject();
        root["tokens"]!["refresh_token"]!.GetValue<string>().Should().Be(SignInCopy.Placeholder);
        root["tokens"]!["id_token"]!.GetValue<string>().Should().Be(IdToken);
        root.Select(pair => pair.Key).Should().BeEquivalentTo(["tokens"]);
        File.GetUnixFileMode(copy).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.GetUnixFileMode(Path.GetDirectoryName(copy)!).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    // ---------- the gate ----------

    [Theory]
    [InlineData(180, 60, true)]
    [InlineData(121, 60, true)]
    [InlineData(119, 60, false)]
    [InlineData(10, 60, false)]
    public void TheCodexGate_NeedsTheUnitsEndPlusAnHour_AndRefusesOnLess(int minutesLeft, int runtimeMinutes, bool launches)
    {
        var expiry = SignInCopy.ExpiryOf(CodexLike(), JsonNode.Parse(CodexFile(Now.AddMinutes(minutesLeft)))!.AsObject());

        var said = SignInCopy.Gate(CodexLike(), expiry, Now, TimeSpan.FromMinutes(runtimeMinutes), "codex");

        (said.Length == 0).Should().Be(launches, said);
        said.Should().NotContain(Refresh).And.NotContain(IdToken);
    }

    [Fact]
    public async Task TheScratchHome_IsNotInTheCodersUnit_WhateverItHolds()
    {
        NeedASandbox();
        await using var bed = await CoderBed.CreateAsync();
        var others = bed.Inner.UseJobsFolderWithAnotherJob();
        var scratch = bed.Job.RefreshFolder;
        Directory.CreateDirectory(scratch);
        await File.WriteAllTextAsync(Path.Combine(scratch, "full-copy.json"), "made-up-full-copy\n", TestContext.Current.CancellationToken);

        var run = await bed.RunLaunchAsync(bed.Shell($"if [ -e {scratch} ] || [ -e {Path.Combine(scratch, "full-copy.json")} ]; then echo sees-the-full-copy; else echo hidden-full-copy; fi"));

        run.Result.StdOut.Should().Contain("hidden-full-copy").And.NotContain("sees-the-full-copy");
        File.Exists(Path.Combine(scratch, "full-copy.json")).Should().BeTrue("a positive control: it is there on the host");
        File.Exists(others).Should().BeTrue();
    }

    // ---------- every copy's tokens are searched for in what the coder commits (K3, C2) ----------

    [Fact]
    public async Task ATokenOfTheCopy_InAFileTheCoderWrote_StopsTheCommit_NamesNoText_AndStagesNothing()
    {
        var (world, tree, git, before) = await StartAsync(CoderTestBed.JobId(31));
        await using var _ = world;
        await File.WriteAllTextAsync(Path.Combine(tree.Root, "leak.txt"), $"here: {Access}\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(tree.Root, "honest.txt"), "honest work\n", TestContext.Current.CancellationToken);

        var made = await CoderCommits.CommitAsync(git, tree, "turn", TestContext.Current.CancellationToken, tokens: Tokens(Access));

        made.Failure.Should().NotBeNull();
        made.Failure!.Stop.Should().Be("coder-boundary");
        made.Failure.Reason.Should().NotContain(Access).And.Contain("sign-in");
        (await CoderCommits.HeadAsync(git, tree, TestContext.Current.CancellationToken)).Head.Should().Be(before, "nothing was committed");
        (await git.InCoderTreeAsync(tree, ["ls-files", "--stage"], TestContext.Current.CancellationToken)).Out.Should().NotContain("leak.txt").And.NotContain("honest.txt");
    }

    [Fact]
    public async Task ATokenOfTheCopy_InAFileWhoseWorkingTreeEncodingIsNotWhatGitCommits_IsFoundInTheStagedBlob_AndTheIndexIsEmptyAgain()
    {
        var (world, tree, git, before) = await StartAsync(CoderTestBed.JobId(33));
        await using var _ = world;
        await File.WriteAllTextAsync(Path.Combine(tree.Root, ".gitattributes"), "leak.txt working-tree-encoding=UTF-16LE\n", TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(tree.Root, "leak.txt"), Encoding.Unicode.GetBytes($"{Access}\n"), TestContext.Current.CancellationToken);

        var made = await CoderCommits.CommitAsync(git, tree, "turn", TestContext.Current.CancellationToken, tokens: Tokens(Access));

        made.Failure.Should().NotBeNull("the blob git commits is UTF-8 and holds the exact text, which the bytes on disk (UTF-16) do not");
        (await CoderCommits.HeadAsync(git, tree, TestContext.Current.CancellationToken)).Head.Should().Be(before);
        (await git.InCoderTreeAsync(tree, ["diff", "--cached", "--name-only"], TestContext.Current.CancellationToken)).Out.Should().BeEmpty("what was staged is unstaged again");
    }

    [Fact]
    public async Task TheLayer_KeepsTheTokensOfACopyItDeleted_AndOfTheFileAsTheVendorRewroteIt()
    {
        NeedAUserManager();
        await using var bed = await CoderBed.CreateAsync();
        var vendor = new CopyVendor("probe", AgyLike("set-json-field", "x", "y", "z"));
        Write(bed, AgyFile(Now.AddHours(5)));
        var layer = new CoderOsLayer(bed.Job, bed.Turns(), bed.Launcher);
        (await bed.Boundary().For(vendor).PrepareSignInAsync(bed.Job, FakeCliInvocations.Exe, TimeSpan.FromMinutes(30), layer.SignIns, Now, TestContext.Current.CancellationToken)).Should().BeEmpty();
        var copy = Path.Combine(bed.Job.CoderHomeOf("probe"), ".probe", "auth.json");
        // agy rewrites its file during a turn: a new access token, a new refresh token — a name the real file never held.
        File.WriteAllText(copy, AgyFile(Now.AddHours(5), access: "made-up-rewritten-access"));

        layer.LeaveVendor(vendor).Should().BeEmpty();

        File.Exists(copy).Should().BeFalse("the copy of the vendor the job left is deleted before the next vendor starts");
        layer.SignInTokens().Select(secret => secret.IsIn("here: made-up-rewritten-access"u8)).Should().Contain(true, "the token the vendor wrote is still searched for");
        layer.SignInTokens().Select(secret => secret.IsIn(Encoding.UTF8.GetBytes($"and {Access}"))).Should().Contain(true, "so is the one the copy was made with");
        layer.SignInTokens().Select(secret => secret.Id).Should().OnlyContain(id => id.StartsWith("sign-in-probe-", StringComparison.Ordinal), "a token is named by an id, never by its text");
    }

    // ---------- the fourth security verify (M8, M10, C3) ----------

    [Fact]
    [SupportedOSPlatform("linux")]
    public void ALinkTwoNamesAbove_AFolderThatIsNotThereYet_DoesNotLeadTheCopyOutOfTheHome()
    {
        // agy's file is two names deep (.gemini/antigravity-cli/...): the link is at the FIRST name, and the second folder is not there yet, so a make of the whole path would follow the link.
        using var dir = TempDir.For("sic-");
        var real = Path.Combine(dir.Path, "real.json");
        File.WriteAllText(real, AgyFile(Now.AddHours(3)));
        var home = Path.Combine(dir.Path, "home");
        var outside = Path.Combine(dir.Path, "outside");
        Directory.CreateDirectory(home);
        Directory.CreateDirectory(outside);
        Directory.CreateSymbolicLink(Path.Combine(home, ".gemini"), outside);

        var made = SignInCopy.Make(AgyLike(), real, Path.Combine(home, ".gemini", "antigravity-cli", "token.json"), home);

        made.Should().BeOfType<SignInCopyResult.Refused>();
        Directory.GetFileSystemEntries(outside).Should().BeEmpty("no folder and no file was made through the link");
    }

    [Fact]
    [SupportedOSPlatform("linux")]
    public void AHomeThatIsALink_IsRefused_ForTheCopy_AndForTheDelete_AndNothingIsWrittenOrDeletedThroughIt()
    {
        using var dir = TempDir.For("sic-");
        var real = Path.Combine(dir.Path, "real.json");
        File.WriteAllText(real, CodexFile(Now.AddHours(3)));
        var target = Path.Combine(dir.Path, "elsewhere");
        Directory.CreateDirectory(Path.Combine(target, ".probe"));
        File.WriteAllText(Path.Combine(target, ".probe", "auth.json"), "made-up-file-of-another-folder");
        var home = Path.Combine(dir.Path, "home");
        Directory.CreateSymbolicLink(home, target);

        SignInCopy.HomeProblem(home).Should().Contain("not a real folder");
        SignInCopy.Make(CodexLike(), real, Path.Combine(home, ".probe", "auth.json"), home).Should().BeOfType<SignInCopyResult.Refused>().Which.Sentence.Should().Contain("home");
        CoderSignInCopy.Remove(home, Path.Combine(home, ".probe", "auth.json")).Should().Contain("not a real folder");

        File.ReadAllText(Path.Combine(target, ".probe", "auth.json")).Should().Be("made-up-file-of-another-folder", "the file behind the link was neither overwritten nor deleted");
    }

    [Fact]
    public void TheHomesOfTwoVendors_AreTwoFolders_AndEachUnitBindsItsOwnVendorFolderAndNotTheOthers()
    {
        using var dir = TempDir.For("sic-");
        var job = new BoundaryJob("job-x", new CoaiMcp.Runners.Worktrees.CoderTree(Path.Combine(dir.Path, "wt"), Path.Combine(dir.Path, "main"), string.Empty), Path.Combine(dir.Path, "jobs", "job-x"), NetworkChoice.None("t"), NetworkChoice.None("t"), 100);
        var host = BoundaryHost.Current() with { RealHome = "/nonexistent/coai-real-home" };
        var program = new CoderProgram("/usr/bin/true", string.Empty, string.Empty);

        job.CoderHomeOf("codex").Should().Be(Path.Combine(job.JobRoot, "coder", "codex", "home"));
        job.CoderHomeOf("agy").Should().Be(Path.Combine(job.JobRoot, "coder", "agy", "home"));
        job.CoderHomeFolder.Should().Be(Path.Combine(job.JobRoot, "coder", "claude", "home"));
        var codex = CoderUnit.Properties(host, job, program, TimeSpan.FromMinutes(5), "codex");
        var agy = CoderUnit.Properties(host, job, program, TimeSpan.FromMinutes(5), "agy");

        codex.Should().Contain($"BindPaths={job.CoderVendorFolder("codex")}").And.NotContain(property => property.Contains(job.CoderVendorFolder("agy"), StringComparison.Ordinal));
        agy.Should().Contain($"BindPaths={job.CoderVendorFolder("agy")}").And.NotContain(property => property.Contains(job.CoderVendorFolder("codex"), StringComparison.Ordinal));
        codex.Should().NotContain($"BindPaths={job.CoderFolder}", "the whole coder folder of the job is bound by no unit");
        CoderUnit.Environment(host, job, "codex").Should().Contain(new KeyValuePair<string, string>("HOME", job.CoderHomeOf("codex")));
        CoderUnit.Environment(host, job, "agy").Should().Contain(new KeyValuePair<string, string>("HOME", job.CoderHomeOf("agy")));
    }

    // ---------- helpers ----------

    private static string RealFile(CoderBed bed) => Path.Combine(bed.RealHome, ".probe", "auth.json");

    private static void Write(CoderBed bed, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(RealFile(bed))!);
        File.WriteAllText(RealFile(bed), text);
    }

    private static IReadOnlyList<ClaudeKeySecret> Tokens(params string[] texts) => [.. texts.Select((text, index) => new ClaudeKeySecret($"sign-in-test-{index + 1}", text))];

    private static async Task<(CoderSubmoduleWorld World, CoaiMcp.Runners.Worktrees.CoderTree Tree, CoaiMcp.Runners.Collecting.GitHistory Git, string Head)> StartAsync(string job)
    {
        var world = await CoderSubmoduleWorld.CreateAsync();
        foreach (var (key, value) in new[] { ("user.email", "t@t"), ("user.name", "t"), ("commit.gpgsign", "false") })
        {
            await world.Launcher.RunAsync(new ProcessRequest("git", ["config", key, value], world.Main.Path), TestContext.Current.CancellationToken);
        }

        var tree = await world.WorktreeAsync(job);
        var git = new CoaiMcp.Runners.Collecting.GitHistory(world.Launcher);

        return (world, tree, git, (await CoderCommits.HeadAsync(git, tree, TestContext.Current.CancellationToken)).Head);
    }

    /// <summary>A vendor that stands in for codex or agy: claude's argv, probe and unit (the fake CLI answers as claude), its own id and home folder, and the recipe a test gives it.</summary>
    private sealed class CopyVendor(string id, CoderSignInRecipe recipe) : ICoderVendor
    {
        public string Id => id;

        public string PromptId => $"coder-copy-{id}";

        public string PromptResource => CoderVendors.Claude.PromptResource;

        public CoderSignInRecipe SignIn => recipe;

        public IConsultantRuntime Runtime => new ClaudeConsultant(new ClaudeRuntime(), id);

        public string FixClause => "you run no command of your own";

        public bool PointsAtInstructionBlock => true;

        public CoderTurnVerdict CheckTurn(ProcessResult process, string expectedSession) => new CoderTurnVerdict.Fine();

        public Task<CoderCapability> ProbeAsync(IProcessLauncher launcher, string executable, string workingDirectory, CancellationToken ct) => CoderVendors.Claude.ProbeAsync(launcher, executable, workingDirectory, ct);

        public IReadOnlyList<string> FreshArgv(string model, string worktree) => CoderVendors.Claude.FreshArgv(model, worktree);

        public IReadOnlyList<string> ResumedArgv(string model, string worktree, string sessionId) => CoderVendors.Claude.ResumedArgv(model, worktree, sessionId);

        public IReadOnlyList<string> UnitProperties(BoundaryHost host, BoundaryJob job, CoderProgram program, TimeSpan runtimeMax) => CoderUnit.Properties(host, job, program, runtimeMax, id);

        public string WorkingDirectory(BoundaryJob job) => CoderVendors.Claude.WorkingDirectory(job);

        public IReadOnlyList<KeyValuePair<string, string>> Environment(BoundaryHost host, BoundaryJob job) => CoderUnit.Environment(host, job, id);

        public CoderHomeLayout Home(BoundaryJob job) => new(job.CoderHomeOf(id), Path.Combine(job.CoderHomeOf(id), ".probe", "auth.json"), [.. job.CoderFoldersOf(id), Path.Combine(job.CoderHomeOf(id), ".probe")]);

        public CoderProgram Program(string executable, string path, BoundaryJob job) => CoderVendors.Claude.Program(executable, path, job);
    }
}
