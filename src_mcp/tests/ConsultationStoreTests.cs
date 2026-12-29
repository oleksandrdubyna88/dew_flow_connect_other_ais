using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The consultation file: written before the launch, swept when its server is gone.</summary>
public sealed class ConsultationStoreTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-consult-store-").Path;
    private readonly ConsultationStore _store;

    public ConsultationStoreTests() => _store = new ConsultationStore(_data);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    private static ConsultationRecord Record(string status = ConsultationStatuses.Asking, string handle = "", int pid = 4242, DateTime? updated = null) =>
        new(ConsultationStore.NewId(), "caller-1", CallerIdentity.Claude, "no-session", "D:/repo", "main", "0123abc",
            "codex", "gpt-5.6", "codex", "vendorRemembers", 5, ConsultationStore.Stamp(DateTime.UtcNow))
        {
            Status = status,
            Handle = handle,
            RunnerPid = pid,
            UpdatedUtc = ConsultationStore.Stamp(updated ?? DateTime.UtcNow),
        };

    [Fact]
    public void AnIdThatIsNotOneOfOurs_IsNeverTurnedIntoAPath()
    {
        // The id arrives from a caller and becomes a file name.
        foreach (var hostile in (string[])["../../settings", "a/b", "nope", "", new string('f', 40)])
        {
            _store.Read(hostile).Should().BeNull($"'{hostile}' is not a consultation id");
        }
    }

    /// <summary>
    /// A well-NAMED file whose JSON carries no id is skipped — it does not take the sweep down.
    /// </summary>
    /// <remarks>
    /// The name is the guard, so such a file gets as far as being deserialised, and a missing
    /// <c>id</c> deserialises to null however non-nullable the property is — a state this store's own
    /// remark records having met live, when the local route's answer schema landed in this directory.
    /// <c>Regex.IsMatch(null)</c> throws, and `All` is what `Sweep` enumerates, so ONE such file
    /// stopped the sweep for every record behind it: interrupted consultations never reconciled,
    /// finished ones never retired. (CodeRabbit, on the pull request.)
    /// </remarks>
    [Fact]
    public void AFileWithNoIdAtAll_IsSkippedRatherThanStoppingTheSweep()
    {
        var real = Record(handle: "0198-bbbb");
        _store.Write(real);
        // Named like one of ours — 32 hex digits — and holding JSON with no `id` at all.
        File.WriteAllText(
            Path.Combine(_store.Directory, new string('a', 32) + ".json"),
            "{\"repoPath\": \"D:/repo\", \"branch\": \"main\"}");

        var act = () => _store.All();

        act.Should().NotThrow("one unreadable file must not hide every readable one");
        _store.All().Should().ContainSingle(one => one.Id == real.Id);
        _store.Sweep(_ => false, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7))
            .Should().Be(1, "the real record is still reconciled");
    }

    /// <summary>
    /// A turn is NOT orphaned while somebody still holds the repository's lock.
    /// </summary>
    /// <remarks>
    /// The pid alone was the whole test, and a pid is not a fact every server can see: a second one
    /// in another container or under another user reads the first's process as gone and writes a
    /// terminal record over a consultation that is still running — which the live card and the log
    /// then show as interrupted while the vendor is mid-answer. The lock is what both CAN see.
    /// (CodeRabbit, on the pull request.)
    /// </remarks>
    [Fact]
    public async Task ASweepLeavesAnAskingRecordAlone_WhileItsRepositoryLockIsHeld()
    {
        var repo = TempDir.For("coai-held-").Path;
        try
        {
            var record = Record(handle: "0198-bbbb") with { RepoPath = repo };
            _store.Write(record);

            // Somebody IS working in there — the lock the running consultation holds.
            using (await RepositoryLock.TryTakeAsync(_data, repo, TimeSpan.Zero, TestContext.Current.CancellationToken))
            {
                _store.Sweep(_ => false, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7))
                    .Should().Be(0, "a dead pid this server cannot vouch for is not a finished turn");
                _store.Read(record.Id)!.Status.Should().Be(ConsultationStatuses.Asking);
            }

            // Released, and the same sweep now reconciles it.
            _store.Sweep(_ => false, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7)).Should().Be(1);
            _store.Read(record.Id)!.Status.Should().Be(ConsultationStatuses.Interrupted);
        }
        finally
        {
            try
            {
                Directory.Delete(repo, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void ASweepFlipsAnAskingRecordWhoseServerIsGone_ToInterruptedWhenItHoldsAHandle()
    {
        // The turn may have been accepted and paid for. The handle is what makes it resumable.
        var record = Record(handle: "0198-bbbb");
        _store.Write(record);

        _store.Sweep(_ => false, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7)).Should().Be(1);

        _store.Read(record.Id)!.Status.Should().Be(ConsultationStatuses.Interrupted);
    }

    [Fact]
    public void ALIVEServersConsultationIsLeftAlone()
    {
        // Two servers share one data directory as a matter of course — one per MCP client.
        var record = Record(handle: "0198-cccc");
        _store.Write(record);

        _store.Sweep(_ => true, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7)).Should().Be(0);

        _store.Read(record.Id)!.Status.Should().Be(ConsultationStatuses.Asking);
    }

    /// <summary>
    /// An <c>asking</c> record older than any turn may run is not a running turn, whoever its pid is.
    /// </summary>
    /// <remarks>
    /// Observed live on 2026-09-26: a turn's record could not be rewritten after the consultant had
    /// answered, the exception left the turn without settling it, and the record sat at <c>asking</c>
    /// for over an hour naming the SERVER's own pid — which was alive, so the pid rule kept it for
    /// ever while the cadence gate refused the epic's code round for want of a consultation nobody
    /// could end. A live turn is protected by the repository's lock, not by its pid; a record nobody
    /// holds the lock for, past the deadline the turn itself runs under, was left behind.
    /// </remarks>
    [Fact]
    public void AnAskingRecordPastItsTurnDeadline_IsSweptAlthoughItsServerIsAlive()
    {
        var record = Record(updated: DateTime.UtcNow.AddMinutes(-16));
        _store.Write(record);

        _store.Sweep(_ => true, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7))
            .Should().Be(1, "nobody holds the repository's lock and the turn's deadline is long past");

        var swept = _store.Read(record.Id)!;
        swept.Status.Should().Be(ConsultationStatuses.Failed, "nothing was said on the stream, so there is no handle to resume");
        swept.Reason.Should().Contain("deadline");
        swept.EndedUtc.Should().NotBeEmpty();
    }

    [Fact]
    public void ASweepHoldingAStaleCopy_DoesNotDeleteAnOldConsultationThatHasSinceBeenGivenItsVerdict()
    {
        // The same race on the expiry side (CodeRabbit, the pull request): a lapsed cadence consultation past
        // retention is read by the sweep, then somebody records how it ended — which makes it the group's
        // evidence, never to be deleted — and the sweep's delete, decided on the old copy, would take it.
        var ended = ConsultationStore.Stamp(DateTime.UtcNow.AddDays(-9));
        var stale = Record(ConsultationStatuses.Closed, updated: DateTime.UtcNow.AddDays(-9)) with
        {
            Kind = "cadence",
            Outcome = ConsultationOutcomes.Lapsed,
            EndedUtc = ended,
        };
        _store.Write(stale with { Outcome = ConsultationOutcomes.Solved, UpdatedUtc = ConsultationStore.Stamp(DateTime.UtcNow) });

        var swept = _store.SweepOne(stale, _ => true, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7));

        swept.Should().BeFalse("the record on disk now carries a verdict; the sweep's copy is out of date");
        _store.Read(stale.Id)!.Outcome.Should().Be(ConsultationOutcomes.Solved);
    }

    [Fact]
    public void AFinishedRecordInsideRetention_IsKeptForTheLog()
    {
        var record = Record(ConsultationStatuses.Closed, updated: DateTime.UtcNow.AddDays(-1)) with
        {
            EndedUtc = ConsultationStore.Stamp(DateTime.UtcNow.AddDays(-1)),
        };
        _store.Write(record);

        _store.Sweep(_ => true, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7)).Should().Be(0);

        File.Exists(_store.PathFor(record.Id)).Should().BeTrue();
    }

    /// <summary>
    /// A record file written by an OLDER build comes back with empty strings, never nulls.
    /// </summary>
    /// <remarks>
    /// <para>The source-generated deserializer skips property INITIALISERS for members the JSON
    /// does not carry — the <c>PersistedSession</c> precedent this record already names for its
    /// collections. Every string on it had the same hole: a file from before a field existed reads
    /// back null, and the first <c>.Length</c> anywhere downstream throws.</para>
    /// <para>Found by the <c>--close-consult</c> scenario, which crashed with a
    /// <c>NullReferenceException</c> on a record whose <c>reason</c> the file simply did not have —
    /// which is every record written before issue #309. (issue #309.)</para>
    /// </remarks>
    [Fact]
    public void ARecordFromAnOlderBuild_ReadsBackWithEmptyStringsRatherThanNulls()
    {
        var store = new ConsultationStore(_data);
        var id = ConsultationStore.NewId();
        Directory.CreateDirectory(store.Directory);
        // Exactly the members an older build wrote, and not one more.
        File.WriteAllText(store.PathFor(id), $$"""
            {
              "id": "{{id}}",
              "caller": "repo:somewhere",
              "callerKind": "claude",
              "sessionId": "s1",
              "repoPath": "D:/repo",
              "branch": "main",
              "headSha": "sha",
              "vendor": "codex",
              "model": "gpt-6",
              "runtime": "codex",
              "memory": "vendorRemembers",
              "maxTurns": 5,
              "startedUtc": "2026-09-17T09:00:00.0000000Z",
              "status": "open"
            }
            """);

        var record = store.Read(id)!;

        record.Reason.Should().NotBeNull("a missing member must not come back as null");
        record.EndedUtc.Should().NotBeNull();
        record.UpdatedUtc.Should().NotBeNull();
        record.Outcome.Should().NotBeNull();
        record.Handle.Should().NotBeNull();
        record.Alert.Should().NotBeNull();
        // And the one thing anybody does with them does not throw.
        var lengths = () => record.Reason.Length + record.EndedUtc.Length + record.Outcome.Length
            + record.UpdatedUtc.Length + record.Handle.Length + record.Alert.Length;
        lengths.Should().NotThrow();
    }
}

