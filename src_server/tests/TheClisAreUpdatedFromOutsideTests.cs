using System.Net;
using System.Net.Http.Json;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>An admin updates a CLI of a Team server from the settings page (issue #1292). Whenever the updater has a part in it, its real script runs.</summary>
[Collection(ServerCollection.Name)]
public sealed class TheClisAreUpdatedFromOutsideTests : IDisposable
{
    private const string Mia = "mia@example.com";

    private readonly CliUpdaterHost _host;

    public TheClisAreUpdatedFromOutsideTests()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the updater is a systemd unit of a Linux host");
        _host = new CliUpdaterHost();
    }

    public void Dispose() => _host?.Dispose();

    /// <summary>A server with 1.0.0 in use, on a machine whose updater works.</summary>
    private async Task<CliUpdates> WithOneInstalled()
    {
        _host.SystemdStarts();
        var server = _host.Server();
        await Change(server, "1.0.0");

        return server;
    }

    private async Task<CliOperationDto> Change(CliUpdates server, string version, string review = CliUpdaterHost.Answers, string kind = CliUpdates.Update)
    {
        _host.Publish(version, review);
        server.Start("claude", kind, Mia).Should().BeOfType<CliStart.Begun>();

        return await Ended(server);
    }

    private static async Task<CliOperationDto> Ended(CliUpdates server)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (server.Operation is not { EndedUtc: not null })
        {
            await Task.Delay(20, limit.Token);
        }

        return server.Operation!;
    }

    private string InUse => _host.Mailbox().VersionInUse(CliUpdaterHost.Cli);

    [Fact]
    public async Task AnUpdateIsTriedBesideTheOldVersion_ThenUsed_AndTheOldOneIsOnePressAway()
    {
        var server = await WithOneInstalled();
        var duringTheTrial = Path.Combine(_host.Data, "seen");

        var done = await Change(server, "1.1.0", $"readlink '{_host.Clis}/bin/claude' > '{duringTheTrial}'; {CliUpdaterHost.Answers}");

        done.Step.Should().Be("done", done.Reason);
        (done.From, done.To, InUse).Should().Be(("1.0.0", "1.1.0", "1.1.0"));
        File.ReadAllText(duringTheTrial).Should().NotContain(done.Id, "everybody else's reviews still ran the old version while the new one was tried");
        server.Previous()["claude"].Should().Be("1.0.0");

        (await Change(server, "1.1.0", kind: CliUpdates.Back)).Step.Should().Be("done");
        InUse.Should().Be("1.0.0");
        server.Previous()["claude"].Should().Be("1.1.0", "a second press returns to the newer one");

        await Change(server, "1.2.0");
        _host.Releases().Should().HaveCount(2, "what is neither in use nor one press away only fills the disk");
    }

    [Fact]
    public async Task AVersionWhoseTrialFailsNeverComesIntoUse_AndTheAccountsFilesAreNotPutBack()
    {
        var server = await WithOneInstalled();
        var signIn = Path.Combine(_host.Account, ".claude", ".credentials.json");
        Directory.CreateDirectory(Path.GetDirectoryName(signIn)!);
        File.WriteAllText(signIn, "before");

        var failed = await Change(server, "1.1.0", """echo rotated > "$CLAUDE_CONFIG_DIR/.credentials.json"; echo "no option --json, sent Bearer abcdefghijklmnop" >&2; exit 3""");

        failed.Step.Should().Be("failed");
        failed.Reason.Should().Contain("no option --json").And.NotContain("abcdefghijklmnop", "the reason is kept, logged and shown");
        InUse.Should().Be("1.0.0");
        _host.Releases().Should().ContainSingle();
        File.ReadAllText(signIn).Trim().Should().Be("rotated", "the older copy of a rotated token is dead, and putting it back would break a working account");
    }

    [Fact]
    public async Task AnAccountInTheMiddleOfAReviewIsNotWaitedFor_TheNextOneTriesIt()
    {
        File.WriteAllText(Path.Combine(_host.Data, "vendors.json"), """[{ "id": "claude", "runtime": "claude", "models": ["claude-haiku-5-5"], "slots": ["a", "b"] }]""");
        var slots = new SlotRegistry(_host.Data, new JsonFileStore());
        Directory.CreateDirectory(slots.DirectoryFor("claude", "b"));
        File.WriteAllText(Path.Combine(slots.DirectoryFor("claude", "b"), "claude.token"), "not-a-real-token");
        using var reviewed = ((Acquisition.Taken)await slots.AcquireAsync(slots.Read("claude", "a"), TimeSpan.Zero, ct: TestContext.Current.CancellationToken)).Lease;

        var triedWith = Path.Combine(_host.Data, "account");
        var done = await Change(_host.Server(), "1.0.0", $"echo \"$CLAUDE_CONFIG_DIR\" > '{triedWith}'; {CliUpdaterHost.Answers}");

        (done.Step, InUse).Should().Be(("done", "1.0.0"));
        File.ReadAllText(triedWith).Should().StartWith(slots.DirectoryFor("claude", "b"), "two processes on one account break its sign-in");
    }

    [Fact]
    public async Task WithoutAReadyAccountNothingIsTriedAndNothingIsSwitched()
    {
        var server = await WithOneInstalled();
        new SlotRegistry(_host.Data, new JsonFileStore()).MarkNeedsSignIn(new SlotRegistry(_host.Data, new JsonFileStore()).Read("claude", "a"), "signed out");

        (await Change(server, "1.1.0")).Step.Should().Be("failed");

        InUse.Should().Be("1.0.0");
    }

    [Theory]
    [InlineData("", "")]
    // The server still offers the last good list, which has no vendor for this CLI. The edit under way may be the one that adds it.
    [InlineData("""[{ "id": "codex", "runtime": "codex", "models": ["m"], "slots": ["a"] }]""", "[{")]
    public async Task WithAVendorFileThatSaysNothingNoVersionComesIntoUseUntried(string atTheStart, string now)
    {
        _host.SystemdStarts();
        var file = Path.Combine(_host.Data, "vendors.json");
        File.WriteAllText(file, atTheStart);
        var server = _host.Server();
        File.WriteAllText(file, now);

        (await Change(server, "1.0.0")).Reason.Should().Contain("No trial review was possible");

        InUse.Should().BeEmpty();
    }

    [Fact]
    public async Task ARequestThatNobodyTookIsWithdrawn_SoItCannotSwitchLaterAndDoesNotBlockTheNext()
    {
        var server = _host.Server(pickUp: TimeSpan.FromMilliseconds(200));

        var first = await Change(server, "1.0.0");

        first.Reason.Should().Contain("does not answer");
        _host.Updater("serve");
        InUse.Should().BeEmpty();
        _host.Releases().Should().BeEmpty();
        _host.SystemdStarts();
        (await Change(_host.Server(), "1.0.0")).Step.Should().Be("done");
    }

    [Fact]
    public void ASecondRequestMeetsTheOneThatRuns()
    {
        var server = _host.Server();
        var first = (CliStart.Begun)server.Start("claude", CliUpdates.Update, Mia);

        server.Start("codex", CliUpdates.Update, "leo@example.com").Should().BeOfType<CliStart.Busy>()
            .Which.Running.Id.Should().Be(first.Operation.Id);
    }

    [Theory]
    [InlineData(false, true, "failed", "1.0.0")]
    [InlineData(true, true, "done", "1.1.0")]
    [InlineData(true, false, "done", "1.1.0")]
    public async Task AfterARestartAnOpenUpdateEndsAsWhatReallyHappened(bool switched, bool setUp, string step, string inUse)
    {
        await WithOneInstalled();
        _host.Publish("1.1.0");
        var open = new CliOperationDto(new string('b', 32), "claude", CliUpdates.Update, Mia, DateTimeOffset.UtcNow, "switching", "1.0.0", "1.1.0", Release: $"claude-{new string('b', 32)}");
        new JsonFileStore().Write(Path.Combine(_host.Data, "cli-operation.json"), open, ServerJsonContext.Default.CliOperationDto);
        foreach (var action in switched ? (string[])["prepare", "switch"] : ["prepare"])
        {
            (await _host.Mailbox().AskAsync(open.Id, action, CliUpdaterHost.Cli, TimeSpan.FromSeconds(20), null, default)).Done.Should().BeTrue();
        }

        var restarted = _host.Server(searchPath: setUp ? null : "/usr/bin:/bin");
        await Ended(restarted);

        (restarted.Operation!.Step, InUse).Should().Be((step, inUse));
        _host.Releases().Should().HaveCount(switched ? 2 : 1);
        (await Change(setUp ? restarted : _host.Server(), "1.2.0")).Step.Should().Be("done", "a restart must not leave something behind that forbids every later update");
    }

    [Theory]
    [InlineData("another PATH", "The server was restarted")]
    [InlineData("no folder of its own", "The server was restarted")]
    [InlineData("a folder of its own that is closed to it", "Its log says more")]
    [InlineData("", "The server was restarted")]
    public async Task ASwitchThatNobodyTookBeforeARestartNeverHappensAfterIt(string missing, string reason)
    {
        var id = new string('c', 32);
        _host.Install("1.0.0");
        _host.Publish("1.1.0");
        _host.Updater($"OP={id} ACTION=prepare CLI=claude; prepare");
        var open = new CliOperationDto(id, "claude", CliUpdates.Update, Mia, DateTimeOffset.UtcNow, "switching", "1.0.0", "1.1.0", Release: $"claude-{id}");
        new JsonFileStore().Write(Path.Combine(_host.Data, "cli-operation.json"), open, ServerJsonContext.Default.CliOperationDto);
        var left = Path.Combine(_host.Requests, "new", $"{id}.switch");
        File.WriteAllText(left, $"{id} switch claude\n");

        if (missing == "no folder of its own")
        {
            Directory.Delete(Path.Combine(_host.Requests, "mine"));
        }

        if (missing == "a folder of its own that is closed to it")
        {
            _host.Updater("chmod 500 \"$REQUESTS/mine\"");
        }

        // With a set-up that is incomplete now, nobody can be asked any more. And where it is whole, the updater is simply not running.
        var restarted = _host.Server(pickUp: TimeSpan.FromMilliseconds(100), searchPath: missing == "another PATH" ? "/usr/bin:/bin" : null);
        await Ended(restarted);
        _host.Updater("serve");

        restarted.Operation!.Reason.Should().Contain(reason);
        InUse.Should().Be("1.0.0");
    }

    [Fact]
    public async Task ASwitchThatComesLateIsWaitedForAndNotCalledFailed()
    {
        _host.Install("1.0.0");
        _host.Install("1.1.0");
        var server = _host.Server(pickUp: TimeSpan.FromSeconds(1), quick: TimeSpan.FromMilliseconds(100));
        var begun = ((CliStart.Begun)server.Start("claude", CliUpdates.Back, Mia)).Operation;
        var asked = Path.Combine(_host.Requests, "new", $"{begun.Id}.back");

        // The updater takes it, and is slow.
        SpinWait.SpinUntil(() => File.Exists(asked), TimeSpan.FromSeconds(20)).Should().BeTrue();
        File.Delete(asked);
        SpinWait.SpinUntil(() => Directory.EnumerateFiles(Path.Combine(_host.Requests, "new"), "*.discard").Any(), TimeSpan.FromSeconds(20)).Should().BeTrue();
        server.Operation!.EndedUtc.Should().BeNull("the version can still change, so nobody may be told that it did not");
        _host.Updater($"OP={begun.Id} ACTION=back CLI=claude; back");
        _host.SystemdStarts();
        await Ended(server);

        (server.Operation!.Step, InUse).Should().Be(("done", "1.0.0"));
    }

    [Fact]
    public async Task GoingBackToAReleaseOfTheSameVersionNumberIsNotDoneUntilItHappened()
    {
        _host.Install("1.0.0");
        _host.Install("1.0.0");
        var server = _host.Server(pickUp: TimeSpan.FromMilliseconds(100));

        (await Change(server, "1.0.0", kind: CliUpdates.Back)).Step.Should().Be("failed", "nobody took the request");
    }

    /// <summary>systemd runs <c>--closed</c> after every run of the updater, also after one that it had to kill.</summary>
    [Theory]
    [InlineData("prepare", 1, "step=done")]
    [InlineData("install_into() { kill -9 $BASHPID; }; (prepare)", 0, "reason=killed")]
    public void AKilledRunLeavesNoHalfAVersion_AndAPreparedOneIsNotTakenAway(string run, int releases, string said)
    {
        var id = new string('d', 32);
        _host.Publish("1.0.0");

        _host.Updater($"printf '{id} prepare claude' > \"$CLIS/running\"; OP={id} ACTION=prepare CLI=claude; {run}; OP=''; closed");

        _host.Releases().Should().HaveCount(releases);
        File.ReadAllText(Path.Combine(_host.Clis, "status", $"{id}.prepare")).Should().Contain(said);
    }

    [Fact]
    public async Task WhoUpdatedWhatIsForAdminsOnly()
    {
        new JsonFileStore().Write(
            Path.Combine(_host.Data, "cli-operation.json"),
            new CliOperationDto("a", "claude", CliUpdates.Update, Mia, DateTimeOffset.UtcNow, "done", EndedUtc: DateTimeOffset.UtcNow),
            ServerJsonContext.Default.CliOperationDto);
        using var server = new TeamServer(new Dictionary<string, string?>
        {
            ["Coai__DataDir"] = _host.Data,
            ["Coai__RemoteManagement"] = "true",
            ["Coai__Clis__Folder"] = _host.Clis,
            ["Coai__Clis__Requests"] = _host.Requests,
            ["PATH"] = _host.SearchPath,
        });

        var admin = await server.ClientFor($"boss@{TeamServer.Domain}").GetFromJsonAsync<CatalogDto>("/api/catalog");
        var dev = server.ClientFor($"dev@{TeamServer.Domain}");

        (admin!.Manage!.Clis, admin.Manage.Operation!.By).Should().Be((true, Mia));
        (await dev.GetStringAsync("/api/catalog")).Should().NotContain(Mia);
        foreach (var kind in (string[])[CliUpdates.Update, CliUpdates.Back])
        {
            (await dev.PostAsync($"/api/clis/claude/{kind}", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [Theory]
    [InlineData("prepare claude")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa prepare ../../etc")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa prepare claude; touch pwned")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa install_by_hand claude")]
    public void AFileThatIsNotOneOfTheFixedRequestsDoesNothing(string line)
    {
        _host.Publish("1.0.0");
        File.WriteAllText(Path.Combine(_host.Requests, "new", "x"), line + "\n");

        _host.Updater("serve");

        _host.Releases().Should().BeEmpty();
        Directory.EnumerateFileSystemEntries(Path.Combine(_host.Requests, "new")).Should().BeEmpty("a file that stays would start the unit again and again");
    }
}
