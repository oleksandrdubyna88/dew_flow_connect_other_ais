namespace CoaiMcp.FakeCli;

/// <summary>
/// The fake coder for the loop scenarios of epoch 3 E4 s6 t4. A model-map entry that is a list repeats its LAST item for every later launch, so "a new failure each turn" cannot be told launch by launch for a cap of ten: the text of <c>writeFiles</c> (names and contents) may hold the
/// placeholder <c>{letter}</c>, which becomes <c>a</c> for the first launch of the model, <c>b</c> for the second, and so on. A letter, never a digit: the fingerprint of a failure makes digit runs equal, and the point is a failure that is NEW.
/// </summary>
internal static class HardeningVerbs
{
    /// <summary>The placeholder a launch's letter replaces.</summary>
    internal const string LetterPlaceholder = "{letter}";

    /// <summary>The letter of the launch with this number from 0: <c>a</c> to <c>z</c>, then <c>aa</c>, <c>ab</c> and so on.</summary>
    internal static string LetterOf(int index)
    {
        var text = string.Empty;
        for (var n = index; ; n = n / 26 - 1)
        {
            text = (char)('a' + n % 26) + text;
            if (n < 26)
            {
                return text;
            }
        }
    }

    /// <summary>The <c>writeFiles</c> text of a launch, with the letter of the launch in place of every placeholder.</summary>
    internal static string Lettered(string writeFiles, int launchIndex) =>
        writeFiles.Contains(LetterPlaceholder, StringComparison.Ordinal) ? writeFiles.Replace(LetterPlaceholder, LetterOf(launchIndex), StringComparison.Ordinal) : writeFiles;
}
