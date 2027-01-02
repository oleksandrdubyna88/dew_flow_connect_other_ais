using System.Text.Json;
using System.Text.RegularExpressions;

namespace CoaiMcp.Core.ManualTests;

/// <summary>Reads the checks for a person out of the <c>acceptance</c> of <c>review_tests</c>; every refusal is a part of a sentence that names the entry.</summary>
public static partial class PersonCheckReader
{
    /// <summary>The form of a check for a person, said in every refusal of one.</summary>
    public const string Form = "a check for a person is the whole test: {\"by\": \"person\", \"id\": \"short-name\", \"when\": \"before\" | \"after\", \"title\", \"affects\", \"where\", "
        + "\"steps\": [1 to 8 short steps], \"expect\", \"failure\", \"whyHuman\": {\"kind\": \"looks\" | \"editor_or_os\" | \"account_or_secret\" | \"hardware\" | \"taste\", \"text\"}, "
        + "\"whyNotBefore\" (only with \"after\")}";

    private const int Short = 160;
    private const int Long = 800;

    /// <summary>One entry as it was read: a check, or an "after" check that is dropped, and the reason for more checks than the rule allows when this entry says it.</summary>
    public sealed record Entry(PersonCheck? Check, DroppedCheck? Dropped, string OverLimit);

    /// <summary>The entry, or what is wrong with it.</summary>
    public static (Entry? Entry, string Wrong) Read(JsonElement item)
    {
        var id = Text(item, "id");
        if (!IdShape().IsMatch(id))
        {
            return (null, $"its id is missing or is not 1 to 40 small letters, digits and '-' — {Form}");
        }

        if (Text(item, "dropped") is { Length: > 0 } dropped)
        {
            return dropped.Length > Long ? (null, TooLong("dropped", Long)) : (new Entry(null, new DroppedCheck(id, dropped), string.Empty), string.Empty);
        }

        var check = new PersonCheck(
            id, Text(item, "when"), Text(item, "title"), Text(item, "affects"), Text(item, "where"), Steps(item), Text(item, "expect"), Text(item, "failure"), Why(item),
            Text(item, "whyNotBefore") is { Length: > 0 } notBefore ? notBefore : null);
        var wrong = Wrong(check);

        return wrong.Length > 0 ? (null, $"{wrong} — {Form}") : (new Entry(check, null, Text(item, "overLimitReason")), string.Empty);
    }

    /// <summary>What is wrong with all of them together: a double id, or more than the rule allows with no reason for it.</summary>
    public static string WrongTogether(PersonChecks all)
    {
        var ids = all.Checks.Select(check => check.Id).Concat(all.Dropped.Select(one => one.Id)).ToList();
        if (ids.GroupBy(id => id, StringComparer.Ordinal).FirstOrDefault(same => same.Count() > 1) is { } twice)
        {
            return $"two checks for a person have the id \"{twice.Key}\": the id is the identity of a check.";
        }

        var (before, after) = (all.Of(PersonCheck.Before).Count, all.Of(PersonCheck.After).Count);

        return all.OverLimit.Length == 0 && (before > PersonCheck.MostBefore || after > PersonCheck.MostAfter)
            ? FormattableString.Invariant($"a person is asked for as little as possible: at most {PersonCheck.MostBefore} checks before the release and {PersonCheck.MostAfter} after it, and {before} and {after} were sent. ")
                + "Do yourself what you can, join what is seen in one place, or say in one of them why all are needed: \"overLimitReason\" (the person reads it)."
            : string.Empty;
    }

    private static string Wrong(PersonCheck check) =>
        WrongKind(check) is { Length: > 0 } kind ? kind
        : WrongSteps(check.Steps) is { Length: > 0 } steps ? steps
        : WrongTexts(check);

    private static string WrongKind(PersonCheck check)
    {
        if (check.When is not (PersonCheck.Before or PersonCheck.After))
        {
            return "its `when` is not \"before\" or \"after\" (the release)";
        }

        if (check.When == PersonCheck.After && check.WhyNotBefore is null)
        {
            return "it comes after the release and does not say in `whyNotBefore` why it is impossible earlier, on a build of the branch";
        }

        if (check.When == PersonCheck.Before && check.WhyNotBefore is not null)
        {
            return "it comes before the release, so `whyNotBefore` has no place in it";
        }

        return WhyHuman.Kinds.Contains(check.WhyHuman.Kind) ? string.Empty : $"its whyHuman.kind is not one of {string.Join(", ", WhyHuman.Kinds)}";
    }

    private static string WrongSteps(IReadOnlyList<string> steps) =>
        steps.Count is 0 or > PersonCheck.MostSteps ? $"it has {steps.Count} steps, and 1 to {PersonCheck.MostSteps} are allowed"
        : steps.Any(step => step.Length is 0 or > Long / 2) ? $"a step is empty or over {Long / 2} characters"
        : string.Empty;

    private static string WrongTexts(PersonCheck check)
    {
        (string Name, string Text, int Most)[] texts =
        [
            ("title", check.Title, Short), ("affects", check.Affects, Long), ("where", check.Where, Long), ("expect", check.Expect, Long), ("failure", check.Failure, Long),
            ("whyHuman.text", check.WhyHuman.Text, Long), ("whyNotBefore", check.WhyNotBefore ?? "-", Long),
        ];
        var (name, text, most) = texts.FirstOrDefault(one => one.Text.Length == 0 || one.Text.Length > one.Most);

        return name is null ? string.Empty : text.Length == 0 ? $"its `{name}` is missing" : TooLong(name, most);
    }

    private static string TooLong(string name, int most) => $"its `{name}` is over {most} characters";

    private static WhyHuman Why(JsonElement item) =>
        item.TryGetProperty("whyHuman", out var why) && why.ValueKind == JsonValueKind.Object ? new(Text(why, "kind"), Text(why, "text")) : new(string.Empty, string.Empty);

    private static IReadOnlyList<string> Steps(JsonElement item) =>
        item.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array
            ? [.. steps.EnumerateArray().Select(step => step.ValueKind == JsonValueKind.String ? (step.GetString() ?? string.Empty).Trim() : string.Empty)]
            : [];

    private static string Text(JsonElement item, string field) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? (value.GetString() ?? string.Empty).Trim()
            : string.Empty;

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]{0,39}\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdShape();
}
