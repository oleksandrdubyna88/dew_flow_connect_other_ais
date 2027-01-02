using CoaiMcp.Core.ManualTests;

namespace CoaiMcp.Server.ManualTests;

/// <summary>Puts a round together: the tests from the record, the rest from the agent's file (issue #1264). Nothing in it depends on the clock, so the same call again makes the same text.</summary>
internal static class ManualPageText
{
    public static ManualTestsFile Build(ManualHistory history, ManualShow show, int number)
    {
        var (record, ask) = (history.Record, show.Ask);
        var asked = ask.Tests!.ToDictionary(one => one.Id!, StringComparer.Ordinal);
        var build = ask.Build!;

        return new ManualTestsFile(
            ManualFiles.FileIdOf(record.Id, number), show.Kind, number, ask.Language!.Trim().ToLowerInvariant(), record.RepoPath, record.Branch, ask.Title!.Trim(), ask.Problem!.Trim(),
            ManualAsk.Trimmed(ask.Issue), ManualAsk.Trimmed(ask.NoIssue), new ManualBuild(build.Where!.Trim(), build.Verify!.Trim(), ManualAsk.Trimmed(build.Prepare)),
            show.Release is null ? record.Commit : show.Release.Commit ?? string.Empty, show.Release,
            [.. record.Checks.Where(check => asked.ContainsKey(check.Id)).Select(check => TestOf(history, check, asked[check.Id]))],
            [.. record.Checks.Where(check => !asked.ContainsKey(check.Id) && check.When == show.Kind).Select(check => DoneOf(history, check))],
            show.Kind == PersonCheck.Before ? [.. record.Checks.Where(check => check.When == PersonCheck.After).Select(check => check.Title)] : [],
            ManualAsk.Trimmed(record.OverLimit));
    }

    private static ManualTest TestOf(ManualHistory history, PersonCheck check, ManualAskTest asked) => new(
        check, ManualAsk.Trimmed(asked.Changed), ManualAsk.Trimmed(asked.Again), history.Earlier(check.Id), history.Record.Remarks.FirstOrDefault(remark => remark.Id == check.Id));

    private static ManualDone DoneOf(ManualHistory history, PersonCheck check) =>
        new(check.Id, check.Title, history.AnswerTo(check), history.LastTo(check)?.Round.File.Commit ?? string.Empty);
}