/// <summary>The per-caller call cap — and what it does when it cannot write its own counter.</summary>
public sealed class ConsultCallCounterTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-consult-count-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    [Fact]
    public void CallsAreCountedUntilTheCap_ThenRefused()
    {
        var counter = new ConsultCallCounter(_data);
        var now = DateTime.UtcNow;

        for (var i = 1; i <= 3; i++)
        {
            var taken = counter.TryTake("caller-a", 3, now);
            (taken.Allowed, taken.Used, taken.Note).Should().Be((true, i, string.Empty));
        }

        counter.TryTake("caller-a", 3, now).Allowed.Should().BeFalse();
    }

    [Fact]
    public void AnUnwritableCounter_StillENFORCESTheCap_AndSaysSo()
    {
        // NEVER fail open: the split-order claim can, because a repeated instruction is cheap; a
        // call cap that fails open is a runaway agent on a paid vendor. Two reviewers, plan round.
        var unwritable = Path.Combine(_data, "not-a-directory");
        File.WriteAllText(unwritable, "this is a file, so no directory can be made inside it");
        var counter = new ConsultCallCounter(unwritable);
        var now = DateTime.UtcNow;
        var caller = "caller-" + Guid.NewGuid().ToString("N");

        var first = counter.TryTake(caller, 2, now);
        first.Allowed.Should().BeTrue();
        first.Note.Should().Contain("in memory");

        counter.TryTake(caller, 2, now).Allowed.Should().BeTrue();
        counter.TryTake(caller, 2, now).Allowed.Should().BeFalse("the cap holds even with no file to write it in");
    }
}

