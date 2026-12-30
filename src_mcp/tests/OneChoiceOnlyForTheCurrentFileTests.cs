using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Critical test 5 of issue #1174, on a real data folder: a choice is recorded only for the current file of its gate, exactly
/// once, and a process that died between <c>choice.json</c> and the session save is repaired by the next load, exactly once.
/// A miss records a stale or a double choice, or leaves the agent waiting for ever.
/// </summary>
public sealed class OneChoiceOnlyForTheCurrentFileTests : IDisposable
{
    private const string Repo = "/work/repo";
    private const string Branch = "feature";
    private readonly string _data = TempDir.For("coai-gates-data-").Path;
    private readonly SessionStore _store;

    public OneChoiceOnlyForTheCurrentFileTests() => _store = new SessionStore(_data);

    public void Dispose() => Directory.Delete(_data, recursive: true);

    /// <summary>A session at the design gate whose file <paramref name="fileNumber"/> was reviewed, resolved and shown.</summary>
    private GateMeta Shown(int fileNumber = 1, PersistedSession? session = null)
    {
        session ??= new PersistedSession(new SessionState("abcd1234", Repo, Branch, new PanelConfig())
        {
            Stage = Stage.DesignGate,
            PlanProceeded = true,
            Declarations = new PlanDeclarations(true, "a reason with words", false, "a reason with words"),
        }, []);
        var state = session.State.WithTrack(GateKind.Design, new GateTrack { FileNumber = fileNumber, ReviewRan = true, ReviewResolved = true });
        _store.Save(session with { State = state });
        var meta = new GateMeta(GateFiles.FileIdOf("abcd1234", GateKind.Design, fileNumber), "abcd1234", Repo, Branch, "design", fileNumber,
            "A title", "p", "r", $"sha{fileNumber}", "h1", "h2", DateTime.UtcNow, "person", GateStates.Waiting, null,
            [new GateCard("v1", "One", "the first", [], [], "small", "low"), new GateCard("v2", "Two", "the second", [], [], "small", "low")], "v1");
        GateFiles.WriteMeta(GateFiles.FolderOf(_data, "abcd1234", GateKind.Design, fileNumber), meta);
        return meta;
    }

    private ChoiceAnswer Choose(GateMeta meta, string choice, string sha = "", string note = "") =>
        GateChoices.Record(_data, _store, meta.FileId, sha.Length > 0 ? sha : meta.FinalSha256, choice, note, "person", [], TimeProvider.System);

    [Fact]
    public void A_stale_sha_is_refused_and_a_second_choice_is_refused()
    {
        var meta = Shown();

        Choose(meta, "v1", sha: "not-the-shown-one").Outcome.Should().Be(ChoiceOutcome.Stale);
        Choose(meta, "neither").Outcome.Should().Be(ChoiceOutcome.BadRequest, "Neither needs a note");
        Choose(meta, "v2").Outcome.Should().Be(ChoiceOutcome.Recorded);
        Choose(meta, "v1").Outcome.Should().Be(ChoiceOutcome.Stale);

        var state = _store.Load(Repo, Branch)!.State;
        state.Stage.Should().Be(Stage.CodeReview);
        state.TrackOf(GateKind.Design).Choice.Should().Be("v2");
    }

    [Fact]
    public async Task Two_choosers_that_overlap_on_the_lock_record_exactly_one()
    {
        var meta = Shown();
        Task<ChoiceAnswer> first, second;
        using (SessionClaim.TryTake(_data, Repo, Branch))
        {
            first = Task.Run(() => Choose(meta, "v1"));
            second = Task.Run(() => Choose(meta, "v2"));
            await Task.Delay(300, TestContext.Current.CancellationToken);
        }

        var answers = await Task.WhenAll(first, second);

        answers.Count(a => a.Outcome == ChoiceOutcome.Recorded).Should().Be(1);
        var recorded = GateFiles.ReadChoice(GateFiles.FolderOf(_data, "abcd1234", GateKind.Design, 1))!;
        _store.Load(Repo, Branch)!.State.TrackOf(GateKind.Design).Choice.Should().Be(recorded.Choice);
    }

    [Fact]
    public void A_redraw_makes_the_old_file_impossible_to_choose()
    {
        var first = Shown();
        Choose(first, "neither", note: "bigger buttons").Outcome.Should().Be(ChoiceOutcome.Recorded);

        var state = _store.Load(Repo, Branch)!.State;
        state.Stage.Should().Be(Stage.DesignGate);
        state.TrackOf(GateKind.Design).FileNumber.Should().Be(2);

        // Nothing was written for file 1 since its choice, so a click on it again is stale.
        Choose(first, "v1").Outcome.Should().Be(ChoiceOutcome.Stale);
    }

