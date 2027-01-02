using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CoaiMcp.Core.GateVariants;

/// <summary>
/// Reads and checks a variants file (<c>shared/gate-variants.schema.json</c>, issue #1174 plan section 5): the same check
/// for <c>review_variants</c> and <c>show_variants</c>, so a file the reviewers read is a file the page can be built from.
/// </summary>
/// <remarks>
/// <para>Every markup and diagram is rebuilt here (<see cref="MarkupRebuild"/>) and only the rebuilt text is kept, so the
/// builder never sees what the agent wrote. Refused: a file over <see cref="MaxBytes"/>, a field missing or blank, markup that
/// is not well-formed XML, CSS that <see cref="CssCheck"/> refuses, a diagram block without <c>data-explain</c> (the owner
/// asked for an explanation on every block). Warned: a sentence over <see cref="LongSentenceWords"/> words, an arrow
/// without <c>data-explain</c>, a variant with no change mark, a key the schema does not know, a <c>data-goto</c> to a
/// screen that does not exist.</para>
/// <para>At most <see cref="MaxErrors"/> errors are reported: the drawer fixes them and sends the file again, and a list of
/// eighty is not easier to act on than ten.</para>
/// </remarks>
public static partial class GateVariantsReader
{
    /// <summary>The largest variants file, in UTF-8 bytes.</summary>
    public const int MaxBytes = 1024 * 1024;

    /// <summary>The most errors one refusal lists.</summary>
    public const int MaxErrors = 10;

    /// <summary>A sentence longer than this many words is a warning.</summary>
    public const int LongSentenceWords = 25;

    private static readonly string[] RootKeys =
        ["gate", "title", "problem", "whatChanges", "how", "affects", "newPage", "newSystem", "today", "variants", "comparison", "recommendation"];

    private static readonly string[] VariantKeys = ["id", "name", "summary", "good", "bad", "effort", "risk", "screens", "diagram"];

    private static readonly string[] TodayKeys = ["screens", "diagram"];

    private static readonly string[] ScreenKeys = ["name", "markup", "css"];

    private static readonly string[] ComparisonKeys = ["difference", "better", "worse", "tradeOffs", "why"];

    private static readonly string[] RecommendationKeys = ["variant", "why"];

    private sealed class Context(GateKind gate, bool wasShown)
    {
        public GateKind Gate { get; } = gate;

        /// <summary>The file was taken and shown by another version, and nobody can add to it now.</summary>
        public bool WasShown { get; } = wasShown;

        public List<string> Errors { get; } = [];
        public List<string> Warnings { get; } = [];
        public int Dropped { get; set; }
        public List<string> DroppedNames { get; } = [];

        public void Error(string path, string what)
        {
            if (Errors.Count < MaxErrors)
            {
                Errors.Add(path + ": " + what);
            }
        }

        public void Warn(string path, string what)
        {
            if (Warnings.Count < 20)
            {
                Warnings.Add(path + ": " + what);
            }
        }
    }

    /// <summary>The word the file's <c>gate</c> key uses for <paramref name="gate"/>.</summary>
    public static string Word(GateKind gate) => gate == GateKind.Design ? "design" : "architecture";

    /// <summary>Checks <paramref name="json"/> as a variants file for <paramref name="expected"/>.</summary>
    public static GateVariantsCheck Read(string json, GateKind expected) => Read(json, new Context(expected, wasShown: false));

    /// <summary>
    /// Checks a file that a version of this server has shown already (issue #1305). The markup is rebuilt and checked as ever. A text that an older version did not ask for may be missing, and is empty then.
    /// </summary>
    public static GateVariantsCheck ReadShown(string json, GateKind expected) => Read(json, new Context(expected, wasShown: true));

