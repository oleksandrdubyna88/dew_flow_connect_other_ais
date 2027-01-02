using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.ManualTests;

namespace CoaiMcp.Server.ManualTests;

/// <summary>One test of the agent's file: its id, what was changed since its last answer, and why a passed one is asked again. The test itself is in the record.</summary>
public sealed record ManualAskTest(string? Id, string? Changed = null, string? Again = null);

/// <summary>The build as the agent's file names it.</summary>
public sealed record ManualAskBuild(string? Where, string? Verify, string? Prepare = null);

/// <summary>The file of <c>show_manual_tests</c>.</summary>
public sealed partial record ManualAsk(
    string? Language, string? Title, string? Problem, string? Issue, string? NoIssue, ManualAskBuild? Build, IReadOnlyList<ManualAskTest>? Tests)
{
    private const int Short = 160;
    private const int Long = 1500;

    /// <summary>The form of the file, said in every refusal.</summary>
    private const string Form = "the file is {\"language\": \"en\" | \"ru\" | \"uk\" | \"de\" | \"es\", \"title\", \"problem\", \"issue\": an issue URL (or \"noIssue\": the reason), "
        + "\"build\": {\"where\", \"prepare\" (only before the release), \"verify\"}, \"tests\": [{\"id\", \"changed\"?, \"again\"?}]}. The texts of the tests come from review_tests, not from this file";

    /// <summary>The file, or the sentence that refuses it.</summary>
    public static (ManualAsk? Ask, string Refusal) Parse(string json, string kind)
    {
        ManualAsk? ask;
        try
        {
            ask = JsonSerializer.Deserialize(json, ServerJsonContext.Default.ManualAsk);
        }
        catch (JsonException e)
        {
            return (null, $"the file is not valid JSON: {e.Message} — {Form}.");
        }

        if (ask is null)
        {
            return (null, Form + ".");
        }

        var wrong = WrongTexts(ask) is { Length: > 0 } text ? text : WrongIssue(ask) is { Length: > 0 } issue ? issue : WrongBuild(ask.Build, kind) is { Length: > 0 } build ? build : WrongTests(ask);

        return wrong.Length > 0 ? (null, $"{wrong} — {Form}.") : (ask, string.Empty);
    }

    private static string WrongTexts(ManualAsk ask) =>
        !GateLanguages.Known(ask.Language ?? string.Empty) ? "`language` is missing or not one of the five"
        : Blank(ask.Title, Short) ? $"`title` is missing or over {Short} characters"
        : Blank(ask.Problem, Long) ? $"`problem` is missing or over {Long} characters"
        : string.Empty;

    private static string WrongIssue(ManualAsk ask)
    {
        if (string.IsNullOrWhiteSpace(ask.Issue))
        {
            return Blank(ask.NoIssue, Long) ? "`issue` is missing; without an issue say in `noIssue` why there is none" : string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(ask.NoIssue))
        {
            return "give `issue` or `noIssue`, not both";
        }

        return IssueShape().IsMatch(ask.Issue.Trim()) ? string.Empty : "`issue` is not the address of an issue (https://.../issues/<number>)";
    }

    private static string WrongBuild(ManualAskBuild? build, string kind) =>
        build is null || Blank(build.Where, Long) || Blank(build.Verify, Long) ? $"`build` needs `where` and `verify`, each up to {Long} characters"
        : build.Prepare is { Length: > Long } ? $"`build.prepare` is over {Long} characters"
        : kind == PersonCheck.After && !string.IsNullOrWhiteSpace(build.Prepare) ? "`build.prepare` has no place after the release: the person has that version installed"
        : string.Empty;

    private static string WrongTests(ManualAsk ask)
    {
        var tests = ask.Tests ?? [];

        return tests.Count == 0 || tests.Any(one => string.IsNullOrWhiteSpace(one?.Id)) ? "`tests` is missing or a test has no `id`"
            : tests.Select(one => one.Id).Distinct(StringComparer.Ordinal).Count() != tests.Count ? "an id stands twice in `tests`"
            : tests.Any(one => one is { Changed.Length: > Long } or { Again.Length: > Long }) ? $"a `changed` or an `again` is over {Long} characters"
            : string.Empty;
    }

    private static bool Blank(string? text, int most) => string.IsNullOrWhiteSpace(text) || text.Length > most;

    /// <summary>What is left of a text that may be missing.</summary>
    public static string? Trimmed(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex(@"\Ahttps://[A-Za-z0-9.-]+(/[A-Za-z0-9._-]+)+/issues/[0-9]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex IssueShape();
}
