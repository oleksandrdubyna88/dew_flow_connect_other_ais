using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>
/// What consults for one caller kind: a DEFINITION — vendor, runtime, model, endpoint and CLI path,
/// the consultant's own — or, with an empty <paramref name="Runtime"/>, a LEGACY reference to a
/// reviewer row by id.
/// </summary>
/// <param name="Vendor">The id: what names the vault entry, the usage ledger and every refusal.</param>
/// <param name="Model">Empty = the runtime's own default; for a legacy reference, the row's model.</param>
/// <param name="Runtime">Which CLI answers. Empty = a legacy reference, resolved by <see cref="ConsultantResolver"/>.</param>
/// <param name="BaseUrl">For a vendor riding the codex CLI. Empty = the CLI's own endpoint.</param>
/// <param name="ExecutablePath">Where the CLI is. Empty = look it up on PATH.</param>
/// <remarks>
/// <para>Until 2026-09-15 this was <c>(Vendor, Model)</c>, and <c>Vendor</c> named a REVIEWER row: the
/// consultant borrowed that row's runtime, endpoint and CLI path, and an empty model meant the row's
/// own. So a reviewer removed took the consultant with it, a reviewer switched off refused a
/// consultation nobody had switched off, and the shipped <c>codex → claude</c> was dead on every
/// machine without a <c>claude</c> reviewer row — the opening symptom of
/// <c>PLAN_the_consultant_has_its_own_vendors</c>. The panel's <c>ConsultantChoice</c> in
/// <c>consultSettings.ts</c> made this move first (story A1); this is its twin, field for field.</para>
/// <para>The three new fields default to EMPTY, and the shipped pairs below say nothing about them —
/// deliberately. <c>new("codex")</c> is a legacy reference, and a legacy reference resolves through the
/// reviewer rows on both halves by one rule (<see cref="ConsultantResolver"/>); that is what lets a
/// settings file written before this change keep working with no rewrite, and what keeps
/// <see cref="ConsultantRouting.Shipped"/> byte-for-byte a sibling plan's to move.</para>
/// </remarks>
public sealed record ConsultantChoice(
    string Vendor,
    string Model = "",
    string Runtime = "",
    string BaseUrl = "",
    string ExecutablePath = "",
    string Row = "")
{
    /// <summary>Whether this entry says which CLI answers — a definition — rather than naming a reviewer row.</summary>
    public bool IsDefinition => Runtime.Length > 0;

    /// <summary>
    /// FURTHER consultants for the same caller, after this one — empty for one consultant, and for every entry OF such a list
    /// (E1.S1 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D1). Read through <see cref="ConsultantRouting.AllFor"/>,
    /// which hands the first and these as one flat list.
    /// </summary>
    public IReadOnlyList<ConsultantChoice> Also { get; init; } = [];

    /// <summary>
    /// Value equality over the list too: a record compares a list by reference, and two entries that name the same consultants
    /// are the same entry.
    /// </summary>
    public bool Equals(ConsultantChoice? other) =>
        other is not null
        && Vendor == other.Vendor && Model == other.Model && Runtime == other.Runtime
        && BaseUrl == other.BaseUrl && ExecutablePath == other.ExecutablePath && Row == other.Row
        && Also.SequenceEqual(other.Also);

    public override int GetHashCode() => HashCode.Combine(Vendor, Model, Runtime, BaseUrl, ExecutablePath, Row, Also.Count);
}

/// <summary>
/// The parsed <c>COAI_CONSULTANTS</c> setting: the map, what was wrong with it, and whether it could
/// be read AT ALL.
/// </summary>
/// <remarks>
/// <c>Unreadable</c> exists because the complaint was not enough. A <c>COAI_CONSULTANTS</c> that does
/// not parse used to leave the SHIPPED map in force and record a sentence in the panel's
/// "unrecognised" list — so a person who configured a consultant and mistyped the JSON had their
/// working tree sent to a vendor they had not chosen, with the only warning on a page they were not
/// looking at. This class's own doctrine, three lines further down, is that exactly this must not
/// happen. (CodeRabbit, on the pull request.)
/// </remarks>
public sealed record ConsultantsSetting(
    IReadOnlyDictionary<string, ConsultantChoice> Map,
    IReadOnlyList<string> Complaints,
    bool Unreadable = false);

