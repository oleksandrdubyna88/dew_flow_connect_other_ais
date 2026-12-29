using System.Globalization;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Roles;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server.Work;

/// <summary>One finding of a round, as the run keeps it: the id the resolver answers by, the severity word, the title (already through the redaction pass) and the fingerprint of the finding as the SESSION holds it (empty when none was recorded; a fingerprint is 64 lowercase hex digits).</summary>
internal sealed record PendingFinding(string Id, string Severity, string Title, string Fingerprint = "");

/// <summary>One try of the resolver for a pending resolution: its job, when it started, when it ended (empty while it is live), and how it ended (empty while it is live).</summary>
internal sealed record ResolverAttempt(string JobId, string StartedAt, string EndedAt, string Outcome);

/// <summary>The state of the resolver for a pending resolution: the attempts, the last answer it gave, and when it was first asked (empty before).</summary>
internal sealed record ResolverState(IReadOnlyList<ResolverAttempt> Attempts, string LastAnswer, string FirstAskedAt)
{
    public static ResolverState None { get; } = new([], string.Empty, string.Empty);
}

/// <summary>A round that awaits its resolve: the file <c>work/pending/&lt;task&gt;.json</c> of a run's job folder. <c>RejectionCount</c> is how many rejections the session held at the end of the round: the rejections after it are the ones made for this round.</summary>
internal sealed record PendingResolution(
    string Task, string Branch, string Commit, string Session, int Round, string Verdict, IReadOnlyList<PendingFinding> Findings, string At, ResolverState Resolver, string Scope = "", int RejectionCount = 0);

/// <summary>One decision of a resolution: the finding id, <c>accept</c> or <c>reject</c>, and the reason.</summary>
internal sealed record ResolvedDecision(string Id, string Decision, string Reason);

/// <summary>Who resolved a round.</summary>
internal static class ResolvedBy
{
    public const string Main = "main";
    public const string Resolver = "resolver";
    public const string GoodEnough = "good_enough";
}

/// <summary>The terminal record of a round: <c>work/resolved/&lt;task&gt;-&lt;round&gt;.json</c>.</summary>
internal sealed record ResolutionRecord(
    string Task, int Round, string By, string At, string Branch, string Commit, string Session, IReadOnlyList<ResolvedDecision> Decisions, IReadOnlyList<PendingFinding> Open);

/// <summary>The pending resolutions of a run, and the names of the files that could not be read.</summary>
internal sealed record PendingList(IReadOnlyList<PendingResolution> Pending, IReadOnlyList<string> NotReadable);

/// <summary>The resolution records of a run, and the names of the files that could not be read.</summary>
internal sealed record ResolvedList(IReadOnlyList<ResolutionRecord> Resolved, IReadOnlyList<string> NotReadable);

/// <summary>What a close did.</summary>
internal abstract record CloseResult
{
    private CloseResult()
    {
    }

    /// <summary>The record was written (it was not there) and the pending file removed.</summary>
    public sealed record Closed(ResolutionRecord Record) : CloseResult;

    /// <summary>The round had its record already: nothing was written, the pending file (if any) was removed. The record is the first one's.</summary>
    public sealed record AlreadyResolved(ResolutionRecord Record) : CloseResult;

    /// <summary>Nothing was pending for the task and no record was found: not an error.</summary>
    public sealed record NothingPending : CloseResult;

    /// <summary>The pending file is there and does not parse: nothing was written and nothing was removed.</summary>
    public sealed record NotReadable(string Name) : CloseResult;

    /// <summary>The task is not of the strict shape, or a value of the call is not fit: nothing was done.</summary>
    public sealed record Refused(string Sentence) : CloseResult;
}

