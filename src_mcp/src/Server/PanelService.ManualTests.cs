using System.Text.Json;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server.Gates;
using CoaiMcp.Server.ManualTests;

namespace CoaiMcp.Server;

/// <summary>The manual tests (issue #1264): <c>show_manual_tests</c>, <c>manual_test_result</c>, <c>record_manual_skip</c> and <c>close_manual_tests</c>.</summary>
public sealed partial class PanelService
{
    private readonly ManualGate _manual;

    /// <summary>Shows the due checks of one kind to the person.</summary>
    public async Task<string> ShowManualTestsAsync(
        ManualTestsPlace place, string testsPath, string testsText, string release, string replaceReason, string again, CancellationToken ct = default)
    {
        var (json, unread) = PathOrText(place.RepoPath, testsPath, testsText);
        if (unread.Length > 0)
        {
            return Error(unread);
        }

        var (released, wrong) = ReleaseOf(release);
        if (wrong.Length > 0)
        {
            return Error(wrong);
        }

        var (ask, refusal) = ManualAsk.Parse(json, released is null ? PersonCheck.Before : PersonCheck.After);
        if (ask is null)
        {
            return Error(refusal);
        }

        var asker = await GateAsker.OfAsync(_launcher, _environment, _settings.TranscriptHome, ct);
        var (answer, refused) = await _manual.ShowAsync(place.Inner, new ManualShow(ask, released, replaceReason.Trim(), again.Trim()), asker, ct);

        return answer is null ? Error(refused) : Json(answer, ServerJsonContext.Default.ShowManualTestsAnswer);
    }

    /// <summary>Where the manual tests of some work stand — a pure read that may wait for the person.</summary>
    public async Task<string> ManualTestResultAsync(ManualTestsPlace place, int maxSeconds, CancellationToken ct = default)
    {
        var (answer, refusal) = await _manual.ResultAsync(place.Inner, _gateClock.GetUtcNow() + TimeSpan.FromSeconds(Math.Clamp(maxSeconds, 0, 50)), ct);

        return answer is null ? Error(refusal) : Json(answer, ServerJsonContext.Default.ManualTestResultAnswer);
    }

    /// <summary>Records the comment in the issue of a test that the person skipped.</summary>
    public async Task<string> RecordManualSkipAsync(string record, string fileId, string test, string commentUrl)
    {
        var (noted, refusal) = await _manual.SkipAsync(record.Trim(), new SkipComment(fileId.Trim(), test.Trim(), commentUrl.Trim()));

        return noted is null ? Error(refusal) : Json(noted, ServerJsonContext.Default.ManualNoted);
    }

    /// <summary>Ends the manual tests of work that is given up.</summary>
    public async Task<string> CloseManualTestsAsync(string record, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error("say in `reason` why these tests are given up: the person reads it in the log");
        }

        var (noted, refusal) = await _manual.CloseAsync(record.Trim(), reason.Trim());

        return noted is null ? Error(refusal) : Json(noted, ServerJsonContext.Default.ManualNoted);
    }

    private static (string Json, string Refusal) PathOrText(string repoPath, string path, string text)
    {
        if ((path.Trim().Length > 0) == (text.Trim().Length > 0))
        {
            return (string.Empty, "give the file ONE way: testsPath (a file inside this repository; keep it out of your commits) or testsText");
        }

        return path.Trim().Length == 0 ? (text, string.Empty) : DocumentReader.Read(repoPath, new DocumentRequest(Path: path.Trim())) switch
        {
            DocumentOutcome.Ready ready => (ready.Text, string.Empty),
            DocumentOutcome.Refused refused => (string.Empty, refused.Sentence),
            _ => (string.Empty, "the file could not be read"),
        };
    }

    private static (ManualRelease? Release, string Refusal) ReleaseOf(string json)
    {
        const string Shape = "`release` is a JSON object {\"target\": what was released, \"version\", \"commit\"?, \"note\"?}; leave it out for the tests before the release";
        if (json.Trim().Length == 0)
        {
            return (null, string.Empty);
        }

        try
        {
            var release = JsonSerializer.Deserialize(json, ServerJsonContext.Default.ManualRelease);

            return string.IsNullOrWhiteSpace(release?.Target) || string.IsNullOrWhiteSpace(release.Version) || release.Target.Length + release.Version.Length > 200
                ? (null, Shape)
                : (release with { Target = release.Target.Trim(), Version = release.Version.Trim(), Commit = ManualAsk.Trimmed(release.Commit), Note = ManualAsk.Trimmed(release.Note) }, string.Empty);
        }
        catch (JsonException)
        {
            return (null, Shape);
        }
    }

    /// <summary>Why the checks for a person of a new tests round cannot be taken, seen from what the person was already asked; empty when they can.</summary>
    private string ManualRefusal(string repoPath, string branch, PersonChecks next)
    {
        if (_store.Load(repoPath, branch) is not { } session)
        {
            return string.Empty; // the round itself says that there is no session
        }

        _manual.Records.OfSession(session);

        return _manual.Records.Open(session.State.SessionId)?.RefusalOf(next) ?? string.Empty;
    }

    /// <summary>Whether a resolve ends the tests stage: only then its checks for a person are settled.</summary>
    private static bool EndsTheTests(SessionState from, SessionState to) => from.Stage == Stage.TestsReview && to.Stage != Stage.TestsReview;

    /// <summary>What <c>resolve</c> says more when it ended the tests stage: the record is made here, and the agent hears what the person has to check.</summary>
    private string ManualLine(SessionState before, PersistedSession settled)
    {
        if (!EndsTheTests(before, settled.State))
        {
            return string.Empty;
        }

        try
        {
            return _manual.Line(settled) is { Length: > 0 } line ? " " + line : string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The decisions are saved, and the checks with them: the next call makes the record.
            _log.Warning(e, "the manual tests of {SessionId} could not be written yet", settled.State.SessionId);
            return " The checks for the person could not be written yet: call status.";
        }
    }

    /// <summary>The answer of <c>open</c> and <c>status</c> with what the person has to check.</summary>
    private async Task<SessionAnswer> WithManualTestsAsync(SessionAnswer answer, PersistedSession session)
    {
        try
        {
            return answer with { ManualTests = await _manual.StatusAsync(session), ManualTestsElsewhere = await _manual.ElsewhereAsync(session) };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The session is what was asked for; a folder that cannot be read costs these lines only, and the next call says them.
            _log.Warning(e, "the manual tests of {SessionId} could not be read", session.State.SessionId);
            return answer;
        }
    }
}

/// <summary>Where a manual test tool points: the record by its id, or the checkout and the branch whose session has it.</summary>
public sealed record ManualTestsPlace(string RepoPath, string Branch, string Record)
{
    internal ManualPlace Inner => new(RepoPath, Branch.Trim(), Record.Trim());
}
