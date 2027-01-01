using System.Text;
using System.Text.Json;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1255: screenshots in the note of a gate, each with its own words. A miss loses what the person showed: the agent builds without it, a broken
/// picture is recorded as a choice that cannot be made again, or a changed record leads the agent to another file of the machine.
/// </summary>
[Collection("fakecli-env")]
public sealed class AScreenshotInTheNoteReachesTheAgentTests : FakeCliRoundTests
{
    private const string Branch = "feature";
    private static readonly string Sha = new('a', 64);
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 9, 8, 7];
    private readonly StringWriter _said = new();

    private static GateNoteImage Picture(int n, byte[] bytes, string type, string text = "") => new(n, type, Convert.ToBase64String(bytes), text);

    private string FolderOf(SessionState state, int fileNumber = 1) => GateFiles.FolderOf(_data, state.SessionId, GateKind.Design, fileNumber);

    private SessionState State() => new SessionStore(_data).Load(_repo, Branch)!.State;

    /// <summary>A session at the design gate whose first file is shown and waits for the person.</summary>
    private async Task<(PanelService Service, GateMeta Meta)> Waiting()
    {
        var service = ServiceFor(Defaults());
        await service.OpenAsync(_repo, Branch);
        var store = new SessionStore(_data);
        var session = store.Load(_repo, Branch)!;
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
        var id = session.State.SessionId;
        var meta = new GateMeta(GateFiles.FileIdOf(id, GateKind.Design, 1), id, _repo, Branch, "design", 1, "A title", "p", "r", Sha, "h1", "h2", DateTime.UtcNow, "person",
            GateStates.Waiting, null, [new GateCard("v1", "One", "the first", [], [], "small", "low")], "v1");
        GateFiles.WriteMeta(FolderOf(session.State), meta);
        return (service, meta);
    }

    private int Send(GateMeta meta, string choice, byte[] stdin) => GatesMode.ChooseWithImages(
        ["--file", meta.FileId, "--sha256", Sha, "--choice", choice, "--in", "-"], name => name == "COAI_DATA_DIR" ? _data : null,
        () => new MemoryStream(stdin), _said, _ => { }, TimeProvider.System, null);

    private int Send(GateMeta meta, string choice, string note, params GateNoteImage[] images) =>
        Send(meta, choice, JsonSerializer.SerializeToUtf8Bytes(new { note, images }, JsonSerializerOptions.Web));

    private static void NothingIsRecorded(string folder)
    {
        GateFiles.ReadChoice(folder).Should().BeNull("the person can still choose");
        Directory.GetDirectories(folder).Should().BeEmpty();
    }

    [Fact]
    public async Task The_agent_gets_every_picture_as_a_file_with_the_words_under_it()
    {
        var (service, meta) = await Waiting();

        Send(meta, "v1", "Two corrections.", Picture(1, Png, "image/png", "Take the frame away."), Picture(3, Jpeg, "image/jpeg")).Should().Be(GatesMode.Done, _said.ToString());

        var answer = Parse(await service.VariantChoiceAsync(_repo, Branch, 0));
        answer.GetProperty("note").GetString().Should().Be("Two corrections.\nimage 1: Take the frame away.\nimage 3: (no words)");
        answer.GetProperty("instruction").GetString().Should().Contain("read each file in images");
        var images = answer.GetProperty("images").EnumerateArray().ToList();
        images.Select(image => image.GetProperty("n").GetInt32()).Should().Equal(1, 3);
        images.Select(image => File.ReadAllBytes(image.GetProperty("path").GetString()!)).Should().BeEquivalentTo([Png, Jpeg], o => o.WithStrictOrdering());
        images.Should().OnlyContain(image => Path.IsPathFullyQualified(image.GetProperty("path").GetString()!));

        var row = GatesMode.Listing(new PanelSettings { DataDir = _data }, TimeProvider.System, null).Files.Should().ContainSingle().Subject;
        row.Note.Should().Be("Two corrections.", "the panel shows the words of a picture under it, not in the note");
        row.Images!.Select(image => image.Text).Should().Equal("Take the frame away.", string.Empty);

        using var db = RoundsDb.OpenExisting(_data, Serilog.Core.Logger.None)!;
        using var read = db.Command();
        read.CommandText = "SELECT note FROM gate_files";
        read.ExecuteScalar().Should().Be("Two corrections.\nimage 1: Take the frame away.\nimage 3: (no words)", "the database keeps all the words");
    }

    [Fact]
    public async Task Neither_with_words_only_under_a_picture_reaches_the_next_drawing_and_its_reviewers_get_no_picture()
    {
        var (service, meta) = await Waiting();
        Send(meta, "neither", "  ", Picture(1, Png, "image/png")).Should().Be(GatesMode.BadRequest, "a picture alone does not say what must change");
        NothingIsRecorded(FolderOf(State()));

        Send(meta, "neither", "", Picture(1, Png, "image/png", "This button must stand closer.")).Should().Be(GatesMode.Done, _said.ToString());

        var answer = Parse(await service.VariantChoiceAsync(_repo, Branch, 0));
        answer.GetProperty("state").GetString().Should().Be("redraw");
        answer.GetProperty("note").GetString().Should().Contain("This button must stand closer.");
        var path = answer.GetProperty("images")[0].GetProperty("path").GetString()!;
        File.ReadAllBytes(path).Should().Equal(Png);

        var record = TempDir.For("coai-gate-images-").Path;
        Script(Clean);
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            var round = await service.ReviewVariantsAsync(_repo, Branch, "design", string.Empty, GateVariantsSamples.File(GateKind.Design));
            var prompts = Directory.GetFiles(record, "*.argv").Select(f => LaunchRecords.Read(f).Split('\0')[^1]).ToList();
            prompts.Should().NotBeEmpty(round).And.OnlyContain(prompt =>
                prompt.Contains("This button must stand closer.", StringComparison.Ordinal) && prompt.Contains("added 1 picture(s)", StringComparison.Ordinal)
                && !prompt.Contains("note-images", StringComparison.Ordinal) && !prompt.Contains(Convert.ToBase64String(Png), StringComparison.Ordinal));
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(record, recursive: true);
        }
    }

    public static TheoryData<string> Refused => ["six", "large", "together", "number", "twice", "svg", "bytes", "base64", "json", "null", "nothing"];

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task What_is_not_a_picture_within_the_limits_records_nothing(string what)
    {
        var (_, meta) = await Waiting();
        var large = Large();
        var one = Picture(1, Png, "image/png");

        var code = what switch
        {
            "six" => Send(meta, "v1", "n", [.. Enumerable.Range(1, 6).Select(n => one with { N = n })]),
            "large" => Send(meta, "v1", "n", Picture(1, [.. large, 1], "image/png")),
            // One byte over 12 MB, and as text still less than stdin may have.
            "together" => Send(meta, "v1", "n", Picture(1, large, "image/png"), Picture(2, large, "image/png"), Picture(3, [.. large[..(2 * 1024 * 1024)], 1], "image/png")),
            "number" => Send(meta, "v1", "n", one with { N = 0 }),
            "twice" => Send(meta, "v1", "n", one, one),
            "svg" => Send(meta, "v1", "n", Picture(1, "<svg/>"u8.ToArray(), "image/svg+xml")),
            "bytes" => Send(meta, "v1", "n", Picture(1, Png, "image/jpeg")),
            "base64" => Send(meta, "v1", "n", one with { Base64 = "not base64!" }),
            "json" => Send(meta, "v1", "{ damaged"u8.ToArray()),
            "nothing" => Send(meta, "v1", """{"note":"n","images":[null]}"""u8.ToArray()),
            _ => Send(meta, "v1", "null"u8.ToArray()),
        };

        code.Should().Be(GatesMode.BadRequest);
        _said.ToString().Should().Contain("Nothing was recorded");
        NothingIsRecorded(FolderOf(State()));
    }

    [Fact]
    public async Task The_largest_pictures_that_are_allowed_are_taken()
    {
        var (_, meta) = await Waiting();
        var large = Large();

        Send(meta, "v1", "n", Picture(1, large, "image/png"), Picture(2, large, "image/png"), Picture(3, large[..(2 * 1024 * 1024)], "image/png")).Should().Be(GatesMode.Done, _said.ToString());
    }

    private static byte[] Large()
    {
        var bytes = new byte[GateImages.MostBytes];
        Png.CopyTo(bytes, 0);

        return bytes;
    }

    [Fact]
    public async Task What_a_dead_attempt_left_is_gone_and_a_late_choice_does_not_touch_the_recorded_pictures()
    {
        var (_, meta) = await Waiting();
        var folder = FolderOf(State());
        foreach (var rest in new[] { "note-images", $"note-images.{Guid.NewGuid():N}.tmp", "note-images-backup" })
        {
            Directory.CreateDirectory(Path.Combine(folder, rest));
            File.WriteAllBytes(Path.Combine(folder, rest, "2.png"), Png);
        }

        Send(meta, "v1", "n", Picture(1, Jpeg, "image/jpeg")).Should().Be(GatesMode.Done, _said.ToString());
        Send(meta, "v1", "late", Picture(1, Png, "image/png")).Should().Be(GatesMode.Stale);

        Directory.GetDirectories(folder).Select(Path.GetFileName).Should().BeEquivalentTo("note-images", "note-images-backup");
        Directory.GetFiles(Path.Combine(folder, "note-images")).Select(Path.GetFileName).Should().Equal("1.jpg");
        File.ReadAllBytes(Path.Combine(folder, "note-images", "1.jpg")).Should().Equal(Jpeg);
    }

    [Fact]
    public async Task Pictures_that_cannot_be_written_record_no_choice()
    {
        var (_, meta) = await Waiting();
        var folder = FolderOf(State());
        File.WriteAllText(Path.Combine(folder, "note-images"), "a file where the folder must stand");

        Send(meta, "v1", "n", Picture(1, Png, "image/png")).Should().Be(GatesMode.NotRead);

        GateFiles.ReadChoice(folder).Should().BeNull("the person can send it again");
        Directory.GetDirectories(folder).Should().BeEmpty("no screenshot stays that no choice names");
    }

    [Fact]
    public async Task A_changed_record_leads_to_no_other_file_and_a_missing_picture_is_said()
    {
        var (_, meta) = await Waiting();
        var folder = FolderOf(State());
        File.WriteAllBytes(Path.Combine(folder, "2.png"), Png);
        Directory.CreateDirectory(Path.Combine(folder, "note-images"));
        File.WriteAllBytes(Path.Combine(folder, "note-images", "1.png"), Png);
        File.WriteAllBytes(Path.Combine(folder, "note-images", "none"), Png);
        string[] names = ["1.png", "../2.png", Path.Combine(folder, "2.png"), "3.png", "1.png\n"];
        var choice = new GateChoiceRecord(1, meta.FinalSha256, "v1", "One", "n", "person", [], DateTime.UtcNow,
            [.. names.Select((name, i) => new GateStoredImage(i + 1, name, "words"))]);

        GateImages.Of(folder, choice)!.Select(image => image.Path).Should().Equal(Path.Combine(folder, "note-images", "1.png"), null, null, null, null);
    }

    [Fact]
    public async Task A_link_in_place_of_a_picture_or_of_its_folder_is_not_followed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a link needs a right there that a test run may not have");
        var (_, meta) = await Waiting();
        var folder = FolderOf(State());
        var secret = Path.Combine(_data, "secret");
        Directory.CreateDirectory(secret);
        File.WriteAllBytes(Path.Combine(secret, "1.png"), Png);
        var choice = new GateChoiceRecord(1, meta.FinalSha256, "v1", "One", "n", "person", [], DateTime.UtcNow, [new GateStoredImage(1, "1.png", string.Empty)]);

        var images = Directory.CreateDirectory(Path.Combine(folder, "note-images"));
        File.CreateSymbolicLink(Path.Combine(images.FullName, "1.png"), Path.Combine(secret, "1.png"));
        GateImages.Of(folder, choice)!.Single().Path.Should().BeNull();

        images.Delete(recursive: true);
        Directory.CreateSymbolicLink(images.FullName, secret);
        GateImages.Of(folder, choice)!.Single().Path.Should().BeNull();
    }
}
