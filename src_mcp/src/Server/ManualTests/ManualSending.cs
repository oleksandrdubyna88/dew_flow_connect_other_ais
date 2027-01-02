using System.Globalization;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Server.Gates;

namespace CoaiMcp.Server.ManualTests;

/// <summary>One answer as the page sends it.</summary>
public sealed record ManualSentAnswer(string? Id, string? Answer, string? Words = null, IReadOnlyList<GateNoteImage>? Images = null);

/// <summary>What <c>--manual-tests-answer</c> reads from stdin.</summary>
public sealed record ManualSent(IReadOnlyList<ManualSentAnswer>? Answers);

/// <summary>
/// Records what a person sent for a round (issue #1264): once, whole, and for exactly the file that was shown. The pictures are written first and the result takes its name last, so
/// a process that dies in between leaves a round that still waits.
/// </summary>
internal static class ManualSending
{
    /// <summary>The most pictures of one round; each answer takes as many as a note of a gate.</summary>
    private const int MostPictures = 25;

    private const int MostWords = 4000;

    /// <param name="sent">The bytes the answers were read from: the same bytes again are the same answer.</param>
    public static ChoiceAnswer Record(string dataDir, string fileId, string sha256, ManualSent answers, byte[] sent, TimeProvider clock)
    {
        if (ManualFiles.Parse(fileId) is not var (record, number))
        {
            return new(ChoiceOutcome.BadRequest, $"'{fileId}' is not a file of manual tests");
        }

        using var held = ManualFiles.Lock(dataDir);
        if (held is null)
        {
            return new(ChoiceOutcome.NotKept, "The manual tests are being written by another call; try again in a moment.");
        }

        ManualHistory? found;
        try
        {
            found = ManualFiles.Read(dataDir, record);
        }
        catch (IOException e)
        {
            return new(ChoiceOutcome.NotKept, $"Nothing was recorded: {e.Message}");
        }

        if (found is not { } history || history.Rounds.FirstOrDefault(one => one.Meta.Round == number) is not { } round)
        {
            return new(ChoiceOutcome.NoFile, $"There are no manual tests '{fileId}' in this data folder.");
        }

        var digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(sent));

        return Stale(history, round, sha256, digest) ?? Kept(ManualFiles.FolderOf(dataDir, record, number), round, answers, digest, clock);
    }

    /// <summary>Why this round takes no answer any more; the same answer a second time is the success that got lost.</summary>
    private static ChoiceAnswer? Stale(ManualHistory history, ManualRound round, string sha256, string digest)
    {
        if (!string.Equals(sha256, round.Meta.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            return new(ChoiceOutcome.Stale, "These tests are no longer the ones that were shown: open them again.");
        }

        if (round.Result is { } result)
        {
            return result.SentSha256 == digest ? new(ChoiceOutcome.Recorded, Recorded) : new(ChoiceOutcome.Stale, "This round was already answered.");
        }

        return history.ReplacedBy(round) is { } newer ? new(ChoiceOutcome.Stale, $"Round {newer.Meta.Round} took the place of this one.")
            : history.Record.Closed is not null ? new(ChoiceOutcome.Stale, "The agent closed these tests.")
            : null;
    }

    private const string Recorded = "Recorded. The agent reads it.";

    private static ChoiceAnswer Kept(string folder, ManualRound round, ManualSent sent, string digest, TimeProvider clock)
    {
        var (answers, images, problem) = Checked(round, sent.Answers ?? []);
        if (problem.Length > 0)
        {
            return new(ChoiceOutcome.BadRequest, $"Nothing was recorded: {problem}.");
        }

        try
        {
            GateImages.Store(folder, images);
            var result = new ManualResult(round.Meta.FileId, round.Meta.Sha256, digest, clock.GetUtcNow().UtcDateTime, answers);

            return ManualFiles.TryPublish(folder, result) ? new(ChoiceOutcome.Recorded, Recorded) : new(ChoiceOutcome.Stale, "This round was already answered.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(ChoiceOutcome.NotKept, $"The answers could not be written, so nothing was recorded: {e.Message}");
        }
    }

    private static (IReadOnlyList<ManualAnswer> Answers, IReadOnlyList<CheckedImage> Images, string Problem) Checked(ManualRound round, IReadOnlyList<ManualSentAnswer> sent)
    {
        var answers = new List<ManualAnswer>();
        foreach (var test in round.File.Tests)
        {
            var one = sent.Where(answer => answer?.Id == test.Check.Id).ToList();
            if (one.Count > 1)
            {
                return ([], [], $"\"{test.Check.Title}\" was answered twice");
            }

            var (answer, problem) = one.Count == 0 ? (new ManualAnswer(test.Check.Id, ManualAnswers.Open, string.Empty, []), string.Empty) : CheckedOne(test, one[0]);
            if (problem.Length > 0)
            {
                return ([], [], problem);
            }

            answers.Add(answer!);
        }

        if (!answers.Any(one => ManualAnswers.EndsTheRound(one.Answer)) && answers.Any(one => one.Answer == ManualAnswers.Open))
        {
            return ([], [], "a test has no answer. A round with open tests is sent only when one failed, could not be run, or goes back to the agent");
        }

        return Pictures(answers, sent);
    }

    /// <summary>The words under a picture say it as well, but not for a skip: its reason goes into the issue, and no picture does.</summary>
    private static bool NeedsWords(string answer, IReadOnlyList<GateNoteImage> images) =>
        answer == ManualAnswers.Skipped || (ManualAnswers.EndsTheRound(answer) && images.All(one => string.IsNullOrWhiteSpace(one?.Text)));

    private static (ManualAnswer? Answer, string Problem) CheckedOne(ManualTest test, ManualSentAnswer sent)
    {
        var (answer, words) = (sent.Answer ?? string.Empty, (sent.Words ?? string.Empty).Trim());
        var problem = !ManualAnswers.All.Contains(answer) && answer != ManualAnswers.Open ? $"'{answer}' is not an answer"
            : words.Length > MostWords ? $"the words to \"{test.Check.Title}\" are over {MostWords.ToString(CultureInfo.InvariantCulture)} characters"
            : words.Length == 0 && NeedsWords(answer, sent.Images ?? []) ? $"\"{test.Check.Title}\" needs words"
            : (sent.Images ?? []).Count > GateImages.MostImages ? $"\"{test.Check.Title}\" has more than {GateImages.MostImages} pictures"
            : string.Empty;

        return problem.Length > 0 ? (null, problem) : (new ManualAnswer(test.Check.Id, answer, words, []), string.Empty);
    }

    /// <summary>The pictures of all answers checked together, because they share one folder and one limit, and each answer with the names of its own.</summary>
    private static (IReadOnlyList<ManualAnswer> Answers, IReadOnlyList<CheckedImage> Images, string Problem) Pictures(List<ManualAnswer> answers, IReadOnlyList<ManualSentAnswer> sent)
    {
        var mine = answers.ToDictionary(one => one.Id, one => sent.FirstOrDefault(other => other?.Id == one.Id)?.Images ?? [], StringComparer.Ordinal);
        var (images, problem) = GateImages.Check([.. mine.Values.SelectMany(of => of)], MostPictures);

        return problem.Length > 0
            ? ([], [], problem)
            : ([.. answers.Select(one => one with { Images = [.. mine[one.Id].Select(image => NameOf(images.First(kept => kept.N == image.N)))] })], images, string.Empty);
    }

    private static ManualPicture NameOf(CheckedImage image) => new(image.N, GateImages.NameOf(image), image.Text);
}
