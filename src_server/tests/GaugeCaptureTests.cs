using System.Net.Http.Json;
using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The Team server captures the codex gauge, safely — story 6.1a of <c>research/PLAN_every_round_is_counted.md</c>: inside
/// the slot's lease, after the job, behind the expiry guard, suspended on an authentication error, never changing the
/// job's result, never logging what the reader said.
/// </summary>
/// <remarks>
/// <para>Through the REAL <see cref="JobRunner"/>, <see cref="SlotRegistry"/> on disk and <see cref="GaugeCapture"/>,
/// with two fakes for the two processes a test cannot have: a reviewer (a fake <see cref="IReviewLauncher"/>, the seam
/// every runner test uses) and the reader (a fake <see cref="IProcessLauncher"/> answering the MEASURED app-server
/// line, research/RESULTS_vendor_quota_gauges.md §2.2). The containment against a real process is
/// <see cref="ReaderBarrierTests"/>'s and the crash harness's.</para>
/// <para>Every credential is fake and disposable: a token set in codex's shape under a temp directory, a JWT signed by
/// nobody whose one claim is its expiry.</para>
/// <para>In the server collection because two of these start the in-process <see cref="TeamServer"/>, whose
/// configuration is process-global environment variables: run beside another class's server, the catalog read
/// another test's data directory — seen once in the full suite (1 of 572) and never alone.</para>
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class GaugeCaptureTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("gauge-");

    private readonly List<string> _notes = [];

    /// <summary>Far enough that the guard passes by days, not minutes.</summary>
    private static readonly DateTimeOffset FarExpiry = DateTimeOffset.UtcNow.AddDays(9);

    public GaugeCaptureTests()
    {
        File.WriteAllText(
            Path.Combine(_dir, "vendors.json"),
            """[{ "id": "codex", "runtime": "codex", "models": ["m"], "slots": ["a"] }]""");
        var registry = new SlotRegistry(_dir, new JsonFileStore());
        registry.MarkSignedIn(registry.Read("codex", "a"));
        GaugeFixtures.WriteAuth(Slot().Directory, FarExpiry);
    }

    /// <summary>The capture refuses to spawn where descendants cannot be listed (macOS), so a test of what it reads skips there.</summary>
    private static void RequiresATree() =>
        Assert.SkipUnless(ProcessTree.Supported, "the capture refuses to spawn where descendants cannot be listed");

    public void Dispose() => _dir.Dispose();

    [Fact]
    public async Task TheReaderIsAsked_OnlyTheRead_InsideTheSlotsOwnHome_Confined()
    {
        RequiresATree();
        var reader = new GaugeFixtures.Reader(GaugeFixtures.Answer + "\n");
        var (jobs, runner) = Build(new GaugeFixtures.Reviewer(), reader.For);
        jobs.Submit(Job());

        await runner.PumpAsync("codex", CancellationToken.None);

        var request = reader.Requests.Should().ContainSingle("one read per job").Subject;
        request.Arguments.Should().Equal("app-server");
        request.StdIn.Should().Contain("account/rateLimits/read");
        request.StdIn.Should().NotContain("consume").And.NotContain("login", "a read reads: never a reset credit, never a sign-in");
        request.StdIn.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().HaveCount(3, "initialize, initialized, the read — and nothing else");
        request.Environment["CODEX_HOME"].Should().Be(Path.Combine(Slot().Directory, ".codex"), "the slot's own token set, no copy");
        request.InheritsEnvironment.Should().BeFalse("confined, as every launch on this box is");
        request.EndsEarly.Should().BeTrue("a server is ended on its answer, not waited out");
        request.Timeout.Should().Be(GaugeCapture.ReaderLifetime);
        request.TrackAs.Should().Be(GaugeCapture.ReaderLabel);
    }

    [Fact]
    public async Task ANearExpiryToken_SpawnsNothing()
    {
        RequiresATree();
        GaugeFixtures.WriteAuth(Slot().Directory, DateTimeOffset.UtcNow + GaugeCapture.ReaderLifetime + GaugeCapture.ExpiryMargin - TimeSpan.FromSeconds(30));
        var counting = new GaugeFixtures.Counting();
        var (jobs, runner) = Build(new GaugeFixtures.Reviewer(), counting.For);
        jobs.Submit(Job());

        await runner.PumpAsync("codex", CancellationToken.None);

        counting.Launches.Should().Be(0, "a token this close to its expiry is one codex would refresh on the read");
        _notes.Should().ContainSingle(note => note.Contains(GaugeCodes.TokenNearExpiry, StringComparison.Ordinal));
        State().Reader.Should().BeNull("no marker is written for a reader that is not spawned");
        Lines().Single().TryGetProperty("gaugeWindows", out _).Should().BeFalse("no reading, no window — never 0");
    }

    [Theory]
    [InlineData(GaugeFixtures.AuthError, GaugeCodes.AuthRefused)]
    [InlineData(GaugeFixtures.RefreshRequest, GaugeCodes.RefreshRequested)]
    public async Task AnAuthError_SuspendsCaptureOnly_TheNextJobStillSchedules_AndNeedsSignInIsUntouched(string said, string code)
    {
        RequiresATree();
        var reader = new GaugeFixtures.Reader(said + "\n");
        var reviewer = new GaugeFixtures.Reviewer();
        var (jobs, runner) = Build(reviewer, reader.For);
        jobs.Submit(Job());

        await runner.PumpAsync("codex", CancellationToken.None);

        var slot = Slot();
        slot.GaugeSuspended.Should().Be(code, "its OWN state on the slot");
        slot.NeedsSignIn.Should().BeFalse("never needs-sign-in, which would make the recovery launch unschedulable");
        slot.IsReady(DateTimeOffset.UtcNow).Should().BeTrue();
        jobs.All().Single().Status.Should().Be(JobStatus.Done, "the capture's failure is not the job's");

        // The next job schedules — and FAILS at the vendor, which is no proof about the token set: still suspended, no read.
        reviewer.Fails = true;
        jobs.Submit(Job());
        (await runner.PumpAsync("codex", CancellationToken.None)).Should().BeTrue("the next job still schedules on this account");
        reviewer.Environments.Should().HaveCount(2);
        reader.Requests.Should().ContainSingle("no read while suspended: the second job spawned no reader");
        Slot().GaugeSuspended.Should().Be(code, "a launch that failed lifts nothing");

        // The third job SUCCEEDS on this token set, which lifts the suspension; the capture after it reads again.
        reviewer.Fails = false;
        jobs.Submit(Job());
        await runner.PumpAsync("codex", CancellationToken.None);
        reader.Requests.Should().HaveCount(2, "a later launch on the slot that succeeds lifts the suspension");
    }

    /// <summary>
    /// Epic 6's code round: the launcher ended the reader's tree but could not record a descendant, so the marker on disk
    /// names the root alone. A marker like that must NOT be cleared by reconciling the root — the slot stays fail-closed
    /// until a person proves it safe, and the job's result is untouched.
    /// </summary>
    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(ProcessTreeUnlistedException))]
    public async Task ADescendantThatCouldNotBeRecorded_KeepsTheSlotFailClosed(Type inner)
    {
        RequiresATree();
        var (jobs, runner) = Build(new GaugeFixtures.Reviewer(), new GaugeFixtures.DescendantNotRecorded((Exception)Activator.CreateInstance(inner, "the reason")!).For);
        jobs.Submit(Job());

        await runner.PumpAsync("codex", CancellationToken.None);

        jobs.All().Single().Status.Should().Be(JobStatus.Done, "a capture failure never changes the finished job's result");
        Slot().Blocked.Should().Be(BlockedReasons.ReaderIdentityMissing, "a partial identity is a reader nobody can fully name");
        (await new SlotRegistry(_dir, new JsonFileStore()).AcquireAsync(Slot(), TimeSpan.Zero)).Should().BeOfType<Acquisition.Blocked>(
            "reconciling the one recorded root would clear a marker that never named the descendant");
        _notes.Should().Contain(note => note.Contains(inner.Name, StringComparison.Ordinal), "the log carries the inner type's name, which is all it may carry of the reason");
    }

    /// <summary>
    /// The server-side half of the launcher's "a child that exited before its start time was read" path
    /// (todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md, C2): the launch RETURNED and <c>Record</c> was never called, so
    /// the reader marker still says "spawning". The capture's own end clears it — the gauge is stored and the slot is not
    /// blocked. A guard: it is green against the code as it stands, written because the plan's first draft claimed this
    /// outcome for a reason that was wrong.
    /// </summary>
    [Fact]
    public async Task ALaunchThatReturnedWithoutRecord_ClearsTheMarker_StoresTheGauge_AndBlocksNoSlot()
    {
        RequiresATree();
        var reader = new GaugeFixtures.Reader(GaugeFixtures.Answer + "\n") { RecordsItsIdentity = false };
        var (jobs, runner) = Build(new GaugeFixtures.Reviewer(), reader.For);
        jobs.Submit(Job());

        await runner.PumpAsync("codex", CancellationToken.None);

        reader.Requests.Should().ContainSingle("the reader ran; only the identity was never recorded");
        jobs.All().Single().Status.Should().Be(JobStatus.Done);
        State().Reader.Should().BeNull("the capture's own end clears the marker (GaugeCapture.ReadAsync, ClearReader) — nothing else would");
        Slot().Gauge.Should().NotBeNull("the answer the reader gave is stored");
        Slot().Gauge!.PlanType.Should().Be("prolite");
        Slot().Blocked.Should().BeEmpty("a marker cleared by the launch's own end blocks nothing");
        var next = await new SlotRegistry(_dir, new JsonFileStore()).AcquireAsync(Slot(), TimeSpan.Zero);
        next.Should().BeOfType<Acquisition.Taken>("the next job on the slot is not held up");
        (next as Acquisition.Taken)?.Lease.Dispose();
    }

    private (JobStore Jobs, JobRunner Runner) Build(IReviewLauncher reviewer, Func<IProcessTracker, IProcessLauncher> launchers)
    {
        var jobs = new JobStore();
        var registry = new SlotRegistry(_dir, new JsonFileStore());
        var gauge = new GaugeCapture(registry, launchers, "0.0.0-test", _notes.Add);
        var runner = new JobRunner(jobs, new VendorCatalogHost(_dir), registry, reviewer, new UsageLedger(_dir), gauge: gauge);

        return (jobs, runner);
    }

    private AccountSlot Slot() => new SlotRegistry(_dir, new JsonFileStore()).Read("codex", "a");

    private SlotStateDto State() =>
        new JsonFileStore().Read(Path.Combine(Slot().Directory, "state.json"), ServerJsonContext.Default.SlotStateDto)!;

    private static JobRecord Job(string vendor = "codex") =>
        new(JobId.New(), "dev@example.com", vendor, "m", "Architecture", "review this",
            JobStatus.Queued, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10), TimeSpan.FromSeconds(60));

    private IReadOnlyList<JsonElement> Lines() =>
        [.. File.ReadAllLines(Path.Combine(_dir, "usage.jsonl")).Select(l => JsonDocument.Parse(l).RootElement.Clone())];
}
