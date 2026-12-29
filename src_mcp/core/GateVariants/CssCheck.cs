using System.Text.RegularExpressions;

namespace CoaiMcp.Core.GateVariants;

/// <summary>
/// The check every piece of CSS in a variants file passes before it reaches the page: a screen's <c>css</c> and an element's
/// <c>style</c> attribute (issue #1174, plan section 6).
/// </summary>
/// <remarks>
/// <para>The page's CSP already stops every fetch (<c>default-src 'none'</c>, <c>img-src data:</c>); this check is the second
/// wall, and the one that keeps a <c>&lt;/style&gt;</c> from closing the kit's style element early. It refuses rather than
/// repairs: a mockup's CSS is the drawer's to fix.</para>
/// <para>A backslash is refused outright. CSS escapes spell any letter (<c>u\72l(</c> is <c>url(</c>), so a check that only
/// looks for words would be blind to them; a mockup never needs one. Comments are removed before the words are looked for,
/// because <c>@im/**/port</c> is not an at-rule but a commented <c>url</c> argument is still read.</para>
/// </remarks>
public static partial class CssCheck
{
    /// <summary>Why <paramref name="css"/> may not be used, or an empty string when it may.</summary>
    public static string Problem(string css)
    {
        if (css.Contains('\\', StringComparison.Ordinal))
        {
            return "a backslash (CSS escapes are not allowed)";
        }

        if (css.Contains("</", StringComparison.Ordinal) || css.Contains("<!--", StringComparison.Ordinal))
        {
            return "'</' or '<!--'";
        }

        var plain = Comments().Replace(css, " ");
        if (plain.Contains("@import", StringComparison.OrdinalIgnoreCase))
        {
            return "@import";
        }

        if (plain.Contains("expression(", StringComparison.OrdinalIgnoreCase))
        {
            return "expression(";
        }

        // image-set() takes a bare string, no url( at all.
        if (plain.Contains("image-set(", StringComparison.OrdinalIgnoreCase))
        {
            return "image-set(";
        }

        foreach (Match url in Urls().Matches(plain))
        {
            if (!DataImage().IsMatch(url.Groups["arg"].Value) && !Fragment().IsMatch(url.Groups["arg"].Value))
            {
                return "url( that is not a data: image or a #fragment";
            }
        }

        // A url( the pattern above could not read (no closing bracket) is refused, never let through.
        var opened = Opened().Matches(plain).Count;
        return opened == Urls().Matches(plain).Count ? string.Empty : "url( that is not a data: image or a #fragment";
    }

    [GeneratedRegex(@"/\*.*?(\*/|$)", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"url\s*\((?<arg>[^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex Urls();

    [GeneratedRegex(@"url\s*\(", RegexOptions.IgnoreCase)]
    private static partial Regex Opened();

    [GeneratedRegex(@"^\s*['""]?#[A-Za-z0-9_\-.:]+['""]?\s*$")]
    private static partial Regex Fragment();

    [GeneratedRegex(@"^\s*['""]?\s*data:image/(png|jpeg|webp);base64,[A-Za-z0-9+/=\s]*['""]?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex DataImage();
}
