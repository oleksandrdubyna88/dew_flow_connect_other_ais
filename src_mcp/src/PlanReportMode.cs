using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Server;

namespace CoaiMcp;

/// <summary>
/// <c>coai-mcp --plan-report &lt;feature-dir&gt; --json</c> — what each item of a plan cost the gate and the consultants, as ONE JSON object on stdout, read from the
/// rounds database, then exit 0 (v2 E3.S8; <c>v2/architecture/server.md</c> §21). The items are the folders of the feature found on disk; the numbers are the rounds,
/// consultations, questions and role jobs whose <c>workItem</c> names one of them.
/// </summary>
/// <remarks>
/// <para><b>A reader, and it never makes the data directory.</b> It opens <c>coai.db</c> read-only (<c>RoundCounts.OpenReadOnly</c>: no migration, no new file), and a
/// folder with no database, or a database an older server last wrote (no <c>work_item</c> column yet), answers every item as zeros. <c>Program.WriterModes</c> does not
/// hold it, and <c>AReaderModeNeverMakesTheDataDirectoryTests</c> runs it against a missing named root.</para>
/// <para><b>The items are read from folder NAMES, never from YAML</b> (a later epoch adds the YAML contract): an <c>epoch-N</c> folder is an epoch, an <c>eN-*</c> folder an
/// epic, an <c>sN-*</c> folder a story, a <c>tN-*</c> folder a task (an OLD task folder: since issue #1161 a story is the last level and nothing makes one, but the events of a
/// plan that has them are still counted), found by walking down from the feature folder through the items themselves and the <c>stories</c> and
/// <c>tasks</c> containers (a folder that is none of these, such as <c>archive</c>, is not walked into). The feature folder itself is the first item (<c>kind: feature</c>), because a plan gate may be about the whole. An item's <c>path</c> is what a caller sends as
/// <c>workItem</c>: relative to the repository's top level (the nearest folder above the feature folder holding <c>.git</c>), written with <c>/</c>.</para>
/// <para><b>What is counted, per item and for that item alone</b> (the keys of the item) — an epic's own numbers do not include its stories'. The numbers of the item AND of everything below it are the
/// <c>rollup</c> object (epoch 4 E5 s1 t2): computed again over the real events of the item and of every item below it, never a sum of the children's numbers, so an event on the parent itself is counted and
/// two events that overlap are counted once in the wall time. See <see cref="PlanTotals"/>; <c>roleJobs</c> counts the role jobs of the item and those that ended <c>succeeded</c>, and <c>sizeIn</c> and <c>sizeOut</c> are the
/// tokens of its rounds with a <c>known</c> flag (no record is no number, never a zero).
/// <c>rounds</c>: the rounds that ran (a <c>skipped</c> round launched nothing and is no round here); <c>gates</c>: the distinct (session, stage) they belong to — a plan gate
/// of three rounds and a code gate of two are 2 gates, 5 rounds; <c>cons</c> and <c>consask</c>: the consultation and question records; <c>firstUtc</c> and <c>lastUtc</c>: the
/// earliest start and the latest end of any of them; <c>wallSeconds</c>: the length of the UNION of their intervals, so a consultation running beside a round is counted
/// once. <b>An item with no events reports zeros</b> — every key present, the two instants the empty string — never a missing item.</para>
/// <para>An attributed event whose item is under the feature folder but matches no folder now (renamed, deleted, mistyped) is listed under <c>unlisted</c> in the same shape,
/// so a number never disappears for want of a folder.</para>
/// <para><b>Exit codes.</b> 0 with the object; <b>65</b> for the wrong arguments or a folder that is not one inside a git checkout (the sentence on stderr); <b>74</b> for
/// a database the disk will not read. Never 64 — that is "never heard of this mode", how a caller takes an older binary.</para>
/// </remarks>
internal static class PlanReportMode
{
    internal const string Usage = "--plan-report takes a feature folder and --json: coai-mcp --plan-report <feature-dir> --json";

    internal const string RoundKind = "round";
    internal const string ConsKind = "cons";
    internal const string ConsaskKind = "consask";
    internal const string JobKind = "job";

    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>One folder of the feature.</summary>
    internal sealed record Item(string Path, string Parent, string Kind, string Name);

