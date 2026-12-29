using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The claude coder's write launch: the measured flag set R11, in the job's worktree, resumable only with a handle bound to that job and that
/// worktree, and no other launch can carry <c>acceptEdits</c> (epoch 3 E2 s2 t3, d1 and d2).
/// </summary>
/// <remarks>
/// <para><b>These assert what is SENT, not what it does.</b> A flag in an argv is a request to the CLI. That <c>--restricted</c> with this tool list
/// stops a write outside the worktree, a shell, a read outside and a write through a symlink is a measurement of claude 2.1.330, fresh and resumed
/// (<c>v2/spikes/RESULTS_coder_write_boundary.md</c>, rows R11 to R11l and the t3 section); a unit test only sees the argv, so the golden below is
/// the whole list, in order, spelled the way that measurement spelled it.</para>
/// <para>The worktree paths are made up and never opened: <c>Build</c> is pure, and <see cref="CoderWorktree"/> (t2) is what makes the folder.</para>
/// </remarks>
public sealed class ClaudeCoderLaunchTests
{
    private const string Session = "67289235-65f7-40b5-9532-e63515d90f30";
    private const string Model = "claude-opus-5";
    private const string Job = "job-a";
    private const string OtherJob = "job-b";

    private static readonly string Root = Path.GetFullPath("coder-root");

    private static string Tree(string job, string? root = null) => Path.Combine(root ?? Root, CoderWorktree.FolderOf(job));

    private static LaunchConfinement.Coder Coder(string job = Job, string? root = null, CoderHandle? resume = null) =>
        new(job, Tree(job, root)) { Resume = resume ?? CoderHandle.None };

    private static ConsultantLaunch Launch(LaunchConfinement.Coder coder, string model = "", ClaudeCapability? cli = null) =>
        new(Path.GetFullPath("main-checkout"), "make the change", string.Empty, Path.GetFullPath("answers"),
            new ReviewerSettings("claude") { Model = model, ClaudeCli = cli ?? ClaudeCapability.WithRestricted })
        {
            Confinement = coder,
        };

    private static ClaudeConsultant Claude() => new(new ClaudeRuntime());

    private static string[] Measured(string tree) =>
    [
        "-p", "--output-format", "json", "--restricted", "--tools", "Read,Edit,Write,Glob,Grep", "--permission-mode", "acceptEdits",
        "--permission-prompts", "none", "--strict-mcp-config", "--add-dir", tree,
    ];

    // ---------- d1: the argv ----------

    [Fact]
    public void AFirstCoderTurn_IsTheMeasuredFlagSetR11_InTheWorktree()
    {
        var launch = Claude().Build(Launch(Coder()));

        launch.Request.Arguments.Should().Equal(Measured(Tree(Job)));
        launch.Request.WorkingDirectory.Should().Be(Tree(Job), "the cwd is the worktree");
        launch.Role.Should().Be(CoderLaunches.Role);
        launch.Request.StdIn.Should().Be("make the change", "the prompt travels on stdin, never in argv");
    }

    // ---------- d1: the handle is bound to the job and the worktree ----------

    [Fact]
    public async Task AHandleOfAnotherJob_IsRefusedBeforeAnyProcessStarts()
    {
        var anothers = CoderHandle.Bind(Coder(OtherJob), Session);
        var launch = Launch(Coder(Job, resume: anothers));

        var build = () => Claude().Build(launch);
        build.Should().Throw<ArgumentException>().WithMessage("*another job*");

        var launcher = new WatchedLauncher(new ProcessLauncher(), AnAcceptableClaude);
        var prepared = await Claude().PrepareAsync(launch, launcher, TestContext.Current.CancellationToken);

        var refused = prepared.Should().BeOfType<ConsultantPreparation.Refused>().Subject;
        refused.Failure.Should().BeOfType<ConsultFailure.LaunchRefused>().Which.Said.Should().Contain("another job");
        launcher.Requests.Should().BeEmpty("the handle is checked before the CLI is even asked its version");
    }

    [Fact]
    public void AWorktreeThatIsNotTheFolderOfTheJob_IsRefused()
    {
        CoderLaunches.WhyNot(new LaunchConfinement.Coder(Job, Tree(OtherJob))).Should().Contain("not the worktree of job");
        CoderLaunches.WhyNot(new LaunchConfinement.Coder(Job, Path.Combine("relative", CoderWorktree.FolderOf(Job)))).Should().Contain("absolute");
        CoderLaunches.WhyNot(Coder()).Should().BeEmpty("the folder coai makes for a job is the one a launch may stand in");
    }

    [Fact]
    public void ACoderLaunchNobodyPrepared_IsRefused_NeverBuiltWithAWeakerBoundary()
    {
        var unprepared = () => Claude().Build(Launch(Coder(), cli: ClaudeCapability.Unprobed));
        var withoutTheFlag = () => Claude().Build(Launch(Coder(), cli: ClaudeCapability.NoRestricted));

        unprepared.Should().Throw<ArgumentException>().WithMessage("*PrepareAsync*");
        withoutTheFlag.Should().Throw<ArgumentException>("a coder is never launched without --restricted");
    }

    // ---------- d2: acceptEdits cannot reach a consult or a question launch ----------

