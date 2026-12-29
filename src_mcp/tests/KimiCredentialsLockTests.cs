using System.Diagnostics;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The sign-in's two locks (E4.2 decisions 1, 9 and 10, S2.27–S2.28 and S2.41–S2.43 of <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>):
/// the server's GATE serialises launchers per sign-in, keyed by the folder's IDENTITY as the kernel names it and never by its
/// spelling; the shim's TREE HOLD outlives its opener while any process that inherited it lives.
/// </summary>
/// <remarks>
/// Every lock folder and every sign-in folder here is under this test's own <c>kimilock-</c> folder, and the lock root is
/// overridden per async flow (<see cref="KimiCredentialsLock.RootFor"/>), never by assigning a static: the suite runs eight tests at once.
/// NO inheritable handle ever lives in the test host — S2.43 plays the shim as a child process.
/// </remarks>
public sealed class KimiCredentialsLockTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly TempDir _dir = TempDir.For("kimilock-");

    private string Locks => _dir.At("locks");

    private string Persons => _dir.At("persons", "credentials");

    public KimiCredentialsLockTests() => Directory.CreateDirectory(Persons);

    public void Dispose() => _dir.Dispose();

    private IDisposable Rooted() => KimiCredentialsLock.RootFor(Locks);

    private T In<T>(Func<T> read)
    {
        using var rooted = Rooted();

        return read();
    }

    // ---------- S2.41 ----------

    public static TheoryData<string> Spellings => ["upper", "trailing", "slashes", "dotdot", "alias"];

    private async Task<string> Spelled(string row)
    {
        switch (row)
        {
            case "upper":
                return Persons.ToUpperInvariant();
            case "trailing":
                return Persons + Path.DirectorySeparatorChar;
            case "slashes":
                return Persons.Replace('\\', '/');
            case "dotdot":
                Directory.CreateDirectory(_dir.At("persons", "x"));
                return Path.Combine(_dir.At("persons", "x"), "..", "credentials");
            default:
                var alias = _dir.At("alias");
                await DirectoryLink.MakeAsync(new ProcessLauncher(), alias, _dir.At("persons"));
                return Path.Combine(alias, "credentials");
        }
    }

    // ---------- S2.43 ----------

    [Fact]
    public async Task TheTreeHold_OutlivesItsOpener_WhileAChildLives()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() || OperatingSystem.IsLinux(), "the child names the sign-in folder with the product's own key, and macOS has no folder-identity rule (a Kimi launch is refused there, D18) — a test's stand-in cannot reach into the child");
        var home = _dir.At("owned", "kh-x");
        Directory.CreateDirectory(home);
        var tree = In(() => KimiCredentialsLock.TreePathFor(Persons));
        var homeHold = Path.Combine(home, KimiCredentialsLock.HomeHoldName);
        var (shim, grandchild) = await ShimChild.StartAsync("tree", Locks, Persons, home);
        try
        {
            await ShimChild.EndAsync(shim);

            (await ShimChild.StaysHeldAsync(tree)).Should().BeTrue("the sleeping grandchild inherited the sign-in hold, so it stays Held after the opener is gone");
            (await ShimChild.StaysHeldAsync(homeHold)).Should().BeTrue("and the per-home one");
            var second = await ShimChild.FailsAsync("tree", Locks, Persons, home);
            second.Exit.Should().Be(69, "a second shim on the same sign-in waits its second, then gives up");
            second.Error.Should().Contain("Busy");
            using (Rooted())
            {
                KimiCredentialsLock.HomeProbe(home).Should().Be(LockProbe.Held);
            }

            await ShimChild.EndAsync(grandchild);

            (await Polls.Until(() => HeldFile.Probe(tree) == LockProbe.Free && HeldFile.Probe(homeHold) == LockProbe.Free, Patience))
                .Should().BeTrue("both holds are free once the last process that inherited them is gone");
            // Re-taken with the NON-inheriting calls: the test host never holds an inheritable handle (the scan next door pins it).
            using var signIn = HeldFile.TakeWithin(tree, TimeSpan.FromSeconds(1)).Should().BeOfType<Hold.Taken>("the sign-in's tree file is free to take again").Subject.Stream;
            using var homeFile = HeldFile.Take(homeHold).Should().BeOfType<Hold.Taken>("and the home's").Subject.Stream;
        }
        finally
        {
            await ShimChild.EndAsync(grandchild);
            await ShimChild.EndAsync(shim);
        }
    }
    // ---------- the tree hold's decisions, with the NON-inheriting take (no test holds an inheritable handle) ----------

    private static readonly TimeSpan Brief = TimeSpan.FromMilliseconds(80);

    private static Hold Take(string path, TimeSpan within) => HeldFile.TakeWithin(path, within);
}
