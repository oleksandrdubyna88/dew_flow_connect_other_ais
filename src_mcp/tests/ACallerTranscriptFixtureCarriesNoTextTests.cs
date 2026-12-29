using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The fixtures under <c>fixtures/caller-transcripts</c> are cut from real Claude Code sessions and PUBLISHED, so this class is
/// the privacy boundary of the repository's tests (research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E1.md, E1.S5).
/// EVERY file of every case is classified and validated — transcripts, metas, <c>rounds.json</c>, registry entries and the
/// manifest — and a file that is none of those fails by name. Every string is the sentinel, an allowlisted shape or an approved
/// vocabulary; every key is structural or <c>k&lt;n&gt;</c>; every path sits under a fixture root; every instant is on the
/// synthetic clock and every count is a small non-negative integer (a real timestamp or a real magnitude is a leak); no byte is a
/// carriage return; children join parents; the manifest's counts equal the files and its prose equals a pinned list.
/// </summary>
/// <remarks>
/// <para>No regex over emails or user names is hard-coded: the shape rule already refuses them, and a real name in a public test
/// file would itself be the leak.</para>
/// <para><b>The policy is pinned here, not only read.</b> <c>allowlist.json</c> is read by the cutter and by this class, so a
/// widened allowlist would widen both at once and every test would still pass. Two independent pins stop that:
/// <see cref="ApprovedAllowlistSha256"/> (any edit to the file must be matched by a deliberate edit of this constant, which a
/// reviewer sees in the same diff) and a probe that every shape, enum and vocabulary REJECTS a set of private-looking strings.
/// A hash alone is silent about WHAT was widened; the probe alone is silent about a harmless narrowing needing no review — together
/// the first makes widening deliberate and the second makes a careless widening fail even after the hash was updated.</para>
/// </remarks>
public sealed partial class ACallerTranscriptFixtureCarriesNoTextTests
{

    /// <summary>
    /// The folder of each case: SHORT, because a fixture path must stay under Windows' 260 characters when a checkout lives in a long
    /// folder (the coai server's review worktree is about 71 characters deep and git adds ".lock"). The human name lives in the manifest.
    /// Pinned here so a folder cannot be renamed, added or dropped without this list changing in the same diff.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> RequiredDirs = new Dictionary<string, string>
    {
        ["background-agent-across-round-start"] = "c01",
        ["message-as-several-lines"] = "c02",
        ["message-last-line-below-max"] = "c03",
        ["meta-without-model"] = "c04",
        ["missing-child-transcripts"] = "c05",
        ["model-switch-in-window"] = "c06",
        ["nested-agents"] = "c07",
        ["no-effort-lines"] = "c08",
        ["no-evidence-two-repositories"] = "c09",
        ["persistence-off"] = "c10",
        ["refused-agent-call"] = "c11",
        ["registry-and-variable-disagree"] = "c12",
        ["replay-same-round-twice"] = "c13",
        ["resumed-agent"] = "c14",
        ["second-gate-session-same-caller"] = "c15",
        ["skipped-round-between-recorded"] = "c16",
        ["two-repositories-one-session"] = "c17",
        ["work-before-open"] = "c18",
        ["write-into-submodule-and-scratchpad"] = "c19",
        ["writes-only-elsewhere"] = "c20",
    };

