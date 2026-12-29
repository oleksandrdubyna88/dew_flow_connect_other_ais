using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Snapshots;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A granted root that is a PARENT of repositories (E1.2 of <c>research/PLAN_vibe_reads_a_folder_of_repositories.md</c>, D1, D3–D6):
/// <see cref="ConsultantPlaces.OneShotAsync"/> expands it into the repositories beneath it, each copied through the one
/// method a work-tree root goes through. The boundary these tests hold: a candidate git does not confirm is SKIPPED with a
/// note; a copy that is refused REFUSES THE ROW and every copy made is disposed.
/// </summary>
public sealed class AVibeDiskRowExpandsAParentFolderTests : IDisposable
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);

    private readonly ProcessLauncher _launcher = new();
    private readonly TempDir _dir = TempDir.For("vibe-parent-");
    private readonly SnapshotBudget _bytes = SnapshotTestKit.RoomyBudget();

    private string Row => Directory.CreateDirectory(_dir.At("row")).FullName;

    private string Tree => Path.Combine(Row, "tree");

    public void Dispose() => _dir.Dispose();

    private ConsultantPlaces Places() => Places(_ => { });

    private ConsultantPlaces Places(Action<string> note) =>
        new(string.Empty, string.Empty, _launcher, note) { Maker = SnapshotTestKit.Snapshots(_launcher, budget: _bytes) };

    private Task<ConsultantPlace> PlaceAsync(ConsultantPlaces places, params string[] sources) =>
        places.OneShotAsync(Row, sources, Budget, TestContext.Current.CancellationToken);

    /// <summary>A repository: its files written, then (when asked) added and committed. Plain files need no commit for the live snapshot.</summary>
    private async Task<string> RepositoryAsync(string at, bool commit = true, params (string Path, string Text)[] files)
    {
        Directory.CreateDirectory(at);
        foreach (var (path, text) in files)
        {
            var full = Path.Combine([at, .. path.Split('/')]);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, text, TestContext.Current.CancellationToken);
        }

        string[][] steps = commit
            ? [["init", "-b", "main"], ["config", "user.email", "t@example.com"], ["config", "user.name", "t"], ["add", "."], ["commit", "-m", "base"]]
            : [["init", "-b", "main"]];
        foreach (var args in steps)
        {
            await GitAsync(at, args);
        }

        return at;
    }

    private async Task<string> GitAsync(string at, string[] args, string stdin = "")
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", args, at) { StdIn = stdin }, TestContext.Current.CancellationToken);
        result.ExitCode.Should().Be(0, string.Join(' ', args) + ": " + result.StdErr);

        return result.StdOut;
    }

    private string Parent(string name = "parent") => Directory.CreateDirectory(_dir.At(name)).FullName;

    private string[] Snapshots() =>
        Directory.Exists(Tree) ? [.. Directory.EnumerateDirectories(Tree, "snapshot-*", SearchOption.AllDirectories)] : [];

    // ---------- S12: a copy that is refused refuses the row ----------

    [Fact]
    public async Task TheSecondRepositorysCopyIsRefused_RefusesTheRow_AndDisposesTheFirst()
    {
        var parent = Parent();
        await RepositoryAsync(Path.Combine(parent, "a-clean"), true, ("a.txt", "alpha"));
        var second = await RepositoryAsync(Path.Combine(parent, "b-linked"), true, ("b.txt", "beta"));
        // A symbolic link git LISTS: a committed entry of mode 120000, written into the index — no link on disk, no privilege.
        var blob = await GitAsync(second, ["hash-object", "-w", "--stdin"], _dir.At("elsewhere"));
        await GitAsync(second, ["update-index", "--add", "--cacheinfo", $"120000,{blob.Trim()},escape"]);
        await GitAsync(second, ["commit", "-m", "a link out"]);

        using var place = await PlaceAsync(Places(), parent);

        place.Refusal.Should().Contain("escape");
        place.Roots.Should().BeEmpty();
        Snapshots().Should().BeEmpty("the first copy is disposed with the refusal");
        _bytes.Held.Should().Be(0);
    }

    // ---------- S13: the link boundary reaches up to the grant ----------

    [Fact]
    public async Task AGroupingFolderReplacedByALinkBetweenTheWalkAndTheCopy_RefusesTheRow()
    {
        var parent = Parent();
        await RepositoryAsync(Path.Combine(parent, "group", "repo"), true, ("r.txt", "root"));
        var group = Path.Combine(parent, "group");
        var places = Places();
        places.BeforeCopyOf = _ =>
        {
            Directory.Move(group, group + "-aside");
            SnapshotTestKit.LinkNow(group, group + "-aside");
        };

        using var place = await PlaceAsync(places, parent);

        place.Refusal.Should().Contain("is a link, and the granted folder");
        Snapshots().Should().BeEmpty();
    }

    private async Task<string> WorktreeAsync(string main, string at, string branch)
    {
        // testsToDelete-exempt: raw-worktree — `at` is under the caller's `parent`, a test's own folder under the run folder
        await GitAsync(main, ["worktree", "add", "-b", branch, at]);

        return at;
    }
}