/// <summary>
/// The pending resolutions and the resolution records of ONE run — the files <c>work/pending/&lt;task&gt;.json</c> and <c>work/resolved/&lt;task&gt;-&lt;round&gt;.json</c> of the run's job folder (epoch 3 E5 s4 t2; spec F).
/// </summary>
/// <remarks>
/// <para><b>The task name.</b> A task of a run is a story of the plan (the last level, issue #1161): its node, three ids of the plan's own shapes joined by <c>/</c> (<c>epoch-3/e5-work-scheduler/s4-gate-and-resolver</c>), at most <see cref="MaxTaskLength"/> characters. In a file name the <c>/</c> is a <c>.</c>: no
/// id has one, so the name reads back to the node and holds nothing that could leave the folder. A name that is not of that shape is refused before any file is made.</para>
/// <para><b>Whole or not at all.</b> A pending file is written through <see cref="AtomicFile"/> (a temporary file and a rename). A resolution record is written to a temporary file and moved into place without replacing: the FIRST record of a round stands, and a second writer finds it.</para>
/// <para><b>The record first</b> (plan gate F4). <see cref="Close"/> writes the record, and only then removes the pending file. A process that ends between the two leaves both; the next reader (<see cref="List"/>, <see cref="Close"/>) finds the record, removes the pending file and does not
/// resolve the round again. A process that ends before the record leaves the round pending.</para>
/// <para><b>Nothing is dropped and nothing is followed.</b> A file that does not parse, is over <see cref="MaxFileBytes"/>, is a link, or holds another task than its name says is listed as not readable, with its name, and stays where it is. Every text goes through the redaction pass before it is written.</para>
/// </remarks>
internal sealed class PendingResolutions(string jobFolder, TimeProvider clock)
{
    /// <summary>The most bytes of one file that is read; a larger one is not readable.</summary>
    public const int MaxFileBytes = 512 * 1024;

    /// <summary>The longest task name.</summary>
    public const int MaxTaskLength = 200;

    private const int MostRound = 9999;
    private const int MostFindings = 500;
    private const int TitleLimit = 500;
    private const int ReasonLimit = 2000;
    private const int ScopeLimit = 24_000;
    private const string Json = ".json";

    public string Folder => jobFolder;

    /// <summary>A seam for a test: told <c>before-record</c>, <c>record-written</c> and <c>pending-removed</c> in a close, in that order. A test ends the "process" by throwing from it.</summary>
    internal Action<string> Step { get; init; } = _ => { };

    /// <summary>
    /// The fence of the run that owns this folder (epoch 3 E5 s5 t2 d6, C11): every write of a pending file and of a resolution record runs as one step of it, with the compare of the generation. Null for a reader that writes nothing of the run (a test of the files alone). A write the fence refuses was NOT made, and the answer says so.
    /// </summary>
    internal IWorkFence? Fence { get; init; }

    private string PendingDir => Path.Combine(jobFolder, "work", "pending");

    private string ResolvedDir => Path.Combine(jobFolder, "work", "resolved");

    /// <summary>True for a story node of the strict shape: <c>epoch-N/eN-x/sN-x</c>, each by its own pattern, in printable ASCII (a story is the unit of a run, issue #1161).</summary>
    public static bool IsStoryNode(string task)
    {
        if (task is null || task.Length == 0 || task.Length > MaxTaskLength)
        {
            return false;
        }

        var parts = task.Split('/');

        return parts.Length == 3
            && WorkTables.IsId(WorkTables.EpochIdPattern, parts[0])
            && WorkTables.IsId(WorkTables.EpicIdPattern, parts[1])
            && WorkTables.IsId(WorkTables.StoryIdPattern, parts[2]);
    }

    public string PendingFile(string task) => Path.Combine(PendingDir, Stem(task) + Json);

    public string ResolvedFile(string task, int round) =>
        round is >= 1 and <= MostRound
            ? Path.Combine(ResolvedDir, $"{Stem(task)}-{round.ToString(CultureInfo.InvariantCulture)}{Json}")
            : throw new ArgumentOutOfRangeException(nameof(round), $"a round is 1 to {MostRound}");

    private static string Stem(string task) =>
        IsStoryNode(task) ? task.Replace('/', '.') : throw new ArgumentException("the task is not a story node of the plan: epoch-N/eN-x/sN-x", nameof(task));

    // ---------- the pending file ----------

    /// <summary>Writes the pending file of a round. The empty string when it was written; else the sentence that refuses it (nothing was written).</summary>
    public string Write(PendingResolution resolution)
    {
        if (Refusal(resolution) is { Length: > 0 } refused)
        {
            return refused;
        }

        if (File.Exists(ResolvedFile(resolution.Task, resolution.Round)))
        {
            return $"the round {resolution.Round} of {resolution.Task} has its resolution record: it is not made pending again";
        }

        var clean = Cleaned(resolution);

        return Fenced("the pending file", () =>
        {
            Directory.CreateDirectory(PendingDir);
            AtomicFile.Write(PendingFile(clean.Task), JsonSerializer.Serialize(clean, ResolutionJsonContext.Default.PendingResolution), AtomicFile.SharingRetry);
        });
    }