    /// <summary>
    /// One attributed row of the database, reduced to what the report totals and what the status rule reads. The members below the first five are filled for the kinds that have them:
    /// <see cref="RecordId"/> is the row's own id, zero-padded for a round so that an ordinal comparison orders it; <see cref="Resolved"/> is a round whose caller has resolved it (<c>accepted</c> is -1 until then);
    /// <see cref="TokensIn"/> and <see cref="TokensOut"/> are null for a round that recorded no size.
    /// </summary>
    internal sealed record Event(string WorkItem, string Kind, string Group, DateTimeOffset? Start, DateTimeOffset? End)
    {
        internal string RecordId { get; init; } = string.Empty;

        internal string Stage { get; init; } = string.Empty;

        internal string Verdict { get; init; } = string.Empty;

        internal bool Resolved { get; init; }

        /// <summary>For a round: the latest time a finding of it was decided (<c>findings.resolved_utc</c>), or null when no finding of it has one.</summary>
        internal DateTimeOffset? DecidedAt { get; init; }

        internal string Role { get; init; } = string.Empty;

        internal string State { get; init; } = string.Empty;

        internal long? TokensIn { get; init; }

        internal long? TokensOut { get; init; }

        /// <summary>The checkout the record was made in, as the writer recorded it (a full path, or empty for an old record): which repository it is of (<see cref="PlanEvents"/>).</summary>
        internal string Checkout { get; init; } = string.Empty;

        /// <summary>The commit the record was made at (<c>head_sha</c>), or empty: what places a checkout that is gone.</summary>
        internal string Commit { get; init; } = string.Empty;
    }

    internal static int Run(string[] args, Func<string, string?> env, string workingDirectory, TextWriter output, Action<string> note)
    {
        var rest = args.Skip(1).ToList();
        if (rest.Count != 2 || rest.Count(one => one == "--json") != 1 || rest.Any(one => one.StartsWith("--", StringComparison.Ordinal) && one != "--json"))
        {
            note(Usage);

            // 65, NOT 64: this binary HAS the mode and is refusing the request.
            return 65; // EX_DATAERR
        }

        var folder = System.IO.Path.GetFullPath(rest.Single(one => one != "--json"), workingDirectory);
        if (!Directory.Exists(folder))
        {
            note($"--plan-report: {folder} is not a folder");

            return 65;
        }

        if (RepositoryRoot(folder) is not { } root)
        {
            note($"--plan-report: {folder} is not inside a git checkout, so an item has no path from the repository's top level to be named by");

            return 65;
        }

        try
        {
            output.WriteLine(Answer(PanelSettings.FromEnvironment(env).DataDir, root, folder));

            return 0;
        }
        catch (Exception e) when (Program.Unreadable(e))
        {
            note(Program.WhyUnreadable(e));

            return 74; // EX_IOERR
        }
    }

    /// <summary>The nearest folder at or above <paramref name="folder"/> that holds <c>.git</c> (a folder, or the file a worktree has), or null.</summary>
    internal static string? RepositoryRoot(string folder)
    {
        for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
        {
            var git = System.IO.Path.Combine(at.FullName, ".git");
            if (Directory.Exists(git) || File.Exists(git))
            {
                return at.FullName;
            }
        }

        return null;
    }

    /// <summary>The object, on one line.</summary>
    internal static string Answer(string dataDir, string repositoryRoot, string featureFolder)
    {
        var prefix = Relative(repositoryRoot, featureFolder);
        var read = PlanEvents.Of(dataDir, repositoryRoot, prefix);

        return Json(prefix, Items(repositoryRoot, featureFolder), read.Events, read.Left);
    }

