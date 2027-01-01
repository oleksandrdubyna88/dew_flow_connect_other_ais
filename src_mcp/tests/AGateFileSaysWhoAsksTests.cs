using CoaiMcp.Core.GateVariants;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1254: a person with several agents open has to find the one that asks. A wrong name sends them to another conversation, and a
/// failure to learn the name must never cost the round that draws the file.
/// </summary>
[Collection("fakecli-env")]
public sealed class AGateFileSaysWhoAsksTests : FakeCliRoundTests
{
    private const string Conversation = "11111111-2222-3333-4444-555555555555";

    private sealed class Tmux(IProcessLauncher inner, Func<ProcessResult> says) : IProcessLauncher
    {
        public List<ProcessRequest> Asked { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            if (request.Executable != "tmux")
            {
                return inner.RunAsync(request, ct);
            }

            Asked.Add(request);
            return Task.FromResult(says());
        }
    }

    private static ProcessResult Printed(string text, int code = 0, bool late = false) => new(code, text, string.Empty, late);

    private static Func<string, string?> Env(params (string Name, string Value)[] set) =>
        name => set.FirstOrDefault(one => one.Name == name).Value;

    private static readonly Func<string, string?> InTmux = Env(("TMUX", "/tmp/tmux-1/default,1,0"), ("TMUX_PANE", "%7"), ("CLAUDE_CODE_SESSION_ID", Conversation));

    /// <summary>A Claude that keeps no registry, so the variable alone says the conversation.</summary>
    private static readonly ClaudeHome NoRegistry = new("/nowhere/projects", "/nowhere/sessions");

    private static Task<GateAsker> Ask(Func<ProcessResult> says, Func<string, string?>? env = null, ClaudeHome? home = null) =>
        GateAsker.OfAsync(new Tmux(null!, says), env ?? InTmux, home ?? NoRegistry, TestContext.Current.CancellationToken);

    [Fact]
    public async Task The_name_is_that_of_the_agents_own_pane()
    {
        var tmux = new Tmux(null!, () => Printed("garden work\n"));

        var asker = await GateAsker.OfAsync(tmux, InTmux, NoRegistry, TestContext.Current.CancellationToken);

        asker.Should().Be(new GateAsker("garden work", Conversation));
        var asked = tmux.Asked.Should().ContainSingle().Which;
        asked.Arguments.Should().Equal("display-message", "-p", "-t", "%7", "#{session_name}");
        asked.Timeout.Should().BePositive();
        (asked.Timeout + asked.DrainGrace).Should().BeLessThanOrEqualTo(TimeSpan.FromSeconds(1), "a tmux that hangs holds no round up");
    }

    [Theory]
    [InlineData("", 0, false)]
    [InlineData("\n", 0, false)]
    [InlineData("one\ntwo\n", 0, false)]
    [InlineData("a\u001b[31mred", 0, false)]
    [InlineData("garden", 1, false)]
    [InlineData("garden", 0, true)]
    public async Task What_is_no_name_is_not_known(string printed, int code, bool late) =>
        (await Ask(() => Printed(printed, code, late))).Should().Be(new GateAsker(null, Conversation));

    [Fact]
    public async Task A_name_longer_than_a_saved_session_may_have_is_not_known()
    {
        (await Ask(() => Printed(new string('a', GateAsker.LongestName)))).Terminal.Should().HaveLength(GateAsker.LongestName);
        (await Ask(() => Printed(new string('a', GateAsker.LongestName + 1)))).Terminal.Should().BeNull();
    }

    [Fact]
    public async Task Without_tmux_nothing_is_started_and_a_tmux_that_cannot_start_costs_nothing()
    {
        var tmux = new Tmux(null!, () => Printed("garden"));
        (await GateAsker.OfAsync(tmux, Env(("TMUX_PANE", "%7")), NoRegistry, TestContext.Current.CancellationToken)).Should().Be(new GateAsker(null, null));
        tmux.Asked.Should().BeEmpty();

        (await Ask(() => throw new InvalidOperationException("no such program"))).Terminal.Should().BeNull();
    }

    /// <summary>After <c>/clear</c> the variable still names the conversation before; an id that the operator stated is not Claude's to correct.</summary>
    [Theory]
    [InlineData("CLAUDE_CODE_SESSION_ID", "99999999-2222-3333-4444-555555555555")]
    [InlineData("COAI_CALLER_SESSION", Conversation)]
    public async Task The_conversation_is_the_one_that_Claude_is_in_now(string variable, string asks)
    {
        var sessions = Directory.CreateDirectory(Path.Combine(_data, "claude-sessions")).FullName;
        await File.WriteAllTextAsync(Path.Combine(sessions, "4242.json"), """{"sessionId":"99999999-2222-3333-4444-555555555555"}""", TestContext.Current.CancellationToken);

        var asker = await Ask(() => Printed("garden"), Env((variable, Conversation), ("CLAUDE_PID", "4242")), new ClaudeHome("/nowhere/projects", sessions));

        asker.Caller.Should().Be(asks);
    }

    private static readonly GateMeta Meta = new("a.design-1", "a", "/garden", "main", "design", 1, "A file", "", "", "", "", "", default, "person", GateStates.Waiting, null, [], "v1");

    [Theory]
    [InlineData("another", null)]
    [InlineData("one", "garden")]
    [InlineData(null, "garden")]
    public void Another_conversation_does_not_get_the_terminal_of_the_one_before(string? caller, string? terminal) =>
        new GateAsker(null, caller).Of(Meta with { Terminal = "garden", Caller = "one" }).Should().Match<GateMeta>(meta => meta.Terminal == terminal && meta.Caller == (caller ?? "one"));

