using System.Collections.Concurrent;
using System.ComponentModel;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Snapshots;
using CoaiMcp.Runners.Vibe;

namespace CoaiMcp.Server;

/// <summary>
/// A round's own scratch folder, deleted when the round ends: the sanitised snapshot of its tree that the reviewers which read
/// files are given, and the coai-owned homes its Vibe (D17) and Kimi (D19) reviewers run on.
/// </summary>
/// <remarks>
/// <para><b>A <c>coai-answers-*</c> folder under the temp directory</b>, so a crash leaves nothing the six-hour scratch
/// sweep does not already remove (<c>PanelService.PruneOldScratchDirs</c>, the prefixes in <c>shared/temp-sweep.json</c>).
/// Its PATH is chosen when the round prepares and the folder is made only when something is put in it — a round with no
/// reviewer that reads files pays nothing.</para>
/// <para><b>One snapshot per round, shared</b> by every reviewer that reads files (D6: "one per round per pinned
/// SHA"). It is made once, before the roster is built, because making it is asynchronous and the roster is not. A refusal
/// is kept rather than thrown: the round runs without the code and says so (<see cref="RoundTree.Refused"/>).</para>
/// <para>Owned by the round: <c>RoundEngine</c> disposes it with the round, whatever ended it.</para>
/// </remarks>
internal sealed class RoundScratch : IDisposable
{
    private readonly Action<string> _note;
    private readonly ConcurrentQueue<string> _owned;
    private int _disposed;

    private RoundScratch(string directory, RoundTree tree, Action<string> note, OneShotReservation homes, ConcurrentQueue<string> owned)
    {
        Directory = directory;
        Tree = tree;
        _note = note;
        Homes = homes;
        _owned = owned;
    }

    /// <summary>No scratch at all, and so no copy of the code: every reviewer starts in an empty folder.</summary>
    public static RoundScratch None { get; } = new(string.Empty, new RoundTree.NotMade(), static _ => { }, OneShotReservation.None.Instance, new());

    /// <summary>
    /// The round's reservation under <c>&lt;homes root&gt;/coai-vh</c> (D1): its folder holds the reviewers' Vibe homes and their
    /// exports, short whatever TEMP is. <see cref="OneShotReservation.None"/> when no row keeps a home or no root is configured
    /// (settings built by hand); <see cref="OneShotReservation.Refused"/> leaves the home-keeping rows out of the round with its sentence.
    /// </summary>
    public OneShotReservation Homes { get; }

    /// <summary>
    /// What a home-keeping reviewer is handed as <c>OwnedScratch</c>: the reserved one-shot folder, or — with none — this scratch
    /// folder itself, made so the home has a parent (the way homes lived before the reservation).
    /// </summary>
    public string HomeFolder => Homes is OneShotReservation.Reserved reserved ? reserved.Home.Folder : Directory;

    /// <summary>
    /// <see cref="HomeFolder"/>, made when it is the round's own scratch folder (no reservation): the launch control makes a home
    /// inside a folder that exists and never the chain above it (D7), so a home-keeping reviewer's parent is made here, once.
    /// </summary>
    public string MadeHomeFolder()
    {
        if (Homes is not OneShotReservation.Reserved && Directory.Length > 0)
        {
            System.IO.Directory.CreateDirectory(Directory);
        }

        return HomeFolder;
    }

    /// <summary>The sentence the home-keeping rows are refused with, or empty.</summary>
    public string HomesRefusal => Homes is OneShotReservation.Refused refused ? refused.Sentence : string.Empty;

    /// <summary>The folder's path — empty for <see cref="None"/>.</summary>
    public string Directory { get; }

    /// <summary>The round's snapshot, its refusal, or that none was asked for.</summary>
    public RoundTree Tree { get; }

    /// <summary>Why the reviewers that read files have no code to read — empty when they have it or nobody asked for it.</summary>
    public string WhyNoCode => Tree is RoundTree.Refused refused ? refused.Reason : string.Empty;