    /// <summary>The pending resolution of a task, or null when there is none or it cannot be read.</summary>
    public PendingResolution? Read(string task) =>
        IsStoryNode(task) && ReadPending(PendingFile(task), task) is Parsed<PendingResolution> parsed ? parsed.Value : null;

    /// <summary>Changes the pending resolution of a task (the resolver's state, mostly). False when there is none that can be read, or the change is refused.</summary>
    public bool Update(string task, Func<PendingResolution, PendingResolution> change) =>
        Read(task) is { } current && Write(change(current)).Length == 0;

    /// <summary>
    /// Writes the pending file, and only then waits (P3): a process that ends at the wait has left the file. A refused write throws and never waits.
    /// </summary>
    public async Task<T> WaitingAsync<T>(PendingResolution resolution, Func<Task<T>> wait)
    {
        if (Write(resolution) is { Length: > 0 } refused)
        {
            throw new ArgumentException(refused, nameof(resolution));
        }

        return await wait();
    }

    /// <summary>Every pending file of the run, whatever the state of the run: the rounds that await their resolve, and the names of the files that cannot be read. A pending file whose round has its record is removed here, and is not listed.</summary>
    public PendingList List(bool removeResolved = true)
    {
        var pending = new List<PendingResolution>();
        var unreadable = new List<string>();
        foreach (var file in Names(PendingDir))
        {
            var name = Path.GetFileName(file);
            if (TaskOf(name) is not { } task || ReadPending(file, task) is not Parsed<PendingResolution> parsed)
            {
                unreadable.Add(name);

                continue;
            }

            if (ReadRecord(ResolvedFile(task, parsed.Value.Round), task, parsed.Value.Round) is Parsed<ResolutionRecord>)
            {
                if (removeResolved)
                {
                    _ = Fenced("the pending file", () => Remove(file));
                }

                continue;
            }

            pending.Add(parsed.Value);
        }

        return new PendingList(pending, unreadable);
    }

    // ---------- the records ----------

    /// <summary>Every resolution record of the run, in the order of their names, and the names of the files that cannot be read.</summary>
    public ResolvedList Resolved()
    {
        var records = new List<ResolutionRecord>();
        var unreadable = new List<string>();
        foreach (var file in Names(ResolvedDir))
        {
            var name = Path.GetFileName(file);
            if (TaskAndRoundOf(name) is not var (task, round) || ReadRecord(file, task, round) is not Parsed<ResolutionRecord> parsed)
            {
                unreadable.Add(name);

                continue;
            }

            records.Add(parsed.Value);
        }

        return new ResolvedList(records, unreadable);
    }

    /// <summary>
    /// Closes the round of <paramref name="task"/>: the resolution record first, then the removal of the pending file (plan gate F4). <paramref name="decisions"/> are the findings decided; <paramref name="open"/> are the findings a <c>good_enough</c> leaves open (each one, by id) and
    /// are never recorded as rejected. A round that has its record already is not written again: the record that is there is the answer.
    /// </summary>
    public CloseResult Close(string task, string by, IReadOnlyList<ResolvedDecision> decisions, IReadOnlyList<PendingFinding> open)
    {
        if (!IsStoryNode(task))
        {
            return new CloseResult.Refused("the task is not a story node of the plan: epoch-N/eN-x/sN-x");
        }

        if (by is not (ResolvedBy.Main or ResolvedBy.Resolver or ResolvedBy.GoodEnough))
        {
            return new CloseResult.Refused($"a round is resolved by {ResolvedBy.Main}, {ResolvedBy.Resolver} or {ResolvedBy.GoodEnough}, not by '{by}'");
        }

        var file = PendingFile(task);
        if (!File.Exists(file))
        {
            return new CloseResult.NothingPending();
        }

        if (ReadPending(file, task) is not Parsed<PendingResolution> parsed)
        {
            return new CloseResult.NotReadable(Path.GetFileName(file));
        }

        var pending = parsed.Value;
        var recordFile = ResolvedFile(task, pending.Round);
        if (File.Exists(recordFile))
        {
            return ReadRecord(recordFile, task, pending.Round) is Parsed<ResolutionRecord> found
                ? Finished(file, new CloseResult.AlreadyResolved(found.Value))
                : new CloseResult.NotReadable(Path.GetFileName(recordFile));
        }

        if (Unfit(pending, by, decisions, open) is { Length: > 0 } unfit)
        {
            return new CloseResult.Refused(unfit);
        }

        Step("before-record");
        var record = RecordOf(pending, by, decisions, open);
        var wrote = false;
        if (Fenced("the resolution record", () =>
        {
            Directory.CreateDirectory(ResolvedDir);
            wrote = WriteNew(recordFile, JsonSerializer.Serialize(record, ResolutionJsonContext.Default.ResolutionRecord));
        }) is { Length: > 0 } notWritten)
        {
            return new CloseResult.Refused(notWritten);
        }

        if (!wrote)
        {
            // another writer's record came first: it stands
            return ReadRecord(recordFile, task, pending.Round) is Parsed<ResolutionRecord> first
                ? Finished(file, new CloseResult.AlreadyResolved(first.Value))
                : new CloseResult.NotReadable(Path.GetFileName(recordFile));
        }

        Step("record-written");

        return Finished(file, new CloseResult.Closed(record));
    }

