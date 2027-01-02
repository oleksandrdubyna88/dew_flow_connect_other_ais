using CoaiMcp.Core.ManualTests;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.Gates;

namespace CoaiMcp.Server.ManualTests;

/// <summary>Where a call of a manual test tool points: a record by its id, or the record of the session of a checkout and a branch.</summary>
internal sealed record ManualPlace(string RepoPath, string Branch, string Record);

/// <summary>
/// The gate of the manual tests (issue #1264): shows a round, reads what it came to, and records a comment or a closing. It calls no model and no network, and it changes no
/// session: coai has no hook in git, so "wait for the person" is a word to the agent and never a lock.
/// </summary>
internal sealed partial class ManualGate(
    string dataDir, SessionStore store, IProcessLauncher launcher, TimeProvider clock, Func<Core.Notices.ServerNotice, bool> notice,
    Action<string> project)
{
    private const string Busy = "the manual tests of this data folder are being written by another call; try again in a moment";
    private static readonly TimeSpan Git = TimeSpan.FromSeconds(20);
    private readonly ManualRecords _records = new(dataDir, clock);

    public ManualRecords Records => _records;

    /// <summary>The record a call means, or the sentence that says why there is none.</summary>
    /// <param name="make">Whether the record of a settled tests round is made when a server died before it did; not by a call that only reads.</param>
    public (ManualHistory? History, string Refusal) Find(ManualPlace place, bool make = true)
    {
        if (place.Record.Length + place.Branch.Length == 0)
        {
            return (null, "say which manual tests you mean: `branch`, or `record` with the id that status gives");
        }

        if (place.Record.Length > 0)
        {
            return ManualFiles.Read(dataDir, place.Record) is not { } named ? (null, $"there are no manual tests '{place.Record}' in this data folder")
                : ManualRecords.IsOf(named.Record, place.RepoPath) ? (named, string.Empty)
                : (null, $"the manual tests '{place.Record}' belong to another repository than '{place.RepoPath}'");
        }

        if (store.Load(place.RepoPath, place.Branch) is { } session)
        {
            if (!make && _records.IsBehind(session))
            {
                return (null, "the checks of the last tests round are not in the record yet, because the server ended too early: call status, which writes them, and then this again");
            }

            if (_records.OfSession(session) is { } own)
            {
                return (own, string.Empty);
            }
        }

        // Found by the name of the branch alone it may be other work, so the ids are named and the caller chooses.
        var others = _records.InRepository(place.RepoPath).Where(one => one.Record.Branch == place.Branch).Select(one => one.Record.Id).ToList();

        return (null, others.Count > 0
            ? $"this checkout has no session with manual tests for '{place.Branch}'. Other work on a branch of this name has: {string.Join(", ", others)}. Pass the one you mean as `record`."
            : "no check for a person is known for this repo+branch: they come from `acceptance` of review_tests, and that round must be resolved. Without one nothing is asked of the person.");
    }

    /// <summary>Shows a round, or answers the one that waits when the same is sent again.</summary>
    /// <param name="owes">Why a NEW round may not be shown yet: the consultation that comes before it (issue #1266). Asked when all else is right and nothing is written.</param>
    public async Task<(ShowManualTestsAnswer? Answer, string Refusal)> ShowAsync(ManualPlace place, ManualShow show, GateAsker asker, Func<ManualHistory, string> owes, CancellationToken ct)
    {
        var (found, missing) = Find(place);
        if (found is null)
        {
            return (null, missing);
        }

        var outside = await OutsideAsync(place.RepoPath, found.Record, show, ct);
        if (outside.Length > 0)
        {
            return (null, outside);
        }

        var (answer, refusal) = ShownUnderTheLock(found.Record, show, asker, owes);
        if (answer is not null)
        {
            project(answer.Record);
        }

        return (answer, refusal);
    }

    private (ShowManualTestsAnswer? Answer, string Refusal) ShownUnderTheLock(ManualRecord found, ManualShow show, GateAsker asker, Func<ManualHistory, string> owes)
    {
        using var held = ManualFiles.Lock(dataDir);
        if (held is null || ManualFiles.Read(dataDir, found.Id) is not { } history)
        {
            return (null, Busy);
        }

        return history.Record.Commit == found.Commit ? Shown(history, show, asker, owes) : (null, "a tests round was settled meanwhile; call again");
    }

    /// <summary>What git has to say: the checkout before a release, the released commit after it.</summary>
    private async Task<string> OutsideAsync(string repoPath, ManualRecord record, ManualShow show, CancellationToken ct)
    {
        if (show.Release is null)
        {
            return await WrongCheckoutAsync(repoPath, record, ct);
        }

        return show.Release.Commit is { Length: > 0 } commit && (await GitAsync(repoPath, ["rev-parse", "--verify", "-q", "--end-of-options", $"{commit}^{{commit}}"], ct)) is null
            ? $"this repository has no commit '{commit}': leave release.commit out, or fetch it first."
            : string.Empty;
    }

    /// <summary>Why this checkout is not the one that was reviewed, or an empty sentence.</summary>
    private async Task<string> WrongCheckoutAsync(string repoPath, ManualRecord record, CancellationToken ct)
    {
        var branch = await GitAsync(repoPath, ["symbolic-ref", "--short", "-q", "HEAD"], ct);
        if (branch is null || branch != record.Branch)
        {
            return $"'{repoPath}' stands on '{branch}', and these tests are of '{record.Branch}': give the checkout of that branch.";
        }

        var head = await GitAsync(repoPath, ["rev-parse", "HEAD"], ct);
        if (head != record.Commit)
        {
            return $"the branch is at {Short(head ?? "an unknown commit")}, and the last resolved tests round read {Short(record.Commit)}. What was not reviewed is not shown to the person: call review_code "
                + "(again: true), resolve, review_tests, resolve, and then show the tests.";
        }

        return await GitAsync(repoPath, ["status", "--porcelain", "--untracked-files=no"], ct) switch
        {
            null => $"git could not say whether '{repoPath}' has uncommitted changes; try again",
            "" => string.Empty,
            _ => "this checkout has uncommitted changes in tracked files, so the build would not be the commit that was reviewed: commit them and have them reviewed, or take them away.",
        };
    }

    private static string Short(string sha) => sha.Length > 9 ? sha[..9] : sha;

    /// <summary>What git said, or null when it did not end well: that is never the same as an empty answer.</summary>
    private async Task<string?> GitAsync(string repoPath, IReadOnlyList<string> args, CancellationToken ct)
    {
        var said = await launcher.RunAsync(new ProcessRequest("git", args, repoPath) { Timeout = Git }, ct);

        return said is { ExitCode: 0, TimedOut: false } ? said.StdOut.Trim() : null;
    }

    private (ShowManualTestsAnswer? Answer, string Refusal) Shown(ManualHistory history, ManualShow show, GateAsker asker, Func<ManualHistory, string> owes)
    {
        var waiting = history.WaitingRound(show.Kind);
        if (waiting is not null && IsAgain(history, waiting, show))
        {
            return (AnswerOf(waiting.Meta), string.Empty); // the answer got lost: the same round again
        }

        if (waiting is not null && show.ReplaceReason.Length == 0)
        {
            return (null, $"round {waiting.Meta.Round} already waits for the person and may be half filled in. Another one takes its place only with `replaceReason`, which the log keeps.");
        }

        if (ManualRoundRules.Refusal(history, show) is { Length: > 0 } refusal)
        {
            return (null, refusal);
        }

        return owes(history) is { Length: > 0 } owed ? (null, owed) : (AnswerOf(Written(history, show, asker, waiting)), string.Empty);
    }

    /// <summary>Whether this is the call that made the waiting round, sent once more. With a reason to replace, only the very text that was shown for that reason is.</summary>
    private static bool IsAgain(ManualHistory history, ManualRound waiting, ManualShow show) => show.ReplaceReason.Length == 0
        ? IsOfRelease(waiting, show) || SameText(history, waiting, show)
        : waiting.Meta.ReplaceReason == show.ReplaceReason && SameText(history, waiting, show);

    private static bool IsOfRelease(ManualRound waiting, ManualShow show) => show.Release is { } release && release.Same(waiting.File.Release);

    private static bool SameText(ManualHistory history, ManualRound waiting, ManualShow show) =>
        ManualFiles.TextOf(ManualPageText.Build(history, show, waiting.Meta.Round)) == ManualFiles.TextOf(waiting.File);

    private ManualMeta Written(ManualHistory history, ManualShow show, GateAsker asker, ManualRound? waiting)
    {
        var number = history.NextRound;
        var file = ManualPageText.Build(history, show, number);
        var text = ManualFiles.TextOf(file);
        var meta = new ManualMeta(
            file.FileId, history.Record.Id, number, show.Kind, GateFiles.Sha256(text), clock.GetUtcNow().UtcDateTime, waiting?.Meta.FileId,
            waiting is null ? null : show.ReplaceReason, ManualAsk.Trimmed(show.Again), asker.Terminal, asker.Caller);
        ManualFiles.WriteRound(dataDir, meta, text);
        notice(ManualNotices.Waiting(file, history.Record, clock.GetUtcNow()));

        return meta;
    }

    private static ShowManualTestsAnswer AnswerOf(ManualMeta meta) => new(
        meta.FileId, meta.Record, meta.Round, meta.Kind, ManualStates.Waiting,
        "The tests wait in the coai sidebar, under Manual tests. Call manual_test_result (it waits up to 50 s), or end your turn and tell the person that they wait there. "
            + "Do not repeat the tests in the chat.");

    /// <summary>Records the comment of a skip, once.</summary>
    public async Task<(ManualNoted? Noted, string Refusal)> SkipAsync(string record, SkipComment comment)
    {
        using (var held = ManualFiles.Lock(dataDir))
        {
            if (held is null || ManualFiles.Read(dataDir, record) is not { } history)
            {
                return (null, held is null ? Busy : $"there are no manual tests '{record}' in this data folder");
            }

            if (WrongSkip(history, comment) is { Length: > 0 } wrong)
            {
                return (null, wrong);
            }

            ManualFiles.Write(dataDir, history.Record with
            {
                Skips = [.. history.Record.Skips.Where(one => (one.FileId, one.Test) != (comment.FileId, comment.Test)), comment],
            });
        }

        return (await NotedAsync(record, "Recorded: this skip stands in the issue."), string.Empty);
    }

    private static string WrongSkip(ManualHistory history, SkipComment comment)
    {
        var round = history.Rounds.FirstOrDefault(one => one.Meta.FileId == comment.FileId);
        if (round?.Result?.Answers.Any(answer => answer.Id == comment.Test && answer.Answer == ManualAnswers.Skipped) is not true)
        {
            return $"the person did not skip \"{comment.Test}\" in '{comment.FileId}'";
        }

        return round.File.Issue is { } issue && IsCommentOf(issue, comment.Url)
            ? string.Empty
            : $"'{comment.Url}' is not the address of a comment in {round.File.Issue ?? "an issue: this round has none"}";
    }

    private static bool IsCommentOf(string issue, string url) =>
        url.StartsWith(issue + "#issuecomment-", StringComparison.Ordinal) && url[(issue.Length + "#issuecomment-".Length)..] is { Length: > 0 } number && number.All(char.IsAsciiDigit);

    /// <summary>Ends manual tests of work that is given up. They never count as passed.</summary>
    public async Task<(ManualNoted? Noted, string Refusal)> CloseAsync(string record, string reason)
    {
        using (var held = ManualFiles.Lock(dataDir))
        {
            if (held is null || ManualFiles.Read(dataDir, record) is not { } history)
            {
                return (null, held is null ? Busy : $"there are no manual tests '{record}' in this data folder");
            }

            if (history.Record.Closed is null)
            {
                ManualFiles.Write(dataDir, history.Record with { Closed = reason, ClosedAt = clock.GetUtcNow().UtcDateTime });
            }
        }

        return (await NotedAsync(record, "Closed by the agent, not tested."), string.Empty);
    }

    private async Task<ManualNoted> NotedAsync(string record, string said)
    {
        var states = await StatesAsync(ManualFiles.Read(dataDir, record)!);
        project(record);

        return new(record, said, states.Before, states.After);
    }
}