    /// <summary>
    /// A path for a new round's scratch, not made yet — and, when <paramref name="keepsAHome"/> (a runnable row's runtime writes a
    /// session into a home), its one-shot folder under <paramref name="homesRoot"/>, made now and locked until <see cref="Dispose"/>.
    /// </summary>
    public static RoundScratch Reserve(Action<string> note, string homesRoot = "", bool keepsAHome = false) =>
        new(Path.Combine(Path.GetTempPath(), $"coai-answers-{Guid.NewGuid().ToString("N")[..12]}"), new RoundTree.NotMade(), note,
            keepsAHome ? VibeHomes.ReserveOneShot(homesRoot, note) : OneShotReservation.None.Instance, new());

    /// <summary>A scratch at a path somebody chose (a test's own folder, never the system temp), not made yet — the same object <see cref="Reserve"/> makes.</summary>
    internal static RoundScratch At(string directory, Action<string> note) => new(directory, new RoundTree.NotMade(), note, OneShotReservation.None.Instance, new());

    /// <summary>
    /// This scratch with the reviewers' copy of <paramref name="tree"/>'s committed files in it, or with the reason there is none.
    /// A cancellation disposes the scratch: nobody else holds it yet, and its reservation would stay locked until a restart.
    /// </summary>
    /// <param name="commit">The commit the tree stands at; the reviewers are told its short form.</param>
    public async Task<RoundScratch> WithTheCodeAsync(IProcessLauncher launcher, string tree, string commit, CancellationToken ct)
    {
        SnapshotOutcome made;
        try
        {
            made = await new ReviewSnapshots(launcher, SnapshotOptions.Reviewers, SnapshotBudget.Shared, _note)
                .MakeAsync(new SnapshotSource.Pinned(tree), Directory, ct);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            made = new SnapshotOutcome.Refused(e.Message);
        }
        catch
        {
            Dispose();
            throw;
        }

        return With(made is SnapshotOutcome.Refused refused ? new SnapshotOutcome.Refused(ForTheReviewers(refused.Reason, tree)) : made, commit);
    }

    /// <summary>
    /// A refusal as the reviewers read it, in their prompt: one short line, because it may quote a file name of the branch, and
    /// without the tree's path, because that is the one folder they are kept out of.
    /// </summary>
    private static string ForTheReviewers(string reason, string tree)
    {
        var line = string.Concat(reason.Replace(tree, "the project's files", StringComparison.Ordinal).Select(static c => char.IsControl(c) ? ' ' : c));

        return line.Length > 300 ? line[..300] + "…" : line;
    }

    /// <summary>This scratch with the round's snapshot outcome.</summary>
    /// <param name="commit">The commit the snapshot was made from.</param>
    private RoundScratch With(SnapshotOutcome outcome, string commit) => new(Directory, outcome switch
    {
        SnapshotOutcome.Made made => new RoundTree.Made(made.Snapshot, commit[..Math.Min(12, commit.Length)]),
        SnapshotOutcome.Refused refused => new RoundTree.Refused(refused.Reason),
        _ => throw new InvalidOperationException("the union is closed"),
    }, _note, Homes, _owned);

    /// <summary>
    /// A folder this round made that is ALWAYS empty (<c>coai-repair-</c>, <c>coai-noworkspace-</c>; D4 of
    /// the "suite is deterministic and leaves no temp" plan): <see cref="Dispose"/> removes it by this path, NON-recursive, only when it is
    /// empty. <see cref="None"/> takes nothing — it is one static object shared by every scratch-less build, so a list on it would grow for ever.
    /// </summary>
    public void Owns(string folder)
    {
        if (Directory.Length > 0)
        {
            _owned.Enqueue(folder);
        }
    }

    /// <summary>The folders <see cref="Owns"/> has been given, in order — shared by every scratch <see cref="With"/> makes from this one.</summary>
    internal IReadOnlyCollection<string> OwnedFolders => _owned;

    /// <summary>The snapshot disposed (its bytes given back), then the whole folder deleted — best effort, said when it fails.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        if (Directory.Length == 0)
        {
            return;
        }