    /// <summary>The object for <paramref name="items"/> over <paramref name="events"/> (this repository's, under the feature): the events are grouped by item once (<see cref="PlanEventIndex"/>).</summary>
    internal static string Json(string prefix, IReadOnlyList<Item> items, IReadOnlyList<Event> events, PlanEvents.LeftOut left)
    {
        var known = items.Select(item => item.Path).ToHashSet(StringComparer.Ordinal);
        var index = new PlanEventIndex(events);

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            json.WriteString("mode", "plan-report");
            json.WriteString("featureDir", prefix);
            json.WriteStartArray("items");
            foreach (var item in items)
            {
                WriteItem(json, item.Path, item.Parent, item.Kind, item.Name, index.Own(item.Path), index.Below(item.Path));
            }

            json.WriteEndArray();
            json.WriteStartArray("unlisted");
            foreach (var group in events.Where(e => !known.Contains(e.WorkItem)).GroupBy(e => e.WorkItem, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                WriteItem(json, group.Key, string.Empty, "unlisted", group.Key[(group.Key.LastIndexOf('/') + 1)..], [.. group], index.Below(group.Key));
            }

            json.WriteEndArray();
            left.Write(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    // ---------- the folders ----------

    /// <summary>The feature folder and every epoch, epic, story and task folder below it, parents before children, in the order a person numbers them.</summary>
    internal static List<Item> Items(string repositoryRoot, string featureFolder)
    {
        var root = Relative(repositoryRoot, featureFolder);
        var items = new List<Item> { new(root, string.Empty, "feature", System.IO.Path.GetFileName(featureFolder.TrimEnd(System.IO.Path.DirectorySeparatorChar, '/'))) };
        Walk(repositoryRoot, featureFolder, root, items);

        return items;
    }

    private static void Walk(string repositoryRoot, string folder, string parent, List<Item> items)
    {
        foreach (var child in Directory.EnumerateDirectories(folder).Select(path => new DirectoryInfo(path)).OrderBy(d => WorkNames.Number(d.Name)).ThenBy(d => d.Name, StringComparer.Ordinal))
        {
            // A symbolic link is never followed: a link inside the feature folder must not lead the walk out of it, or round in a circle.
            if (child.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            if (KindOf(child.Name) is { } kind)
            {
                var path = Relative(repositoryRoot, child.FullName);
                items.Add(new Item(path, parent, kind, child.Name));
                Walk(repositoryRoot, child.FullName, path, items);
            }
            else if (child.Name is "stories" or "tasks")
            {
                Walk(repositoryRoot, child.FullName, parent, items);
            }
        }
    }

    private static string? KindOf(string name) => WorkNames.KindOf(name) is { Length: > 0 } kind ? kind : null;

    internal static string Relative(string root, string path) =>
        System.IO.Path.GetRelativePath(root, path).Replace('\\', '/') is var relative && relative == "." ? string.Empty : relative;

    // ---------- one item ----------

    private static void WriteItem(Utf8JsonWriter json, string path, string parent, string kind, string name, IReadOnlyList<Event> own, IReadOnlyList<Event> below)
    {
        json.WriteStartObject();
        json.WriteString("path", path);
        json.WriteString("parent", parent);
        json.WriteString("kind", kind);
        json.WriteString("name", name);
        PlanTotals.Of(own).Write(json);
        json.WriteStartObject("rollup");
        PlanTotals.Of(below).Write(json);
        json.WriteEndObject();
        json.WriteEndObject();
    }

    /// <summary>The length of the union of the events' intervals: an event with no end, or an end before its start, is a point and adds nothing.</summary>
    internal static double WallSeconds(IEnumerable<Event> events) => Spans(events).Sum(span => (span.To - span.From).TotalSeconds);

    /// <summary>
    /// The union of the events' intervals, as spans in time order that do not touch: two events that overlap are one span. An event with no end, or an end before its start, is a point; a point
    /// inside a span adds nothing, and a point alone is no span.
    /// </summary>
    internal static List<(DateTimeOffset From, DateTimeOffset To)> Spans(IEnumerable<Event> events)
    {
        var intervals = events
            .Where(e => e.Start is not null)
            .Select(e => (Start: e.Start!.Value, End: e.End is { } end && end > e.Start ? end : e.Start.Value))
            .OrderBy(i => i.Start)
            .ToList();
        var spans = new List<(DateTimeOffset From, DateTimeOffset To)>();
        foreach (var (start, end) in intervals)
        {
            if (spans.Count > 0 && start <= spans[^1].To)
            {
                spans[^1] = (spans[^1].From, end > spans[^1].To ? end : spans[^1].To);
            }
            else
            {
                spans.Add((start, end));
            }
        }

        return [.. spans.Where(span => span.To > span.From)];
    }
}
