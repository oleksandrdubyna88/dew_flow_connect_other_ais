using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server.Gates;

/// <summary>What recording a choice came to; the exit code of <c>--gate-choose</c> follows it.</summary>
public enum ChoiceOutcome
{
    /// <summary>Recorded, and the session moved (exit 0).</summary>
    Recorded,

    /// <summary>A bad request: an unknown file, an unknown variant, <c>neither</c> without a note (exit 65).</summary>
    BadRequest,

    /// <summary>Stale: not the current file of that gate, or a choice already exists (exit 75).</summary>
    Stale,

    /// <summary>The pictures of the note could not be written, so nothing was recorded (exit 74).</summary>
    NotKept,

    /// <summary>There is no such file (exit 66). Only the manual tests say it.</summary>
    NoFile,
}

/// <summary>A choice's outcome and the sentence that says it.</summary>
public sealed record ChoiceAnswer(ChoiceOutcome Outcome, string Sentence);

/// <summary>
/// Records a choice — a person's click (<c>--gate-choose</c>) or the models' agreement — in ONE step under the session's claim: it
/// writes <c>choice.json</c> create-new, then moves the session (plan section 4). The same road for both, so a model result can never
/// overwrite a person's choice.
/// </summary>
public static class GateChoices
{
    /// <summary>The word for <c>neither</c>.</summary>
    public const string Neither = "neither";

    /// <summary>How long to wait for the session's claim before answering stale-busy.</summary>
    internal static TimeSpan ClaimWait { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Records <paramref name="choice"/> for <paramref name="fileId"/> when the SHA-256 is the current file's, with the checked pictures of the note.</summary>
    public static ChoiceAnswer Record(
        string dataDir, SessionStore store, string fileId, string sha256, string choice, string note, string by,
        IReadOnlyList<string> reasons, TimeProvider clock, Func<ServerNotice, bool>? notice = null,
        IReadOnlyList<CheckedImage>? images = null)
    {
        images ??= [];
        if (GateFiles.Parse(fileId) is not var (sessionId, gate, fileNumber))
        {
            return new(ChoiceOutcome.BadRequest, $"'{fileId}' is not a gate file id");
        }

        var folder = GateFiles.FolderOf(dataDir, sessionId, gate, fileNumber);
        if (GateFiles.ReadMeta(folder) is not { } meta || meta.FinalSha256.Length == 0)
        {
            return new(ChoiceOutcome.BadRequest, $"there is no shown gate file '{fileId}' in this data folder");
        }

        var card = meta.Cards.FirstOrDefault(c => c.Id == choice);
        if (card is null && choice != Neither)
        {
            return new(ChoiceOutcome.BadRequest,
                $"'{choice}' is not a variant of '{fileId}' — choose {string.Join(", ", meta.Cards.Select(c => c.Id))} or neither");
        }

        if (choice == Neither && string.IsNullOrWhiteSpace(note) && images.All(image => image.Text.Length == 0))
        {
            return new(ChoiceOutcome.BadRequest, "'Neither' needs a note: say what the new drawings must do differently");
        }

        if (!string.Equals(sha256, meta.FinalSha256, StringComparison.OrdinalIgnoreCase))
        {
            return new(ChoiceOutcome.Stale, "This file is no longer current: its SHA-256 is not the one that was shown.");
        }

        using var claim = TakeClaim(dataDir, meta, clock);
        if (claim is null)
        {
            return new(ChoiceOutcome.Stale, "The session is busy (a round or a model pick is running); try again in a moment.");
        }

        var session = store.Load(meta.RepoPath, meta.Branch);
        if (GateFiles.ReadChoice(folder) is { } already)
        {
            return new(ChoiceOutcome.Stale, $"Already chosen: {Spoken(already)}.");
        }

        if (session is null || session.State.SessionId != sessionId)
        {
            return new(ChoiceOutcome.Stale, "This file is no longer current: its session was replaced by a new one.");
        }

        var track = session.State.TrackOf(gate);
        if (session.State.Stage != RoundMachine.StageOf(gate) || track.FileNumber != fileNumber || track.Chosen)
        {
            return new(ChoiceOutcome.Stale, "This file is no longer current: the gate has moved on.");
        }

        var (kept, problem) = Kept(folder, images);
        if (problem.Length > 0)
        {
            return new(ChoiceOutcome.NotKept, problem);
        }

        var text = card is null ? string.Empty : $"{card.Name}: {card.Summary}";
        var record = new GateChoiceRecord(fileNumber, meta.FinalSha256, choice, text, note.Trim(), by, reasons, clock.GetUtcNow().UtcDateTime, kept);
        if (!GateFiles.TryWriteChoice(folder, record))
        {
            return new(ChoiceOutcome.Stale, $"Already chosen: {Spoken(GateFiles.ReadChoice(folder))}.");
        }

        // The session moves in the same step. Should this process die here, the next load replays choice.json (GateFiles.Replayed).
        var moved = RoundMachine.Choose(session.State, gate, fileNumber, choice, text, GateImages.Words(record), by);
        store.Save(session with { State = moved });
        GateFiles.WriteMeta(folder, meta with { State = choice == Neither ? GateStates.Redraw : GateStates.Chosen, PickStarted = null });
        if (by == "models")
        {
            notice?.Invoke(GateNotices.ModelsPicked(meta, card!, clock.GetUtcNow()));
        }

        return new(ChoiceOutcome.Recorded, choice == Neither
            ? $"Recorded: neither. The agent draws file {fileNumber + 1} with the note."
            : $"Recorded: {card!.Name} ({choice}).");
    }

    /// <summary>
    /// The pictures written beside the file, before its choice. A choice that is there but cannot be read keeps its pictures: the write that follows
    /// answers that it exists. What a dead attempt left and cannot be deleted never stops a choice without pictures.
    /// </summary>
    private static (IReadOnlyList<GateStoredImage>? Images, string Problem) Kept(string folder, IReadOnlyList<CheckedImage> images)
    {
        if (File.Exists(Path.Combine(folder, "choice.json")))
        {
            return (null, string.Empty);
        }

        try
        {
            return (GateImages.Store(folder, images), string.Empty);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, images.Count == 0 ? string.Empty : $"The pictures could not be kept, so nothing was recorded: {e.Message}");
        }
    }

