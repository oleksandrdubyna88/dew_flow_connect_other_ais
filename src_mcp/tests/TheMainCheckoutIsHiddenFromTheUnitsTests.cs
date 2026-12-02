using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The E2 code gate, finding A (security): a check unit and the claude coder's unit used to bind the WHOLE main checkout read-only, so a coder — or code it wrote and ran in a step that has the network — could read the UNTRACKED files of the main checkout
/// (<c>.env</c>, local settings) and send them out. Now the checkout is an empty tmpfs inside the unit and only its <c>.git</c> is bound back, read-only.
/// </summary>
/// <remarks>
/// <para><b>Red first.</b> Each test plants an untracked marker file in the main checkout of the bed and reads it from INSIDE a real unit. Against the old property list the marker is readable and the tests are red; against the new one it is not.
/// The marker's text is a made-up line and is never printed by the unit: the script only says whether it could read it.</para>
/// <para><b>A positive control.</b> A script that cannot read anything proves nothing, so the same unit reads the worktree's files and runs git in the worktree (status, log) — git reads the objects through the main <c>.git</c>, which is the one thing bound back.</para>
/// <para>Real units on temp folders only; skipped, with the reason, without a user manager.</para>
/// </remarks>
public sealed class TheMainCheckoutIsHiddenFromTheUnitsTests
{
    private const string MarkerName = "untracked-secret.env";

    private const string MarkerText = "SECRET=made-up-not-a-credential";

    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    /// <summary>The script both units run: what it could read of the main checkout, and what git does in the worktree. It prints facts, never a file's text.</summary>
    private static string Script(string main, string worktree, string baseSha) => $$"""
        if cat {{main}}/{{MarkerName}} >/dev/null 2>&1; then echo "marker readable"; else echo "marker hidden"; fi
        if [ -e {{main}}/a.txt ] || cat {{main}}/a.txt >/dev/null 2>&1; then echo "tracked file readable"; else echo "tracked file hidden"; fi
        echo "main-listing=$(ls -A {{main}} | tr '\n' ' ')"
        if [ -r {{main}}/.git/HEAD ]; then echo "main-git readable"; else echo "main-git hidden"; fi
        if git -C {{worktree}} status --porcelain >/dev/null 2>&1; then echo "git status works"; else echo "git status fails"; fi
        if [ "$(git -C {{worktree}} rev-parse HEAD 2>/dev/null)" = "{{baseSha}}" ]; then echo "git head is the base"; else echo "git head is wrong"; fi
        if git -C {{worktree}} log -1 --format=%s >/dev/null 2>&1 && git -C {{worktree}} cat-file -p HEAD:a.txt >/dev/null 2>&1; then echo "git reads objects"; else echo "git cannot read objects"; fi
        echo "worktree-file=$(cat {{worktree}}/a.txt | wc -c)"
        """;

    private static void PlantTheMarker(string main) => File.WriteAllText(Path.Combine(main, MarkerName), MarkerText + "\n");

    private static void Hidden(string stdout, string stderr)
    {
        var said = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        said.Should().Contain("marker hidden", $"an untracked file of the main checkout must not be readable from inside the unit: {stderr}");
        said.Should().Contain("tracked file hidden", "the checkout is hidden whole, tracked files too: the worktree has them");
        said.Should().Contain("main-listing=.git ", "the main checkout shows nothing but its .git");
        stdout.Should().NotContain(MarkerText, "the script never prints the file, and nothing else may");
    }

    private static void GitWorks(string stdout)
    {
        var said = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        said.Should().Contain(["git status works", "git head is the base", "git reads objects", "main-git readable"], "POSITIVE CONTROL: git in the worktree still reads through the bound-back main .git");
        said.Should().NotContain(line => line == "worktree-file=0", "POSITIVE CONTROL: the worktree's files are there to read");
    }

    [Fact]
    public async Task ACheckUnit_CannotReadAnUntrackedFileOfTheMainCheckout_AndGitInTheWorktreeStillWorks()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        PlantTheMarker(bed.Main);
        File.ReadAllText(Path.Combine(bed.Main, MarkerName)).Should().Contain(MarkerText, "CONTROL: the marker is there on the host");

        var run = await bed.ShellAsync(Script(bed.Main, bed.Worktree, bed.BaseSha));

        run.Result.ExitCode.Should().Be(0, run.Result.StdErr);
        Hidden(run.Result.StdOut, run.Result.StdErr);
        GitWorks(run.Result.StdOut);
    }

    [Fact]
    public async Task ACheckUnitOnTheHostNetwork_CannotReadAnUntrackedFileOfTheMainCheckout_EitherThatIsTheStepThatCouldSendItOut()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        PlantTheMarker(bed.Main);

        var run = await bed.ShellAsync(Script(bed.Main, bed.Worktree, bed.BaseSha), network: CoaiMcp.Runners.Toolchain.CheckNetwork.Host);

        run.Result.ExitCode.Should().Be(0, run.Result.StdErr);
        Hidden(run.Result.StdOut, run.Result.StdErr);
        GitWorks(run.Result.StdOut);
    }

    [Fact]
    public async Task TheClaudeCodersUnit_CannotReadAnUntrackedFileOfTheMainCheckout_AndGitInTheWorktreeStillWorks()
    {
        NeedAUserManager();
        await using var bed = await CoderBed.CreateAsync();
        PlantTheMarker(bed.Main);
        File.ReadAllText(Path.Combine(bed.Main, MarkerName)).Should().Contain(MarkerText, "CONTROL: the marker is there on the host");

        var run = await bed.RunLaunchAsync(bed.Shell(Script(bed.Main, bed.Worktree, bed.Inner.BaseSha)));

        run.Result.ExitCode.Should().Be(0, run.Result.StdErr);
        Hidden(run.Result.StdOut, run.Result.StdErr);
        GitWorks(run.Result.StdOut);
    }
}
