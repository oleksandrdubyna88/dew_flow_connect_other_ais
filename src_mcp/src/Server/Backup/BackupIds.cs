using System.Globalization;

namespace CoaiMcp.Server;

/// <summary>The names of a backup's dated folders (D10): <c>2026-12-11T04-12-08Z</c>, <c>.partial</c> while a run writes, <c>.quarantine</c> when a run was put aside (D5).</summary>
internal static class BackupIds
{
    public const string PartialSuffix = ".partial";

    public const string QuarantineSuffix = ".quarantine";

    private const string Format = "yyyy-MM-dd'T'HH-mm-ss'Z'";

    /// <summary>The id of a run that starts at <paramref name="utc"/>, and never one that sorts at or before <paramref name="after"/>: two runs in one second are two folders.</summary>
    public static string Next(DateTimeOffset utc, string after)
    {
        var moment = utc.UtcDateTime;
        var id = moment.ToString(Format, CultureInfo.InvariantCulture);
        while (IsId(after) && string.CompareOrdinal(id, after) <= 0)
        {
            moment = moment.AddSeconds(1);
            id = moment.ToString(Format, CultureInfo.InvariantCulture);
        }

        return id;
    }

    /// <summary>Whether the text is exactly the shape of a dated folder's name — the only thing a manifest's <c>in</c> or a folder name may be.</summary>
    public static bool IsId(string text) =>
        text.Length == 20
        && DateTime.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out _);

    public static string Partial(string id) => id + PartialSuffix;

    public static string Quarantine(string id) => id + QuarantineSuffix;

    /// <summary>The id a folder name carries (<c>id</c>, <c>id.partial</c> or <c>id.quarantine</c>), or empty when it is none of the three.</summary>
    public static string IdOfFolder(string name) =>
        name.EndsWith(PartialSuffix, StringComparison.Ordinal) ? Valid(name[..^PartialSuffix.Length])
        : name.EndsWith(QuarantineSuffix, StringComparison.Ordinal) ? Valid(name[..^QuarantineSuffix.Length])
        : Valid(name);

    /// <summary>The moment an id names, or null.</summary>
    public static DateTimeOffset? MomentOf(string id) =>
        IsId(id) ? new DateTimeOffset(DateTime.ParseExact(id, Format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal), TimeSpan.Zero) : null;

    private static string Valid(string text) => IsId(text) ? text : string.Empty;
}