        if (Tree is RoundTree.Made made)
        {
            made.Snapshot.Dispose();
        }

        Delete();
        if (Homes is OneShotReservation.Reserved reserved)
        {
            reserved.Home.Dispose();
        }

        RemoveTheEmptyFolders();
    }

    /// <summary>
    /// D4: each folder <see cref="Owns"/> was given, by the PATH it was recorded under — after the scratch's own folder and its homes, which are the existing work. Every
    /// removal is its own best effort: a folder that stays does not stop the next one.
    /// </summary>
    private void RemoveTheEmptyFolders()
    {
        foreach (var folder in _owned)
        {
            RemoveIfEmpty(folder, _note);
        }
    }

    /// <summary>
    /// A NON-recursive removal: it succeeds only for an EMPTY folder, so what a surviving descendant or another process wrote there is never the round's to delete.
    /// A folder that is not empty (<see cref="IOException"/>) or is in use or refused (<see cref="IOException"/> / <see cref="UnauthorizedAccessException"/>) is SAID, once, and left
    /// to the six-hour scratch sweep (<c>PanelService.PruneOldScratchDirs</c>); one that is already gone is nothing. Never throws — the round has ended and its outcome stands.
    /// </summary>
    private static void RemoveIfEmpty(string folder, Action<string> note)
    {
        try
        {
            System.IO.Directory.Delete(folder, recursive: false);
        }
        catch (DirectoryNotFoundException)
        {
            // Already gone: nothing to remove, nothing to say.
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note($"the round's folder {folder} was not removed ({e.Message}); the six-hour scratch sweep takes it");
        }
    }

    private void Delete()
    {
        try
        {
            if (System.IO.Directory.Exists(Directory) && KimiHomesDisposed())
            {
                GitScratch.DeleteEvenIfReadOnly(Directory);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _note($"the round's scratch folder {Directory} could not be deleted ({e.Message}); the scratch sweep takes it");
        }
    }

    /// <summary>
    /// D19's order for the Kimi homes this scratch KNOWS it holds (S4.15): every
    /// <c>kh-*</c> home has its <c>credentials</c> junction removed by its own name, the person's folder verified, under no live tree — BEFORE the
    /// shared deleter, which then meets no link. A stop is noted and the scratch is KEPT whole (the sweep's rule, <c>ConsultantHomeSweep</c>):
    /// deleting "the rest" would unlink the junction under a Kimi that is still running — its next refresh would write the rotated token into a
    /// folder it re-creates inside coai's home and sign the person out. The six-hour scratch sweep (<c>PanelService.PruneOldScratchDirs</c>) finishes it once
    /// the tree has ended — and it asks the same per-home hold before it deletes anything (E4.4 review B1), so it never takes the folder from under a live Kimi either.
    /// </summary>
    private bool KimiHomesDisposed()
    {
        var stopped = false;
        KimiHome.DisposeAllUnder(Directory, said =>
        {
            stopped = true;
            _note($"the round's scratch {Directory} is kept: {said}");
        });

        return !stopped;
    }
}

/// <summary>What a round has of the project's code for the reviewers that read files.</summary>
internal abstract record RoundTree
{
    private RoundTree()
    {
    }

    /// <summary>Nothing was asked for — no reviewer of this round reads files, the workspace is <c>none</c>, or the stage reads no code.</summary>
    public sealed record NotMade : RoundTree;

    /// <param name="Commit">The commit it was made from, shortened: the reviewers are told it.</param>
    public sealed record Made(ReviewSnapshot Snapshot, string Commit) : RoundTree;

    /// <summary>Asked for and refused: the round runs without the code, and says this sentence.</summary>
    public sealed record Refused(string Reason) : RoundTree;
}

/// <summary>Where one runtime's review launch starts, and how its citations come back — or why it does not start at all.</summary>
internal abstract record LaunchPlace
{
    private LaunchPlace()
    {
    }

    public sealed record At(string Directory, Runners.Reviewers.ICitedPaths Citations) : LaunchPlace;

    public sealed record Refused(string Reason) : LaunchPlace;
}
