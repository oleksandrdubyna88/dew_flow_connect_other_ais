using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CoaiMcp.Conventions;

/// <summary>
/// Where the shared conventions come from: the setting <c>COAI_CONVENTIONS_SOURCE</c> as a value coai may act on — a git URL
/// it clones, a folder it reads as is, <c>off</c>, or a value it refuses before any git process starts.
/// </summary>
/// <remarks>
/// <para><b>Only three URL forms</b> (plan §2.1, rounds 1-2): <c>https://host/path</c> with no user information,
/// <c>ssh://[user@]host/path</c> and <c>user@host:path</c> whose user part is a bare name (no <c>:</c>, no password),
/// never a query or a fragment. A private repository is reached through the machine's own git credential helper, never
/// a token in the value. Anything else is refused, and the refusal never repeats the value: it may hold a secret.</para>
/// <para><b>Never an option.</b> Every accepted form starts with a letter, and the clone passes it after <c>--</c>.</para>
/// </remarks>
internal abstract record ConventionsSource
{
    /// <summary>The setting's name, in the environment and in the data directory's <c>settings.json</c>.</summary>
    public const string Setting = "COAI_CONVENTIONS_SOURCE";

    /// <summary>What every install reads when the setting is not set (the owner's answer, 2026-12-29).</summary>
    public const string DefaultUrl = "https://github.com/oleksandrdubyna88/dew_flow_conventions";

    private ConventionsSource()
    {
    }

    /// <summary>Switched off: nothing is fetched, served or deleted.</summary>
    public sealed record Off : ConventionsSource;

    /// <summary>A git URL coai clones (its latest <c>main</c>).</summary>
    public sealed record Url(string Value) : ConventionsSource;

    /// <summary>An absolute folder, read as it is and never fetched.</summary>
    public sealed record Folder(string Path) : ConventionsSource;

    /// <summary>A value coai will not use, with why — never the value itself.</summary>
    public sealed record Refused(string Reason) : ConventionsSource;

    /// <summary>The value as people read it: the URL or the folder; empty for off and refused.</summary>
    public string Shown => this switch
    {
        Url url => url.Value,
        Folder folder => folder.Path,
        _ => string.Empty,
    };

    /// <summary>
    /// The folder name of this source's copy: the first 16 hex of the SHA-256 of its normalised value. Each source has
    /// its own folder, so no source's copy is ever replaced by another's (plan v2 round 2).
    /// </summary>
    public string Key => Shown.Length == 0
        ? string.Empty
        : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Shown))).ToLowerInvariant()[..16];

    /// <summary>The setting as coai reads it: the environment over the data directory's settings file; unset is the default URL.</summary>
    public static ConventionsSource From(Func<string, string?> layered) => Parse(layered(Setting));

    /// <summary>One value of the setting, judged before anything runs.</summary>
    public static ConventionsSource Parse(string? raw)
    {
        var value = (raw ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return new Url(DefaultUrl);
        }

        if (value.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            return new Off();
        }

        if (System.IO.Path.IsPathFullyQualified(value))
        {
            return new Folder(System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(value)));
        }

        return WhyNotAUrl(value) is { Length: > 0 } why ? new Refused(why) : new Url(value.TrimEnd('/'));
    }

    /// <summary>The scp-like form: a bare user name, a host, a colon and a path that is not <c>//</c>.</summary>
    private static readonly Regex ScpLike = new(
        @"^[A-Za-z0-9._-]+@[A-Za-z0-9.-]+:(?!/)[^\s?#]+$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>Why <paramref name="value"/> is not a URL coai clones — empty when it is. Never quotes the value.</summary>
    private static string WhyNotAUrl(string value)
    {
        const string Forms = "use https://host/path, ssh://[user@]host/path or user@host:path, or an absolute folder, or off";
        if (value.Any(char.IsWhiteSpace) || value.Any(char.IsControl))
        {
            return $"the conventions source has a space or a control character; {Forms}";
        }

        if (value.Contains("://", StringComparison.Ordinal))
        {
            return WhyNotAUri(value, Forms);
        }

        return ScpLike.IsMatch(value)
            ? string.Empty
            : $"the conventions source is not one of the accepted forms; {Forms}";
    }

    private static string WhyNotAUri(string value, string forms)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Host.Length == 0)
        {
            return $"the conventions source is not a URL coai can read; {forms}";
        }

        if (uri.Query.Length > 0 || uri.Fragment.Length > 0 || value.Contains('?') || value.Contains('#'))
        {
            return "the conventions source carries a query or a fragment, which may hold a secret; "
                + "a private repository is reached through git's credential helper, never through the URL";
        }

        return uri.Scheme switch
        {
            "https" when uri.UserInfo.Length > 0 =>
                "the conventions source carries user information in an https URL, which may be a token; "
                + "a private repository is reached through git's credential helper, never through the URL",
            "https" => string.Empty,
            "ssh" when uri.UserInfo.Contains(':') =>
                "the conventions source carries a password in an ssh URL; use a bare user name (ssh://git@host/path)",
            "ssh" => string.Empty,
            _ => $"the conventions source uses a scheme coai does not clone; {forms}",
        };
    }
}
