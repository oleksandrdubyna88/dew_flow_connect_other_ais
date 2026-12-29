using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Every ONE-SHOT Kimi home — a question row's, a consultant check's — is disposed junction-first by its owner, by the one-shot sweep
/// after a crash, and by the root-less fallbacks (E5.3 decision g and judgement R4–R6 of <c>todo/PLAN_vibe_and_kimi_runtimes_E5.md</c>;
/// S5.3.7–S5.3.10, S5.3.20): <c>KimiHome.DisposeAllUnder</c> runs UNDER the folder's lock, a <c>Stopped</c> keeps the folder and its lock
/// file, every other entry goes under the lock, and the lock file and the folder go last, after the release.
/// </summary>
/// <remarks>
/// Every junction points at a fake person's folder inside this test's own <c>kimi-</c> fixture, which lives OUTSIDE the
/// one-shot root being deleted (a past CI failure: a person's folder inside the swept tree is deleted by enumeration order). The
/// tree hold is a plain non-inheriting <c>HeldFile.Take</c> in the test host; no test ever runs a real <c>kimi</c>.
/// </remarks>
public sealed class AOneShotKimiHomeIsDisposedJunctionFirstTests : IDisposable
{
    private readonly KimiFixture _person = new();
    private readonly TempDir _root = TempDir.For("kimi-oneshot-");
    private readonly List<string> _warned = [];
    private readonly List<string> _unlinkedByTheDeleter = [];

    public void Dispose()
    {
        GitScratch.AfterUnlink = null;
        KimiHome.AfterUnlink = null;
        _root.Dispose();
        _person.Dispose();
    }

    /// <summary>The deleter's own unlink recorder — a Kimi home disposed junction-first never lets the deleter meet its junction.</summary>
    private void RecordingTheDeleter() => GitScratch.AfterUnlink = _unlinkedByTheDeleter.Add;

    /// <summary>A made Kimi home <c>kh-x</c> inside <paramref name="folder"/>, with a session file Kimi would write.</summary>
    private KimiPlaces MadeHomeIn(string folder)
    {
        var places = _person.PlacesAt(Path.Combine(folder, "kh-x"));
        KimiHome.Made(HostKind.Windows, places, _person.ExpectedConfig()).Should().BeEmpty();
        Directory.CreateDirectory(Path.Combine(places.Home, "sessions"));
        File.WriteAllText(Path.Combine(places.Home, "sessions", "index.jsonl"), "x");

        return places;
    }

    private OneShotHome Reserved() =>
        VibeHomes.ReserveOneShot(_root, _warned.Add).Should().BeOfType<OneShotReservation.Reserved>().Subject.Home;

    private void ThePersonsFolderIsWhole(IReadOnlyList<string> before) =>
        _person.Hash().Should().Equal(before, "the person's folder: the same names, bytes and read-only bits as before");

    private void TheDeleterNeverMetTheJunction() =>
        _unlinkedByTheDeleter.Should().BeEmpty("the deleter's unlink recorder must not be invoked, because KimiHome unlinks the junction first");

    // ---------- S5.3.8 ----------

    [Fact]
    public void AOneShotHomeUnderALiveTree_IsKept_AndTheSweepTakesItLater()
    {
        using var standIn = WindowsStandIn.Begin();
        var home = Reserved();
        var places = MadeHomeIn(home.Folder);
        var before = _person.Hash();
        RecordingTheDeleter();
        var tree = ((Hold.Taken)HeldFile.Take(Path.Combine(places.OwnedRoot, KimiCredentialsLock.HomeHoldName))).Stream;
        try
        {
            home.Dispose();

            Directory.Exists(home.Folder).Should().BeTrue("a live tree keeps its home");
            OwnedPaths.IsLinkIfThere(places.Link).Should().BeTrue("the junction is still a link: unlinking it under a live kimi would sign the person out");
            File.Exists(Path.Combine(home.Folder, VibeHomes.LockName)).Should().BeTrue("a kept folder keeps its lock file (R4)");
            _warned.Where(said => !said.StartsWith("made ", StringComparison.Ordinal)).Should().ContainSingle()
                .Which.Should().Contain("kept").And.Contain("still running").And.Contain(home.Folder);
            HeldFile.IsHeld(Path.Combine(home.Folder, VibeHomes.LockName)).Should().BeFalse("the owner gave the lock back when it kept the folder");
        }
        finally
        {
            tree.Dispose();
        }

        _warned.Clear();

        VibeHomes.SweepOneShot(_root, DateTime.UtcNow + TimeSpan.FromDays(1), _warned.Add).Should().Be(1, "the tree ended, so the sweep finishes the folder");

        Directory.Exists(home.Folder).Should().BeFalse();
        TheDeleterNeverMetTheJunction();
        ThePersonsFolderIsWhole(before);
    }
}