    private static string NameOfDir(string dir) => RequiredDirs.Where(p => p.Value == dir).Select(p => p.Key).DefaultIfEmpty(dir).First();

    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "fixtures", "caller-transcripts");
    private static readonly Regex Renamed = RenamedKey();
    private static readonly Regex Segment = MappedSegment();
    private static readonly Regex FixtureRoot = FixtureRootShape();
    private static readonly Regex Count = NonNegativeInteger();

    [GeneratedRegex(@"^k\d+\z")] private static partial Regex RenamedKey();
    [GeneratedRegex(@"^p[0-9]+([.][a-z0-9]{1,5})?\z")] private static partial Regex MappedSegment();
    [GeneratedRegex(@"^([A-Za-z]:/fixture|/fixture)/(repo-[a-z]|other|scratch)\z")] private static partial Regex FixtureRootShape();
    [GeneratedRegex(@"^(0|[1-9][0-9]*)\z")] private static partial Regex NonNegativeInteger();
    [GeneratedRegex(@"^projects/[^/]+/[^/]+\.jsonl\z")] private static partial Regex MainFilePath();
    [GeneratedRegex(@"^projects/[^/]+/[^/]+/subagents/agent-[0-9a-f]+\.jsonl\z")] private static partial Regex AgentFilePath();
    [GeneratedRegex(@"^projects/[^/]+/[^/]+/subagents/agent-[0-9a-f]+\.meta\.json\z")] private static partial Regex MetaFilePath();
    [GeneratedRegex(@"^sessions/[0-9]{1,9}\.json\z")] private static partial Regex RegistryFilePath();
    [GeneratedRegex(@"^projects/(?<slug>(-|[A-Z]--)fixture(-(repo-[a-z]|other|scratch)(-p[0-9]+)*)?)/(?<id>[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})(\.jsonl|/subagents/agent-[0-9a-f]{8,64}\.(jsonl|meta\.json))\z")]
    private static partial Regex WholeTranscriptPath();
    [GeneratedRegex(@"^2000-01-01T[0-9]{2}:[0-9]{2}:[0-9]{2}\.[0-9]{3}Z\z")] private static partial Regex SyntheticInstant();
    [GeneratedRegex(@"^[0-9a-f]{40}\z")] private static partial Regex ShaForty();
    [GeneratedRegex(@"^[A-Za-z]:/fixture/(repo-[a-z]|other)(/p[0-9]+)*\z")] private static partial Regex CheckoutShape();

    /// <summary>Output forms the cutter produces for remapped ids: lowercase hex after the prefix, so a typed word cannot pass as an id.</summary>
    private static readonly IReadOnlyDictionary<string, Regex> IdOutputForms = new Dictionary<string, Regex>
    {
        ["msgid"] = new(@"^msg_[0-9a-f]{8,64}\z"),
        ["toolid"] = new(@"^toolu_[0-9a-f]{8,80}\z"),
        ["uuid"] = new(@"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\z"),
        ["hexid"] = new(@"^[0-9a-f]{8,64}\z"),
    };

    // ---- the allowlist, read as the cutter reads it ------------------------------------------------------------------
    private sealed record Allowlist(string Sentinel, IReadOnlyDictionary<string, Regex> Shapes, IReadOnlyDictionary<string, Vocabulary> Vocabularies,
        IReadOnlyDictionary<string, string> Fields, IReadOnlySet<string> KeptKeys);

    private sealed record Vocabulary(IReadOnlySet<string> Builtin, Regex Rewritten);

    private static Regex Anchored(string source) => new(source.EndsWith('$') ? source[..^1] + @"\z" : source);

    private static readonly Regex NeverMatches = new("(?!)");

    private static Allowlist LoadAllowlist()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "allowlist.json")));
        var top = doc.RootElement;
        var fields = top.GetProperty("fields").EnumerateArray().ToDictionary(f => f.GetProperty("path").GetString()!, f => f.GetProperty("shape").GetString()!);
        var kept = fields.Keys.SelectMany(p => p.Split('.')).Select(s => s.Replace("[]", string.Empty)).ToHashSet();
        return new Allowlist(
            top.GetProperty("sentinel").GetString()!,
            top.GetProperty("shapes").EnumerateObject().ToDictionary(p => p.Name, p => Anchored(p.Value.GetString()!)),
            top.GetProperty("vocabularies").EnumerateObject().ToDictionary(p => p.Name, p => new Vocabulary(
                p.Value.GetProperty("builtin").EnumerateArray().Select(e => e.GetString()!).ToHashSet(),
                p.Value.TryGetProperty("rewritten", out var rewritten) ? Anchored(rewritten.GetString()!) : NeverMatches)),
            fields, kept);
    }

    // ---- the cases on disk -------------------------------------------------------------------------------------------
    private sealed record Case(string Name, string Dir, IReadOnlyList<string> Files)
    {
        public IReadOnlyList<string> MainFiles => Files.Where(f => MainFilePath().IsMatch(f)).ToList();
        public string Main => MainFiles.Count == 1 ? MainFiles[0] : string.Empty;
        public IEnumerable<string> AgentFiles => Files.Where(f => AgentFilePath().IsMatch(f));
        public IEnumerable<string> Metas => Files.Where(f => MetaFilePath().IsMatch(f));
        public IEnumerable<string> Registry => Files.Where(f => RegistryFilePath().IsMatch(f));
        public IEnumerable<string> TranscriptFiles => MainFiles.Concat(AgentFiles);
        public string Read(string relative) => File.ReadAllText(Path.Combine(Dir, relative));
        public IEnumerable<JsonDocument> Lines(string relative) =>
            Read(relative).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => JsonDocument.Parse(l)).ToList();
    }

    private static IReadOnlyList<Case> LoadCases() => Directory.GetDirectories(Root).OrderBy(d => d, StringComparer.Ordinal)
        .Select(d => new Case(NameOfDir(Path.GetFileName(d)), d, Directory.GetFiles(d, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(d, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToList())).ToList();

    // ---- the manifest ------------------------------------------------------------------------------------------------
    private sealed record ManifestCase(string Name, string Dir, string Serves, string Provenance, string Version, string Side, string PathStyle, bool HasTranscript, bool BreaksJoin,
        IReadOnlyList<string> FixtureRoots, IReadOnlyList<string> Checkouts, int AssistantLines, int DistinctMessageIds, int AgentFiles, int Metas, int AgentToolUses);

    private static IReadOnlyList<ManifestCase> LoadManifest()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "manifest.json")));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(c =>
        {
            var counts = c.GetProperty("counts");
            return new ManifestCase(c.GetProperty("name").GetString()!, c.GetProperty("dir").GetString()!, c.GetProperty("serves").GetString()!, c.GetProperty("provenance").GetString()!,
                c.GetProperty("version").GetString()!, c.GetProperty("side").GetString()!, c.GetProperty("pathStyle").GetString()!, c.GetProperty("hasTranscript").GetBoolean(),
                c.GetProperty("breaksJoin").GetBoolean(), c.GetProperty("fixtureRoots").EnumerateArray().Select(r => r.GetString()!).ToList(),
                c.GetProperty("checkouts").EnumerateArray().Select(r => r.GetString()!).ToList(),
                counts.GetProperty("assistantLines").GetInt32(), counts.GetProperty("distinctMessageIds").GetInt32(), counts.GetProperty("agentFiles").GetInt32(),
                counts.GetProperty("metas").GetInt32(), counts.GetProperty("agentToolUses").GetInt32());
        }).ToList();
    }

    /// <summary>The manifest entry of a case on disk; a case with none fails here, by name, instead of as an opaque "no matching element".</summary>
    private static ManifestCase ManifestOf(IEnumerable<ManifestCase> manifest, string name)
    {
        var found = manifest.Where(m => m.Name == name).ToList();
        found.Should().ContainSingle($"case '{name}' must be listed in manifest.json");
        return found[0];
    }

    // ---- the side-file schemas (rounds.json, registry entry, manifest): unknown members are violations ----------------
    private abstract record Node;
    private sealed record Obj(IReadOnlyDictionary<string, Node> Members) : Node;
    private sealed record Arr(Node Item) : Node;
    private sealed record Str(string Shape) : Node;
    private sealed record Num : Node;
    private sealed record Bool : Node;

    private sealed record Ctx(Allowlist List, IReadOnlyList<string> Roots, IReadOnlyCollection<string> CaseNames, long MaxCount);

    private delegate IEnumerable<string> SchemaValidator(Ctx ctx, JsonElement element, Node node, string path);

    /// <summary>One validator per node kind (a table, not a switch: each stays a small method).</summary>
    private static readonly IReadOnlyDictionary<Type, SchemaValidator> SchemaValidators = new Dictionary<Type, SchemaValidator>
    {
        [typeof(Obj)] = ValidateObject,
        [typeof(Arr)] = ValidateArray,
        [typeof(Str)] = ValidateStringNode,
        [typeof(Num)] = ValidateNumberNode,
        [typeof(Bool)] = ValidateBoolNode,
    };

    private static IEnumerable<string> Validate(Ctx ctx, JsonElement element, Node node, string path) =>
        SchemaValidators.TryGetValue(node.GetType(), out var validator) ? validator(ctx, element, node, path) : [$"'{path}': unknown schema node"];

    private static IEnumerable<string> ValidateArray(Ctx ctx, JsonElement element, Node node, string path) =>
        element.ValueKind != JsonValueKind.Array
            ? [$"'{path}' is not an array"]
            : element.EnumerateArray().SelectMany((e, i) => Validate(ctx, e, ((Arr)node).Item, $"{path}[{i}]")).ToList();

    private static IEnumerable<string> ValidateStringNode(Ctx ctx, JsonElement element, Node node, string path) =>
        element.ValueKind != JsonValueKind.String ? [$"'{path}' is not a string"] : ValidateString(ctx, element.GetString()!, ((Str)node).Shape, path);

    private static IEnumerable<string> ValidateNumberNode(Ctx ctx, JsonElement element, Node node, string path) =>
        element.ValueKind == JsonValueKind.Number && Count.IsMatch(element.GetRawText()) ? [] : [$"'{path}' is not a non-negative integer"];

    private static IEnumerable<string> ValidateBoolNode(Ctx ctx, JsonElement element, Node node, string path) =>
        element.ValueKind is JsonValueKind.True or JsonValueKind.False ? [] : [$"'{path}' is not a boolean"];

    private static IEnumerable<string> ValidateObject(Ctx ctx, JsonElement element, Node node, string path)
    {
        var obj = (Obj)node;
        if (element.ValueKind != JsonValueKind.Object) return [$"'{path}' is not an object"];
        var present = element.EnumerateObject().ToList();
        var unknown = present.Where(p => !obj.Members.ContainsKey(p.Name)).Select(p => $"'{path}' carries the unknown member '{Clip(p.Name)}'");
        var missing = obj.Members.Keys.Where(k => present.All(p => p.Name != k)).Select(k => $"'{path}' lacks the member '{k}'");
        var children = present.Where(p => obj.Members.ContainsKey(p.Name)).SelectMany(p => Validate(ctx, p.Value, obj.Members[p.Name], $"{path}.{p.Name}"));
        return unknown.Concat(missing).Concat(children).ToList();
    }

    /// <summary>The shapes only the side files use (everything else is an allowlist shape): a table, so the check is one lookup.</summary>
    private static readonly IReadOnlyDictionary<string, Func<Ctx, string, bool>> SideFileShapes = new Dictionary<string, Func<Ctx, string, bool>>
    {
        ["free"] = AnyText,
        ["enum-cases"] = IsCaseName,
        ["enum-dirs"] = IsCaseDir,
        ["sha40"] = IsShaForty,
        ["manifest-version"] = IsManifestVersion,
        ["fixture-root"] = IsFixtureRoot,
        ["checkout"] = IsCheckout,
    };

    private static bool AnyText(Ctx ctx, string value) => true;
    private static bool IsCaseName(Ctx ctx, string value) => ctx.CaseNames.Contains(value);
    private static bool IsCaseDir(Ctx ctx, string value) => RequiredDirs.Values.Contains(value);
    private static bool IsShaForty(Ctx ctx, string value) => ShaForty().IsMatch(value);
    private static bool IsManifestVersion(Ctx ctx, string value) => value == "none" || Accepts(ctx.List, "version", value, ctx.Roots);
    private static bool IsFixtureRoot(Ctx ctx, string value) => FixtureRoot.IsMatch(value);
    private static bool IsCheckout(Ctx ctx, string value) => CheckoutShape().IsMatch(value);

    private static bool SideFileShapeAccepts(Ctx ctx, string shape, string value) =>
        SideFileShapes.TryGetValue(shape, out var accepts) ? accepts(ctx, value) : Accepts(ctx.List, shape, value, ctx.Roots);

    private static IEnumerable<string> ValidateString(Ctx ctx, string value, string shape, string path) =>
        SideFileShapeAccepts(ctx, shape, value) ? [] : [$"'{path}' is '{Clip(value)}', which is not a {shape}"];

    // ---- the transcript walk -----------------------------------------------------------------------------------------
    private static string Clip(string text) => text.Length <= 60 ? text : text[..60] + "...";

    private static bool UnderRoot(string path, IEnumerable<string> roots)
    {
        var folded = path.Replace('\\', '/');
        return roots.Any(r => folded == r || folded.StartsWith(r + "/", StringComparison.Ordinal)) && folded.Split('/').Skip(3).All(Segment.IsMatch);
    }

    private static bool RelativeMapped(string value) => !value.StartsWith('/') && !value.Contains(':') && value.Replace('\\', '/').Split('/').All(Segment.IsMatch);

    private static bool IsFixturePath(string value, IReadOnlyList<string> roots) => UnderRoot(value, roots) || RelativeMapped(value);
    private static bool IsSyntheticInstant(string value, IReadOnlyList<string> roots) => SyntheticInstant().IsMatch(value);

    /// <summary>The allowlist shapes that are not a regex or a vocabulary: judged by the guard's own rules.</summary>
    private static readonly IReadOnlyDictionary<string, Func<string, IReadOnlyList<string>, bool>> BuiltinShapes = new Dictionary<string, Func<string, IReadOnlyList<string>, bool>>
    {
        ["fixture-path"] = IsFixturePath,
        ["iso-utc"] = IsSyntheticInstant,
    };

    private static bool EnumAccepts(string shape, string value) => shape[5..].Split('|').Contains(value);

    private static bool VocabularyAccepts(Vocabulary vocabulary, string value) => vocabulary.Builtin.Contains(value) || vocabulary.Rewritten.IsMatch(value);

    private static bool IdFormAccepts(string shape, string value) => !IdOutputForms.TryGetValue(shape, out var form) || form.IsMatch(value);

    private static bool PatternAccepts(Allowlist list, string shape, string value) =>
        list.Shapes.TryGetValue(shape, out var re) && re.IsMatch(value) && IdFormAccepts(shape, value);

    private static bool ShapeAccepts(Allowlist list, string shape, string value, IReadOnlyList<string> roots)
    {
        if (BuiltinShapes.TryGetValue(shape, out var builtin)) return builtin(value, roots);
        if (shape.StartsWith("enum:", StringComparison.Ordinal)) return EnumAccepts(shape, value);
        return list.Vocabularies.TryGetValue(shape, out var vocabulary) ? VocabularyAccepts(vocabulary, value) : PatternAccepts(list, shape, value);
    }

    private static bool Accepts(Allowlist list, string shape, string value, IReadOnlyList<string> roots) =>
        value == list.Sentinel || ShapeAccepts(list, shape, value, roots);

    /// <summary>Every violation in one JSON value; <paramref name="locked"/> is true below a renamed key, where nothing is allowlisted any more.</summary>
    private delegate IEnumerable<string> JsonWalker(Ctx ctx, JsonElement element, string path, bool locked);

    /// <summary>One walker per JSON value kind that can carry a violation (null, true and false cannot).</summary>
    private static readonly IReadOnlyDictionary<JsonValueKind, JsonWalker> Walkers = new Dictionary<JsonValueKind, JsonWalker>
    {
        [JsonValueKind.Object] = WalkObject,
        [JsonValueKind.Array] = WalkArray,
        [JsonValueKind.String] = WalkString,
        [JsonValueKind.Number] = WalkNumber,
    };

    private static IEnumerable<string> Walk(Ctx ctx, JsonElement element, string path, bool locked) =>
        Walkers.TryGetValue(element.ValueKind, out var walker) ? walker(ctx, element, path, locked) : [];

    private static IEnumerable<string> WalkObject(Ctx ctx, JsonElement element, string path, bool locked) =>
        element.EnumerateObject().SelectMany(p => WalkProperty(ctx, p, path, locked)).ToList();

    private static IEnumerable<string> WalkArray(Ctx ctx, JsonElement element, string path, bool locked) =>
        element.EnumerateArray().SelectMany(e => Walk(ctx, e, path + "[]", locked)).ToList();

    private static IEnumerable<string> WalkString(Ctx ctx, JsonElement element, string path, bool locked) => CheckString(ctx, element.GetString()!, path, locked);

    private static IEnumerable<string> WalkNumber(Ctx ctx, JsonElement element, string path, bool locked) => CheckNumber(ctx, element, path, locked);

    private static bool IsStructural(Ctx ctx, string name, bool locked) => !locked && ctx.List.KeptKeys.Contains(name);

    private static string ChildPath(string path, string name) => path.Length == 0 ? name : path + "." + name;

    /// <summary>Below a renamed key, or one that is not structural, nothing is allowlisted any more.</summary>
    private static bool LocksBelow(Ctx ctx, string name, bool locked) => locked || Renamed.IsMatch(name) || !IsStructural(ctx, name, locked);

    private static IEnumerable<string> KeyViolation(Ctx ctx, string name, string path, bool locked) =>
        Renamed.IsMatch(name) || IsStructural(ctx, name, locked) ? [] : [$"key '{Clip(name)}' under '{path}' is neither a structural key nor k<n>"];

    private static IEnumerable<string> WalkProperty(Ctx ctx, JsonProperty property, string path, bool locked) =>
        KeyViolation(ctx, property.Name, path, locked).Concat(Walk(ctx, property.Value, ChildPath(path, property.Name), LocksBelow(ctx, property.Name, locked))).ToList();

    private static IEnumerable<string> CheckSentinel(Ctx ctx, string value, string path) =>
        value == ctx.List.Sentinel ? [] : [$"'{path}' is '{Clip(value)}', not the sentinel"];

    private static string ShapeMessage(string shape, string path, string value) =>
        shape == "iso-utc" ? $"'{path}' is '{Clip(value)}', which is not on the synthetic clock" : $"'{path}' is '{Clip(value)}', which is not a {shape}";

    private static IEnumerable<string> CheckShaped(Ctx ctx, string value, string path, string shape) =>
        Accepts(ctx.List, shape, value, ctx.Roots) ? [] : [ShapeMessage(shape, path, value)];

    private static bool IsAllowlisted(Ctx ctx, string path, bool locked, out string shape)
    {
        shape = string.Empty;
        return !locked && ctx.List.Fields.TryGetValue(path, out shape!);
    }

    private static IEnumerable<string> CheckString(Ctx ctx, string value, string path, bool locked) =>
        IsAllowlisted(ctx, path, locked, out var shape) ? CheckShaped(ctx, value, path, shape) : CheckSentinel(ctx, value, path);

    private static bool IsIntPath(Ctx ctx, string path, bool locked) => !locked && ctx.List.Fields.TryGetValue(path, out var shape) && shape == "int";

    private static long CountLimit(Ctx ctx, string path) => path == "spawnDepth" ? 10 : ctx.MaxCount;

    private static IEnumerable<string> MagnitudeViolation(Ctx ctx, string raw, string path)
    {
        var limit = CountLimit(ctx, path);
        return long.Parse(raw) <= limit ? [] : [$"'{path}' is {Clip(raw)}, a real magnitude: a count is a rank and never exceeds {limit}"];
    }

    private static IEnumerable<string> NumberViolation(Ctx ctx, string raw, string path, bool locked)
    {
        if (!IsIntPath(ctx, path, locked)) return [$"'{path}' holds the number {Clip(raw)} where only 0 is allowed"];
        return Count.IsMatch(raw) ? MagnitudeViolation(ctx, raw, path) : [$"'{path}' is {Clip(raw)}, not a non-negative integer"];
    }

    private static IEnumerable<string> CheckNumber(Ctx ctx, JsonElement number, string path, bool locked)
    {
        var raw = number.GetRawText();
        return raw == "0" ? [] : NumberViolation(ctx, raw, path, locked);
    }

    private static IEnumerable<string> Violations(Func<Allowlist, Case, ManifestCase, IEnumerable<string>> check)
    {
        var list = LoadAllowlist();
        var manifest = LoadManifest();
        return LoadCases().SelectMany(c => check(list, c, ManifestOf(manifest, c.Name))).ToList();
    }

    private static JsonElement Member(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;

    private static string RootOf(string checkout) => string.Join('/', checkout.Split('/').Take(3));

    // ---- the relations the cases exist for: a regeneration that loses one must fail, not pass vacuously -------------------
    // A round's window is [the gate session's open or the previous round's start, this round's start): evidence only BEFORE the start.

    private sealed record Window(string Case, string Repo, int Round, string Lo, string Hi);

    private sealed record Line(string At, JsonElement Json);

    /// <summary>The write tools: the cutter's <c>WRITE_TOOLS</c> in <c>scripts/lib/transcript-sanitise.mjs</c> is held equal to this list by <see cref="TheCuttersWriteToolsAreTheGuardsTests"/>.</summary>
    internal static readonly string[] WriteTools = ["Write", "Edit", "MultiEdit", "NotebookEdit"];
}
