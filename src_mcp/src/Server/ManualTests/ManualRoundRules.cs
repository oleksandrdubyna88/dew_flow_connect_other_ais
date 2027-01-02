using CoaiMcp.Core.ManualTests;

namespace CoaiMcp.Server.ManualTests;

/// <summary>What <c>show_manual_tests</c> was asked beside its file.</summary>
internal sealed record ManualShow(ManualAsk Ask, ManualRelease? Release, string ReplaceReason, string Again)
{
    /// <summary>A round with a release comes after it.</summary>
    public string Kind => Release is null ? PersonCheck.Before : PersonCheck.After;
}

/// <summary>Which tests a round may ask (issue #1264). Pure: the checkout is looked at by the caller.</summary>
internal static class ManualRoundRules
{
    /// <summary>Why this round cannot be shown, or an empty sentence.</summary>
    public static string Refusal(ManualHistory history, ManualShow show) =>
        WrongRecord(history, show) is { Length: > 0 } record ? record
        : WrongTests(history, show) is { Length: > 0 } tests ? tests
        : show.Release is { } release ? WrongRelease(history, show, release)
        : WrongCommit(history, show);

    private static string WrongRecord(ManualHistory history, ManualShow show)
    {
        if (history.Record.Closed is { } closed)
        {
            return $"these manual tests were closed: {closed}";
        }

        var due = history.Due(PersonCheck.Before);

        return show.Release is null ? string.Empty
            : due.Count > 0 ? $"{Named(due)} must be answered before the release, so no round after it can be shown. Show a round without `release` first."
            : history.WaitingRound(PersonCheck.Before) is { } waiting ? $"round {waiting.Meta.Round} before the release still waits for the person: read its answer first."
            : string.Empty;
    }

    private static string WrongTests(ManualHistory history, ManualShow show)
    {
        var due = history.Due(show.Kind);
        if (due.FirstOrDefault(check => history.AnswerTo(check) == ManualAnswers.Automate) is { } yours)
        {
            return $"the person says that you can check \"{yours.Id}\" yourself: do it, leave it out of the person's checks (put it there with \"by\": \"claude\"), and call review_tests again.";
        }

        var asked = show.Ask.Tests!;
        if (history.HandedBack.FirstOrDefault(check => asked.Any(one => one.Id == check.Id)) is { } back)
        {
            return $"the person gave \"{back.Id}\" back: check it yourself on the released version, and do not ask them again.";
        }

        var again = asked.Where(one => ManualAsk.Trimmed(one.Again) is not null && due.All(check => check.Id != one.Id)).ToList();
        if (due.Count == 0 && again.Count == 0)
        {
            return $"no check {show.Kind} the release is due: there is nothing to show. A passed test is asked once more only with `again`, the reason.";
        }

        return Mismatch(history, show, due, again);
    }

    private static string Mismatch(ManualHistory history, ManualShow show, IReadOnlyList<PersonCheck> due, List<ManualAskTest> again)
    {
        var ids = show.Ask.Tests!.Select(one => one.Id!).ToList();
        if (again.FirstOrDefault(one => history.Record.Checks.All(check => check.Id != one.Id || check.When != show.Kind)) is { } foreign)
        {
            return $"\"{foreign.Id}\" is no check {show.Kind} the release of these manual tests.";
        }

        var wanted = due.Select(check => check.Id).Concat(again.Select(one => one.Id!)).ToList();
        if (!wanted.ToHashSet(StringComparer.Ordinal).SetEquals(ids))
        {
            return $"`tests` must hold every check {show.Kind} the release that is due, no more and no fewer: {string.Join(", ", due.Select(check => check.Id))}. Sent: {string.Join(", ", ids)}.";
        }

        var silent = show.Ask.Tests!.FirstOrDefault(one => ManualAsk.Trimmed(one.Changed) is null && history.Earlier(one.Id!) is { Answer: ManualAnswers.Failed });

        return silent is null ? string.Empty : $"\"{silent.Id}\" failed the last time: say in `changed` what was changed since.";
    }

    /// <summary>A failed test is not asked again on the same commit: nothing was changed for it.</summary>
    private static string WrongCommit(ManualHistory history, ManualShow show)
    {
        var last = history.Rounds.LastOrDefault(round => round.File.Kind == PersonCheck.Before && round.Result is not null);
        if (last is null || last.File.Commit != history.Record.Commit)
        {
            return string.Empty;
        }

        var failed = history.Due(PersonCheck.Before)
            .Where(check => history.LastTo(check) is { Answer.Answer: ManualAnswers.Failed } said && said.Round.File.Commit == history.Record.Commit).ToList();

        return failed.Count > 0
            ? $"{Named(failed)} failed on the commit that would be shown again. Fix it, then review_code (again: true), resolve, review_tests, resolve, and show the next round."
            : WrongAgain(history, show) is { Length: > 0 } again ? again : OnlyTheBuild(last, show);
    }

    private static string WrongAgain(ManualHistory history, ManualShow show)
    {
        var due = history.Due(PersonCheck.Before);
        var passed = show.Ask.Tests!.FirstOrDefault(one => due.All(check => check.Id != one.Id));

        return passed is null ? string.Empty : $"\"{passed.Id}\" passed on this very commit, and nothing was changed since: leave it out.";
    }

    /// <summary>What is said about the work stays as it was, the issue among it: the reason of a skip is written there.</summary>
    private static string OnlyTheBuild(ManualRound last, ManualShow show)
    {
        var couldNotRun = last.Result!.Answers.Any(answer => answer.Answer == ManualAnswers.CannotRun);
        var (file, ask) = (last.File, show.Ask);
        var same = (file.Title, file.Problem, file.Issue, file.NoIssue)
            == (ask.Title!.Trim(), ask.Problem!.Trim(), ManualAsk.Trimmed(ask.Issue), ManualAsk.Trimmed(ask.NoIssue));

        return couldNotRun && !same
            ? "the person could not run the build of this same commit: only `build` may differ in the next round, and `title`, `problem` or the issue does."
            : string.Empty;
    }

    private static string WrongRelease(ManualHistory history, ManualShow show, ManualRelease release)
    {
        var last = history.Rounds.LastOrDefault(round => round.Result is not null && release.Same(round.File.Release));
        if (last is null)
        {
            return string.Empty;
        }

        // With a failure the release needs a fix, whatever else was said. One that only could not be run, or went back to the agent, left the other tests to ask.
        var said = last.Result!.Answers.Select(answer => answer.Answer).ToHashSet(StringComparer.Ordinal);

        return said.Contains(ManualAnswers.Failed) || !said.Overlaps([ManualAnswers.CannotRun, ManualAnswers.Automate])
            ? $"{release.Target} {release.Version} was already tested. The next round needs the next release."
            : show.Again.Length == 0 ? $"{release.Target} {release.Version} was already asked and not tested to the end: say in `again` what is different now." : string.Empty;
    }

    private static string Named(IReadOnlyList<PersonCheck> checks) => string.Join(", ", checks.Select(check => $"\"{check.Id}\""));
}