    /// <summary>Through the service: drawn in one terminal, then shown from another one, or where the name cannot be learned.</summary>
    [Theory]
    [InlineData("shown there\n", "shown there")]
    [InlineData("", "drawn here")]
    public async Task The_file_says_the_terminal_that_showed_it_and_keeps_the_last_name_it_knew(string shownIn, string kept)
    {
        var name = "drawn here\n";
        var tmux = new Tmux(_launcher, () => Printed(name));
        var service = new PanelService(Defaults() with { Rounds = Core.Rounds.PanelConfig.Uniform(1, 2) }, VaultKeys.None("no vault in tests"), default, tmux, Logger.None, Noticing.None, InTmux);
        await service.OpenAsync(_repo, "epic-1");
        Script(Clean);
        await Resolved(service, await service.ReviewPlanAsync(_repo, "epic-1", Plan));
        var drawn = GateVariantsSamples.File(GateKind.Design);
        await Resolved(service, await service.ReviewVariantsAsync(_repo, "epic-1", "design", string.Empty, drawn));
        Stored().Should().Be(("drawn here", Conversation));

        name = shownIn;
        await service.ShowVariantsAsync(_repo, "epic-1", "design", string.Empty, drawn);
        Stored().Should().Be((kept, Conversation), "a name that is not known now takes nothing back");
        Listed().Should().ContainSingle().Which.Should().Match<GateRow>(row => row.Terminal == kept && row.Caller == Conversation);
    }

    /// <summary>A file of an older server: the conversation is that of its session's newest round that has one, decided or not.</summary>
    [Fact]
    public async Task An_older_file_gets_the_conversation_from_the_rounds()
    {
        await The_file_says_the_terminal_that_showed_it_and_keeps_the_last_name_it_knew("", "drawn here");
        var (folder, meta) = GateFiles.All(_data).Single();
        GateFiles.WriteMeta(folder, meta with { Terminal = null, Caller = null });
        Callers("older", "newest", "");
        AnotherSession("another agent's");

        Listed().Single().Caller.Should().Be("newest");
        Sql("UPDATE rounds SET authors_session = 'found out' WHERE caller = 'newest'");
        Listed().Single().Caller.Should().Be("found out", "the caller of a round can be the conversation before a /clear");
        Sql("DROP INDEX rounds_by_authors_session; ALTER TABLE rounds DROP COLUMN authors_session");
        Listed().Single().Caller.Should().Be("newest", "a database of an older server has no such column");

        GateChoices.Record(_data, new SessionStore(_data), meta.FileId, meta.FinalSha256, "v1", "", "person", [], TimeProvider.System).Outcome.Should().Be(ChoiceOutcome.Recorded);
        Listed().Single().Should().Match<GateRow>(row => row.State == GateStates.Chosen && row.Caller == "newest" && row.Terminal == null);
    }

    private const string Plan =
        "The sidebar lists the gates of every open session by terminal, so a person finds the agent that asks. The store keeps each file.\n\n"
        + "UI change: yes — the sidebar gets groups.\nArchitecture change: no — one optional field.\n";

    private async Task Resolved(PanelService service, string round)
    {
        var count = Parse(round).TryGetProperty("findings", out var list) ? list.GetArrayLength() : 0;
        var all = string.Join(",", Enumerable.Range(0, count).Select(i => $"{{\"finding\":{i},\"action\":\"reject\",\"reason\":\"not this test's subject\"}}"));
        await service.ResolveAsync(_repo, "epic-1", "[" + all + "]");
    }

    private (string?, string?) Stored() => GateFiles.All(_data).Single().Meta is var meta ? (meta.Terminal, meta.Caller) : default;

    private IReadOnlyList<GateRow> Listed() => GatesMode.Listing(Defaults(), TimeProvider.System, null).Files;

    private void Sql(string words)
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(_data, RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var write = db.CreateCommand();
        write.CommandText = words;
        write.ExecuteNonQuery();
    }

    /// <summary>A newer round of another session: what it says is of another agent.</summary>
    private void AnotherSession(string caller)
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(_data, Store.RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var write = db.CreateCommand();
        write.CommandText = "PRAGMA foreign_keys = OFF; INSERT INTO rounds (session_id, stage, number, status, verdict, started_utc, completed_utc, caller) "
            + "SELECT 'another', stage, number, status, verdict, started_utc, completed_utc, $caller FROM rounds ORDER BY id LIMIT 1";
        write.Parameters.AddWithValue("$caller", caller);
        write.ExecuteNonQuery().Should().Be(1);
    }

    /// <summary>Gives the rounds so far the first of these callers, and adds one newer round for each of the others.</summary>
    private void Callers(params string[] callers)
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(_data, Store.RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var write = db.CreateCommand();
        write.CommandText = "UPDATE rounds SET caller = $caller";
        foreach (var (at, caller) in callers.Index())
        {
            write.Parameters.Clear();
            write.Parameters.AddWithValue("$caller", caller);
            write.Parameters.AddWithValue("$number", 100 + at);
            write.ExecuteNonQuery().Should().BePositive();
            write.CommandText = "INSERT INTO rounds (session_id, stage, number, status, verdict, started_utc, completed_utc, caller) "
                + "SELECT session_id, stage, $number, status, verdict, started_utc, completed_utc, $caller FROM rounds ORDER BY id LIMIT 1";
        }
    }
}
