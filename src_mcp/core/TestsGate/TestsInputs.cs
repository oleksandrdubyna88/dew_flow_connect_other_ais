using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Core.TestsGate;

/// <summary>Which suite a test is in — told by the caller per test, never guessed from a name or a folder.</summary>
public enum TestSuite
{
    /// <summary>A realistic failure with a serious or likely consequence that should block a pull request.</summary>
    Critical,

    /// <summary>On demand: worth having, never worth blocking on.</summary>
    Additional,
}

/// <summary>One test of the change's inventory, as the caller claims it.</summary>
public sealed record TestEntry(string Name, TestSuite Suite, string File);

/// <summary>One acceptance check: what is checked, and whether Claude or a person does it (and, for a person, why an AI cannot).</summary>
public sealed record AcceptanceCheck(string Check, bool ByPerson, string Why);

/// <summary>
/// The owner's count rule for the tests gate (issue #1136), computed by code and never by a model: Additional tests never
/// outnumber Critical ones, and from <see cref="HalfFrom"/> Critical tests on they are at most half of them.
/// </summary>
public static class TestCountRule
{
    /// <summary>The Critical count from which Additional tests may be at most half of the Critical ones.</summary>
    public const int HalfFrom = 6;

    /// <summary>How many Additional tests <paramref name="critical"/> Critical tests allow.</summary>
    public static int LimitFor(int critical) => critical >= HalfFrom ? critical / 2 : critical;

    /// <summary>The refusal for a breach, or an empty string when the counts obey the rule.</summary>
    public static string Breach(int critical, int additional)
    {
        var limit = LimitFor(critical);
        if (additional <= limit)
        {
            return string.Empty;
        }

        return FormattableString.Invariant($"the test inventory breaks the count rule: {critical} Critical and {additional} Additional, and {critical} Critical allow at most ")
            + FormattableString.Invariant($"{limit} Additional (Additional never outnumber Critical; from {HalfFrom} Critical on, Additional are at most half of them). ")
            + "First check the inventory is the change's real one — a missing or misfiled entry is corrected in the inventory. Then delete or "
            + FormattableString.Invariant($"merge at least {additional - limit} Additional test(s) in the test files AND the inventory, and call review_tests again. ")
            + "Relabelling an Additional test as Critical to make room is what the reviewers check. No round was spent.";
    }
}

/// <summary>
/// The tests gate's inputs, validated before anything runs (issue #1136): the inventory, the definition of done and the
/// acceptance checks. A refusal names the first bad entry and the cure.
/// </summary>
public sealed record TestsInputs(IReadOnlyList<TestEntry> Tests, string DefinitionOfDone, IReadOnlyList<AcceptanceCheck> Acceptance)
{
    public const int MaxTests = 500;
    public const int MaxNameChars = 300;
    public const int MaxChecks = 100;
    public const int MaxCheckChars = 1000;
    public const int MaxDoneBytes = 16 * 1024;

    public int Critical => Tests.Count(t => t.Suite == TestSuite.Critical);

    public int Additional => Tests.Count(t => t.Suite == TestSuite.Additional);

    /// <summary>The inputs, or the sentence that refuses them — every check, the count rule last.</summary>
    public static (TestsInputs? Inputs, string Refusal) Parse(string tests, string definitionOfDone, string acceptance)
    {
        definitionOfDone ??= string.Empty;
        if (!ReviewScope.IsSubstantial(definitionOfDone) || Encoding.UTF8.GetByteCount(definitionOfDone) > MaxDoneBytes)
        {
            return (null, $"review_tests needs the definitionOfDone: the conditions that must be true when the work is done, at least {ReviewScope.Floor} "
                + $"characters and at most {MaxDoneBytes / 1024} KiB — the reviewers judge whether they guarantee the requirement and whether each one is "
                + "covered by a test or an acceptance check.");
        }

        var (entries, testsRefusal) = ParseTests(tests);
        if (testsRefusal.Length > 0)
        {
            return (null, testsRefusal);
        }

        var (checks, checksRefusal) = ParseChecks(acceptance);
        if (checksRefusal.Length > 0)
        {
            return (null, checksRefusal);
        }

        var inputs = new TestsInputs(entries, definitionOfDone.Trim(), checks);
        var breach = TestCountRule.Breach(inputs.Critical, inputs.Additional);

        return breach.Length > 0 ? (null, breach) : (inputs, string.Empty);
    }