    private static GateVariantsCheck Read(string json, Context context)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxBytes)
        {
            context.Error("file", string.Create(CultureInfo.InvariantCulture, $"larger than {MaxBytes} bytes"));
            return new GateVariantsCheck(null, context.Errors, context.Warnings);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        }
        catch (JsonException e)
        {
            context.Error("file", "not valid JSON: " + e.Message);
            return new GateVariantsCheck(null, context.Errors, context.Warnings);
        }

        using (document)
        {
            GateVariantsFile? file;
            try
            {
                file = ReadRoot(document.RootElement, context);
            }
            catch (InvalidOperationException)
            {
                // A name or a string holding a lone surrogate (\uD800) parses, then cannot be read as text.
                context.Error("file", "a name or a string holds an invalid \\u escape (a lone surrogate)");
                return new GateVariantsCheck(null, context.Errors, context.Warnings);
            }

            return context.Errors.Count == 0
                ? new GateVariantsCheck(file, context.Errors, context.Warnings)
                : new GateVariantsCheck(null, context.Errors, context.Warnings);
        }
    }

    private static GateVariantsFile? ReadRoot(JsonElement root, Context context)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            context.Error("file", "must be a JSON object");
            return null;
        }

        UnknownKeys(root, RootKeys, "file", context);
        var gate = Text(root, "gate", "gate", context, sentences: false);
        if (gate.Length > 0 && gate != Word(context.Gate))
        {
            context.Error("gate", "is \"" + gate + "\", but this is the " + Word(context.Gate) + " gate");
        }

        var title = Text(root, "title", "title", context);
        // Asked for since issue #1254.
        var problem = context.WasShown && !root.TryGetProperty("problem", out _) ? string.Empty : Text(root, "problem", "problem", context);
        var whatChanges = Text(root, "whatChanges", "whatChanges", context);
        var how = Text(root, "how", "how", context);
        var affects = Text(root, "affects", "affects", context);

        var newKey = context.Gate == GateKind.Design ? "newPage" : "newSystem";
        var otherNewKey = context.Gate == GateKind.Design ? "newSystem" : "newPage";
        if (root.TryGetProperty(otherNewKey, out _))
        {
            context.Error(otherNewKey, "belongs to the " + (context.Gate == GateKind.Design ? "architecture" : "design") + " gate; use " + newKey);
        }

        var isNew = root.TryGetProperty(newKey, out var newValue) && newValue.ValueKind == JsonValueKind.True;
        GateView? today = null;
        if (root.TryGetProperty("today", out var todayElement))
        {
            if (isNew)
            {
                context.Error("today", newKey + " is true, so there is no today; remove one of the two");
            }
            else if (todayElement.ValueKind != JsonValueKind.Object)
            {
                context.Error("today", "must be an object");
            }
            else
            {
                UnknownKeys(todayElement, TodayKeys, "today", context);
                today = Picture(todayElement, "today", "today", "Today", context, card: null);
            }
        }
        else if (!isNew)
        {
            context.Error("today", "missing (or set " + newKey + ": true when it does not exist yet)");
        }

        var variants = Variants(root, context);
        var comparison = Comparison(root, context);
        var (recommended, recommendedWhy) = Recommendation(root, context);

        return new GateVariantsFile(
            context.Gate, title, problem, whatChanges, how, affects, today, variants, comparison, recommended, recommendedWhy,
            context.Dropped, context.DroppedNames);
    }

    private static List<GateView> Variants(JsonElement root, Context context)
    {
        var views = new List<GateView>();
        if (!root.TryGetProperty("variants", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            context.Error("variants", "missing (an array of 2 or 3 variants)");
            return views;
        }

        var count = array.GetArrayLength();
        if (count is < 2 or > 3)
        {
            context.Error("variants", string.Create(CultureInfo.InvariantCulture, $"has {count}; there must be 2 or 3"));
        }

        var index = 0;
        foreach (var item in array.EnumerateArray().Take(3))
        {
            var path = string.Create(CultureInfo.InvariantCulture, $"variants[{index}]");
            var expectedId = string.Create(CultureInfo.InvariantCulture, $"v{index + 1}");
            index++;
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Error(path, "must be an object");
                continue;
            }

            UnknownKeys(item, VariantKeys, path, context);
            var id = Text(item, "id", path + ".id", context, sentences: false);
            if (id.Length > 0 && id != expectedId)
            {
                context.Error(path + ".id", "is \"" + id + "\"; the variants are v1, v2, v3 in this order, so this one is " + expectedId);
            }

            var card = new Card(
                Text(item, "name", path + ".name", context),
                Text(item, "summary", path + ".summary", context),
                List(item, "good", path + ".good", context),
                List(item, "bad", path + ".bad", context),
                OneOf(item, "effort", path + ".effort", ["small", "medium", "large"], context),
                OneOf(item, "risk", path + ".risk", ["low", "medium", "high"], context));
            var view = Picture(item, path, expectedId, card.Name, context, card);
            if (view is not null)
            {
                views.Add(view);
            }
        }

        return views;
    }

    private sealed record Card(string Name, string Summary, IReadOnlyList<string> Good, IReadOnlyList<string> Bad, string Effort, string Risk);

    private static GateView? Picture(JsonElement element, string path, string id, string name, Context context, Card? card)
    {
        var screens = new List<GateScreen>();
        var diagram = string.Empty;
        var marks = 0;
        var errorsBefore = context.Errors.Count;

        if (context.Gate == GateKind.Design)
        {
            if (element.TryGetProperty("diagram", out _))
            {
                context.Error(path + ".diagram", "belongs to the architecture gate; a design picture is screens");
            }

            marks = Screens(element, path, screens, context);
        }
        else
        {
            if (element.TryGetProperty("screens", out _))
            {
                context.Error(path + ".screens", "belong to the design gate; an architecture picture is one diagram");
            }

            var svg = Text(element, "diagram", path + ".diagram", context, sentences: false);
            if (svg.Length > 0)
            {
                var rebuilt = MarkupRebuild.Diagram(svg);
                marks = Absorb(rebuilt, path + ".diagram", context);
                diagram = rebuilt.Html;
            }
        }

        if (card is not null && marks == 0 && context.Errors.Count == errorsBefore)
        {
            context.Warn(path, "has no data-change mark at all; mark what this variant adds, changes or removes");
        }

        return context.Errors.Count > errorsBefore
            ? null
            : new GateView(
                id,
                name,
                card?.Summary ?? string.Empty,
                card?.Good ?? [],
                card?.Bad ?? [],
                card?.Effort ?? string.Empty,
                card?.Risk ?? string.Empty,
                screens,
                diagram);
    }

    private static int Screens(JsonElement element, string path, List<GateScreen> screens, Context context)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (!element.TryGetProperty("screens", out var array) || array.ValueKind != JsonValueKind.Array || array.GetArrayLength() == 0)
        {
            context.Error(path + ".screens", "missing (an array of at least one screen)");
            return 0;
        }

        var marks = 0;
        var gotos = new List<string>();
        var index = 0;
        foreach (var screen in array.EnumerateArray())
        {
            var at = string.Create(CultureInfo.InvariantCulture, $"{path}.screens[{index}]");
            index++;
            if (screen.ValueKind != JsonValueKind.Object)
            {
                context.Error(at, "must be an object");
                continue;
            }

            UnknownKeys(screen, ScreenKeys, at, context);
            var name = Text(screen, "name", at + ".name", context, sentences: false);
            if (name.Length > 0 && !names.Add(name))
            {
                context.Error(at + ".name", "\"" + name + "\" is used twice in this picture");
            }

            var css = string.Empty;
            if (screen.TryGetProperty("css", out var cssElement))
            {
                css = cssElement.ValueKind == JsonValueKind.String ? cssElement.GetString() ?? string.Empty : string.Empty;
                var problem = CssCheck.Problem(css);
                if (problem.Length > 0)
                {
                    context.Error(at + ".css", "has " + problem);
                }
            }

            var markup = Text(screen, "markup", at + ".markup", context, sentences: false);
            if (markup.Length == 0)
            {
                continue;
            }

            var rebuilt = MarkupRebuild.Screen(markup);
            marks += Absorb(rebuilt, at + ".markup", context);
            gotos.AddRange(GotoTargets().Matches(rebuilt.Html).Select(m => System.Net.WebUtility.HtmlDecode(m.Groups["name"].Value)));
            screens.Add(new GateScreen(name, rebuilt.Html, css));
        }

        foreach (var target in gotos.Distinct(StringComparer.Ordinal).Where(t => !names.Contains(t)))
        {
            context.Warn(path + ".screens", "data-goto=\"" + target + "\" names no screen of this picture");
        }

        return marks;
    }

    private static int Absorb(RebuiltMarkup rebuilt, string path, Context context)
    {
        foreach (var problem in rebuilt.Problems)
        {
            context.Error(path, problem);
        }

        context.Dropped += rebuilt.Dropped;
        foreach (var name in rebuilt.DroppedNames.Where(n => !context.DroppedNames.Contains(n, StringComparer.Ordinal)).Take(10 - context.DroppedNames.Count))
        {
            context.DroppedNames.Add(name);
        }

        if (rebuilt.FlowsWithoutExplain > 0)
        {
            context.Warn(path, string.Create(CultureInfo.InvariantCulture, $"{rebuilt.FlowsWithoutExplain} arrow(s) without data-explain"));
        }

        return rebuilt.ChangeMarks;
    }

    private static GateComparison Comparison(JsonElement root, Context context)
    {
        if (!root.TryGetProperty("comparison", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            context.Error("comparison", "missing (difference, better, worse, tradeOffs, why)");
            return new GateComparison(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
        }

        UnknownKeys(element, ComparisonKeys, "comparison", context);
        return new GateComparison(
            Text(element, "difference", "comparison.difference", context),
            Text(element, "better", "comparison.better", context),
            Text(element, "worse", "comparison.worse", context),
            Text(element, "tradeOffs", "comparison.tradeOffs", context),
            Text(element, "why", "comparison.why", context));
    }

    private static (string Variant, string Why) Recommendation(JsonElement root, Context context)
    {
        if (!root.TryGetProperty("recommendation", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            context.Error("recommendation", "missing (variant, why)");
            return (string.Empty, string.Empty);
        }

        UnknownKeys(element, RecommendationKeys, "recommendation", context);
        var variant = Text(element, "variant", "recommendation.variant", context, sentences: false);
        var count = root.TryGetProperty("variants", out var array) && array.ValueKind == JsonValueKind.Array ? Math.Min(array.GetArrayLength(), 3) : 0;
        if (variant.Length > 0 && !Enumerable.Range(1, count).Any(n => variant == string.Create(CultureInfo.InvariantCulture, $"v{n}")))
        {
            context.Error("recommendation.variant", "\"" + variant + "\" is not one of the variants");
        }

        return (variant, Text(element, "why", "recommendation.why", context));
    }

    private static string Text(JsonElement element, string key, string path, Context context, bool sentences = true)
    {
        if (!element.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            context.Error(path, "missing or blank (a text)");
            return string.Empty;
        }

        var text = value.GetString()!.Trim();
        if (sentences)
        {
            LongSentences(text, path, context);
        }

        return text;
    }

    private static List<string> List(JsonElement element, string key, string path, Context context)
    {
        var items = new List<string>();
        if (!element.TryGetProperty(key, out var array) || array.ValueKind != JsonValueKind.Array || array.GetArrayLength() == 0)
        {
            context.Error(path, "missing or empty (a list of texts)");
            return items;
        }

        var index = 0;
        foreach (var item in array.EnumerateArray())
        {
            var at = string.Create(CultureInfo.InvariantCulture, $"{path}[{index}]");
            index++;
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
            {
                context.Error(at, "missing or blank (a text)");
                continue;
            }

            var text = item.GetString()!.Trim();
            LongSentences(text, at, context);
            items.Add(text);
        }

        return items;
    }

    private static string OneOf(JsonElement element, string key, string path, string[] allowed, Context context)
    {
        var value = Text(element, key, path, context, sentences: false);
        if (value.Length > 0 && !allowed.Contains(value, StringComparer.Ordinal))
        {
            context.Error(path, "is \"" + value + "\"; use " + string.Join(", ", allowed));
            return string.Empty;
        }

        return value;
    }

    private static void UnknownKeys(JsonElement element, string[] known, string path, Context context)
    {
        foreach (var property in element.EnumerateObject().Where(p => !known.Contains(p.Name, StringComparer.Ordinal)))
        {
            context.Warn(path, "unknown key \"" + property.Name + "\" is ignored");
        }
    }

    private static void LongSentences(string text, string path, Context context)
    {
        foreach (var sentence in SentenceEnd().Split(text))
        {
            var words = sentence.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            if (words > LongSentenceWords)
            {
                context.Warn(path, string.Create(CultureInfo.InvariantCulture, $"a sentence of {words} words; keep sentences under {LongSentenceWords + 1} words"));
                return;
            }
        }
    }

    [GeneratedRegex(@"(?<=[.!?;])\s+|\n")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\sdata-goto=""(?<name>[^""]*)""")]
    private static partial Regex GotoTargets();
}
