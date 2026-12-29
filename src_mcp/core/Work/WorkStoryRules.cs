using CoaiMcp.Core.Notices;

namespace CoaiMcp.Core.Work;

/// <summary>
/// The rules of one story (the last level of the plan, issue #1161): a <c>dod</c> with items and unique ids, and no <c>security: false</c> on a story of kind <c>security</c>. Also what the answer
/// carries beside the errors: the <c>important</c> stories with their reason (<see cref="ImportantRule"/>), and the notes — a feature <c>workMethod</c> that differs from the device's, a story
/// text that holds a word of <c>shared/credential-words.json</c> while the story is not <c>security: true</c>, and a story read from old task folders. Notes never fail a plan.
/// </summary>
internal static class WorkStoryRules
{
    internal static void Check(WorkFeature feature, List<WorkError> errors, List<WorkImportant> important)
    {
        foreach (var story in feature.AllStories.Where(story => story.Loaded))
        {
            Dod(story, errors);
            if (story.Kind == "security" && story.Security == SecurityFlag.False)
            {
                errors.Add(new WorkError(WorkErrorCodes.SecurityContradiction, story.Path, story.Node, "the story is kind: security but says security: false; remove the flag or the kind"));
            }

            if (ImportantRule.Reason(story.Kind, story.Complexity, story.Security == SecurityFlag.True) is { Length: > 0 } reason)
            {
                important.Add(new WorkImportant(story.Node, reason));
            }
        }
    }

    private static void Dod(WorkStory story, List<WorkError> errors)
    {
        if (story.Dod.Count == 0)
        {
            errors.Add(new WorkError(WorkErrorCodes.EmptyDod, story.Path, story.Node, "a story needs at least one dod item: how anybody knows it is done"));
        }

        foreach (var id in story.Dod.GroupBy(item => item.Id, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key))
        {
            errors.Add(new WorkError(WorkErrorCodes.DuplicateDodId, story.Path, story.Node, $"the dod id '{id}' is used by more than one item"));
        }
    }

    /// <summary>The notes of a plan, in a fixed order.</summary>
    internal static IReadOnlyList<string> Notes(WorkFeature feature, WorkLimits limits)
    {
        var notes = new List<string>();
        var device = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["maxEpicsPerEpoch"] = limits.MaxEpicsPerEpoch,
            ["maxStoriesPerEpic"] = limits.MaxStoriesPerEpic,
            ["mvpEpics.min"] = limits.MvpMin,
            ["mvpEpics.max"] = limits.MvpMax,
        };
        foreach (var (key, value) in feature.MethodNumbers.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (device.TryGetValue(key, out var limit) && limit != value)
            {
                notes.Add($"feature.yaml workMethod.{key} is {value}; this device's limit is {limit} and it is the one checked");
            }
        }

        foreach (var story in feature.AllStories)
        {
            notes.AddRange(StoryNotes(story));
        }

        return notes;
    }

    private static IEnumerable<string> StoryNotes(WorkStory story)
    {
        if (story.LegacyTaskPaths.Count > 0)
        {
            yield return $"{story.Node}: read from {story.LegacyTaskPaths.Count} old task folders (tasks/); a story is the last level now — move the work keys into story.yaml";
        }

        if (story.TaskFoldersIgnored)
        {
            yield return $"{story.Node}: the story has work keys of its own, so its old tasks/ folders are not read";
        }

        if (story.Loaded && story.Security != SecurityFlag.True && CredentialWordIn(story) is { Length: > 0 } word)
        {
            yield return $"{story.Node}: the text holds the credential word '{word}' but the story has no security: true";
        }
    }

    private static string CredentialWordIn(WorkStory story)
    {
        var text = string.Join(' ', new[] { story.Title }.Concat(story.Dod.Select(item => item.Item)));
        var words = text.Split(
            [.. text.Where(c => !char.IsLetterOrDigit(c)).Distinct()], StringSplitOptions.RemoveEmptyEntries);

        return words.FirstOrDefault(CredentialWords.NamesACredential) ?? string.Empty;
    }
}