    [Theory]
    [InlineData("v2")]
    [InlineData("neither")]
    public void A_choice_written_before_the_session_was_saved_is_replayed_exactly_once(string choice)
    {
        var meta = Shown();
        // The process died after choice.json and before the session save.
        GateFiles.TryWriteChoice(GateFiles.FolderOf(_data, "abcd1234", GateKind.Design, 1),
            new GateChoiceRecord(1, meta.FinalSha256, choice, "Two: the second", "a note", "person", [], DateTime.UtcNow)).Should().BeTrue();

        var once = _store.Load(Repo, Branch)!.State;
        _store.Save(_store.Load(Repo, Branch)!);
        var twice = _store.Load(Repo, Branch)!.State;

        foreach (var state in new[] { once, twice })
        {
            if (choice == "neither")
            {
                state.Stage.Should().Be(Stage.DesignGate);
                state.TrackOf(GateKind.Design).FileNumber.Should().Be(2, "one new file number, not one per load");
            }
            else
            {
                state.Stage.Should().Be(Stage.CodeReview);
                state.TrackOf(GateKind.Design).Choice.Should().Be("v2");
            }
        }

        Choose(meta, "v1").Outcome.Should().Be(ChoiceOutcome.Stale);
    }

    /// <summary>
    /// Issue #1228: the database gets a copy of each decision, for analysis. A miss either loses the person's click because a database is broken, or leaves a decision out of the copy, or takes one back.
    /// </summary>
    [Fact]
    public void A_broken_database_costs_no_choice_and_gets_the_decision_later_once_and_for_good()
    {
        var meta = Shown();
        var folder = GateFiles.FolderOf(_data, meta.FileId)!;
        var broken = Directory.CreateDirectory(Path.Combine(_data, RoundsDb.FileName)); // a folder in the place of the file: SQLite cannot open it
        var note = Path.Combine(_data, "note.txt");
        File.WriteAllText(note, "bigger buttons");
        var said = new List<string>();
        using var answer = new StringWriter();
        string? answered = null;

        var exit = GatesMode.Choose(
            ["--file", meta.FileId, "--sha256", meta.FinalSha256, "--choice", "v2", "--note-file", note],
            name => name == "COAI_DATA_DIR" ? _data : null, () => Stream.Null, answer,
            line =>
            {
                said.Add(line);
                answered ??= answer.ToString();
            }, TimeProvider.System, null);

        exit.Should().Be(GatesMode.Done);
        _store.Load(Repo, Branch)!.State.TrackOf(GateKind.Design).Choice.Should().Be("v2", "the agent goes on");
        answered.Should().Contain("recorded", "the caller has its answer before the database is tried");
        said.Should().HaveCount(2).And.Contain(line => line.Contains("not in the database yet", StringComparison.Ordinal));

        broken.Delete();
        var rows = new GateProjection(_data, Serilog.Core.Logger.None);
        rows.CatchUp().Should().Be(1, "the next start takes over what the database does not have");
        rows.CatchUp().Should().Be(0, "and does it once");
        Decision().Should().Be(("chosen", "v2", "Two", "person", "bigger buttons", 2));

        // The write of show_variants read the folder before the click and lands after it.
        File.Delete(Path.Combine(folder, "choice.json"));
        GateFiles.WriteMeta(folder, meta);
        rows.Write(folder).Should().BeTrue();
        Decision().Should().Be(("chosen", "v2", "Two", "person", "bigger buttons", 2), "a decision is never taken back");
    }

    private (string State, string Chosen, string Name, string By, string Note, long Offered) Decision()
    {
        using var db = RoundsDb.OpenExisting(_data, Serilog.Core.Logger.None)!;
        using var read = db.Command();
        read.CommandText = "SELECT state, chosen, chosen_name, decided_by, note, (SELECT count(*) FROM gate_variants v WHERE v.file_id = f.file_id) FROM gate_files f";
        using var row = read.ExecuteReader();
        row.Read().Should().BeTrue();
        return (row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetInt64(5));
    }

    [Fact]
    public void The_listing_keeps_a_waiting_file_after_twenty_newer_finished_ones()
    {
        Shown(fileNumber: 1);
        for (var n = 2; n <= 22; n++)
        {
            var folder = GateFiles.FolderOf(_data, "abcd1234", GateKind.Design, n);
            GateFiles.WriteMeta(folder, GateFiles.ReadMeta(GateFiles.FolderOf(_data, "abcd1234", GateKind.Design, 1))! with
            {
                FileId = GateFiles.FileIdOf("abcd1234", GateKind.Design, n),
                FileNumber = n,
                Created = DateTime.UtcNow.AddMinutes(n),
                State = GateStates.Chosen,
            });
        }

        var listing = GatesMode.Listing(new PanelSettings { DataDir = _data }, TimeProvider.System, null);

        listing.Files.Should().Contain(f => f.FileId.EndsWith("design-1", StringComparison.Ordinal) && f.State == GateStates.Waiting);
        listing.Files.Count(f => f.State == GateStates.Chosen).Should().Be(GatesMode.FinishedPerGate);
    }
}