    private static (IReadOnlyList<TestEntry> Entries, string Refusal) ParseTests(string json)
    {
        const string Shape = "`tests` is a JSON array of {\"name\": \"...\", \"suite\": \"critical\" | \"additional\", \"file\": \"...\" (optional)} — the tests of this change";
        if (!TryArray(json, out var array))
        {
            return ([], $"{Shape}; what was sent is not a JSON array.");
        }

        using (array)
        {
            var items = array!.RootElement.EnumerateArray().ToList();
            if (items.Count > MaxTests)
            {
                return ([], $"{Shape}; at most {MaxTests} entries, and {items.Count} were sent.");
            }

            var entries = new List<TestEntry>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < items.Count; i++)
            {
                var name = Text(items[i], "name").Trim();
                var suite = Text(items[i], "suite");
                var file = Text(items[i], "file").Trim();
                var wrong = name.Length == 0 || name.Length > MaxNameChars ? $"its name is blank or over {MaxNameChars} characters"
                    : !names.Add(name) ? "its name repeats an earlier entry's"
                    : suite is not ("critical" or "additional") ? "its suite is not \"critical\" or \"additional\""
                    : file.Length > MaxNameChars || IsOutsidePath(file) ? $"its file is over {MaxNameChars} characters, absolute, or has a '..' segment"
                    : string.Empty;
                if (wrong.Length > 0)
                {
                    return ([], $"{Shape}; entry {i} is refused: {wrong}.");
                }

                entries.Add(new TestEntry(name, suite == "critical" ? TestSuite.Critical : TestSuite.Additional, file));
            }

            return (entries, string.Empty);
        }
    }

    private static (IReadOnlyList<AcceptanceCheck> Checks, string Refusal) ParseChecks(string json)
    {
        const string Shape = "`acceptance` is a JSON array (it may be []) of {\"check\": \"...\", \"by\": \"claude\" | \"person\", \"why\": \"...\"} — "
            + "Claude does every check it can; a person check says in `why` what an AI cannot do here";
        if (!TryArray(json, out var array))
        {
            return ([], $"{Shape}; what was sent is not a JSON array.");
        }

        using (array)
        {
            var items = array!.RootElement.EnumerateArray().ToList();
            if (items.Count > MaxChecks)
            {
                return ([], $"{Shape}; at most {MaxChecks} entries, and {items.Count} were sent.");
            }

            var checks = new List<AcceptanceCheck>();
            for (var i = 0; i < items.Count; i++)
            {
                var check = Text(items[i], "check").Trim();
                var by = Text(items[i], "by");
                var why = Text(items[i], "why").Trim();
                var wrong = check.Length == 0 || check.Length > MaxCheckChars ? $"its check is blank or over {MaxCheckChars} characters"
                    : by is not ("claude" or "person") ? "its `by` is not \"claude\" or \"person\""
                    : by == "person" && why.Length == 0 ? "it is a person's check with no `why`"
                    : why.Length > MaxCheckChars ? $"its why is over {MaxCheckChars} characters"
                    : string.Empty;
                if (wrong.Length > 0)
                {
                    return ([], $"{Shape}; entry {i} is refused: {wrong}.");
                }

                checks.Add(new AcceptanceCheck(check, by == "person", why));
            }

            return (checks, string.Empty);
        }
    }

    private static bool TryArray(string json, out JsonDocument? array)
    {
        array = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            var parsed = JsonDocument.Parse(json);
            if (parsed.RootElement.ValueKind == JsonValueKind.Array)
            {
                array = parsed;
                return true;
            }

            parsed.Dispose();
        }
        catch (JsonException)
        {
        }

        return false;
    }

    /// <summary>A string field of an object, or empty — a field of another type is read as missing, so the check names it.</summary>
    private static string Text(JsonElement item, string field) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static bool IsOutsidePath(string file) =>
        file.Length > 0 && (Path.IsPathRooted(file) || file.StartsWith('/') || file.StartsWith('\\')
            || file.Split('/', '\\').Any(segment => segment == ".."));

    /// <summary>
    /// What the reviewers are told: the definition of done, the inventory with the count rule's result, the acceptance
    /// checks — each fenced as the caller's claims, which they reconcile with the change rather than believe.
    /// </summary>
    public string Section()
    {
        var text = new StringBuilder();
        text.Append("## The definition of done (the caller's claim)\n\n").Append(DefinitionOfDone).Append("\n\n");
        text.Append(FormattableString.Invariant($"## The test inventory (the caller's claim: {Critical} Critical, {Additional} Additional)\n\n"))
            .Append(FormattableString.Invariant($"The count rule was checked by the server and holds: {Critical} Critical allow at most {TestCountRule.LimitFor(Critical)} Additional. "))
            .Append("Do not recount; a test labelled Critical only to make room is a \"not really critical\" finding.\n\n");
        foreach (var test in Tests)
        {
            text.Append("- [").Append(test.Suite == TestSuite.Critical ? "critical" : "additional").Append("] ").Append(test.Name)
                .Append(test.File.Length > 0 ? $" ({test.File})" : string.Empty).Append('\n');
        }

        text.Append(Tests.Count == 0 ? "(no tests listed)\n" : string.Empty);
        text.Append("\n## The acceptance checks (the caller's claim)\n\n");
        foreach (var check in Acceptance)
        {
            text.Append(check.ByPerson ? "- [person] " : "- [claude] ").Append(check.Check)
                .Append(check.Why.Length > 0 ? $" — why: {check.Why}" : string.Empty).Append('\n');
        }

        text.Append(Acceptance.Count == 0 ? "(no acceptance checks listed)\n" : string.Empty);

        return text.Append('\n').ToString();
    }
}
