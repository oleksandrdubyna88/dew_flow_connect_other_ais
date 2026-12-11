using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server;

/// <summary>
/// The ONE function that builds a consultant's health key (E1.S5 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D13): <c>&lt;kind&gt;</c> for a
/// caller's first consultant — today's files, unchanged — and <c>also-&lt;kind&gt;-&lt;name&gt;</c> for each further one, beside the
/// <c>model-&lt;row id&gt;</c> of a catalog row's own check. The key names the files <c>&lt;key&gt;.answer.json</c>, <c>.failure.json</c>,
/// <c>.check.json</c> and <c>.check.lock</c>, and a row of <c>consultants.json</c>.
/// </summary>
/// <remarks>
/// The extension builds the same key on its side (E2); the two are held level by the seam test, not by copying. The key is computed from the
/// CURRENT list, at the moment a file is written, so a consultant that was promoted to first since its conversation opened writes under
/// <c>&lt;kind&gt;</c>, where the page now looks for it.
/// </remarks>
public static class ConsultHealthKeys
{
    /// <summary>What every further consultant's key starts with — and what the beat looks for.</summary>
    public const string FurtherPrefix = "also-";

    private static readonly string[] Suffixes = [".answer.json", ".failure.json", ".check.json", ".check.lock"];

    /// <summary>The key of the consultant called <paramref name="name"/> of a caller of <paramref name="callerKind"/>; <paramref name="first"/> is whether it is the caller's first.</summary>
    public static string Of(string callerKind, string name, bool first) => first ? callerKind : $"{FurtherPrefix}{callerKind}-{Spelled(name)}";

    /// <summary>
    /// The characters a file name cannot hold on either family of OS — the Windows set, whatever OS this runs on, and every control character. The
    /// extension's <c>healthKey</c> swaps the same set, so a row id with a colon is one file name to both halves on Linux too (the code gate, round 2); the
    /// vectors are tests on both sides.
    /// </summary>
    private const string Unsafe = "<>:\"/\\|?*";

    private static string Spelled(string name) =>
        string.Concat(name.Select(c => c < ' ' || Unsafe.Contains(c, StringComparison.Ordinal) ? '_' : c));

    /// <summary>
    /// The key of <paramref name="name"/> for this caller kind, from its place in the caller's list: the first is the kind's own key, any other — one
    /// that is listed further down, or none longer listed — the <c>also-</c> form. An empty name is a conversation asked alone: the first.
    /// </summary>
    public static string For(IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants, string callerKind, string name) =>
        name.Length == 0 || ConsultantRouting.NameOf(ConsultantRouting.AllFor(consultants, callerKind)[0]).Equals(name, StringComparison.OrdinalIgnoreCase)
            ? callerKind
            : Of(callerKind, name, first: false);

    /// <summary>The key a record's health is kept under: its caller kind and the consultant it was asked of.</summary>
    internal static string OfRecord(IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants, ConsultationRecord record) =>
        For(consultants, record.CallerKind, record.Consultant);

    /// <summary>Every key the current setting configures — the first of each caller kind and every further consultant.</summary>
    public static IReadOnlySet<string> Configured(IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants) =>
        new HashSet<string>(
            CallerIdentity.Kinds.SelectMany(kind => ConsultantRouting.AllFor(consultants, kind).Select(choice => For(consultants, kind, ConsultantRouting.NameOf(choice)))),
            StringComparer.Ordinal);

    /// <summary>
    /// The key a health or check FILE name belongs to when it is a further consultant's (<c>also-…</c>, as it is on disk), or empty when it is anything
    /// else — a first consultant's file, a catalog row's <c>model-…</c>, the survey file.
    /// </summary>
    public static string FurtherKeyOf(string fileName)
    {
        if (!fileName.StartsWith(FurtherPrefix, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        var suffix = Suffixes.FirstOrDefault(one => fileName.EndsWith(one, StringComparison.Ordinal));

        return suffix is null ? string.Empty : fileName[..^suffix.Length];
    }

    /// <summary>The key as it is spelled in a file name.</summary>
    internal static string OnDisk(string key) => FileName.Safe(key);
}
