using System.Text;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A persistent consultant home has a BOUNDED life (D20 of <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>): a conversation's
/// folder under <c>coai-vibe/</c> or <c>coai-kimi/</c> is removed on the consultation sweep's beat and at server start once
/// its conversation is over, unknown to the store, or idle past the window — never while a turn could still run in it
/// (its locks, its turn's ceiling), never a folder another store made, never through a link, and never as the reason the
/// sweep fails.
/// </summary>
/// <remarks>
/// Against fake roots and real record stores in temp folders — never the machine's own local data. A Kimi home here is
/// only its SHAPE (a <c>credentials</c> junction to a folder standing in for the person's): no Kimi adapter exists yet, and
/// the sweep is runtime-neutral, so it must already be safe for the home a later build will make.
/// </remarks>
public sealed class ConsultantHomeSweepTests : IAsyncLifetime
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    /// <summary>A consult turn's ceiling at the default ten-minute launch: <c>ConsultationDeadline.For</c>.</summary>
    private static readonly TimeSpan Ceiling = ConsultationDeadline.For(TimeSpan.FromMinutes(10));

    private static readonly byte[] Token = Encoding.UTF8.GetBytes("""{"refresh_token":"not-a-real-one"}""");

    private readonly TempDir _dir = TempDir.For("coai-answers-homesweep-");
    private readonly List<string> _said = [];
    private readonly List<string> _deleted = [];
    private ConsultationStore _store = null!;

    private string Homes => Directory.CreateDirectory(_dir.At("local")).FullName;

    private string Data => _dir.At("data");

    /// <summary>This test's store as an owner — what its folders are stamped with, unless a test says another.</summary>
    private string Store => ConversationFolder.StoreOf(Data);

    private string Persons => _dir.At("persons-credentials");

    private string Secret => Path.Combine(Persons, "kimi-code-env.json");

    public async ValueTask InitializeAsync()
    {
        _store = new ConsultationStore(Data);
        Directory.CreateDirectory(Persons);
        await File.WriteAllBytesAsync(Secret, Token, TestContext.Current.CancellationToken);
        File.SetAttributes(Secret, FileAttributes.ReadOnly);
    }

    public ValueTask DisposeAsync()
    {
        foreach (var file in Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories).Where(file => !Runners.Snapshots.SnapshotLinks.IsLink(file)))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        _dir.Dispose();

        return ValueTask.CompletedTask;
    }

    private static ConsultationRecord Record(string status, DateTime? updated = null) =>
        new(ConsultationStore.NewId(), "caller-1", CallerIdentity.Claude, "no-session", "D:/repo", "main", "0123abc",
            "mistral", "glm-5-3", "vibe", "vendorRemembers", 5, ConsultationStore.Stamp(DateTime.UtcNow))
        {
            Status = status,
            RunnerPid = Environment.ProcessId,
            UpdatedUtc = ConsultationStore.Stamp(updated ?? DateTime.UtcNow),
        };

    /// <summary>
    /// A conversation's folder with a home and a snapshot in it, every stamp <paramref name="age"/> old, stamped by
    /// <paramref name="store"/> (this test's unless said) with a turn that started then and ENDED — or, with
    /// <paramref name="running"/>, a turn that started <paramref name="startedAgo"/> ago and never ended (a killed server).
    /// </summary>
    private string Home(string homes, string id, TimeSpan age, string? store = null, bool running = false, TimeSpan? startedAgo = null, string? root = null)
    {
        var folder = ConsultantHomes.ConversationFolder(root ?? Homes, homes, id);
        var home = Path.Combine(folder, "vh-0123456789");
        Directory.CreateDirectory(Path.Combine(home, "logs"));
        Directory.CreateDirectory(Path.Combine(folder, "tree"));
        File.WriteAllText(Path.Combine(home, "vibehistory"), "x");
        File.WriteAllText(Path.Combine(folder, "tree", "Parser.cs"), "x");
        if (store is not "")
        {
            ConversationFolder.Begin(folder, store ?? Store, DateTime.UtcNow - (startedAgo ?? age), Ceiling);
            if (!running)
            {
                ConversationFolder.End(folder);
            }
        }

        Aged(folder, age);

        return folder;
    }

    /// <summary>The folder and its direct entries stamped <paramref name="age"/> ago — what the sweep reads.</summary>
    private static void Aged(string folder, TimeSpan age)
    {
        var then = DateTime.UtcNow - age;
        foreach (var entry in Directory.EnumerateFileSystemEntries(folder).Where(entry => !Runners.Snapshots.SnapshotLinks.IsLink(entry)))
        {
            Directory.SetLastWriteTimeUtc(entry, then);
        }

        Directory.SetLastWriteTimeUtc(folder, then);
    }

    private HomeSweepInputs Inputs(string? store = null, Func<string, ConsultationRecord?>? recordOf = null, string? root = null) =>
        new(root ?? Homes, store ?? Store, recordOf ?? _store.Read, DateTime.UtcNow, Window);

    /// <summary>The shared deleter, recording every entry it is handed.</summary>
    private void Recording(string entry)
    {
        _deleted.Add(entry);
        GitScratch.DeleteEvenIfReadOnly(entry);
    }

    private int Sweep(HomeSweepInputs? inputs = null, Action<string>? delete = null) =>
        ConsultantHomeSweep.Sweep(inputs ?? Inputs(), _said.Add, delete ?? Recording);

    private void TheSecretIsUntouched()
    {
        File.ReadAllBytes(Secret).Should().Equal(Token, "the person's credentials keep their bytes");
        File.GetAttributes(Secret).HasFlag(FileAttributes.ReadOnly).Should().BeTrue("and their attribute — the sweep never walked through the link");
    }

    // ---------- E5.3: the CONVERSATION shape — `kh-x` beside `tree\`, the stamp and the lock (S5.3.5, S5.3.6, S5.3.18, S5.3.19) ----------

    /// <summary>
    /// A Kimi conversation's folder as E5.3 shapes it: <c>coai-kimi\&lt;id&gt;\</c> holding <c>tree\</c>, the stamp, <c>coai-turn.lock</c> and
    /// <c>kh-x\home\credentials</c> — a junction to the fake person's folder, which lives OUTSIDE the swept tree. Stamped by this store, its turn ended.
    /// </summary>
    private async Task<(string Folder, string Root, string Junction)> KimiKhConversationAsync(string id, TimeSpan? age = null)
    {
        var folder = ConsultantHomes.ConversationFolder(Homes, ConsultantHomes.Kimi, id);
        var root = Path.Combine(folder, "kh-x");
        Directory.CreateDirectory(Path.Combine(folder, "tree"));
        File.WriteAllText(Path.Combine(folder, "tree", "Parser.cs"), "x");
        Directory.CreateDirectory(Path.Combine(root, "home", "sessions"));
        Directory.CreateDirectory(Path.Combine(root, "os"));
        File.WriteAllText(Path.Combine(root, "home", "config.toml"), "coai's render");
        File.WriteAllText(Path.Combine(root, "home", "sessions", "index.jsonl"), "x");
        var junction = Path.Combine(root, "home", "credentials");
        await DirectoryLink.MakeAsync(new ProcessLauncher(), junction, Persons);
        ConversationFolder.Begin(folder, Store, DateTime.UtcNow - (age ?? Window * 2), Ceiling);
        ConversationFolder.End(folder);
        // The lock file as a turn leaves it: taken once and given back.
        ConversationFolder.TakeTurn(folder).Should().BeOfType<Hold.Taken>().Which.Stream.Dispose();
        Aged(folder, age ?? Window * 2);

        return (folder, root, junction);
    }

    /// <summary>What the sweep SAID, without the one line about a temp root's homes folder being made private (a temp root passes its ACL down).</summary>
    private List<string> Warned() => [.. _said.Where(said => !said.StartsWith("made ", StringComparison.Ordinal))];

    /// <summary>S5.3.18 (R10 (v)): a tree alive on the kh home — its <c>coai-tree.lock</c> held — keeps the folder with the junction intact; the next beat after it ends finishes junction-first.</summary>
    [Fact]
    public async Task TheConversationSweep_KeepsAKhHomeWhoseTreeIsAlive_AndTakesItOnceItEnds()
    {
        var closed = Record(ConsultationStatuses.Closed);
        _store.Write(closed);
        var (folder, root, junction) = await KimiKhConversationAsync(closed.Id);
        var hold = Path.Combine(root, KimiCredentialsLock.HomeHoldName);
        await File.WriteAllTextAsync(hold, string.Empty, TestContext.Current.CancellationToken);
        Aged(folder, Window * 2);
        var unlinkedByTheDeleter = new List<string>();
        GitScratch.AfterUnlink = unlinkedByTheDeleter.Add;
        var held = ((Hold.Taken)HeldFile.Take(hold)).Stream;
        try
        {
            Sweep().Should().Be(0, "a live tree keeps its home");

            OwnedPaths.IsLinkIfThere(junction).Should().BeTrue($"{junction} must still be a link because a live tree keeps its home");
            Warned().Should().ContainSingle().Which.Should().Contain("still running").And.Contain("kept this beat");
            Directory.Exists(folder).Should().BeTrue();
            held.Dispose();

            Sweep().Should().Be(1, "the tree ended: the next beat finishes");
        }
        finally
        {
            held.Dispose();
            GitScratch.AfterUnlink = null;
        }

        Directory.Exists(folder).Should().BeFalse();
        unlinkedByTheDeleter.Should().BeEmpty("the deleter met no link: KimiHome unlinked the junction first");
        TheSecretIsUntouched();
    }

    [Fact]
    public void ALiveConversationsHome_IsKept_AndARunningTurnsHomeEvenWhenItsStampsAreOld()
    {
        var open = Record(ConsultationStatuses.Open);
        var asking = Record(ConsultationStatuses.Asking, DateTime.UtcNow - Window * 2);
        _store.Write(open);
        _store.Write(asking);
        var openHome = Home(ConsultantHomes.Vibe, open.Id, TimeSpan.FromMinutes(1));
        var askingHome = Home(ConsultantHomes.Vibe, asking.Id, Window * 2, running: true, startedAgo: TimeSpan.FromMinutes(2));

        Sweep().Should().Be(0);

        Directory.Exists(openHome).Should().BeTrue("an open conversation written inside the window is alive");
        Directory.Exists(askingHome).Should().BeTrue("its turn started two minutes ago — inside its ceiling, so its child may still run");
    }

    /// <summary>
    /// P0 of the plan round: a host that died mid-turn leaves an <c>asking</c> record and a stamp that never ended. Once the
    /// turn's own ceiling has passed and nobody holds its lock, that home is due like an over one; inside the ceiling it is
    /// kept, whatever its stamps say.
    /// </summary>
    [Fact]
    public void AnAskingRecordWhoseHostDied_IsDueOnceItsTurnsCeilingHasPassed_NeverBefore()
    {
        var stale = Record(ConsultationStatuses.Asking, DateTime.UtcNow - Ceiling * 2);
        var running = Record(ConsultationStatuses.Asking, DateTime.UtcNow - Ceiling * 2);
        _store.Write(stale);
        _store.Write(running);
        var staleHome = Home(ConsultantHomes.Vibe, stale.Id, Ceiling * 2, running: true, startedAgo: Ceiling + TimeSpan.FromMinutes(1));
        var runningHome = Home(ConsultantHomes.Vibe, running.Id, Ceiling * 2, running: true, startedAgo: Ceiling - TimeSpan.FromMinutes(1));

        Sweep().Should().Be(1);

        Directory.Exists(staleHome).Should().BeFalse("its turn's ceiling has passed and no lock is held: nothing of it still runs");
        Directory.Exists(runningHome).Should().BeTrue("a minute inside its ceiling its Vibe child may still be running");
    }

    // ---------- whose folder it is, and the locks (R1) ----------

    /// <summary>
    /// R1 (a): two servers with two data directories share one homes root. A folder the OTHER store made is not judged by
    /// this store's records — its own records may well be open — and is left alone until it has not been written for the
    /// foreign age (seven days); one nobody stamped the same.
    /// </summary>
    [Fact]
    public void AnotherStoresFolder_AndAnUnstampedOne_AreLeftAlone_UntilTheyArePastTheForeignAge()
    {
        var other = ConversationFolder.StoreOf(_dir.At("other-data"));
        var theirs = Home(ConsultantHomes.Vibe, ConsultationStore.NewId(), TimeSpan.FromDays(1), store: other);
        var unstamped = Home(ConsultantHomes.Vibe, ConsultationStore.NewId(), TimeSpan.FromDays(1), store: "");
        var abandoned = Home(ConsultantHomes.Vibe, ConsultationStore.NewId(), TimeSpan.FromDays(8), store: other);

        Sweep().Should().Be(1);

        Directory.Exists(theirs).Should().BeTrue("a day old, idle past this store's window — and none of this store's business");
        Directory.Exists(unstamped).Should().BeTrue("no stamp, no owner: judged by age alone");
        Directory.Exists(abandoned).Should().BeFalse("past the record store's own retention nobody's record can still be open");
        _deleted.Should().NotContain(entry => entry.StartsWith(theirs, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>R1 (b): a turn held in ANOTHER process — the folder's turn lock, which the in-process turns cannot see.</summary>
    [Fact]
    public void AFolderWhoseTurnLockIsHeldElsewhere_IsSkipped_NothingDeleted_AndGoneOnceLetGo()
    {
        var record = Record(ConsultationStatuses.Closed);
        _store.Write(record);
        var folder = Home(ConsultantHomes.Vibe, record.Id, Window * 2);
        var elsewhere = ConversationFolder.TakeTurn(folder).Should().BeOfType<Hold.Taken>().Which.Stream;

        Sweep().Should().Be(0, "another process runs a turn in it");
        _deleted.Should().BeEmpty("not one entry is touched while the lock is held");
        Directory.Exists(folder).Should().BeTrue();

        elsewhere.Dispose();
        Sweep().Should().Be(1);
        Directory.Exists(folder).Should().BeFalse();
    }

    // ---------- never through a link (R2) ----------

    /// <summary>
    /// R2: the homes folder itself redirected — <c>coai-vibe</c> a junction to a folder outside, holding an aged conversation
    /// and a read-only sentinel. Nothing is swept through it: the conversation stays, the sentinel keeps its bytes and its
    /// attribute, and the sweep says why.
    /// </summary>
    [Fact]
    public async Task AHomesFolderThatIsALink_IsNeverSweptThrough()
    {
        var outside = _dir.At("outside");
        var conversation = Home(ConsultantHomes.Vibe, ConsultationStore.NewId(), Window * 2, root: outside);
        var sentinel = Path.Combine(outside, ConsultantHomes.Vibe, "sentinel.txt");
        await File.WriteAllBytesAsync(sentinel, Token, TestContext.Current.CancellationToken);
        File.SetAttributes(sentinel, FileAttributes.ReadOnly);
        Directory.CreateDirectory(Homes);
        await DirectoryLink.MakeAsync(new ProcessLauncher(), Path.Combine(Homes, ConsultantHomes.Vibe), Path.Combine(outside, ConsultantHomes.Vibe));

        Sweep().Should().Be(0);

        Directory.Exists(conversation).Should().BeTrue("the aged conversation behind the link is not this root's");
        File.ReadAllBytes(sentinel).Should().Equal(Token);
        File.GetAttributes(sentinel).HasFlag(FileAttributes.ReadOnly).Should().BeTrue();
        _said.Should().Contain(line => line.Contains("is a link", StringComparison.Ordinal));
        DirectoryLink.Remove(Path.Combine(Homes, ConsultantHomes.Vibe));
    }

    [Fact]
    public async Task AConversationFolderThatIsALink_IsLeftAlone_AndItsTargetUntouched()
    {
        var outside = Home(ConsultantHomes.Vibe, ConsultationStore.NewId(), Window * 2, root: _dir.At("outside"));
        var link = ConsultantHomes.ConversationFolder(Homes, ConsultantHomes.Vibe, ConsultationStore.NewId());
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        await DirectoryLink.MakeAsync(new ProcessLauncher(), link, outside);

        Sweep().Should().Be(0);

        Directory.Exists(outside).Should().BeTrue();
        File.Exists(Path.Combine(outside, "tree", "Parser.cs")).Should().BeTrue("nothing behind the link was deleted");
        _said.Should().Contain(line => line.Contains("is a link", StringComparison.Ordinal));
        DirectoryLink.Remove(link);
    }

    // ---------- through the service: the start sweep, and the beat's order ----------

    private PanelService Service() => new(
        new PanelSettings
        {
            Providers = [],
            Rounds = PanelConfig.Uniform(3, 2),
            DataDir = Data,
            ConsultIdle = Window,
            ConsultantHomesRoot = Homes,
        },
        VaultKeys.None("no vault in tests"),
        default,
        new ProcessLauncher(),
        Logger.None, Noticing.None);

    [Fact]
    public void OnOneBeat_TheRecordsAreSweptFirst_SoALapsedConversationsHomeGoesWithIt()
    {
        var service = Service();
        var record = Record(ConsultationStatuses.Open, DateTime.UtcNow - Window * 2);
        _store.Write(record);
        var folder = Home(ConsultantHomes.Vibe, record.Id, Window * 2);
        // The home's own stamps young, so only rule (b) — the record the pass just lapsed — can take it.
        Aged(folder, TimeSpan.Zero);

        service.SweepConsultations();

        _store.Read(record.Id)!.IsOver.Should().BeTrue("the record pass lapsed it");
        Directory.Exists(folder).Should().BeFalse("and its home went on the same beat, by rule (b)");
    }
}