/// <summary>
/// The consultant per CALLER kind — and the rule behind the shipped map.
/// </summary>
/// <remarks>
/// <para>A different vendor by default, because a stuck agent has a blind spot by definition and the
/// one model that cannot see it is the one that produced it. The same vendor is allowed as an
/// explicit choice — Fable for a Sonnet session is worth it because the model is stronger — and the
/// panel says so beside the row; the server cannot see the caller's MODEL, only its vendor.</para>
/// <para>Malformed JSON is the shipped map plus a sentence in <c>Unrecognised</c>, never half a map:
/// a consultant silently falling back to a vendor nobody chose is the failure this exists to avoid —
/// which is why a setting that does not PARSE now refuses the call outright rather than leaving the
/// shipped map quietly in force. (CodeRabbit, on the pull request, against a remark that still
/// described the behaviour this change replaced.)</para>
/// </remarks>
public static class ConsultantRouting
{
    public static IReadOnlyDictionary<string, ConsultantChoice> Shipped { get; } =
        new Dictionary<string, ConsultantChoice>(StringComparer.Ordinal)
        {
            [CallerIdentity.Claude] = new("codex"),
            [CallerIdentity.Codex] = new("claude"),
            [CallerIdentity.Gemini] = new("codex"),
            [CallerIdentity.Other] = new("codex"),
        };

    /// <summary>The most consultants one caller kind has: its entry and two <c>also</c> entries (D2 of the plan) — the one constant.</summary>
    public const int MaxConsultants = 3;

    /// <summary>
    /// Every consultant of a caller kind, in the order they are asked: the configured entry and its <c>also</c> entries, else
    /// the shipped one, else <c>other</c>'s. Never empty, and never longer than <see cref="MaxConsultants"/>; each item is a plain
    /// choice with no list of its own.
    /// </summary>
    /// <remarks>
    /// The ONE road to a caller's consultants: it replaced <c>For</c>, which handed the first and forgot the rest, and a test
    /// fails naming file and line if a call to that comes back.
    /// </remarks>
    public static IReadOnlyList<ConsultantChoice> AllFor(IReadOnlyDictionary<string, ConsultantChoice> map, string kind)
    {
        var first = map.TryGetValue(kind, out var chosen) && chosen.Vendor.Length > 0 ? chosen
            : Shipped.TryGetValue(kind, out var shipped) ? shipped
            : Shipped[CallerIdentity.Other];

        return Listed(first);
    }

    /// <summary>A caller's entry as its list of consultants: the entry itself with no <c>also</c>, then its <c>also</c> entries — at most <see cref="MaxConsultants"/>.</summary>
    public static IReadOnlyList<ConsultantChoice> Listed(ConsultantChoice first) =>
        [.. new[] { first with { Also = [] } }.Concat(first.Also).Take(MaxConsultants)];

    /// <summary>
    /// The name a person sees for a consultant and the one two entries are told apart by: the catalog row's id when the entry
    /// carries a row, else the vendor id (D1) — two rows can share one vendor id, so the vendor alone cannot tell them apart.
    /// </summary>
    public static string NameOf(ConsultantChoice choice) =>
        RowId(choice.Row) is { Length: > 0 } id ? id : choice.Vendor;

    private static string RowId(string row)
    {
        if (row.Length == 0)
        {
            return string.Empty;
        }

        // The text came from a JsonElement in the first place (RowText), so it parses.
        using var document = JsonDocument.Parse(row);

        return document.RootElement.ValueKind == JsonValueKind.Object
            ? document.RootElement.EnumerateObject()
                .Where(member => member.Name.Equals("id", StringComparison.OrdinalIgnoreCase) && member.Value.ValueKind == JsonValueKind.String)
                .Select(member => member.Value.GetString()!.Trim())
                .FirstOrDefault() ?? string.Empty
            : string.Empty;
    }

