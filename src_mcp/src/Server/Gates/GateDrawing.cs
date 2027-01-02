using System.Text.RegularExpressions;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server.Gates;

/// <summary>
/// The page of a gate file as THIS binary draws it (issue #1305). <c>gate.html</c> is built by the process of the session that shows the file, and that process lives on after an update: without this,
/// a page that waits keeps the look of the old version.
/// </summary>
/// <remarks>
/// <para><b>It reads and never writes.</b> The folder belongs to the process that waits. A new <c>gate.html</c> needs new hashes in <c>meta.json</c>: two files that cannot be replaced at once, beside a list that was read
/// before. And while the models pick, that process writes its own <c>meta.json</c> back.</para>
/// <para>Everything that is not a file waiting for a choice, with the very content that was shown, is given as it is stored.</para>
/// </remarks>
internal static partial class GateDrawing
{
    /// <summary>What a page says around the variants. One source for the page that is shown first and for the one drawn later: they say the same.</summary>
    /// <param name="sayNotHeard">Whether consultations are asked for, so that the page names the ones nobody answered.</param>
    public static GatePageInfo InfoOf(PersistedSession session, GateKind gate, string language, bool sayNotHeard) => new(
        Path.GetFileName(session.State.RepoPath.TrimEnd('/', '\\')), session.State.Branch,
        session.State.Declarations?.ReasonFor(gate) ?? string.Empty,
        [.. Reviewed(session, language), .. NotHeard(session, gate, sayNotHeard)])
    { Language = language };

    /// <summary>The page to show now, with the hashes of its own two scripts.</summary>
    /// <exception cref="IOException">Not even the stored page can be read; so is <see cref="UnauthorizedAccessException"/>.</exception>
    public static GatePageResult Of(PanelSettings settings, ShownGateFile file)
    {
        var stored = new GatePageResult(SharedRead.Text(Path.Combine(file.Folder, GateFiles.Page)), file.Meta.PageScriptHash, file.Meta.FrameScriptHash);

        return Waits(file) ? Drawn(settings, file, stored.Html) ?? stored : stored;
    }

    private static bool Waits(ShownGateFile file) =>
        file.Meta.State is GateStates.Waiting or GateStates.Picking && !GateFiles.HasChoice(file.Folder);

    private static GatePageResult? Drawn(PanelSettings settings, ShownGateFile file, string stored)
    {
        try
        {
            return ContentOf(file) is { } content && WordsAround(settings, file, stored) is { } info ? GatePage.Build(content, info, GateKit.Embedded) : null;
        }
        catch (Exception)
        {
            return null; // whatever an older version wrote that this one trips over: the stored page is a whole page, and an older look is better than none
        }
    }

    /// <summary>The variants, when the stored text is the one that was shown and this version can draw it.</summary>
    private static GateVariantsFile? ContentOf(ShownGateFile file)
    {
        var json = SharedRead.Text(Path.Combine(file.Folder, GateFiles.Final));

        return GateFiles.Sha256(json) == file.Meta.FinalSha256 ? GateVariantsReader.ReadShown(json, file.Gate).File : null;
    }

    /// <summary>The words around the variants, in the language of the stored page: the texts of the file are in it, and the setting may be another one since.</summary>
    private static GatePageInfo? WordsAround(PanelSettings settings, ShownGateFile file, string stored) =>
        LanguageOf().Match(stored).Groups["language"].Value is var language && GateLanguages.Known(language) && SessionAt(settings.DataDir, file) is { } session
            ? InfoOf(session, file.Gate, GateLanguages.Of(language), settings.OwesConsultations)
            : null;

    /// <summary>The session while it stands at this very file: later its last round is about something else. Read without the turn and without a conversion, which write.</summary>
    private static PersistedSession? SessionAt(string dataDir, ShownGateFile file)
    {
        var store = new SessionStore(dataDir);

        return store.LoadFile(store.FileFor(file.Meta.RepoPath, file.Meta.Branch)) is { } session && StandsAt(session.State, file) ? session : null;
    }

    private static bool StandsAt(SessionState state, ShownGateFile file) =>
        state.SessionId == file.Meta.SessionId && state.Stage == RoundMachine.StageOf(file.Gate)
        && state.TrackOf(file.Gate) is { Chosen: false } track && track.FileNumber == file.Meta.FileNumber;

    /// <summary>The result of the last round of this gate.</summary>
    private static IReadOnlyList<string> Reviewed(PersistedSession session, string language) => session.Rounds.Count == 0
        ? []
        : [GateLabels.In(language).Reviewed(session.Rounds[^1].Verdict, session.Rounds[^1].GatingCount), session.Rounds[^1].Reviewers];

    /// <summary>The consultants nobody heard about this file.</summary>
    private static IReadOnlyList<string> NotHeard(PersistedSession session, GateKind gate, bool say) =>
        say && ConsultDuties.NotHeard(session.State, session.Duties, ConsultSteps.OfGate(gate)) is { Length: > 0 } said ? [said] : [];

    /// <summary>The first tag of the document: a frame inside it has a <c>lang</c> of its own.</summary>
    [GeneratedRegex(@"\A<!DOCTYPE html>\s*<html lang=""(?<language>[a-z]{2})""")]
    private static partial Regex LanguageOf();
}
