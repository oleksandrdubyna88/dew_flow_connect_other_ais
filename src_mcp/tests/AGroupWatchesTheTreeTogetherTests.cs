using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D11: several consultants share ONE checkout and one first snapshot, and the tree
/// is watched by the call, not by each consultant on its own — a consultant's advice is kept only while no comparison of the call has seen a
/// change, and the first change seen stays seen.
/// </summary>
/// <remarks>
/// Two snapshots cannot name a writer, so the writer is never singled out: whoever ends after the change is withheld, and whoever ended before
/// it keeps its advice. The ORDER of the endings is the whole point, so every scenario holds the launches at a door and lets them go one by one,
/// waiting for the record each one settles before the next move (<see cref="ConsultGroupScenarioBase.Gates"/>).
/// </remarks>
[Collection("fakecli-env")]
public sealed class AGroupWatchesTheTreeTogetherTests : ConsultGroupScenarioBase
{
    private const string Problem = "The parser returns 3 where 4 is expected, after two fix attempts.";

    private string IdOf(string name) => new ConsultationStore(_data).All().Single(r => r.Consultant == name).Id;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheWriterIsWithheldAndTheOneThatEndedBeforeItKeepsItsAdvice_WhicheverIsConfiguredFirst(bool writerFirst)
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-w"] = new("Advice from the writer.") { WritesFile = "Written.cs" }, ["codex-o"] = new("Advice from the other one.") });
        var gates = new Gates(this, ModelOf("codex-w"), ModelOf("codex-o"));
        var order = writerFirst ? new[] { "codex-w", "codex-o" } : ["codex-o", "codex-w"];
        var service = Service(providers: [], consultants: Consultants(order), callsPerSession: 1, launcher: gates.Launcher);

        var call = Consult(service, Problem);
        await gates.EnteredAsync("codex-w");
        await gates.EnteredAsync("codex-o");
        gates.Release("codex-o");
        await SettledAsync(IdOf("codex-o"), r => r.Status == ConsultationStatuses.Open, "the other consultant's answer to be recorded, before the write");
        gates.Release("codex-w");
        var reply = await call;

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("partial");
        Names(reply).Should().Equal(order);
        Row(reply, "codex-o").GetProperty("status").GetString().Should().Be("answered");
        Row(reply, "codex-w").GetProperty("status").GetString().Should().Be("withheld");
        Row(reply, "codex-w").GetProperty("reason").GetString().Should().Contain("Written.cs");
        Advise(reply).Should().Contain("Advice from the other one").And.NotContain("Advice from the writer");
        reply.GetProperty("alert").GetString().Should().Contain("Written.cs");
        var writer = new ConsultationStore(_data).Read(IdOf("codex-w"))!;
        writer.Turns.Should().BeEmpty("the withheld advice is nowhere in the record");
        writer.Alert.Should().Contain("Written.cs");
        Refusal(await Consult(service, Problem)).Should().Contain("cap", "a withheld consultant is not a failure that gives the call back");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BothStillRunningAtTheWrite_BothAreWithheld_AndTheSentenceSaysTheSnapshotsCannotNameAWriter(bool writerFirst)
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-w"] = new("Advice from the writer.") { WritesFile = "Written.cs" }, ["codex-o"] = new("Advice from the other one.") });
        var gates = new Gates(this, ModelOf("codex-w"), ModelOf("codex-o"));
        var order = writerFirst ? new[] { "codex-w", "codex-o" } : ["codex-o", "codex-w"];
        var service = Service(providers: [], consultants: Consultants(order), launcher: gates.Launcher);