    /// <summary>How a recorded choice is said to a person.</summary>
    public static string Spoken(GateChoiceRecord? choice) => choice switch
    {
        null => "a choice exists",
        { Choice: Neither } => $"neither (by {choice.By})",
        _ => $"{choice.Choice} (by {choice.By})",
    };

    /// <summary>
    /// A pick that cannot finish any more — the state says <c>picking</c> and nobody holds the pick lock, which a pick takes BEFORE it
    /// writes <c>picking</c> and holds until it ends — becomes <c>waiting</c>, with one <c>gate-models-disagree</c> notice, so the
    /// person always gets the buttons (plan section 9). The check is made again under the lock, so two readers write it once.
    /// Answers the meta as it stands after the check.
    /// </summary>
    public static GateMeta Unstuck(string folder, GateMeta meta, TimeProvider clock, Func<ServerNotice, bool>? notice)
    {
        if (meta.State != GateStates.Picking || GateFiles.ReadChoice(folder) is not null)
        {
            return meta;
        }

        using var held = GateFiles.TryTakePickLock(folder);
        if (held is null)
        {
            return meta; // a live pick still holds it
        }

        if (GateFiles.ReadMeta(folder) is not { State: GateStates.Picking } still || GateFiles.ReadChoice(folder) is not null)
        {
            return GateFiles.ReadMeta(folder) ?? meta; // another reader, or the pick, got there first
        }

        meta = still;
        var waiting = meta with { State = GateStates.Waiting, PickStarted = null };
        GateFiles.WriteMeta(folder, waiting);
        notice?.Invoke(GateNotices.Disagree(waiting, "the model pick did not finish — please choose", clock.GetUtcNow()));
        notice?.Invoke(GateNotices.Waiting(waiting, clock.GetUtcNow()));
        return waiting;
    }

