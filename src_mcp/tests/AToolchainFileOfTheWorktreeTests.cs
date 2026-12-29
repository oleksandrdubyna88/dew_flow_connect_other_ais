using System.Diagnostics;
using CoaiMcp.Core.Roles;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.CodexScript;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3, pass 9, M20 and the shoulds of its family (S66 to S69): the host reads <c>.coai/toolchain.yaml</c> of the WORKTREE — a folder the coder's unit and every check unit can write — in every check round; a FIFO there must never be waited on. The ways of Fable's probe P9_3: (1) the base has no toolchain file and a command makes the
/// FIFO; (2) the base has one, turn 0 deletes it and a fix turn makes the FIFO; (3) the base has one, turn 0 deletes it and a CHECK makes the FIFO — no command of the model. Each ends the job with a stop word, never a wait. Made-up folders only; the rig cases go through the product's road with real units.
/// </summary>
/// <remarks>
/// The stop word is <c>checks-changed-tree</c>, not <c>coder-boundary</c>: a FIFO there proves no command of the model (a check can make it, way 3), so no boundary is said to have broken; it says that the tree the checks ran in is not what coai committed and expected, so what they say is not trusted — the word the existing rule uses for exactly that, which is never sent to the coder and never fails over.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AToolchainFileOfTheWorktreeTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(3);

    private const string ToolchainName = ".coai/toolchain.yaml";

    private static void MakeFifo(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var made = Process.Start(new ProcessStartInfo("mkfifo", [path]) { UseShellExecute = false })!;
        made.WaitForExit();
        made.ExitCode.Should().Be(0, "mkfifo makes the stand-in");
    }

    private static async Task<T?> WithinAsync<T>(Func<T> work, TimeSpan? time = null) where T : class
    {
        var task = Task.Run(work);

        return await Task.WhenAny(task, Task.Delay(time ?? Wait)) == task ? await task : null;
    }

    // ---------- the pure reads ----------

    [Fact]
    public async Task P9_2_TheWorktreesToolchainFile_ReadAsAFifo_GivesAnAnswer_InsteadOfWaiting()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the read of an entry a unit can write is the Linux road (O_NONBLOCK | O_NOFOLLOW); the coder runs on Linux only, and a FIFO there is read on the Linux legs");
        using var temp = TempDir.For("coai-m20-");
        MakeFifo(Path.Combine(temp.Path, ".coai", "toolchain.yaml"));

        var read = await WithinAsync(() => new DiskWorkFolder(temp.Path).Read(ToolchainName, ToolchainTables.MaxBytes));

        read.Should().NotBeNull("the read of the worktree's toolchain file never waits on a FIFO");
        read.Should().NotBeOfType<WorkFile.Text>().And.NotBeOfType<WorkFile.Missing>("a FIFO is neither a text nor an absent file");
    }

    [Fact]
    public void S69_ALinkAtTheSignInCopy_IsNotReadThrough_ByTheTokenRoad()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a privilege on Windows");
        using var temp = TempDir.For("coai-s69-");
        var outside = Path.Combine(temp.Path, "outside.json");
        File.WriteAllText(outside, AgyCoderBed.SignInFile(DateTime.UtcNow.AddHours(1)));
        var copy = Path.Combine(temp.Path, "copy.json");
        File.CreateSymbolicLink(copy, outside);
        var recipe = (CoderSignInRecipe.CopyForJob)AgyCoderBed.Vendor().SignIn;

        SignInCopy.TokensOf(recipe, copy).Should().BeEmpty("the tokens of the file behind a link are never read as the copy's");
    }

    // ---------- the product road, with real units: Fable's three ways ----------

    // E4 joined: the head's own definitions run, and the head's toolchain file is read from the COMMIT. A way that deleted the base's file in turn 0 (E3) would now run nothing — so the ways keep the file in the head and make the FIFO where the host's look can see it.
    // A FIFO that replaces a TRACKED file in a turn is a type change that `git add` refuses, so the job ends `coder-commit` before any check: the host reads nothing and waits on nothing. An untracked FIFO, and one a check makes, reach the host's look.
    public static TheoryData<string, string> Ways => new()
    {
        { "base-has-none-and-a-command-makes-a-fifo", "checks-changed-tree" },
        { "a-fix-turn-replaces-the-heads-file-with-a-fifo", "coder-commit" },
        { "a-check-replaces-the-heads-file-with-a-fifo", "checks-changed-tree" },
    };

    // ---------- E4 joined: the other definition files of the head ----------
    // The head's definitions (package.json, the project files, .npmrc ...) are read from the COMMIT by git, never from the worktree, so the host has no plain read of them to wait on. These pin what a FIFO at one of them does to a round: it ends the round, the same way, and never waits.

    private const string NodePackage = "{ \"name\": \"p\", \"version\": \"1.0.0\", \"scripts\": { } }\n";

    private static readonly Dictionary<string, string> Package = new() { ["package.json"] = NodePackage };
}