    [Fact]
    public void NoConsultOrQuestionLaunch_CarriesAWriteFlag()
    {
        var consult = new ConsultantLaunch(Path.GetFullPath("main-checkout"), "q", string.Empty, Path.GetFullPath("answers"),
            new ReviewerSettings("claude") { ClaudeCli = ClaudeCapability.WithRestricted });
        var argvs = new List<IReadOnlyList<string>> { Claude().Build(consult).Request.Arguments };
        foreach (var grant in (CapabilityGrant[])[CapabilityGrant.None, CapabilityGrant.Disk(Path.GetFullPath("alpha")), CapabilityGrant.Web])
        {
            var plan = (Confinement.Planned)ConfinementPlanner.Plan("claude", grant);
            argvs.Add(Claude().Build(consult with { Confinement = new LaunchConfinement.Planned(plan), ScratchDir = Path.GetFullPath("scratch") }).Request.Arguments);
        }

        argvs.Should().HaveCount(4);
        foreach (var argv in argvs)
        {
            argv.Should().NotContain(["acceptEdits", "--permission-prompts", "Edit", "Write"]).And.NotContain(a => a.Contains("Edit,", StringComparison.Ordinal));
        }
    }

    // ---------- d5: claude only ----------

    private static readonly string[] Others = ["codex", "antigravity", "local", "api", "vibe", "kimi"];

    // codex has a coder of its own since epoch 3 E3 s5 t2 (ACodexCoderLaunchTests) and agy since s6 (AAgyCoderLaunchTests); every other runtime is still refused a write launch. Both stay in Others so the scan below still sees every runtime.
    public static TheoryData<string> OtherVendors() => [.. Others.Where(vendor => vendor is not ("codex" or "antigravity"))];

    private static IConsultantRuntime Adapter(string vendor) => vendor switch
    {
        "codex" => new CodexConsultant(new CodexRuntime()),
        "antigravity" => new AntigravityConsultant(new AntigravityRuntime()),
        "local" => new LocalConsultant(new LocalRuntime("local", "http://127.0.0.1:11434/v1"), "local"),
        "api" => new ApiConsultant(new ApiRuntime("grok", "https://api.x.ai/v1"), "grok", "grok"),
        "vibe" => new Runners.Vibe.VibeConsultant(new Runners.Vibe.VibeRuntime("vibe", Runners.Platform.HostKind.Windows)),
        "kimi" => new Runners.Kimi.KimiConsultant(new Runners.Kimi.KimiRuntime("kimi", Runners.Platform.HostKind.Windows,
            new Runners.Kimi.KimiSeams(root => Runners.Kimi.KimiPlaces.ForShim(root, Path.GetFullPath("persons-bin")), () => ("coai-mcp", [])))),
        _ => throw new ArgumentOutOfRangeException(nameof(vendor), vendor, null),
    };

    [Theory]
    [MemberData(nameof(OtherVendors))]
    public async Task AVendorOtherThanClaude_IsRefusedAWriteLaunch_WithTheSentence(string vendor)
    {
        var adapter = Adapter(vendor);
        var launch = Launch(Coder());

        var prepared = await adapter.PrepareAsync(launch, new WatchedLauncher(new ProcessLauncher(), AnAcceptableClaude), TestContext.Current.CancellationToken);

        var refused = prepared.Should().BeOfType<ConsultantPreparation.Refused>(vendor).Subject;
        refused.Failure.Should().BeOfType<ConsultFailure.VendorRefused>().Which.Said.Should().Be(CoderLaunches.NoCoderLaunch);
        CoderLaunches.NoCoderLaunch.Should().Contain("no coder launch").And.NotContain("claude only");

        var build = () => adapter.Build(launch);
        build.Should().Throw<ArgumentException>().WithMessage("*no coder launch*", $"{vendor}: reaching Build with a coder launch is a contract violation");
    }

    // ---------- the capability, asked before the launch ----------

    private static ProcessResult Printed(string stdout, int exit = 0) => new(exit, stdout, string.Empty, false);

    private static string Help(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", name));

    /// <summary>A claude 2.1.330 that answers <c>--version</c> and <c>--help</c> and starts nothing else.</summary>
    private static ProcessResult? AnAcceptableClaude(ProcessRequest request) => request.Arguments switch
    {
        ["--version"] => Printed("2.1.330 (Claude Code)\n"),
        ["--help"] => Printed(Help("help-2.1.330-wsl.txt")),
        _ => throw new InvalidOperationException($"a capability check started a turn: {string.Join(' ', request.Arguments)}"),
    };

    [Theory]
    [InlineData("2.1.329 (Claude Code)\n", "2.1.329")]
    [InlineData("9.0.0 (Claude Code)\n", "9.0.0")]
    [InlineData("a banner and no release\n", "unknown")]
    public async Task AClaudeOfAnyRelease_IsLaunchable_AndTheInstalledReleaseIsRecorded_NoReleaseStopsAnything(string printed, string recorded)
    {
        var launcher = new WatchedLauncher(new ProcessLauncher(), request => request.Arguments switch
        {
            ["--version"] => Printed(printed),
            _ => AnAcceptableClaude(request),
        });

        var prepared = await Claude().PrepareAsync(Launch(Coder()), launcher, TestContext.Current.CancellationToken);

        prepared.Should().BeOfType<ConsultantPreparation.Ready>().Which.CliVersion.Should().Be(recorded, "the release goes into the job's record beside the last measured one; it decides nothing");
    }
}