/// <summary>
/// Whether two spellings name one checkout — the comparison <c>status</c> stands on.
/// </summary>
/// <remarks>
/// The two sides reach this from different places: the RECORD holds what git answered, which is the
/// real path, and the query holds whatever the session was opened with. Nothing keeps those two
/// spellings equal, and on macOS they are routinely not.
/// </remarks>
public sealed class SameCheckoutTests
{
    /// <summary>
    /// The temp folder as the resolver spells it. The seams below stand a link in for ONE path by comparing the path the resolver asks
    /// about with the path the test named, as text; on macOS the temp folder is <c>/var/folders/…</c> and the resolver asks about
    /// <c>/private/var/folders/…</c>, so a seam keyed on the unresolved spelling never matches.
    /// </summary>
    private static string ResolvedTemp { get; } = Path.TrimEndingDirectorySeparator(
        RealPath.Resolve(TempDir.Root) is { Ok: true } real ? real.Path : TempDir.Root);

    /// <summary>
    /// A checkout git reports THROUGH its links is the one the caller asked about.
    /// </summary>
    /// <remarks>
    /// <para>This is what failed on macOS, and it failed silently in the most expensive direction.
    /// <c>status</c> exists so a compacted conversation can find the consultation it already opened;
    /// the record held <c>/private/var/folders/…</c> because that is what git answers, the query
    /// held <c>/var/folders/…</c> because that is what the session was opened with, and
    /// <c>GetFullPath</c> — which normalises separators and <c>..</c> and nothing else — called them
    /// different. So <c>status</c> reported nothing open about an open consultation, and the caller
    /// did the reasonable thing with that answer: opened a second one, collected the tree again, and
    /// asked a model that had already answered, from scratch, on the same budget.</para>
    /// <para>The link is a seam rather than a real one, so this holds on every platform instead of
    /// only on the one that has a <c>/private</c>.</para>
    /// </remarks>
    [Fact]
    public void ACheckoutReachedThroughALink_IsTheSameCheckout()
    {
        var said = Path.Combine(ResolvedTemp, "coai-checkout-as-said");
        var real = Path.Combine(ResolvedTemp, "coai-checkout-as-resolved");

        Entry Link(string p) =>
            string.Equals(
                Path.TrimEndingDirectorySeparator(p),
                Path.TrimEndingDirectorySeparator(said),
                StringComparison.OrdinalIgnoreCase)
                ? Entry.Link(real)
                : RealPath.Lstat(p);

        ConsultationService.SamePath(real, said, Link)
            .Should().BeTrue("git answers with the resolved path and the session was opened with the other one");
    }
}
