using System.Text.RegularExpressions;

namespace CoaiMcp.Core.Feature;

/// <summary>
/// The issue a feature review belongs to (issue #1295): a feature is one plan, and a plan is one issue.
/// </summary>
/// <remarks>
/// <para><b>One spelling is stored.</b> <c>1275</c> and <c>#1275</c> are one issue, and so are <c>abc-12</c> and <c>ABC-12</c>. Each
/// pair has to find one session, so the session holds <see cref="IdentityOf"/> and nothing else. The prefix keeps an issue and a plan file apart: <c>issue:#1275</c> is
/// never put through path resolution, and no path the gate accepts can spell it.</para>
/// </remarks>
public static partial class FeatureIssue
{
    private const string Prefix = "issue:";

    /// <summary>What a caller may write, for the sentence that refuses anything else.</summary>
    public const string Shape = "an issue number such as #1275, or a key such as ABC-12";

    /// <summary>The one spelling of an issue — <c>#1275</c>, <c>ABC-12</c> — or empty when the text names none.</summary>
    public static string Canonical(string text)
    {
        var written = text.Trim();
        var bare = written.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? written[Prefix.Length..] : written;
        var match = Named().Match(bare);

        return !match.Success ? string.Empty
            : match.Groups["number"].Success ? $"#{match.Groups["number"].Value}"
            : bare.ToUpperInvariant();
    }

    /// <summary>What the session stores for an issue, or empty when the text names none — and then it is a plan's path.</summary>
    public static string IdentityOf(string text) => Canonical(text) is { Length: > 0 } issue ? Prefix + issue : string.Empty;

    [GeneratedRegex("^(?:#?(?<number>[1-9][0-9]{0,8})|[A-Za-z][A-Za-z0-9_]{0,19}-[1-9][0-9]{0,8})$", RegexOptions.CultureInvariant)]
    private static partial Regex Named();
}