    /// <summary>
    /// The models did not record a choice: under the session's claim — the one a click takes — and only while no choice exists,
    /// the file waits for the person, with one <c>gate-models-disagree</c> and the waiting notice. A click that landed first wins and
    /// nothing is written; with no claim in time the meta stays <c>picking</c> with its lock about to be freed, which the next
    /// reader hands over (<see cref="Unstuck"/>).
    /// </summary>
    public static void HandToThePerson(string dataDir, string folder, GateMeta meta, string reason, TimeProvider clock, Func<ServerNotice, bool>? notice)
    {
        using var claim = TakeClaim(dataDir, meta, clock);
        if (claim is null || GateFiles.ReadChoice(folder) is not null)
        {
            return;
        }

        var waiting = meta with { State = GateStates.Waiting, PickStarted = null };
        GateFiles.WriteMeta(folder, waiting);
        notice?.Invoke(GateNotices.Disagree(waiting, reason, clock.GetUtcNow()));
        notice?.Invoke(GateNotices.Waiting(waiting, clock.GetUtcNow()));
    }

    private static SessionClaim? TakeClaim(string dataDir, GateMeta meta, TimeProvider clock)
    {
        var until = clock.GetUtcNow() + ClaimWait;
        while (true)
        {
            if (SessionClaim.TryTake(dataDir, meta.RepoPath, meta.Branch) is { } claim)
            {
                return claim;
            }

            if (clock.GetUtcNow() >= until)
            {
                return null;
            }

            Thread.Sleep(100);
        }
    }
}

/// <summary>The three gate notices (plan section 9).</summary>
public static class GateNotices
{
    private const string Source = "gates";

    /// <summary>A person must choose.</summary>
    public static ServerNotice Waiting(GateMeta meta, DateTimeOffset now) => Of(meta, now, ServerNoticeCodes.GateWaitingForYou, "outcome",
        $"The {meta.Gate} gate of {meta.Branch} waits for your choice",
        $"{meta.Title} — open it in the coai sidebar ({Label(meta.Gate)}) and choose a variant, or Neither with a note.") with
    {
        Action = "Open",
    };

    /// <summary>The models agreed and the choice is recorded.</summary>
    public static ServerNotice ModelsPicked(GateMeta meta, GateCard card, DateTimeOffset now) => Of(meta, now, ServerNoticeCodes.GateModelsPicked, "outcome",
        $"The models picked {card.Name} at the {meta.Gate} gate of {meta.Branch}",
        $"{meta.Title} — every model chose {card.Id}. The agent goes on with it.");

    /// <summary>The models did not agree, or one could not answer: the person decides.</summary>
    public static ServerNotice Disagree(GateMeta meta, string why, DateTimeOffset now) => Of(meta, now, ServerNoticeCodes.GateModelsDisagree, "outcome",
        $"The models did not agree at the {meta.Gate} gate of {meta.Branch}",
        $"{meta.Title} — {why}. The gate waits for you.");

    private static string Label(string gate) => gate == "design" ? "Design gates" : "Architecture gates";

    private static ServerNotice Of(GateMeta meta, DateTimeOffset now, string code, string kind, string title, string detail) => new()
    {
        Utc = ServerNotice.Iso(now),
        Class = kind,
        Source = Source,
        Code = code,
        Subject = meta.FileId,
        Title = title,
        Detail = ServerNotice.Shortened(detail, Redaction.DetailLimit),
        Repo = meta.RepoPath,
        Branch = meta.Branch,
        Session = meta.SessionId,
    };
}
