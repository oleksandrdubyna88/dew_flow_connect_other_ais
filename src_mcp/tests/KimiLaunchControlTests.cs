using System.Collections.Concurrent;
using System.ComponentModel;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The ONE Kimi launch control, over a fake <c>kimi</c> (E4.2 brief section 10, S2.25–S2.31, S2.34–S2.35 and S2.42 of
/// <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>): every check before anything starts, in order; the home's in-process turn and the
/// sign-in's gate held until the launch has been read; the version asked in the BUILT environment on the owned home; the shape
/// checked again after it; and everything given back on every way out.
/// </summary>
/// <remarks>Every fake person, junction and lock is inside this test's own <c>kimi-</c> folders; the lock root is overridden per async flow.</remarks>
public sealed class KimiLaunchControlTests : IDisposable
{
    private readonly KimiFixture _person = new();
    private readonly List<IDisposable> _scopes = [];

    public KimiLaunchControlTests() => _scopes.Add(_person);

    public void Dispose() => _scopes.ForEach(scope => scope.Dispose());

    private string Locks => Path.Combine(_person.Folder, "locks");

    private IDisposable Rooted() => KimiCredentialsLock.RootFor(Locks);

    private static ProcessRequest Request(KimiPlaces places, string model = KimiModels.Default) =>
        KimiEnvironment.Built(
            new ProcessRequest(places.Executable, ["--ask-acp", "--profile", "kimi", "--model", model, "--home", places.OwnedRoot, "--persons-bin", places.PersonsBin], places.Home),
            places);

    /// <summary>A Kimi on this "machine": its version, and what asking it does.</summary>
    private sealed class FakeKimi(string version = "2.1.1", int exit = 0, Exception? throws = null) : IProcessLauncher
    {
        public ConcurrentQueue<ProcessRequest> Started { get; } = new();

        /// <summary>What the <c>--version</c> process does to the home while it runs — nothing, unless a test says so.</summary>
        public Action<ProcessRequest> WhileTheVersionIsAsked { get; set; } = _ => { };

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Started.Enqueue(request);
            WhileTheVersionIsAsked(request);
            if (throws is not null)
            {
                throw throws;
            }

            return Task.FromResult(new ProcessResult(exit, exit == 0 ? $"kimi {version}\r\n" : string.Empty, exit == 0 ? string.Empty : "boom\r\n", TimedOut: false));
        }
    }

    // ---------- S2.25 ----------

    public static TheoryData<string> Refusals => new()
    {
        "a native Linux host", "a WSL1 host", "the tools missing", "a model outside the plan", "an inherited request", "a config with no slot",
        "a credentials folder that is not there", "a credentials folder that is a link", "a block on moonshot-ai",
        "a UNC sign-in home",
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task TheLaunchControl_InOrder_StartsNothingOnARefusal(string row)
    {
        using var standIn = WindowsStandIn.Begin();
        using var rooted = Rooted();
        var places = _person.Places();
        var host = KimiHost.Of(HostKind.Windows);
        var request = Request(places);
        var expected = "";
        switch (row)
        {
            case "a native Linux host":
                host = KimiHost.Of(HostKind.Linux);
                expected = "Kimi runs on WSL2 only for now — it is measured on WSL2 and not yet on a native Linux host";
                break;
            case "a WSL1 host":
                host = new KimiHost(HostKind.Wsl, WslGeneration.Wsl1);
                expected = "this is WSL1";
                break;
            case "the tools missing":
                places = places with { ToolsRefusal = KimiTools.Refusal(true, places.PersonsBin, string.Empty, ".EXE", _ => false) };
                expected = "rg and fd were not found";
                break;
            case "a model outside the plan":
                request = Request(places, "moonshot-ai/kimi-k2.6");
                expected = "is not on the Kimi Code plan";
                break;
            case "an inherited request":
                request = request with { InheritsEnvironment = true };
                expected = "was not built with coai's own environment";
                break;
            case "a config with no slot":
                File.WriteAllText(_person.PersonsConfig, "default_model = \"x\"\n");
                expected = "not signed in to Kimi Code";
                break;
            case "a credentials folder that is not there":
                GitScratch.DeleteEvenIfReadOnly(_person.Credentials);
                expected = "has no credentials folder";
                break;
            case "a credentials folder that is a link":
                var real = Path.Combine(_person.Folder, "real-credentials");
                Directory.Move(_person.Credentials, real);
                await DirectoryLink.MakeAsync(new ProcessLauncher(), _person.Credentials, real);
                expected = "is itself a link";
                break;
            case "a UNC sign-in home":
                places = places with { PersonsHome = @"\\kimi-test-host.invalid\share\.kimi-code" };
                request = Request(places);
                expected = "is not on a local drive";
                break;
            default:
                File.WriteAllText(_person.PersonsConfig, KimiFixture.OwnerConfig().Replace("default_model", "# d\ndefault_model")
                    + "\n[models.\"kimi-code/k3-256k\"]\nprovider = \"moonshot-ai\"\nmodel = \"k\"\nmax_context_size = 1\ncapabilities = [ \"a\" ]\n");
                expected = "which is not the Kimi Code plan";
                break;
        }

        var fake = new FakeKimi();

        var turn = await KimiLaunch.TakeAsync(host, request, places, fake, TestContext.Current.CancellationToken);

        turn.Refusal.Should().Contain(expected, row);
        fake.Started.Should().BeEmpty("a refusal starts nothing");
        VibeHomeTurns.Held(places.OwnedRoot).Should().BeFalse("no turn was left held");
        HeldFile.IsHeld(KimiCredentialsLock.PathFor(places.Credentials)).Should().BeFalse("no gate was left held");
    }

    private sealed class Blocking(string sentence) : IKimiSurvivors
    {
        public Task<string> BlockedAsync(string markerPath, CancellationToken ct) => Task.FromResult(sentence);

        public string KeepsHome(string ownedRoot) => string.Empty;
    }

    [Fact]
    public async Task AStandingSurvivorMarker_RefusesTheLaunch_WithItsSentence_HoldingNothing()
    {
        using var standIn = WindowsStandIn.Begin();
        using var rooted = Rooted();
        var places = _person.Places();
        var fake = new FakeKimi();
        using var seam = KimiSurvivors.Using(new Blocking("a survivor marker stands: pid 4242 of an earlier Kimi tree is still running"));

        var turn = await KimiLaunch.TakeAsync(HostKind.Windows, Request(places), places, fake, TestContext.Current.CancellationToken);

        turn.Refusal.Should().Be("a survivor marker stands: pid 4242 of an earlier Kimi tree is still running", "a free gate is not a free sign-in while a marker stands");
        fake.Started.Should().BeEmpty("a refusal starts nothing");
        VibeHomeTurns.Held(places.OwnedRoot).Should().BeFalse("no turn was left held");
        HeldFile.IsHeld(KimiCredentialsLock.PathFor(places.Credentials)).Should().BeFalse("no gate was left held");
    }

    private sealed class Machine(params ProcessEntry[] entries) : IProcessList
    {
        public ProcessListing Snapshot() => new ProcessListing.Listed([new ProcessEntry(100, 1, "coai-mcp"), .. entries]);
    }

    // ---------- S2.30 ----------

    [Fact]
    public async Task AnUnmeasuredKimi_LaunchesWithTheWarning()
    {
        using var standIn = WindowsStandIn.Begin();
        using var rooted = Rooted();
        var places = _person.Places();

        using var turn = await KimiLaunch.TakeAsync(HostKind.Windows, Request(places), places, new FakeKimi("3.0.0"), TestContext.Current.CancellationToken);

        turn.Refusal.Should().BeEmpty("the owner's rule: warn and run");
        turn.Warning.Should().Contain("3.0.0").And.Contain("2.1.1").And.Contain("probe-kimi-confinement.mjs").And.Contain("probe-kimi-tree-hold.mjs").And.NotContain("re-plumbed");
        turn.CliVersion.Should().Be("kimi 3.0.0");
    }

    // ---------- S2.31 ----------

    [Fact]
    public async Task TheShapeIsCheckedAgainAfterTheVersion_AndAThrowGivesEverythingBack()
    {
        using var standIn = WindowsStandIn.Begin();
        using var rooted = Rooted();
        var places = _person.Places();
        var fake = new FakeKimi { WhileTheVersionIsAsked = _ => File.WriteAllText(Path.Combine(places.Home, "mcp.json"), "{}") };

        var turn = await KimiLaunch.TakeAsync(HostKind.Windows, Request(places), places, fake, TestContext.Current.CancellationToken);

        turn.Refusal.Should().Contain("mcp.json");
        VibeHomeTurns.Held(places.OwnedRoot).Should().BeFalse();
        HeldFile.IsHeld(KimiCredentialsLock.PathFor(places.Credentials)).Should().BeFalse();

        File.Delete(Path.Combine(places.Home, "mcp.json"));
        var throwing = new FakeKimi(throws: new IOException("disk"));
        var again = async () => await KimiLaunch.TakeAsync(HostKind.Windows, Request(places), places, throwing, TestContext.Current.CancellationToken);

        await again.Should().ThrowAsync<IOException>();
        VibeHomeTurns.Held(places.OwnedRoot).Should().BeFalse("a throw gives the turn back");
        HeldFile.IsHeld(KimiCredentialsLock.PathFor(places.Credentials)).Should().BeFalse("and the gate");
    }
}
