using System.Globalization;
using System.Text.RegularExpressions;

namespace CoaiMcp.Core.GateVariants;

/// <summary>
/// The two lines every plan declares (issue #1174, plan section 3): whether it changes what a person sees, and whether it
/// changes the architecture — each with a one-sentence reason. They decide which gates run after the plan stage.
/// </summary>
/// <param name="Ui">The plan says <c>UI change: yes</c>.</param>
/// <param name="UiReason">Its reason.</param>
/// <param name="Architecture">The plan says <c>Architecture change: yes</c>.</param>
/// <param name="ArchitectureReason">Its reason.</param>
public sealed record PlanDeclarations(bool Ui, string UiReason, bool Architecture, string ArchitectureReason)
{
    /// <summary>The reason shown on a gate page: the line of that gate.</summary>
    public string ReasonFor(GateKind gate) => gate == GateKind.Design ? UiReason : ArchitectureReason;

    /// <summary>Whether <paramref name="gate"/> runs for this plan.</summary>
    public bool Declares(GateKind gate) => gate == GateKind.Design ? Ui : Architecture;
}

/// <summary>
/// Reads the two declaration lines with a fixed pattern — deterministic, no model (plan section 3).
/// </summary>
/// <remarks>
/// <para>Fenced code blocks are removed first, so an example quoted in a fence never counts. A line counts when, after an
/// optional list marker and optional bold or italic marks around the key, it reads <c>UI change</c> or
/// <c>Architecture change</c>, a colon, <c>yes</c> or <c>no</c>, then a reason of at least <see cref="MinReasonWords"/>
/// words. Each key must appear exactly once: a key twice is refused with both line numbers, never "first match wins".</para>
/// <para>A missing line is refused rather than read as <c>no</c>: <c>no</c> by omission would let a plan skip both gates.</para>
/// </remarks>
public static partial class PlanDeclarationReader
{
    /// <summary>The fewest words a reason may have.</summary>
    public const int MinReasonWords = 3;

    /// <summary>The two lines a refusal shows, to be copied into the plan.</summary>
    public const string Example =
        "UI change: yes — <one sentence: what a person will see or do differently>\n"
        + "Architecture change: no — <one sentence: why no part, data store or data flow is new>";

    /// <summary>The declarations, or the refusal (an empty refusal means the declarations are set).</summary>
    public static (PlanDeclarations? Declarations, string Refusal) Read(string planText)
    {
        var lines = planText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var found = new Dictionary<string, List<(int Line, bool Yes, string Reason)>>(StringComparer.Ordinal)
        {
            ["ui"] = [],
            ["architecture"] = [],
        };
        var fence = string.Empty;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var opener = Fence().Match(line);
            if (opener.Success)
            {
                var marker = opener.Groups["marker"].Value;
                if (fence.Length == 0)
                {
                    fence = marker;
                    continue;
                }

                if (marker[0] == fence[0] && marker.Length >= fence.Length && line.Trim().Length == marker.Length)
                {
                    fence = string.Empty;
                    continue;
                }
            }

            if (fence.Length > 0)
            {
                continue;
            }

            var match = Declaration().Match(line);
            if (!match.Success)
            {
                continue;
            }

            var key = match.Groups["key"].Value.StartsWith("ui", StringComparison.OrdinalIgnoreCase) ? "ui" : "architecture";
            var reason = match.Groups["reason"].Value.Trim().TrimEnd('*', '_').Trim();
            found[key].Add((i + 1, match.Groups["answer"].Value.Equals("yes", StringComparison.OrdinalIgnoreCase), reason));
        }

        var problems = new List<string>();
        foreach (var (key, label) in new[] { ("ui", "UI change"), ("architecture", "Architecture change") })
        {
            var hits = found[key];
            if (hits.Count == 0)
            {
                problems.Add("the line '" + label + ": yes|no — <reason>' is missing");
            }
            else if (hits.Count > 1)
            {
                problems.Add("'" + label + "' is declared " + hits.Count.ToString(CultureInfo.InvariantCulture) + " times (lines "
                    + string.Join(", ", hits.Select(h => h.Line.ToString(CultureInfo.InvariantCulture))) + "); keep exactly one");
            }
            else if (Words(hits[0].Reason) < MinReasonWords)
            {
                problems.Add("'" + label + "' on line " + hits[0].Line.ToString(CultureInfo.InvariantCulture)
                    + " has no reason (at least " + MinReasonWords.ToString(CultureInfo.InvariantCulture) + " words)");
            }
        }

        if (problems.Count > 0)
        {
            return (null, "the plan must declare two lines, each once and with a one-sentence reason, outside code fences — "
                + string.Join("; ", problems) + ". Add them, for example:\n" + Example
                + "\nUI change: a screen, section, control or field is added, removed or moved. Architecture change: a new part, "
                + "process, tool, data store, owner of data, outside system or way data moves between parts. Text, colour or a "
                + "bug fix alone is 'no'. In a feature folder the lines may stand in any packed file, in feature.yaml as comments (# UI change: …). No round was spent.");
        }

        var ui = found["ui"][0];
        var architecture = found["architecture"][0];
        return (new PlanDeclarations(ui.Yes, ui.Reason, architecture.Yes, architecture.Reason), string.Empty);
    }

    /// <summary>
    /// The declarations of a feature folder's PACK: every file of it is one fenced section (<c>## path</c>, then the file inside a
    /// fence longer than any run of backticks in it), so the lines are read from the files' own text, their own fences still
    /// excluded — read from the pack as it stands, every line would be inside a fence.
    /// </summary>
    public static (PlanDeclarations? Declarations, string Refusal) ReadPack(string packText)
    {
        var inside = PackSection().Matches(packText.Replace("\r\n", "\n", StringComparison.Ordinal))
            .Select(section => section.Groups["body"].Value);
        return Read(string.Join("\n\n", inside));
    }

    private static int Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    [GeneratedRegex(@"^## [^\n]+\n\n(?<fence>`{3,})\n(?<body>.*?)\n?\k<fence>$", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex PackSection();

    [GeneratedRegex(@"^\s{0,3}(?<marker>`{3,}|~{3,})")]
    private static partial Regex Fence();

    [GeneratedRegex(@"^\s*(?:#{1,6}\s+)?(?:[-*+]\s+|\d+[.)]\s+)?(?:\*\*|__|\*|_)?(?<key>UI\s+change|Architecture\s+change)\s*(?::\s*(?:\*\*|__|\*|_)?|(?:\*\*|__|\*|_)?\s*:)\s*(?<answer>yes|no)\b\s*(?:\*\*|__|\*|_)?\s*(?:[—–\-:,.;]+\s*|\s+|$)(?<reason>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Declaration();
}
