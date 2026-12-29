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
}
