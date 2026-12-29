using System.Collections.Concurrent;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A Kimi conversation's ONE owned home, kept across its turns (E5.3 decisions a–e, j, k and judgement R1, R2, R8 of
/// <c>todo/PLAN_vibe_and_kimi_runtimes_E5.md</c>; S5.3.1–S5.3.4, S5.3.12, S5.3.13, S5.3.15, S5.3.16): the root is <c>&lt;folder&gt;\kh-&lt;10 hex&gt;</c>
/// and never the conversation folder whose turn the place holds; made at the first turn and written by nobody after; validated before
/// every turn, where the sign-in really is included; and serialised on the sign-in's gate with every other coai Kimi launch.
/// </summary>
/// <remarks>
/// The homes root is a temp folder of this test's; the person is <c>KimiFixture</c>'s, in another; the lock root is overridden
/// per async flow. A network path is a SEAM's answer, never a real target. The arms that drive <c>ConsultationService</c> (S5.3.4's record state,
/// S5.3.16 (i) through two consultations) wait for E5.4's <c>KimiConsultant</c>; what they pin is pinned here at the launch control.
/// </remarks>
public sealed class AConversationsKimiHomeTests : IDisposable
{
    private readonly KimiFixture _person = new();
    private readonly TempDir _homes = TempDir.For("kimi-homes-");
    private readonly List<string> _notes = [];

    public void Dispose()
    {
        _homes.Dispose();
        _person.Dispose();
    }

    private string Locks => Path.Combine(_person.Folder, "locks");

    private IDisposable Rooted() => KimiCredentialsLock.RootFor(Locks);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The shape E5.4's consultant declares to the places: a home under <c>coai-kimi</c>, no copy asked here (the lock order is the point, not the snapshot).</summary>
    private sealed class KimiShaped : IConsultantRuntime
    {
        public string Vendor => "kimi";

        public ConsultantMemory Memory => new ConsultantMemory.VendorRemembers();

        public string HomesFolder => ConsultantHomes.Kimi;

        public ReviewerInvocation Build(ConsultantLaunch launch) => throw new NotSupportedException("never launched here");

        public string ReadHandle(ProcessResult result) => string.Empty;

        public bool DroppedTheConversation(ProcessResult result) => false;
    }

    /// <summary>A Kimi on this "machine": its version, recording what was asked of it.</summary>
    private sealed class FakeKimi : IProcessLauncher
    {
        public ConcurrentQueue<ProcessRequest> Started { get; } = new();

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Started.Enqueue(request);

            return Task.FromResult(new ProcessResult(0, "kimi 2.1.1\r\n", string.Empty, TimedOut: false));
        }
    }

    /// <summary>The conversation's place: <c>&lt;homes&gt;\coai-kimi\&lt;id&gt;</c>, held, stamped and locked for the turn.</summary>
    private async Task<ConsultantPlace> PlaceAsync(string id)
    {
        var places = new ConsultantPlaces(_homes, ConversationFolder.StoreOf(_homes.At("data")), new ProcessLauncher(), _notes.Add);
        var place = await places.ForConversationAsync(new KimiShaped(), id, _homes.At("repo"), TimeSpan.FromMinutes(12), Ct);
        place.Refusal.Should().BeEmpty();

        return place;
    }

    /// <summary>The adapter E5.4 composes over, on this fake person: the launch rooted at <c>KimiHome.HomeFor(OwnedScratch, …)</c>.</summary>
    private KimiRuntime Runtime() => new("kimi", HostKind.Windows, new KimiSeams(root => _person.PlacesAt(root), () => ("coai-mcp", [])));

    private ReviewerInvocation Invocation(KimiRuntime runtime, string ownedScratch) =>
        runtime.Build(ConsultantRoles.Consult, "Reply with exactly: OK", _homes.At("repo"), string.Empty, _homes.At("answers"), new ReviewerSettings("kimi") { OwnedScratch = ownedScratch });

    private static string HomeOf(ReviewerInvocation invocation) => KimiEnvironment.FlagOf(invocation.Request, Runners.Acp.AcpWords.HomeFlag);

    /// <summary>One turn through the ONE control, as the executor asks it — bounded, so a launch that waits for its own caller is a sentence and not a hang.</summary>
    private static async Task<LaunchTurn> TurnAsync(KimiRuntime runtime, ReviewerInvocation invocation, FakeKimi kimi, TimeSpan within)
    {
        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        bounded.CancelAfter(within);
        try
        {
            return await runtime.TakeTurnAsync(invocation, kimi, bounded.Token);
        }
        catch (OperationCanceledException) when (!Ct.IsCancellationRequested)
        {
            Assert.Fail($"Expected the launch turn to be taken within {within.TotalSeconds:0}s, but TakeTurnAsync was cancelled waiting for the turn of {HomeOf(invocation)}");
            throw;
        }
    }

    // ---------- S5.3.2 ----------

    /// <summary>Every entry of <c>home/</c> and <c>os/</c>: a file as its bytes' hash, a link as its target, a folder by name — the junction never entered.</summary>
    private static List<string> Listing(KimiPlaces places) =>
    [
        .. new[] { places.Home, places.Os }.SelectMany(folder => Directory.EnumerateFileSystemEntries(folder).Order(StringComparer.Ordinal))
            .Select(entry => OwnedPaths.IsLinkIfThere(entry) ? $"{entry} -> {Junctions.Target(entry)}"
                : File.Exists(entry) ? $"{entry} {Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(entry)))}"
                : $"{entry}/"),
    ];

    // ---------- S5.3.12 ----------

    [Fact]
    public async Task AConsultTurnAndAReviewerLaunch_OnOneSignIn_NeverOverlap()
    {
        using var standIn = WindowsStandIn.Begin();
        using var rooted = Rooted();
        using var place = await PlaceAsync(ConsultationStore.NewId());
        var runtime = Runtime();
        var conversation = Invocation(runtime, place.Folder);
        var round = Invocation(runtime, Directory.CreateDirectory(_homes.At("coai-answers-round")).FullName);
        var gate = KimiCredentialsLock.PathFor(_person.Credentials);

        var first = await TurnAsync(runtime, conversation, new FakeKimi(), TimeSpan.FromSeconds(5));
        var second = runtime.TakeTurnAsync(round, new FakeKimi(), Ct);

        first.Refusal.Should().BeEmpty();
        HeldFile.IsHeld(gate).Should().BeTrue("both launches key the same gate file: the fake person's credentials folder");
        (await Task.WhenAny(second, Task.Delay(1500, Ct))).Should().NotBe(second, "the round's launch on the one sign-in waits for the conversation's turn");
        first.Dispose();
        var turn = await second.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        turn.Refusal.Should().BeEmpty();
        HeldFile.IsHeld(gate).Should().BeTrue();
        turn.Dispose();
        HeldFile.IsHeld(gate).Should().BeFalse();
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        while ((seen = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, seen) != seen)
        {
        }
    }
}
