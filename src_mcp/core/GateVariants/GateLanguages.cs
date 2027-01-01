namespace CoaiMcp.Core.GateVariants;

/// <summary>
/// The language of the gate texts (issue #1248): what coai writes on a gate page, and what the agent writes into a variants
/// file. The codes are those of <c>shared/gate-language-vectors.json</c>, which the extension reads too.
/// </summary>
public static class GateLanguages
{
    /// <summary>The default, and what an unknown code means.</summary>
    public const string English = "en";

    /// <summary>Every code, in the order of the settings page.</summary>
    public static IReadOnlyList<string> All { get; } = [English, "ru", "uk", "de", "es"];

    /// <summary>Whether a value is one of the codes (case and spaces ignored).</summary>
    public static bool Known(string value) => All.Contains(Folded(value));

    /// <summary>The code a setting means: a known one, else English.</summary>
    public static string Of(string? value) => value is not null && Known(value) ? Folded(value) : English;

    /// <summary>The language's English name, for a sentence to an agent or a reviewer.</summary>
    public static string NameOf(string language) => Of(language) switch
    {
        "ru" => "Russian",
        "uk" => "Ukrainian",
        "de" => "German",
        "es" => "Spanish",
        _ => "English",
    };

    /// <summary>What the drawing agent is told about the language; empty for English, which the instructions already say.</summary>
    public static string ForTheAgent(string language) => Of(language) == English
        ? string.Empty
        : $"The person reads the gate in {NameOf(language)}: write every text of the file in {NameOf(language)} (title, problem, whatChanges, how, "
          + "affects, names, summaries, good, bad, comparison, recommendation, data-note, data-explain). Words inside a mockup and names "
          + "in a diagram stay as the product has them, and effort and risk stay the English words of the format.";

    /// <summary>What a reviewer of the variants file is told about the language.</summary>
    public static string ForTheReviewer(string language) =>
        $"The texts of this file are to be in {NameOf(language)}, the language the person reads. Words inside a mockup and names in a diagram "
        + "stay as the product has them, and effort and risk are always the English words of the format. Write your findings in English.";

    private static string Folded(string value) => value.Trim().ToLowerInvariant();
}
