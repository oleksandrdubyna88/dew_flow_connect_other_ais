using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using FluentAssertions.Execution;
using Xunit;
using static CoaiMcp.Tests.Leftovers.SweepPlants;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>
/// Two sweeps at once, the quarantine name, a FIFO at the claim path, and the same verdicts under a root as given and as resolved (E5 S2-B, B8, B10, B11, B13, B13-W).
/// </summary>
/// <remarks>
/// Every private root is an owned scope's folder, never the machine's temp root; the plants and helpers are <see cref="SweepPlants"/>. Split from one 839-line file ([S2-B code1 1]); the spec's B-numbers are the same.
/// </remarks>
public sealed class StartOfRunSweepRaceAndRootTests : IDisposable
{
    /// <summary>On macOS every test here stands on the identity read, so the layout self-test must hold first.</summary>
    private readonly OwnedScope _owned = DarwinLayout.FreshOwnedScope();

    public void Dispose() => _owned.Dispose();

    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    private void PosixFifoAtTheClaimPath()
    {
        var root = _owned.Dir("b11-root");
        var dead = Dead();
        var dir = PlantFolder(root, Name("fifo"), Rec(dead));
        File.Delete(dir + ".owner");
        Fifo(dir + ".owner");
        AgeFolder(dir);
        try
        {
            var sweep = Task.Run(() => LeftoversSweep.Run(Options(root)), TestContext.Current.CancellationToken);

            sweep.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken).Should().BeTrue("a FIFO is never opened for reading: a sweep that opens it blocks for ever");

            var result = sweep.Result;
            ReasonOf(result, dir).Should().Be("unreadable");
            Directory.Exists(dir).Should().BeTrue();
            File.Exists(dir + ".owner").Should().BeTrue("the FIFO is still there");
            result.Removed.Should().BeEmpty();
        }
        finally
        {
            ReleaseReaders(dir + ".owner"); // a plant that opens it would be blocked on this: let that thread end
        }

        UnmatchablePid.AssertNoSuchProcess(dead);
    }

    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    private static void Fifo(string path)
    {
        PosixFifo.Make(path);
        var mode = Native.IdentityOf(path);
        mode.Should().NotBeNull();
        mode!.Value.IsRegular.Should().BeFalse("the premise: the claim path is a FIFO, not a regular file");
    }

    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    private static void ReleaseReaders(string path) => PosixFifo.ReleaseReaders(path);

    [SupportedOSPlatform("windows")]
    private void WindowsScopeKey()
    {
        var runnerTemp = Environment.GetEnvironmentVariable("RUNNER_TEMP");
        var profile = Native.FinalPathOfFollowing(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        var outside = runnerTemp is { Length: > 0 } && Native.FinalPathOfFollowing(runnerTemp) is { } final && profile is not null && !IsStrictlyInside(final, profile);
        if (!outside)
        {
            var why = $"premise: RUNNER_TEMP ('{runnerTemp}') is set and is NOT inside the profile ('{profile}'); on a hosted runner it is on D:";
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
            {
                Assert.Fail("failed premise on the leg that exists to run this test — " + why);
            }

            Assert.Skip(why);
        }

        var dead = Dead();
        using var ownership = new WindowsOwnership();
        var inside = _owned.Dir("b13w-inside");
        var suffix = Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4));
        var junctionA = Path.Combine(runnerTemp!, "e5s2b-" + suffix);
        var outsideFolder = Path.Combine(runnerTemp!, Name("w-outside-" + suffix));
        var junctionB = Path.Combine(inside, "to-runner-temp");
        try
        {
            // ONE scope over both arms: a red run reports (i) AND (ii), each with its reason, not only the first that failed.
            using var both = new AssertionScope();

            // (i) a root INSIDE the profile reached through a junction OUTSIDE it: the entry's final path is inside, the given path is not.
            DirectoryLinks.CreateOrSkip(junctionA, inside);
            var g = PlantFolder(inside, Name("w-gone"), Rec(dead));
            ownership.OwnedByCaller(g);
            ownership.OwnedByCaller(g + ".owner");
            Scope.IsMine(g).Should().BeTrue("the positive premise: the folder is the caller's, inside the profile");

            var viaA = LeftoversSweep.Run(new SweepOptions(junctionA, DateTimeOffset.UtcNow, LeftoversSweep.MinAge, Liveness.ProbeProcess, Scope.IsMine));

            var reasonA = ReasonOf(viaA, Path.Combine(junctionA, Path.GetFileName(g)));
            TestContext.Current.AddWarning($"E5 S2-B B13-W (i): removed={viaA.Removed.Count} reason={reasonA ?? "(none)"} errors={viaA.Errors.Count}");
            viaA.Removed.Should().Equal([Path.Combine(junctionA, Path.GetFileName(g))], $"the final path of the entry is inside the profile and its SID is the caller's (reason seen: {reasonA})");

            // (ii) a folder OUTSIDE the profile reached through a junction INSIDE it: the given path is inside, the final path is not.
            PlantFolder(runnerTemp!, Path.GetFileName(outsideFolder), Rec(dead));
            ownership.OwnedByCaller(outsideFolder);
            ownership.OwnedByCaller(outsideFolder + ".owner");
            DirectoryLinks.CreateOrSkip(junctionB, runnerTemp!);

            var viaB = LeftoversSweep.Run(new SweepOptions(junctionB, DateTimeOffset.UtcNow, LeftoversSweep.MinAge, Liveness.ProbeProcess, Scope.IsMine));

            var reasonB = ReasonOf(viaB, Path.Combine(junctionB, Path.GetFileName(outsideFolder)));
            TestContext.Current.AddWarning($"E5 S2-B B13-W (ii): removed={viaB.Removed.Count} reason={reasonB ?? "(none)"} errors={viaB.Errors.Count}");
            reasonB.Should().Be("foreign-uid", "the final path of the entry is outside the profile, whatever the given path says");
            viaB.Listed.Should().Contain(line => line.StartsWith("foreign: folder " + Path.GetFileName(outsideFolder), StringComparison.Ordinal));
            Directory.Exists(outsideFolder).Should().BeTrue("kept, bytes intact");
            File.Exists(Path.Combine(outsideFolder, "file.txt")).Should().BeTrue();
        }
        finally
        {
            Unlink(junctionA);
            Unlink(junctionB);
            TryDelete(outsideFolder);
            TryDelete(outsideFolder + ".owner");
        }

        UnmatchablePid.AssertNoSuchProcess(dead);
    }

    /// <summary>The same compare as <see cref="Scope"/>'s own: strictly inside, by path segments, ignoring case.</summary>
    private static bool IsStrictlyInside(string child, string parent)
    {
        var root = parent.TrimEnd('\\');
        return child.Length > root.Length + 1 && child.StartsWith(root, StringComparison.OrdinalIgnoreCase) && child[root.Length] == '\\';
    }

    /// <summary>A junction goes by its OWN name: a non-recursive delete never follows it.</summary>
    private static void Unlink(string link)
    {
        try
        {
            if (Directory.Exists(link))
            {
                Directory.Delete(link, false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The scope's disposal reports what stays; a link left behind must never take its target with it.
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
            else
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: the folder is claimed and owner-form, so a later sweep judges it.
        }
    }
}
