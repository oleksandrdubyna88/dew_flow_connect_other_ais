using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What <c>PanelService.PruneOldScratchDirs</c> DOES, recorded before E5 S2-A touches anything around it
/// (<c>todo/PLAN_test_leftovers_E5_S2_spec.md</c> § A.4).
/// </summary>
/// <remarks>
/// <para>A characterization test states the function's observed behaviour, not what somebody wishes it did: if a result here ever
/// differs from what the function gives, the test records the result and the change says so — it never corrects the function.
/// They landed FIRST in the story, green on the unchanged function, and they change in no later E5 PR: the story that retires the test
/// sweep must not move the product's own sweep by a byte.</para>
/// <para>Every case makes its own private root (<see cref="TempDir.For"/>, inside the run's folder), makes the folders with
/// <see cref="Directory.CreateDirectory(string)"/> and gives each a last-write time relative to an EXPLICIT cutoff passed in — nothing here reads the clock,
/// and the assertion is the EXACT set that remains, never "contains". No collection: the function touches no process static (its throttle is
/// outside it).</para>
/// </remarks>
public sealed class PruneOldScratchDirsCharacterizationTests
{
    /// <summary>A fixed instant, so no case depends on the day it runs.</summary>
    private static readonly DateTime Cutoff = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime Old = Cutoff.AddDays(-2);

    private static string Folder(string root, string name, DateTime lastWrite)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
        Directory.SetLastWriteTimeUtc(dir, lastWrite);

        return dir;
    }

    private static string[] Remaining(string root) =>
        [.. Directory.EnumerateDirectories(root).Select(d => Path.GetFileName(d)!).Order(StringComparer.Ordinal)];

    [Fact]
    public void TheDefaultPrefixes_TakeExactlyTheFourProductKinds()
    {
        using var root = TempDir.For("prune-characterization-");
        // coai-question-a holds no lock file: FolderLock.RemoveIfFree takes a free lock and removes (FolderLock.cs:19-20).
        foreach (var name in (string[])["coai-answers-a", "coai-repair-a", "coai-noworkspace-a", "coai-question-a", "coai-panel-a", "coai-chat-a", "coai-0.17.5", "other-a"])
        {
            Folder(root, name, Old);
        }

        PanelService.PruneOldScratchDirs(root, Cutoff);

        Remaining(root).Should().Equal(["coai-0.17.5", "coai-chat-a", "coai-panel-a", "other-a"]);
    }
}
