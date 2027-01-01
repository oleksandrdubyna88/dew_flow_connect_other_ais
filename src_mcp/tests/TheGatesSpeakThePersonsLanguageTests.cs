using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1248, through the service on a real repository: the language of the settings reaches the agent that draws, the models
/// that review the drawing, and the page. A miss is a page with Ukrainian buttons around English texts, or a reviewer that calls
/// Ukrainian texts a mistake. A page that is stored keeps its bytes when the setting changes: its hash is what a choice is for.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheGatesSpeakThePersonsLanguageTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";

    private const string Plan =
        "Two sidebar sections and a gates store. The sidebar lists the design gates and the architecture gates of every open "
        + "session; the store keeps each shown file under the data folder so a restart loses nothing the person chose.\n\n"
        + "UI change: yes — the sidebar gets two new sections.\n"
        + "Architecture change: yes — a new store in the data folder.\n";

    private PanelService In(string setting) =>
        ServiceFor(Defaults() with { Rounds = PanelConfig.Uniform(1, 2), GateLanguage = GateLanguages.Of(setting) });

    private static string RejectAll(System.Text.Json.JsonElement round) =>
        "[" + string.Join(",", Enumerable.Range(0, round.TryGetProperty("findings", out var list) ? list.GetArrayLength() : 0)
            .Select(i => $"{{\"finding\":{i},\"action\":\"reject\",\"reason\":\"not this test's subject\"}}")) + "]";

    private static string Said(string answer) => Parse(answer).GetProperty("instruction").GetString()!;

    [Theory]
    [InlineData("uk", "uk", "Ukrainian", "Зараз", "Проблема")]
    [InlineData("xx", "en", "English", "Today", "The problem")]
    public async Task The_language_of_the_settings_reaches_the_drawer_the_reviewers_and_the_page(string setting, string code, string name, string today, string problem)
    {
        const string ToTheDrawer = "The person reads the gate in ";
        var service = In(setting);
        await service.OpenAsync(_repo, Branch);
        Script(Clean);
        var plan = Parse(await service.ReviewPlanAsync(_repo, Branch, Plan));
        var toDraw = new List<string> { Said(await service.ResolveAsync(_repo, Branch, RejectAll(plan))) };
        var pages = new List<string>();

        foreach (var (gate, word) in new[] { (GateKind.Architecture, "architecture"), (GateKind.Design, "design") })
        {
            toDraw.Add(await service.StatusAsync(_repo, Branch));
            var file = GateVariantsSamples.File(gate);
            var prompts = await PromptsOf(async () => await service.ResolveAsync(_repo, Branch, RejectAll(Parse(await service.ReviewVariantsAsync(_repo, Branch, word, string.Empty, file)))));
            prompts.Should().NotBeEmpty().And.OnlyContain(prompt => prompt.Contains($"The texts of this file are to be in {name}", StringComparison.Ordinal));

            var shown = Parse(await service.ShowVariantsAsync(_repo, Branch, word, string.Empty, file));
            var page = await File.ReadAllTextAsync(shown.GetProperty("path").GetString()!, TestContext.Current.CancellationToken);
            page.Should().Contain($"<html lang=\"{code}\">").And.Contain($">{today}</button>");
            page.IndexOf("<h2>", StringComparison.Ordinal).Should().Be(page.IndexOf($"<h2>{problem}</h2><p class=\"coai-text\">Nobody sees which gate waits.</p>", StringComparison.Ordinal), "why there is a choice at all comes first");
            pages.Add(page);

            // The setting changes while the file waits: the same call answers the stored file, and the file keeps its bytes.
            var again = Parse(await In("de").ShowVariantsAsync(_repo, Branch, word, string.Empty, file));
            again.GetProperty("path").GetString().Should().Be(shown.GetProperty("path").GetString());
            (await File.ReadAllTextAsync(again.GetProperty("path").GetString()!, TestContext.Current.CancellationToken)).Should().Be(page);

            GateChoices.Record(_data, new SessionStore(_data), shown.GetProperty("fileId").GetString()!, shown.GetProperty("sha256").GetString()!,
                gate == GateKind.Architecture ? "v1" : "neither", "bigger", "person", [], TimeProvider.System).Outcome.Should().Be(ChoiceOutcome.Recorded);
            toDraw.Add(Said(await service.VariantChoiceAsync(_repo, Branch, 0)));
        }

        // Everywhere the agent is told to draw: the plan's resolve, status at each gate, the choice that opens the next gate, and a redraw.
        toDraw.Should().HaveCount(5);
        if (code == GateLanguages.English)
        {
            toDraw.Should().OnlyContain(said => !GateLanguages.All.Any(one => said.Contains(ToTheDrawer + GateLanguages.NameOf(one), StringComparison.Ordinal)),
                "English is what the instructions say already");
        }
        else
        {
            toDraw.Should().OnlyContain(said => said.Contains(ToTheDrawer + name, StringComparison.Ordinal));
        }
    }

    /// <summary>What every reviewer that <paramref name="work"/> launched was asked.</summary>
    private static async Task<IReadOnlyList<string>> PromptsOf(Func<Task> work)
    {
        var record = TempDir.For("coai-gate-language-").Path;
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            await work();
            return [.. Directory.GetFiles(record, "*.argv").Select(f => LaunchRecords.Read(f).Split('\0')[^1])];
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(record, recursive: true);
        }
    }
}