    public static ConsultantsSetting Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new ConsultantsSetting(Shipped, []);
        }

        try
        {
            var rows = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.DictionaryStringConsultantDto)
                ?? throw new JsonException("it is the JSON value null rather than an object of caller kinds");
            List<string> complaints = [];

            return new ConsultantsSetting(Merge(rows, complaints), complaints);
        }
        catch (JsonException e)
        {
            return new ConsultantsSetting(
                Shipped,
                [$"COAI_CONSULTANTS could not be read ({e.Message.Split(" LineNumber:")[0].Trim()}) — consulting is refused until it is fixed"],
                Unreadable: true);
        }
    }

    /// <summary>
    /// The shipped map with every well-formed configured row laid over it. Unknown kinds are kept: a newer panel may know more of them.
    /// What was set aside on the way (an <c>also</c> past the limit, a name twice) is added to <paramref name="complaints"/>.
    /// </summary>
    private static Dictionary<string, ConsultantChoice> Merge(Dictionary<string, ConsultantDto> rows, List<string> complaints)
    {
        var merged = new Dictionary<string, ConsultantChoice>(Shipped, StringComparer.Ordinal);
        foreach (var (kind, row) in rows)
        {
            var key = kind.Trim().ToLowerInvariant();
            if (Trimmed(row?.Vendor).Length > 0)
            {
                merged[key] = ChoiceOf(row!) with { Also = AlsoOf(key, row!, complaints) };
            }
            else if (row?.Also is { Count: > 0 })
            {
                complaints.Add($"COAI_CONSULTANTS: {key} has \"also\" but no first consultant — the \"also\" entries are ignored");
            }
        }

        return merged;
    }

    /// <summary>
    /// One entry as the server's choice. Trimmed here, ONCE, and never null past this line: the DTO's nullables are the wire's
    /// shape, not the server's. A settings file from before the three new fields existed carries none of them, and reads as a
    /// legacy reference — empty runtime. Its own <see cref="ConsultantChoice.Also"/> stays empty; <see cref="AlsoOf"/> fills the first's.
    /// </summary>
    private static ConsultantChoice ChoiceOf(ConsultantDto row) => new(
        Trimmed(row.Vendor),
        Trimmed(row.Model),
        Trimmed(row.Runtime),
        Trimmed(row.BaseUrl),
        Trimmed(row.ExecutablePath),
        RowText(row.Row));

    /// <summary>
    /// The entries after the first, validated (D2): a name already listed (without case), an entry with no vendor and an 'also' of
    /// an 'also' are set aside, entries past <see cref="MaxConsultants"/> are not asked — each with one sentence in
    /// <paramref name="complaints"/>. An entry that is not an object does not parse at all (a <see cref="JsonException"/>, as for any
    /// unreadable setting). A name that resolves to nothing is NOT a fault here: the resolver refuses it by name when it is asked.
    /// </summary>
    private static IReadOnlyList<ConsultantChoice> AlsoOf(string kind, ConsultantDto first, List<string> complaints)
    {
        var listing = new Listing(kind, ChoiceOf(first), complaints);
        foreach (var written in first.Also ?? [])
        {
            listing.Add(written ?? throw new JsonException($"an \"also\" entry of '{kind}' is null rather than an object"));
        }

        return listing.Done();
    }

    /// <summary>The validated list of one caller kind, filled entry by entry in the order written.</summary>
    private sealed class Listing(string kind, ConsultantChoice first, List<string> complaints)
    {
        private readonly List<ConsultantChoice> _kept = [];
        private readonly HashSet<string> _seen = new([NameOf(first)], StringComparer.OrdinalIgnoreCase);
        private int _leftOut;

        public void Add(ConsultantDto entry)
        {
            if (Trimmed(entry.Vendor).Length == 0)
            {
                complaints.Add($"COAI_CONSULTANTS: an \"also\" entry of '{kind}' has no vendor — it is set aside");

                return;
            }

            var choice = ChoiceOf(entry);
            var name = NameOf(choice);
            if (!_seen.Add(name))
            {
                complaints.Add($"COAI_CONSULTANTS: '{kind}' lists the consultant '{name}' more than once — it is asked once");
            }
            else if (_kept.Count + 1 >= MaxConsultants)
            {
                _leftOut++;
            }
            else
            {
                if (entry.Also is { Count: > 0 })
                {
                    complaints.Add($"COAI_CONSULTANTS: the \"also\" entry '{name}' of '{kind}' has an \"also\" of its own — it is ignored");
                }

                _kept.Add(choice);
            }
        }

        public IReadOnlyList<ConsultantChoice> Done()
        {
            if (_leftOut > 0)
            {
                complaints.Add($"COAI_CONSULTANTS: '{kind}' lists more than {MaxConsultants} consultants — only the first {MaxConsultants} are asked, {_leftOut} left out");
            }

            return _kept;
        }
    }

    private static string Trimmed(string? value) => value?.Trim() ?? string.Empty;

    /// <summary>The row as it was written, for the resolver to read — empty when the entry carries none.</summary>
    private static string RowText(JsonElement? row) =>
        row is { ValueKind: not (JsonValueKind.Undefined or JsonValueKind.Null) } written ? written.GetRawText() : string.Empty;
}