    /// <summary>Runs <paramref name="write"/> as one step of the run's fence when there is one: empty when it ran, else the sentence (it did NOT run).</summary>
    private string Fenced(string what, Action write)
    {
        if (Fence is null)
        {
            write();

            return string.Empty;
        }

        return Fence.Step(() =>
        {
            write();

            return true;
        }) is FenceStep<bool>.Refused refused ? $"{what} was not written: {refused.Sentence}" : string.Empty;
    }

    private CloseResult Finished(string pendingFile, CloseResult result)
    {
        // A removal the fence refuses is left for the next reader: the record is there, and a pending file with a record is removed by whoever reads it next.
        _ = Fenced("the pending file", () => Remove(pendingFile));
        Step("pending-removed");

        return result;
    }

    private ResolutionRecord RecordOf(PendingResolution pending, string by, IReadOnlyList<ResolvedDecision> decisions, IReadOnlyList<PendingFinding> open)
    {
        var openIds = open.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);

        return new ResolutionRecord(
            pending.Task,
            pending.Round,
            by,
            clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture),
            pending.Branch,
            pending.Commit,
            pending.Session,
            [.. decisions.Select(d => new ResolvedDecision(d.Id, d.Decision, Redaction.SafeText(d.Reason, ReasonLimit)))],
            by == ResolvedBy.GoodEnough ? [.. pending.Findings.Where(f => openIds.Contains(f.Id))] : []);
    }

    /// <summary>The sentence that refuses a close, or empty: decisions and open findings must be findings of the round, and a good_enough names the findings it leaves open.</summary>
    private static string Unfit(PendingResolution pending, string by, IReadOnlyList<ResolvedDecision> decisions, IReadOnlyList<PendingFinding> open)
    {
        var ids = pending.Findings.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        if (decisions.FirstOrDefault(d => !ids.Contains(d.Id)) is { } stranger)
        {
            return $"the decision names '{Printable(stranger.Id)}', which is no finding of the round";
        }

        if (decisions.Any(d => d.Decision is not ("accept" or "reject")))
        {
            return "a decision is accept or reject";
        }

        if (open.FirstOrDefault(f => !ids.Contains(f.Id)) is { } unknown)
        {
            return $"the open finding '{Printable(unknown.Id)}' is no finding of the round";
        }

        return by == ResolvedBy.GoodEnough && open.Count == 0 && pending.Findings.Count > 0
            ? "a good_enough names the findings it leaves open: none was given"
            : string.Empty;
    }

    // ---------- the files ----------

    /// <summary>A parse of a file that is there and fit.</summary>
    private sealed record Parsed<T>(T Value);

    /// <summary>The <c>*.json</c> files of a folder, by name; none when the folder is not there. A temporary file of a write in progress is not one.</summary>
    private static IReadOnlyList<string> Names(string folder) =>
        Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, "*" + Json).Order(StringComparer.Ordinal)] : [];

    private static Parsed<PendingResolution>? ReadPending(string file, string task) =>
        TextOf(file) is { } text && TryParse(text, ResolutionJsonContext.Default.PendingResolution) is { } value && value.Task == task && IsFit(value) ? new Parsed<PendingResolution>(Normal(value)) : null;

    private static Parsed<ResolutionRecord>? ReadRecord(string file, string task, int round) =>
        TextOf(file) is { } text && TryParse(text, ResolutionJsonContext.Default.ResolutionRecord) is { } value && value.Task == task && value.Round == round && IsFit(value) ? new Parsed<ResolutionRecord>(Normal(value)) : null;

    private static T? TryParse<T>(string text, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info)
        where T : class
    {
        try
        {
            if (HasDoubledMember(text))
            {
                return null;
            }

            return JsonSerializer.Deserialize(text, info);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>True when an object of the text has a member twice (the JSON library keeps the last one and says nothing), or the text cannot be walked: such a file is not read (E5-S28).</summary>
    private static bool HasDoubledMember(string text)
    {
        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text));
            var names = new Stack<HashSet<string>>();
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        names.Push(new HashSet<string>(StringComparer.Ordinal));
                        break;
                    case JsonTokenType.EndObject:
                        names.Pop();
                        break;
                    case JsonTokenType.PropertyName:
                        if (!names.Peek().Add(reader.GetString() ?? string.Empty))
                        {
                            return true;
                        }

                        break;
                }
            }

            return false;
        }
        catch (JsonException)
        {
            return false; // the parse refuses it
        }
        catch (InvalidOperationException)
        {
            return true; // a name that is not valid UTF-16
        }
    }

    /// <summary>A pending file that parsed is FIT when no member is null (a member that is left out reads as null), no list holds a null, and the rules of a write hold: a file that parsed and is not fit is not readable, never a value that makes the run throw (E5-S28).</summary>
    private static bool IsFit(PendingResolution r) =>
        r.Task is not null && r.Branch is not null && r.Commit is not null && r.Session is not null && r.Verdict is not null && r.At is not null && r.Scope is not null
        && r.Findings is not null && r.Findings.All(f => f is { Id: not null, Severity: not null, Title: not null, Fingerprint: not null })
        && r.Resolver is { Attempts: not null, LastAnswer: not null, FirstAskedAt: not null }
        && r.Resolver.Attempts.All(a => a is { JobId: not null, StartedAt: not null, EndedAt: not null, Outcome: not null })
        && Refusal(r).Length == 0;

    /// <summary>A record that parsed is FIT when no member is null, no list holds a null, <c>by</c> is one of the three words and a decision is accept or reject (E5-S28).</summary>
    private static bool IsFit(ResolutionRecord r) =>
        r.Task is not null && r.By is (ResolvedBy.Main or ResolvedBy.Resolver or ResolvedBy.GoodEnough) && r.At is not null && r.Branch is not null && r.Commit is not null && r.Session is not null
        && r.Decisions is not null && r.Decisions.All(d => d is { Id: not null, Decision: "accept" or "reject", Reason: not null })
        && r.Open is not null && r.Open.All(f => f is { Id: not null, Severity: not null, Title: not null, Fingerprint: not null });

    /// <summary>How many times a read is made again when the file was replaced under it (a writer's rename between the open and the check of the name).</summary>
    private const int ReadAgain = 20;

    /// <summary>
    /// The text of a regular file of at most <see cref="MaxFileBytes"/> bytes that is not a link, by the one bounded reader (<see cref="BoundedFile"/>: no link is followed, a larger file is refused); null for anything else. A file that a writer REPLACED
    /// while it was being opened is read again — a rename is the writer's whole step, and the reader must see the new whole or the old whole, never "not readable".
    /// </summary>
    private static string? TextOf(string file)
    {
        for (var attempt = 0; attempt < ReadAgain; attempt++)
        {
            switch (BoundedFile.ReadRegular(file, MaxFileBytes))
            {
                case BoundedRead.Text text:
                    return text.Value;
                case BoundedRead.Refused refused when refused.Failure.Contains("replaced", StringComparison.Ordinal):
                    Thread.Yield();
                    continue;
                default:
                    return null;
            }
        }

        return null;
    }

    /// <summary>A file written whole and moved into place WITHOUT replacing one that is there. False when another record came first.</summary>
    private static bool WriteNew(string file, string text)
    {
        var temp = $"{file}.{Environment.ProcessId.ToString(CultureInfo.InvariantCulture)}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            File.Move(temp, file, overwrite: false);

            return true;
        }
        catch (IOException) when (File.Exists(file))
        {
            return false;
        }
        finally
        {
            Remove(temp);
        }
    }

    private static void Remove(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // left for the next reader; no answer depends on it
        }
    }

    // ---------- names and shapes ----------

    /// <summary>The task a pending file name says (<c>epoch-3.e5-….json</c>), or null for a name that is not of the shape.</summary>
    private static string? TaskOf(string fileName)
    {
        if (!fileName.EndsWith(Json, StringComparison.Ordinal))
        {
            return null;
        }

        var task = fileName[..^Json.Length].Replace('.', '/');

        return IsStoryNode(task) ? task : null;
    }

    /// <summary>The task and the round a record name says (<c>…t1-task-gate-2.json</c>), or null.</summary>
    private static (string Task, int Round)? TaskAndRoundOf(string fileName)
    {
        if (!fileName.EndsWith(Json, StringComparison.Ordinal))
        {
            return null;
        }

        var stem = fileName[..^Json.Length];
        var dash = stem.LastIndexOf('-');
        if (dash <= 0 || !int.TryParse(stem[(dash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var round) || round is < 1 or > MostRound)
        {
            return null;
        }

        var task = stem[..dash].Replace('.', '/');

        return IsStoryNode(task) ? (task, round) : null;
    }

    private static string Refusal(PendingResolution r)
    {
        if (!IsStoryNode(r.Task))
        {
            return "the task is not a story node of the plan: epoch-N/eN-x/sN-x";
        }

        if (r.Round is < 1 or > MostRound)
        {
            return $"the round is 1 to {MostRound}";
        }

        if (!GitHistory.IsCommitish(r.Commit))
        {
            return "the commit is not a full 40-character id";
        }

        if (!Fit(r.Branch, 200) || !Fit(r.Session, 100) || r.Verdict is not { Length: > 0 and <= 40 } || !r.Verdict.All(c => c is >= 'a' and <= 'z' or '_'))
        {
            return "the branch, the session or the verdict is not a plain short word";
        }

        if (r.Findings.Count > MostFindings || r.Findings.Any(f => !JudgeOutputReader.IsId(f.Id) || f.Severity is not { Length: > 0 and <= 16 } || !f.Severity.All(char.IsAsciiLetterLower)))
        {
            return $"a round has at most {MostFindings} findings, each with an id (f1, f2, …) and a severity word";
        }

        if (r.Findings.Any(f => f.Fingerprint is null || (f.Fingerprint.Length != 0 && !IsFingerprint(f.Fingerprint))))
        {
            return "a fingerprint of a finding is 64 lowercase hex digits, or empty when none was recorded";
        }

        if (r.RejectionCount is < 0 or > 1_000_000)
        {
            return "the count of rejections of the session is 0 or more";
        }

        return string.Empty;
    }

    private static bool IsFingerprint(string text) => text.Length == 64 && text.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static bool Fit(string text, int most) => text is { Length: > 0 } && text.Length <= most && !text.Any(char.IsControl) && text[0] != '-';

    /// <summary>The resolution with every text through the redaction pass and cut to its bound.</summary>
    private static PendingResolution Cleaned(PendingResolution r) => r with
    {
        Branch = Redaction.SafeText(r.Branch, 200),
        Session = Redaction.SafeText(r.Session, 100),
        Findings = [.. r.Findings.Select(f => f with { Title = Redaction.SafeText(f.Title, TitleLimit) })],
        Resolver = new ResolverState(
            [.. (r.Resolver?.Attempts ?? []).Select(a => new ResolverAttempt(a.JobId, a.StartedAt, a.EndedAt, Redaction.SafeText(a.Outcome, 300)))],
            Redaction.SafeText(r.Resolver?.LastAnswer ?? string.Empty, ReasonLimit),
            r.Resolver?.FirstAskedAt ?? string.Empty),
        Scope = Cut(Redaction.SafeSource(r.Scope ?? string.Empty), ScopeLimit),
    };

    /// <summary>A text cut at <paramref name="limit"/> characters, with the suffix that says so.</summary>
    private static string Cut(string text, int limit) => text.Length <= limit ? text : text[..limit] + Redaction.Truncated;

    /// <summary>What a reader may meet as null (a member an older or hand-edited file left out) becomes empty.</summary>
    private static PendingResolution Normal(PendingResolution r) => r with
    {
        Findings = r.Findings ?? [],
        Resolver = new ResolverState(r.Resolver?.Attempts ?? [], r.Resolver?.LastAnswer ?? string.Empty, r.Resolver?.FirstAskedAt ?? string.Empty),
        Scope = r.Scope ?? string.Empty,
    };

    private static ResolutionRecord Normal(ResolutionRecord r) => r with { Decisions = r.Decisions ?? [], Open = r.Open ?? [] };

    private static string Printable(string text) => text.Length <= 40 ? new string([.. text.Select(c => c < ' ' ? '?' : c)]) : new string([.. text.Take(40).Select(c => c < ' ' ? '?' : c)]) + "…";
}
