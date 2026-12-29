using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1174, through the service on a real repository: a plan that declares both changes goes through the architecture gate
/// and then the design gate — each with one review round per file, a page shown once per file, a choice — and the code reviewers
/// read both choices and their notes with the scope. A miss reviews code against a scope that lost what the person chose, or lets
/// a gate be passed out of order.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheChoicesReachTheCodeReviewersTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";

    private const string Plan =
        "Two sidebar sections and a gates store. The sidebar lists the design gates and the architecture gates of every open "
        + "session; the store keeps each shown file under the data folder so a restart loses nothing the person chose.\n\n"
        + "UI change: yes — the sidebar gets two new sections.\n"
        + "Architecture change: yes — a new store in the data folder.\n";

    private SessionState State() => new SessionStore(_data).Load(_repo, Branch)!.State;

    /// <summary>A reject for every finding of a round (the server's own notes count as findings too).</summary>
    private static string RejectAll(System.Text.Json.JsonElement round) =>
        "[" + string.Join(",", Enumerable.Range(0, round.TryGetProperty("findings", out var list) ? list.GetArrayLength() : 0)
            .Select(i => $"{{\"finding\":{i},\"action\":\"reject\",\"reason\":\"not this test's subject\"}}")) + "]";

    /// <summary>One gate passed the way the agent and the person pass it, every out-of-order call refused on the way.</summary>
    private async Task Pass(PanelService service, GateKind gate, string word, string choice, string note)
    {
        var file = GateVariantsSamples.File(gate);
        Parse(await service.ShowVariantsAsync(_repo, Branch, word, string.Empty, file)).GetProperty("error").GetString()
            .Should().Contain("review_variants", "nothing is shown before its review round");

        var round = Parse(await service.ReviewVariantsAsync(_repo, Branch, word, string.Empty, file));
        round.TryGetProperty("verdict", out _).Should().BeTrue(round.ToString());
        Parse(await service.ReviewVariantsAsync(_repo, Branch, word, string.Empty, file)).TryGetProperty("error", out _).Should().BeTrue();
        var gateResolved = await service.ResolveAsync(_repo, Branch, RejectAll(round));
        State().Stage.Should().Be(RoundMachine.StageOf(gate), "resolving a gate round never passes the gate: " + gateResolved);
        Parse(await service.ReviewVariantsAsync(_repo, Branch, word, string.Empty, file)).GetProperty("error").GetString()
            .Should().NotBeEmpty("one review round per file");

        var shown = Parse(await service.ShowVariantsAsync(_repo, Branch, word, string.Empty, file));
        shown.GetProperty("state").GetString().Should().Be(GateStates.Waiting);
        Parse(await service.ShowVariantsAsync(_repo, Branch, word, string.Empty, file)).GetProperty("fileId").GetString()
            .Should().Be(shown.GetProperty("fileId").GetString(), "the same content again answers the stored file");
        Parse(await service.ShowVariantsAsync(_repo, Branch, word, string.Empty, file.Replace("Two lists or one.", "One list.", StringComparison.Ordinal)))
            .GetProperty("error").GetString().Should().Contain("already shown");
        Parse(await service.VariantChoiceAsync(_repo, Branch, 0)).GetProperty("state").GetString().Should().Be(GateStates.Waiting);

        GateChoices.Record(_data, new SessionStore(_data), shown.GetProperty("fileId").GetString()!, shown.GetProperty("sha256").GetString()!,
            choice, note, "person", [], TimeProvider.System).Outcome.Should().Be(ChoiceOutcome.Recorded);
    }

    [Fact]
    public async Task Both_gates_in_order_then_the_code_reviewers_read_both_choices_and_notes()
    {
        // One round per role, as coai ships: with more, a redraw refused for want of a round would pass here unseen.
        var service = ServiceFor(Defaults() with { Rounds = PanelConfig.Uniform(1, 2) });
        await service.OpenAsync(_repo, Branch);
        Script(Clean);
        var planRound = Parse(await service.ReviewPlanAsync(_repo, Branch, Plan));
        planRound.GetProperty("verdict").GetString().Should().Be("proceed");
        var planResolved = await service.ResolveAsync(_repo, Branch, RejectAll(planRound));
        State().Stage.Should().Be(Stage.ArchitectureGate, planResolved);

        await Pass(service, GateKind.Architecture, "architecture", "v2", "keep the old folder readable");
        Parse(await service.ShowVariantsAsync(_repo, Branch, "architecture", string.Empty, GateVariantsSamples.File(GateKind.Architecture)))
            .GetProperty("state").GetString().Should().Be(GateStates.Chosen, "a retry after the choice moved the session answers the stored file");

        State().Stage.Should().Be(Stage.DesignGate);
        var after = Parse(await service.VariantChoiceAsync(_repo, Branch, 50));
        after.GetProperty("state").GetString().Should().Be(GateStates.Chosen, "a lost reply is answered with the decision just made, at once");
        after.GetProperty("gate").GetString().Should().Be("architecture");

        // "Neither" first: the redrawn file has its own review round. The live run found it refused as if the roles had no round left.
        await Pass(service, GateKind.Design, "design", "neither", "the buttons are too small");
        State().Stage.Should().Be(Stage.DesignGate);
        await Pass(service, GateKind.Design, "design", "v1", "bigger buttons");
        State().Stage.Should().Be(Stage.CodeReview);

        await File.WriteAllTextAsync(Path.Combine(_repo, "app.cs"), "v2\n", TestContext.Current.CancellationToken);
        await Git("commit", "-am", "the change");
        var record = TempDir.For("coai-gate-scope-").Path;
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            var codeRound = Parse(await service.ReviewCodeAsync(_repo, Branch, "main", string.Empty));
            codeRound.TryGetProperty("verdict", out _).Should().BeTrue(codeRound.ToString());
            var prompts = Directory.GetFiles(record, "*.argv").Select(f => LaunchRecords.Read(f).Split('\0')[^1]).ToList();

            prompts.Should().NotBeEmpty(codeRound.ToString()).And.OnlyContain(prompt =>
                prompt.Contains("architecture gate: v2", StringComparison.Ordinal)
                && prompt.Contains("keep the old folder readable", StringComparison.Ordinal)
                && prompt.Contains("design gate: v1", StringComparison.Ordinal)
                && prompt.Contains("bigger buttons", StringComparison.Ordinal));
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(record, recursive: true);
        }
    }
}
