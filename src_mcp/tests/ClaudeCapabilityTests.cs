using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the installed claude says about <c>--restricted</c> is read off its own <c>--help</c>, as an OPTION, on every
/// call — and the three answers are kept apart: it declares the flag, it does not, or we could not tell.
/// </summary>
/// <remarks>
/// <para>Why it is asked at all (research/RESULTS_claude_consultant_confinement.md, 2026-10-02): claude 2.1.258 on
/// Windows is confined by <c>--restricted</c> 9 of 9, and claude 2.1.197 in WSL refuses the launch outright with
/// <c>error: unknown option '--restricted'</c>. One argv cannot serve both.</para>
/// <para>Why three answers and not two (epic 3's code round, security): the first version read every failure to get
/// the help — a timeout, an exit code, a CLI that would not start — as "not declared", which LAUNCHES the consultant
/// without <c>--restricted</c>. A hung help on a claude that has the flag then ran a consultant that can read outside
/// the repository. "Could not tell" is now its own answer, asked once more, and the turn is refused on it.</para>
/// <para>The two fixtures are the REAL help texts of those two CLIs, captured 2026-10-03 on the measuring machine
/// (<c>fixtures/claude/</c>); the coloured cases are those same texts with ANSI colour put on the option names.</para>
/// </remarks>
public sealed class ClaudeCapabilityTests
{
    private const string Claude = "claude";

    private const string Escape = "\u001b";

    private static string Help(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", name));

    /// <summary>The real help with every long option name coloured, the way a CLI forced into colour prints it.</summary>
    private static string Coloured(string help) =>
        System.Text.RegularExpressions.Regex.Replace(help, "(?m)^(  (?:-\\w, )?)(--[a-z-]+)", $"$1{Escape}[36m$2{Escape}[39m");

    private static ProcessResult Printed(string stdout, int exit = 0, bool timedOut = false) =>
        new(exit, stdout, string.Empty, timedOut);

    private static Task<ClaudeCapability> Probed(IProcessLauncher launcher) =>
        ClaudeCapability.ProbeAsync(launcher, Claude, TempDir.Root, TestContext.Current.CancellationToken);

    /// <summary>A launcher that answers every request from <paramref name="answer"/> and never runs anything.</summary>
    private static WatchedLauncher Answering(Func<ProcessRequest, ProcessResult> answer) =>
        new(new NothingRuns(), request => answer(request));

    private sealed class NothingRuns : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            throw new InvalidOperationException("this test runs no process");
    }

    private sealed class Throwing(Exception error) : IProcessLauncher
    {
        public int Asked { get; private set; }

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Asked++;
            throw error;
        }
    }

    [Fact]
    public void AColouredHelp_IsReadThroughItsColour()
    {
        // A CLI forced into colour (FORCE_COLOR, a terminal it believes it has) wraps the option name in escapes, and
        // `\e[36m--restricted\e[39m` is not the word `--restricted` — so a coloured 2.1.258 would read as NOT declared.
        var coloured = Coloured(Help("help-2.1.258-windows.txt"));
        coloured.Should().Contain($"{Escape}[36m--restricted{Escape}[39m", "the fixture must actually be coloured");

        ClaudeCapability.RestrictedIn(coloured).Should().BeTrue();
        ClaudeCapability.RestrictedIn(Coloured(Help("help-2.1.197-wsl.txt"))).Should().BeFalse();
    }

    [Theory]
    [InlineData(1, false, "help", "exited 1")]
    [InlineData(0, true, "help", "did not answer")]
    [InlineData(0, false, "", "printed nothing")]
    public async Task AHelpThatDidNotComeBack_IsUNKNOWN_AfterOneMoreAsk_NeverNotDeclared(int exit, bool timedOut, string stdout, string reason)
    {
        var help = stdout.Length > 0 ? Help("help-2.1.258-windows.txt") : string.Empty;
        var launcher = Answering(_ => Printed(help, exit, timedOut));

        var cli = await Probed(launcher);

        cli.Support.Should().Be(RestrictedSupport.Unknown,
            "a failed --help says nothing about the flag — reading it as 'not declared' launched an unconfined consultant");
        cli.Reason.Should().Contain(reason);
        cli.Qualifier.Should().BeEmpty("an unknown capability selects no claude row");
        launcher.Requests.Should().HaveCount(2, "asked once more, then given up on");
    }
}