        var call = Consult(service, Problem);
        await gates.EnteredAsync("codex-w");
        await gates.EnteredAsync("codex-o");
        gates.Release("codex-w");
        await SettledAsync(IdOf("codex-w"), r => r.Status == ConsultationStatuses.Failed, "the writer's turn to be withheld");
        gates.Release("codex-o");
        var reply = await call;

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("failed");
        reply.TryGetProperty("advice", out _).Should().BeFalse("everybody was still running when the tree changed");
        Statuses(reply).Should().OnlyContain(s => s == "withheld");
        Row(reply, "codex-o").GetProperty("reason").GetString().Should().Contain("Written.cs").And.Contain("cannot say who wrote");
        Row(reply, "codex-w").GetProperty("reason").GetString().Should().Be(Row(reply, "codex-o").GetProperty("reason").GetString(), "both name the same change");
        reply.GetProperty("alert").GetString().Should().Contain("cannot say who wrote");
    }

    /// <summary>
    /// A passes its final check while the tree is clean; B's check then sees a change that is put back afterwards; C finishes on a clean tree.
    /// A keeps its advice, and B and C are withheld naming the same path — C's own comparison finds nothing, and what stays seen is what was.
    /// </summary>
    [Theory]
    [InlineData("codex-a,codex-b,codex-c")]
    [InlineData("codex-c,codex-b,codex-a")]
    [InlineData("codex-b,codex-c,codex-a")]
    [InlineData("codex-b,codex-a,codex-c")]
    [InlineData("codex-a,codex-c,codex-b")]
    [InlineData("codex-c,codex-a,codex-b")]
    public async Task AChangeSeenOnceStaysSeen_ForEveryFinalCheckAfterIt_WhateverTheConfiguredOrder(string configured)
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A."), ["codex-b"] = new("Advice from B."), ["codex-c"] = new("Advice from C.") });
        var gates = new Gates(this, ModelOf("codex-a"), ModelOf("codex-b"), ModelOf("codex-c"));
        var order = configured.Split(',');
        var service = Service(providers: [], consultants: Consultants(order), launcher: gates.Launcher);
        var changed = Path.Combine(_repo, "Barrier.cs");

        var call = Consult(service, Problem);
        foreach (var name in order)
        {
            await gates.EnteredAsync(name);
        }

        gates.Release("codex-a");
        await SettledAsync(IdOf("codex-a"), r => r.Status == ConsultationStatuses.Open, "A's clean final check and its answer");
        await File.WriteAllTextAsync(changed, "// somebody wrote this\n", TestContext.Current.CancellationToken);
        gates.Release("codex-b");
        await SettledAsync(IdOf("codex-b"), r => r.Status == ConsultationStatuses.Failed, "B's final check to see the change");
        File.Delete(changed);
        gates.Release("codex-c");
        var reply = await call;

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("partial");
        Names(reply).Should().Equal(order);
        Row(reply, "codex-a").GetProperty("status").GetString().Should().Be("answered");
        Row(reply, "codex-b").GetProperty("status").GetString().Should().Be("withheld");
        Row(reply, "codex-c").GetProperty("status").GetString().Should().Be("withheld", "its own comparison found a clean tree, and the change already seen stays seen");
        Row(reply, "codex-b").GetProperty("reason").GetString().Should().Contain("Barrier.cs");
        Row(reply, "codex-c").GetProperty("reason").GetString().Should().Be(Row(reply, "codex-b").GetProperty("reason").GetString(), "the same paths, named once");
        Advise(reply).Should().Contain("Advice from A").And.NotContain("Advice from B").And.NotContain("Advice from C");
        reply.GetProperty("alert").GetString().Should().Contain("Barrier.cs");
        var store = new ConsultationStore(_data);
        store.Read(IdOf("codex-a"))!.Turns.Should().ContainSingle();
        store.Read(IdOf("codex-c"))!.Alert.Should().Contain("Barrier.cs");
    }

    /// <summary>
    /// The known limit, pinned (D11): snapshots compare STATES, not events, so a file created and removed again inside ONE launch, before any
    /// comparison, is not seen. It is today's limit of a single <c>cons</c> and this plan does not widen it; a later mechanism that sees events
    /// must change this test on purpose.
    /// </summary>
    [Fact]
    public async Task ACreateThenRemoveInsideOneLaunch_IsNotReported_BecauseSnapshotsCompareStatesNotEvents()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says>
        {
            ["codex-a"] = new("Advice from A.") { WritesFile = "Ephemeral.cs", RemovesFile = "Ephemeral.cs" },
            ["codex-b"] = new("Advice from B."),
        });
        // The other consultant is held until the first has ended and been compared: a comparison made WHILE the file exists would see it, and
        // that is not what is pinned here — only what a comparison finds once the launch that created and removed it is over.
        var gates = new Gates(this, ModelOf("codex-b"));
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), launcher: gates.Launcher);

        var call = Consult(service, Problem);
        await gates.EnteredAsync("codex-b");
        await SettledAsync(IdOf("codex-a"), r => r.Status == ConsultationStatuses.Open, "the first consultant's launch, which created and removed the file, to be compared");
        gates.Release("codex-b");
        var reply = await call;

        NoError(reply);
        File.Exists(Path.Combine(_repo, "Ephemeral.cs")).Should().BeFalse("the consultant removed what it created");
        reply.GetProperty("status").GetString().Should().Be("complete", "nothing was left to compare: " + reply);
        reply.TryGetProperty("alert", out _).Should().BeFalse();
    }

    /// <summary>
    /// The turn's OTHER comparison, the one before a follow-up, is the call's watch too. The writer ends first and its check sees the change; the
    /// tree is then put back, and the antigravity consultant — whose first launch was denied and would be continued — is compared before its
    /// follow-up: its own comparison finds a clean tree, but what the call has seen stays seen, so it is never handed a second launch.
    /// </summary>
    [Fact]
    public async Task AChangeTheCallAlreadySaw_StopsAnotherConsultantsFollowUp_AtTheComparisonBeforeIt()
    {
        const string AgyModel = "gemini-3.1-pro-high";
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-w"] = new("Advice from the writer.") { WritesFile = "Written.cs" } });
        using var denied = new DeniedFirstLaunch();
        var map = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("antigravity", AgyModel, Runtime: "antigravity", ExecutablePath: FakeCliExe), Choice("codex-w")],
        };
        var gates = new Gates(this, AgyModel, ModelOf("codex-w"));
        var service = Service(providers: [], consultants: map, launcher: gates.Launcher);

        var call = Consult(service, Problem);
        await gates.EnteredModelAsync(AgyModel);
        await gates.EnteredAsync("codex-w");
        gates.Release("codex-w");
        await SettledAsync(IdOf("codex-w"), r => r.Status == ConsultationStatuses.Failed, "the writer's final check to see the change");
        File.Delete(Path.Combine(_repo, "Written.cs"));
        gates.ReleaseModel(AgyModel);
        var reply = await call;

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("failed");
        Row(reply, "antigravity").GetProperty("status").GetString().Should().Be("withheld");
        Row(reply, "antigravity").GetProperty("reason").GetString().Should().Contain("Written.cs");
        gates.Launches.Count(argv => argv.Contains(AgyModel)).Should().Be(1, "a consultant is not handed a follow-up once the call has seen a change");
    }

    /// <summary>The antigravity stand-in's two streams: a first launch whose command was auto-denied (nothing answered), and the follow-up's answer.</summary>
    private sealed class DeniedFirstLaunch : IDisposable
    {
        private static readonly string[] Names = ["FAKECLI_REPAIR_MARKER", "FAKECLI_TURN1_REPAIR_STDOUT", "FAKECLI_TURN1_REPAIR_STDERR"];

        public DeniedFirstLaunch()
        {
            string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "antigravity", name));
            Environment.SetEnvironmentVariable("FAKECLI_STDOUT", Fixture("consult-denied.ndjson"));
            Environment.SetEnvironmentVariable("FAKECLI_STDERR", Fixture("consult-denied.stderr.txt").Trim());
            Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", null);
            Environment.SetEnvironmentVariable("FAKECLI_REPAIR_MARKER", CoaiMcp.Runners.Consultation.AntigravityFollowUps.StaysDenied);
            Environment.SetEnvironmentVariable("FAKECLI_TURN1_REPAIR_STDOUT", Fixture("consult-advice.ndjson"));
            Environment.SetEnvironmentVariable("FAKECLI_TURN1_REPAIR_STDERR", "agy: continuing the conversation");
        }

        public void Dispose()
        {
            foreach (var name in Names)
            {
                Environment.SetEnvironmentVariable(name, null);
            }
        }
    }
}
