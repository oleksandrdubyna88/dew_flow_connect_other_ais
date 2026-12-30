using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using CoaiMcp.Store;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Critical test 6 of issue #1174: "let the models pick" records a choice only when every model of the gate answered one valid
/// variant and all chose the same; anything else waits for the person with one notice, a person's choice is never overwritten,
/// and a pick that cannot finish any more is handed to the person. A miss builds on a choice nobody made, or leaves the gate stuck.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheModelsPickOnlyWhenTheyAllAgreeTests : FakeCliRoundTests
{
    private readonly List<ServerNotice> _notices = [];

    private static string Pick(string id) =>
        "{\"findings\": [{\"severity\": \"minor\", \"category\": \"ux\", \"file\": null, \"line\": null, \"title\": \"" + id
        + "\", \"why\": \"it meets the plan best\", \"fix\": \"\"}]}";

    private PanelService Service() => new(
        Defaults() with
        {
            Providers = [new("codex") { ExecutablePath = FakeCliExe }, new("gemini") { ExecutablePath = FakeCliExe }],
            DesignGatePicker = GatePickers.Models,
        },
        VaultKeys.None("no vault in tests"), default, _launcher, Logger.None,
        new Noticing(notice => { lock (_notices) { _notices.Add(notice); } return true; }, Logger.None));

    /// <summary>A branch session at the design gate whose first file was reviewed and resolved.</summary>
    private async Task<PanelService> AtTheGate()
    {
        var service = Service();
        await service.OpenAsync(_repo, "feature");
        var store = new SessionStore(_data);
        var session = store.Load(_repo, "feature")!;
        store.Save(session with
        {
            PlanText = "Add two sidebar sections.",
            State = session.State.WithTrack(GateKind.Design, new GateTrack { ReviewRan = true, ReviewResolved = true }) with
            {
                Stage = Stage.DesignGate,
                PlanProceeded = true,
                Declarations = new PlanDeclarations(true, "the sidebar changes", false, "nothing new between parts"),
            },
        });
        return service;
    }

    private void Answers(string codex, string gemini)
    {
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", codex);
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", gemini);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
    }

    private Task<string> Show(PanelService service) =>
        service.ShowVariantsAsync(_repo, "feature", "design", string.Empty, GateVariantsSamples.File(GateKind.Design));

    private SessionState State() => new SessionStore(_data).Load(_repo, "feature")!.State;

    private int Notices(string code) => _notices.Count(n => n.Code == code);

    /// <summary>Where the file stands in the database now: nothing here was started again (issue #1228).</summary>
    private (string State, string Chosen) InTheDatabase()
    {
        using var db = RoundsDb.OpenExisting(_data, Logger.None)!;
        return GateFilesTable.Standing(db).Should().ContainSingle().Subject.Value;
    }

    [Fact]
    public async Task Two_models_that_agree_record_the_choice_by_models()
    {
        var service = await AtTheGate();
        Answers(Pick("v2"), Pick("v2"));

        var shown = Parse(await Show(service));

        shown.GetProperty("state").GetString().Should().Be(GateStates.Chosen);
        State().Stage.Should().Be(Stage.CodeReview);
        State().TrackOf(GateKind.Design).ChoiceBy.Should().Be("models");
        Notices(ServerNoticeCodes.GateModelsPicked).Should().Be(1);
        InTheDatabase().Should().Be((GateStates.Chosen, "v2"));
    }

    [Theory]
    [InlineData("v1", "v2")]
    [InlineData("v2", "this is not an answer")]
    public async Task A_disagreement_or_a_failed_model_waits_for_the_person_with_one_notice(string codex, string gemini)
    {
        var service = await AtTheGate();
        Answers(Pick(codex), gemini.StartsWith('v') ? Pick(gemini) : gemini);

        var shown = Parse(await Show(service));

        shown.GetProperty("state").GetString().Should().Be(GateStates.Waiting);
        State().Stage.Should().Be(Stage.DesignGate);
        Notices(ServerNoticeCodes.GateModelsDisagree).Should().Be(1);
        Notices(ServerNoticeCodes.GateWaitingForYou).Should().Be(1);
        InTheDatabase().Should().Be((GateStates.Waiting, ""));
    }

    [Fact]
    public async Task A_person_who_chose_while_the_models_thought_is_never_overwritten()
    {
        var service = await AtTheGate();
        Answers(Pick("v2"), Pick("v2"));
        Environment.SetEnvironmentVariable("FAKECLI_SLEEP_MS", "3000");
        try
        {
            var showing = Show(service);
            var folder = GateFiles.FolderOf(_data, State().SessionId, GateKind.Design, 1);
            while (GateFiles.ReadMeta(folder) is not { State: GateStates.Picking } meta || meta.FinalSha256.Length == 0)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }

            var shownMeta = GateFiles.ReadMeta(folder)!;
            GateChoices.Record(_data, new SessionStore(_data), shownMeta.FileId, shownMeta.FinalSha256, "v1", "", "person", [], TimeProvider.System)
                .Outcome.Should().Be(ChoiceOutcome.Recorded);
            await showing;
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_SLEEP_MS", null);
        }

        State().TrackOf(GateKind.Design).Choice.Should().Be("v1");
        State().TrackOf(GateKind.Design).ChoiceBy.Should().Be("person");
        Notices(ServerNoticeCodes.GateModelsPicked).Should().Be(0);
    }

    [Fact]
    public async Task A_pick_that_cannot_finish_any_more_becomes_waiting_on_the_next_read()
    {
        await AtTheGate();
        var folder = GateFiles.FolderOf(_data, State().SessionId, GateKind.Design, 1);
        GateFiles.WriteMeta(folder, new GateMeta(GateFiles.FileIdOf(State().SessionId, GateKind.Design, 1), State().SessionId, _repo, "feature",
            "design", 1, "A title", "p", "r", "f", "h1", "h2", DateTime.UtcNow.AddHours(-3), GatePickers.Models, GateStates.Picking,
            DateTime.UtcNow.AddHours(-3), [new GateCard("v1", "One", "s", [], [], "small", "low")], "v1"));

        var listing = GatesMode.Listing(Defaults(), TimeProvider.System, notice => { _notices.Add(notice); return true; });

        listing.Files.Single().State.Should().Be(GateStates.Waiting);
        Notices(ServerNoticeCodes.GateModelsDisagree).Should().Be(1);
        GatesMode.Listing(Defaults(), TimeProvider.System, notice => { _notices.Add(notice); return true; });
        Notices(ServerNoticeCodes.GateModelsDisagree).Should().Be(1, "repaired once, not on every read");
    }
}
