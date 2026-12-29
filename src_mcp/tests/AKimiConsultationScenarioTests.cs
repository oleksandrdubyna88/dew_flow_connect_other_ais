using System.Text.Json;
using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A Kimi consultation through the whole <c>consult</c> flow (E5.4 of <c>todo/PLAN_vibe_and_kimi_runtimes_E5.md</c>, S5.4.7–S5.4.10 and
/// S5.4.14–S5.4.20): the real service, the real snapshot (git runs for real), the real launch control over a fake person's sign-in
/// (<see cref="KimiFixture"/>, a real junction on Windows, a symbolic link elsewhere through <see cref="WindowsStandIn"/>) and a real gate file —
/// only the shim is played (<see cref="PlayedKimi"/>), so no turn is paid for and the real <c>kimi</c> is never started.
/// </summary>
/// <remarks>
/// <para>The service builds its Kimi adapter BY NAME, so the fake person and the measured host are stood in per async flow
/// (<see cref="KimiSeams.Using"/>, the <c>VibePathBudget.Using</c> precedent), with the lock root (<c>KimiCredentialsLock.RootFor</c>) beside them.
/// Every folder a test makes is the scenario's data directory, the fixture's <c>kimi-</c> folder, or a temp folder of
/// its own; the person's folder lives outside the homes root the sweeps delete.</para>
/// <para>These are E5.3's service-level arms too (its deviation 16): the re-login refusal with the record left open (S5.4.16), the two-turn canary
/// (S5.4.17), one sign-in's peak (S5.4.18), the gate another process holds (S5.4.19), and the owned root the service hands (S5.4.20).</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class AKimiConsultationScenarioTests : ConsultScenarioBase
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> OnKimi = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
    {
        [CallerIdentity.Claude] = [new("my-kimi", Runtime: "kimi")],
    };

    /// <summary>The homes root, inside the scenario's data directory — removed with it, and never the machine's own local data.</summary>
    private string Homes => Directory.CreateDirectory(Path.Combine(_data, "homes")).FullName;

    private string FolderOf(string id) => ConsultantHomes.ConversationFolder(Homes, ConsultantHomes.Kimi, id);

    /// <summary>Several scopes, given back in reverse.</summary>
    private sealed class Scopes(params IDisposable[] scopes) : IDisposable
    {
        public void Dispose()
        {
            foreach (var scope in scopes.Reverse())
            {
                scope.Dispose();
            }
        }
    }

    /// <summary>
    /// The person, the host and the lock root this flow's Kimi adapters see — set by a SYNCHRONOUS call, so the values reach the test's own flow
    /// and every service call it awaits.
    /// </summary>
    private static Scopes StandIn(KimiFixture person) => new(
        WindowsStandIn.Begin(),
        KimiCredentialsLock.RootFor(Path.Combine(person.Folder, "locks")),
        KimiHost.Using(KimiHost.Of(HostKind.Windows)),
        KimiSeams.Using(new KimiSeams(person.PlacesAt, () => (PlayedKimi.Shim, []))),
        CallingAs("CLAUDE_CODE_SESSION_ID"));

    private PanelService Kimi(PlayedKimi played, Serilog.ILogger? log = null, TimeSpan? timeout = null) =>
        Service(providers: [], consultants: OnKimi, launcher: played, homes: Homes, log: log, reviewerTimeout: timeout);

    private static string IdOf(JsonElement reply) => reply.GetProperty("consultationId").GetString()!;

    private static void Answered(JsonElement reply) =>
        reply.TryGetProperty("error", out var error).Should().BeFalse(error.ToString());

    private JsonElement Record(string id) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(_data, "consultations", id + ".json"))).RootElement;

    /// <summary>The consult lines of the ledger, in order: what each turn was billed.</summary>
    private List<JsonElement> LedgerLines() =>
    [
        .. File.ReadAllLines(Path.Combine(_data, "usage.jsonl")).Select(line => JsonDocument.Parse(line).RootElement)
            .Where(line => line.GetProperty("role").GetString() == ConsultantRoles.Consult),
    ];

    private static (long In, long Out) Tokens(JsonElement element) => (element.GetProperty("tokensIn").GetInt64(), element.GetProperty("tokensOut").GetInt64());

    /// <summary>A three-turn conversation whose shim reports the given CUMULATIVE totals (null: <c>notCaptured</c>).</summary>
    private async Task<(PlayedKimi Played, string Id)> ThreeTurnsAsync(params (long In, long Out)?[] totals)
    {
        var played = new PlayedKimi(_launcher)
        {
            Turn = (n, request) => totals[n] is { } total ? PlayedKimi.Answered(PlayedKimi.SessionOf(request), total.In, total.Out) : PlayedKimi.Uncaptured(PlayedKimi.SessionOf(request)),
        };
        var service = Kimi(played);
        var first = await Consult(service, "why is the count wrong");
        Answered(first);
        var id = IdOf(first);
        foreach (var problem in new[] { "and now?", "and then?" }.Take(totals.Length - 1))
        {
            Answered(await Consult(service, problem, id));
        }

        return (played, id);
    }

    // ---------- S5.4.7 ----------

    [Fact]
    public async Task AThreeTurnConversation_IsBilledEachTurnsShare()
    {
        using var person = new KimiFixture();
        using var stood = StandIn(person);

        var (played, id) = await ThreeTurnsAsync((20_000, 30), (40_004, 72), (60_010, 101));

        var lines = LedgerLines().Select(Tokens).ToList();
        lines.Should().HaveCount(3);
        lines[1].In.Should().Be(20_004L, "Expected the second turn's billed TokensIn to be its share of the session's running total (M-K5b)");
        lines.Should().Equal([(20_000L, 30L), (20_004L, 42L), (20_006L, 29L)]);
        Tokens(Record(id).GetProperty("billed")).Should().Be((60_010L, 101L), "the record's running total is the session's last total");
        var shims = played.Shims.ToArray();
        shims[0].Request.Arguments.Should().NotContain(AcpWords.SessionFlag, "turn 1 starts the session");
        shims.Skip(1).Should().OnlyContain(launch => launch.Request.Arguments.TakeLast(2).SequenceEqual(new[] { AcpWords.SessionFlag, PlayedKimi.Minted }),
            "every later turn continues turn 1's session by the id its report named");
    }

    // ---------- S5.4.16 ----------

    [Fact]
    public async Task AReLoginBetweenTurns_IsLaunchRefused_TheRecordStaysOpen_AndCloseConsultRemovesTheHomeJunctionFirst()
    {
        using var person = new KimiFixture();
        using var stood = StandIn(person);
        var played = new PlayedKimi(_launcher)
        {
            Turn = (n, request) => PlayedKimi.Answered(PlayedKimi.SessionOf(request), n == 0 ? 20_000 : 40_004, n == 0 ? 30 : 72),
        };
        var service = Kimi(played);
        var first = await Consult(service, "why is the count wrong");
        Answered(first);
        var id = IdOf(first);
        File.WriteAllText(person.PersonsConfig, KimiFixture.OwnerConfig().Replace(KimiFixture.SlotKey, "oauth/kimi-code-env-y"));

        var said = Refusal(await Consult(service, "and now?", id));

        said.Should().Contain($"(failure: {ConsultFailureKinds.LaunchRefused})").And.Contain("config.toml is not what coai writes").And.Contain("re-login");
        // E5.4 deviation 33 (R3 of 2026-10-27): a launch-refused turn is not transient, so only the kept-open guard keeps "do not retry" out.
        said.Should().NotContain("do not retry", "the conversation goes on once the person signs in again").And.Contain("still open");
        played.Shims.Should().HaveCount(1, "the refused turn started nothing");
        Record(id).GetProperty("status").GetString().Should().Be(ConsultationStatuses.Open,
            "a refused launch is the turn's failure, not the conversation's: nothing was launched");

        // The sign-in back, and the conversation goes on: the turn that launched nothing moved no counter (R1 of 2026-10-27), so the next
        // report is billed its delta past turn 1 — never turn 1 again.
        File.WriteAllText(person.PersonsConfig, KimiFixture.OwnerConfig());
        Answered(await Consult(service, "and now, signed in?", id));
        Tokens(LedgerLines()[^1]).Should().Be((20_004L, 42L), "the third turn spent 20 004 / 42 past turn 1's report");
        var before = person.Hash();
        var recorded = new List<string>();
        GitScratch.AfterUnlink = recorded.Add;
        try
        {
            Answered(await Close(service, id, ConsultationOutcomes.Abandoned));
        }
        finally
        {
            GitScratch.AfterUnlink = null;
        }

        Directory.Exists(FolderOf(id)).Should().BeFalse("close_consult takes the conversation's home with it");
        recorded.Should().BeEmpty("the junction was unlinked by KimiHome, never met by the bare deleter");
        person.Hash().Should().Equal(before, "the person's sign-in folder is whole — names, attributes and bytes");
    }

    // ---------- S5.4.17 ----------

    /// <summary>Every name under the homes root and the data directory — never entering a link — one per line.</summary>
    private string Names() =>
        string.Join("\n", Directory.EnumerateFileSystemEntries(_data, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .Select(path => Path.GetRelativePath(_data, path)));

    private string Records() =>
        string.Join("\n", Directory.EnumerateFiles(Path.Combine(_data, "consultations")).Select(File.ReadAllText));

    [Fact]
    public async Task NothingOfTheSignIn_AppearsInATwoTurnConversationsRecords()
    {
        using var person = new KimiFixture();
        using var stood = StandIn(person);
        var sink = new ListSink();
        var log = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        var service = Kimi(new PlayedKimi(_launcher), log);
        var seen = new List<(string Where, string Text)>();

        var first = await Consult(service, "why is the count wrong");
        var id = IdOf(first);
        var second = await Consult(service, "and now?", id);
        seen.Add(("names", Names()));
        var closed = await Close(service, id, ConsultationOutcomes.Solved);
        seen.AddRange([("reply", first.GetRawText()), ("reply", second.GetRawText()), ("reply", closed.GetRawText())]);
        seen.Add(("record", Records()));
        seen.Add(("ledger", File.ReadAllText(Path.Combine(_data, "usage.jsonl"))));
        seen.AddRange(sink.Lines.Select(line => ("log", line)));
        seen.Add(("names", Names()));

        // Liveness: a collector that caught nothing proves nothing.
        seen.Should().Contain(entry => entry.Where == "reply" && entry.Text.Contains("separator"), "the replies carry the advice");
        seen.Should().Contain(entry => entry.Where == "record" && entry.Text.Contains("separator") && entry.Text.Contains(PlayedKimi.Minted), "the record carries the advice and the handle");
        seen.Should().Contain(entry => entry.Where == "ledger" && entry.Text.Contains("\"consult\""), "the ledger carries both turns");
        seen.Should().Contain(entry => entry.Where == "log" && entry.Text.Contains(id), "the log names the consultation");
        seen.Should().Contain(entry => entry.Where == "names" && entry.Text.Contains("kh-"), "the folder names were listed while the home stood");
        seen.Where(entry => entry.Text.Contains(KimiFixture.RefreshCanary, StringComparison.Ordinal)).Should().BeEmpty("the refresh-token canary appears in nothing coai writes");
        seen.Where(entry => entry.Text.Contains(KimiFixture.ApiKeyCanary, StringComparison.Ordinal)).Should().BeEmpty("the api-key canary appears in nothing coai writes");
        seen.Where(entry => entry.Text.Contains("CANARY-", StringComparison.Ordinal)).Should().BeEmpty();
    }
}
