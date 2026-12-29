using System.Collections.Concurrent;
using System.ComponentModel;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The ONE Vibe launch control, through the real executor (D8b, D10, D17, D18 of
/// <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>): every launch — a review, its repair, a retry — is checked immediately
/// before it starts, against the host, the built environment, the curated model, the owned home and the installed Vibe's
/// version; a refusal starts nothing; a turn on a home is held until the launch has been read.
/// </summary>
/// <remarks>
/// A scripted launcher stands in for the processes: it answers <c>--version</c> as the installed Vibe would, and a review
/// launch as Vibe does — the array on stdout, the export in <c>--output-dir</c>, and whatever the arm leaves in the home.
/// So every assertion here is about what the CONTROL let start, read off the launcher's own record.
/// </remarks>
public sealed class VibeLaunchControlTests : IDisposable
{
    private const string Answer = FakeVibe.Answer;

    private readonly TempDir _scratch = TempDir.For("coai-answers-vibectl-");
    private readonly TempDir _out = TempDir.For("coai-answers-vibeout-");
    private readonly TempDir _work = TempDir.For("coai-vibe-work-");

    public void Dispose()
    {
        _scratch.Dispose();
        _out.Dispose();
        _work.Dispose();
    }

    private ReviewerInvocation Invocation(string model = "glm-5-3", HostKind host = HostKind.Windows) =>
        new VibeRuntime("vibe", host, VibePathBudget.None).Build(RoleCatalog.ArchitectureRole, "review this", _work, "C:/s.json", _out,
            new ReviewerSettings("vibe") { Model = model, OwnedScratch = _scratch, Timeout = TimeSpan.FromMinutes(1) });

    private static string HomeOf(ReviewerInvocation invocation) => invocation.Request.Environment[VibeLaunch.HomeVariable]!;

    private static string ExportOf(ProcessRequest request) => FakeVibe.ExportOf(request);

    /// <summary>A4: a home that would pass Windows' limit is refused before the home is made or any process starts.</summary>
    [Fact]
    public async Task AHomeThatWouldPassTheWindowsLimit_IsRefused_BeforeTheHomeIsMade_AndNothingStarts()
    {
        using var padded = TempDir.For("vh-budget-");
        var home = Path.Combine(padded, new string('p', Math.Max(1, 120 - padded.Path.Length - 1)));
        var request = VibeLaunch.Built(new ProcessRequest("vibe", ["-p"], _work), home, "glm-5-3");
        var vibe = new FakeVibe();

        using var turn = await VibeLaunch.TakeAsync(VibeHost.Of(HostKind.Windows), request, _out.At("export"), vibe, VibePathBudget.Windows, TestContext.Current.CancellationToken);

        turn.Refusal.Should().Contain("120 characters long").And.Contain("COAI_CONSULTANT_HOMES");
        Directory.Exists(home).Should().BeFalse("refused before the home was made");
        vibe.Started.Should().BeEmpty("not even `--version` ran");
    }

    [Fact]
    public async Task AHooksFileInTheHome_IsRefused_BeforeEvenTheVersionIsAsked()
    {
        var vibe = new FakeVibe();
        var invocation = Invocation();
        Directory.CreateDirectory(HomeOf(invocation));
        await File.WriteAllTextAsync(Path.Combine(HomeOf(invocation), "hooks.toml"), "[[hooks]]\n", TestContext.Current.CancellationToken);

        var outcome = await new ReviewerExecutor(vibe).RunAsync(invocation, ct: TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.NotStarted>().Which.Reason.Should().Contain("hooks.toml").And.Contain(HomeOf(invocation));
        vibe.Started.Should().BeEmpty("nothing of Vibe's starts on a home that holds something Vibe does not write");
    }

    /// <summary>
    /// The risk consultation of 2026-10-13 (epic 2): the `--version` process is Vibe's own and runs on the home, so what it
    /// leaves is checked before the review starts — on the unmeasured branch (where the plugin bytes have no hashes to
    /// re-check) exactly as on the measured one.
    /// </summary>
    [Theory]
    [InlineData("3.0.0")]
    [InlineData("2.26.1")]
    public async Task AHooksFileTheVersionProbeLeaves_RefusesTheReview_OnEitherBranch(string version)
    {
        var vibe = new FakeVibe(version)
        {
            WhileTheVersionIsAsked = request => File.WriteAllText(
                Path.Combine(Directory.CreateDirectory(request.Environment[VibeLaunch.HomeVariable]!).FullName, "hooks.toml"), "[[hooks]]\n"),
        };
        var invocation = Invocation();

        var outcome = await new ReviewerExecutor(vibe).RunAsync(invocation, ct: TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.NotStarted>($"Vibe {version}: the home is checked again after `--version`")
            .Which.Reason.Should().Contain("hooks.toml");
        vibe.Reviews.Should().BeEmpty($"Vibe {version}: the review never starts on a home the version probe wrote a hooks.toml into");
    }

    /// <summary>
    /// The owner's decision of 2026-10-13: "Vibe must WARN, not refuse — set it up once and it must work if it can." A Vibe
    /// version with no manifest entry LAUNCHES — its plugin files admitted by name — and the outcome carries a warning that
    /// names the running version, the measured one, and what to re-run.
    /// </summary>
    [Fact]
    public async Task AnUnmeasuredVibe_Launches_OnAFreshHome_AndOnAResumedOne_AndTheOutcomeCarriesTheWarning()
    {
        foreach (var resumed in new[] { false, true })
        {
            var vibe = new FakeVibe(version: "3.0.0");
            var invocation = Invocation();
            if (resumed)
            {
                // A resumed home of the UNMEASURED version: its session, and plugin bytes no manifest names.
                Directory.CreateDirectory(Path.Combine(HomeOf(invocation), "logs", "session", "unified", "s1"));
                Directory.CreateDirectory(Path.Combine(HomeOf(invocation), "logs", "session", "plugins", "blobs", "zz"));
                await File.WriteAllTextAsync(Path.Combine(HomeOf(invocation), "logs", "session", "plugins", "blobs", "zz", "new-blob"), "3.0.0's bytes", TestContext.Current.CancellationToken);
                await File.WriteAllTextAsync(Path.Combine(HomeOf(invocation), "vibehistory"), "Hello Vibe!\r\n", TestContext.Current.CancellationToken);
            }

            var outcome = await new ReviewerExecutor(vibe).RunAsync(invocation, ct: TestContext.Current.CancellationToken);

            outcome.Should().BeOfType<ReviewerOutcome.Ok>($"resumed={resumed}: an unmeasured version launches");
            outcome.Warning.Should().Contain("3.0.0").And.Contain("2.26.1").And.Contain("vibe-home-manifest.mjs")
                .And.Contain("probe-vibe-confinement.mjs", $"resumed={resumed}: it names the running version, the measured one and what to re-run");
            vibe.Reviews.Should().ContainSingle($"resumed={resumed}");
            Directory.Delete(HomeOf(invocation), recursive: true);
        }
    }

    [Fact]
    public async Task AMeasuredVibe_WithATamperedPluginFile_IsStillRefused()
    {
        var vibe = new FakeVibe();
        var invocation = Invocation();
        var pinned = ((VibeManifestLoad.Loaded)VibeHomeManifest.Builtin).Manifest.For("2.26.1", "win32")[0].Pinned[0].Path;
        var file = Path.Combine([HomeOf(invocation), .. pinned.Split('/')]);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, "tampered", TestContext.Current.CancellationToken);

        var outcome = await new ReviewerExecutor(vibe).RunAsync(invocation, ct: TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.NotStarted>().Which.Reason.Should().Contain(pinned).And.Contain("bytes");
        vibe.Reviews.Should().BeEmpty();
    }

    [Fact]
    public async Task ARepair_StartsOnlyAfterTheHomeIsCheckedAgain_SoWhatTheFirstLaunchLeftIsRefused()
    {
        var vibe = new FakeVibe();
        vibe.Review = request =>
        {
            // The first launch answers nothing the parser can read, and leaves a hooks.toml in its home.
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(request.Environment[VibeLaunch.HomeVariable]!).FullName, "hooks.toml"), "[[hooks]]\n");
            var answered = FakeVibe.Answered(request);
            return answered with { StdOut = """[{"role":"assistant","content":"not the schema"}]""" };
        };
        var first = Invocation();

        var outcome = await new ReviewerExecutor(vibe).RunAsync(first, first with { Request = first.Request with { StdIn = "repair" } },
            TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.NotStarted>().Which.Reason.Should().Contain("hooks.toml");
        vibe.Reviews.Should().ContainSingle("the repair never started");
    }

    [Fact]
    public async Task TwoTurnsOnOneHome_RunOneAfterTheOther()
    {
        var vibe = new FakeVibe { ReviewTakes = TimeSpan.FromMilliseconds(300) };
        var executor = new ReviewerExecutor(vibe);
        var invocation = Invocation();

        await Task.WhenAll(executor.RunAsync(invocation, ct: TestContext.Current.CancellationToken), executor.RunAsync(invocation, ct: TestContext.Current.CancellationToken));

        vibe.Reviews.Should().HaveCount(2);
        vibe.MostAtOnce.Should().Be(1, "D17: turns sharing a home are serialised");
        VibeHomeTurns.Held(HomeOf(invocation)).Should().BeFalse();
    }

    [Fact]
    public async Task AStopAtTheTimeLimit_IsAFailure_EvenWithAnAnswer_AndItsNullUsageIsUnknown()
    {
        var vibe = new FakeVibe { Review = request => FakeVibe.Answered(request, exit: 3, outcome: "deadline", usage: "null") with { StdOut = Answer } };

        var outcome = await new ReviewerExecutor(vibe).RunAsync(Invocation(), ct: TestContext.Current.CancellationToken);

        var failed = outcome.Should().BeOfType<ReviewerOutcome.NonZeroExit>().Subject;
        failed.ExitCode.Should().Be(3);
        failed.FailureReason.Should().Contain("deadline");
        failed.Usage.Should().Be(Usage.Unknown, "§18: usage null in 2 of 3 — unknown, never zero");
    }
}
