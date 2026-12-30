using System.Diagnostics;

namespace CoaiMcp.Runners.Processes;

public sealed record ProcessRequest(
    string Executable,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory)
{
    public IReadOnlyDictionary<string, string?> Environment { get; init; } =
        new Dictionary<string, string?>();

    /// <summary>
    /// Written to the child's stdin, then closed. Empty means "close immediately".
    /// </summary>
    /// <remarks>
    /// This is how every long or multi-line input travels. On Windows the vendor CLIs are npm
    /// <c>.cmd</c> shims, which cmd.exe parses — and cmd.exe truncates an argument at its first
    /// newline. The first real run (2026-08-31) passed a full review prompt in argv and the model
    /// answered "No implementation plan was provided": it had received the first line and nothing
    /// else, silently. stdin has no such parser between us and the process.
    /// </remarks>
    public string StdIn { get; init; } = string.Empty;

    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How much of each stream is kept. Past it the rest is dropped and the text says so.
    /// </summary>
    /// <remarks>
    /// <para>CHARACTERS rather than bytes, and the difference is not pedantry: what is bounded is the
    /// memory of a .NET string, which is two bytes per character. The default is therefore
    /// 8 Mi characters — <b>16 MiB</b> per stream, which is the number the plan named.</para>
    /// <para>It has to be enforced while the stream is READ, not per line. A child can write two
    /// hundred megabytes without a single newline; a line-based reader delivers none of it until the
    /// stream closes, so a ceiling checked in a line callback fires only after the allocation it
    /// exists to prevent has already happened. (codex, plan round.)</para>
    /// <para>The child is not killed for reaching it — the rest is read and discarded, so a runaway
    /// cannot block on a pipe nobody is draining either. Its exit code and the head of what it said
    /// are still returned.</para>
    /// </remarks>
    /// <value>Must be positive: a ceiling of zero would discard every child's output.</value>
    public int MaxOutputChars
    {
        get;
        // Refused rather than clamped, and it is the one number here a caller could plausibly get
        // wrong in the direction that destroys evidence: 0 and -1 are both common spellings of
        // "unlimited" elsewhere, and either would silently return an empty answer for every launch.
        // (gemini, code round.)
        init => field = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(value), value, "a stream ceiling must be positive; zero would keep nothing at all");
    } = 8 * 1024 * 1024;

    /// <summary>
    /// How long the streams are still read AFTER the child is gone, before what is left is dropped.
    /// </summary>
    /// <remarks>
    /// A pipe stays open while any process holds its write end, and a grandchild inherits both — so a
    /// handle that outlives the tree kill would hang the launcher rather than the process it belongs
    /// to. In the ordinary case the streams close with the child and this costs nothing; it is a
    /// bound on the pathological case, and the stream says so when it is what dropped the rest.
    /// </remarks>
    /// <summary>The default drain grace, as one named value a consultation turn's deadline can derive from.</summary>
    public static readonly TimeSpan DefaultDrainGrace = TimeSpan.FromSeconds(5);

    public TimeSpan DrainGrace { get; init; } = DefaultDrainGrace;

    /// <summary>
    /// A name to record this child under while it runs, or empty to track nothing.
    /// </summary>
    /// <remarks>
    /// Opt-in per request rather than for everything, because most processes here are git commands
    /// that finish in milliseconds and would only add write traffic. The ones worth tracking are
    /// the reviewers: minutes long, expensive, and the ones that get orphaned.
    /// </remarks>
    public string TrackAs { get; init; } = string.Empty;

    /// <summary>
    /// Whether the child starts with this process's whole environment, or with only the names in
    /// <see cref="ProcessEnvironment.Passthrough"/>. <see cref="Environment"/> is applied on top
    /// either way, last, exactly as it always was.
    /// </summary>
    /// <remarks>
    /// <para>The default is the whole environment, and that is not a compromise: the local
    /// <c>coai-mcp</c> runs the developer's own CLIs in the developer's own environment, which is
    /// where their sign-ins, proxies and PATH live. Nothing that already calls this launcher
    /// changes.</para>
    /// <para>False is for a launch that was handed everything it needs on the request — the Team
    /// server's reviewers, whose prompt already carries the diff and whose working directory is an
    /// empty temporary directory. There the inherited environment is the server's own configuration
    /// (<c>/etc/coai-server.env</c>, whatever it holds this month), in the environment of a process
    /// running an employee's arbitrary prompt whose answer is returned to that employee verbatim.
    /// ADDING the request's variables to the parent's was finding 1 of the product audit of
    /// 2026-09-09; starting from the allowlist instead is the fix, and it is an allowlist rather
    /// than a list of names to strip because the thing being kept out is not a known name.</para>
    /// </remarks>
    public bool InheritsEnvironment { get; init; } = true;

    /// <summary>
    /// The names a NON-inheriting launch keeps from this process's environment. The Team server's
    /// allowlist by default, so every launch written before the question consultant confines exactly
    /// as it did; a question row's launch names <see cref="ProcessEnvironment.Minimal"/> instead.
    /// </summary>
    /// <remarks>
    /// Widened rather than copied (reuse-first): a second launcher flag or a second filter would be the
    /// second copy of one decision. Ignored while <see cref="InheritsEnvironment"/> is true.
    /// </remarks>
    public IReadOnlySet<string> Passthrough { get; init; } = ProcessEnvironment.Passthrough;

    /// <summary>The predicate that never ends a child early — the default, and what every launch written before it gets.</summary>
    public static readonly Func<string, bool> Never = _ => false;

    /// <summary>
    /// When the child's stdout so far satisfies this, the child is ENDED — its whole tree killed and confirmed gone —
    /// and the launch returns with <see cref="ProcessResult.Ended"/> set. Default: never.
    /// </summary>
    /// <remarks>
    /// <para>For a child that is a SERVER rather than a command: <c>codex app-server</c> answers one request and then
    /// serves until it is told to stop, and the way this product stops it is the way it stops every child it has had
    /// enough of — the tree kill. Asked per chunk of stdout, with the whole text so far, so a predicate looks for a
    /// complete line and nothing else.</para>
    /// <para>A request that sets this takes the tree discipline on EVERY early end — the answer and the deadline alike:
    /// the descendants are listed before the kill and handed to the tracker, and the result says which of them, if any,
    /// survived (<see cref="ProcessResult.Survivors"/>). A request that leaves it alone is killed on its deadline
    /// exactly as before, and nothing is listed; the reviewers lose nothing and gain no new work.</para>
    /// </remarks>
    public Func<string, bool> EndsWhen { get; init; } = Never;

    /// <summary>Whether this request ends its child itself, and so owns the tree it ends.</summary>
    public bool EndsEarly => !ReferenceEquals(EndsWhen, Never);

    /// <summary>How often a request that ends its child itself lists the root's descendants while it runs — the knob a test turns.</summary>
    internal TimeSpan ListingStep { get; init; } = ProcessTree.ListingStep;
}

/// <summary>What a run produced. <see cref="TimedOut"/> true means the tree was killed.</summary>
/// <param name="Cancelled">
/// The tree was killed because the CALLER's token fired, not because this launch ran out of budget.
/// </param>
/// <remarks>
/// <para>Both extra fields are additive and default to false, so every existing construction and
/// every existing reader of <see cref="TimedOut"/> keeps its meaning — "the tree was killed" — and
/// the new ones answer questions that used to need the caller's own bookkeeping.</para>
/// <para><b>Why <see cref="Cancelled"/> is separate rather than a different value of TimedOut.</b>
/// "We ran out of time" and "somebody stopped this" look identical from inside the wait and lead to
/// opposite conclusions outside it: one is a vendor that is too slow for its budget and belongs in
/// the retry ladder, the other is a job the person withdrew and must never be retried or reported as
/// a failure of the model. Two vendors asked for the distinction independently on the code round.</para>
/// <param name="Truncated">
/// At least one stream was cut — by the ceiling or by the drain grace — so what is here is a head
/// rather than the whole. A caller validating machine-readable output can tell that from a vendor
/// that answered badly, without parsing the sentence in the text.
/// </param>
/// <param name="Ended">
/// The tree was killed because the request's <see cref="ProcessRequest.EndsWhen"/> said the child had answered —
/// neither a timeout nor a cancellation. <see cref="TimedOut"/> stays false: the launch got what it asked for.
/// </param>
/// <param name="Survivors">
/// The members of the child's tree that were still alive when the tree discipline gave up confirming — empty for a
/// tree confirmed gone, and for every request that does not end its child itself. A caller holding a lease over
/// what those processes can reach decides what a survivor costs; the launcher only reports it.
/// </param>
/// </remarks>
public sealed record ProcessResult(
    int ExitCode,
    string StdOut,
    string StdErr,
    bool TimedOut,
    bool Cancelled = false,
    bool Truncated = false,
    bool Ended = false,
    IReadOnlyList<ProcessIdentity> Survivors = null!)
{
    /// <summary>Never null, whatever a constructor was handed: an absent list is an empty one.</summary>
    public IReadOnlyList<ProcessIdentity> Survivors { get; init; } = Survivors ?? [];
}

/// <summary>The seam every process in this repository goes through — one launcher, injectable
/// everywhere, so a test hands in a fake and the suite touches no vendor.</summary>
public interface IProcessLauncher
{
    Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default);
}

/// <summary>
/// The real launcher. On timeout the WHOLE process tree is killed — a reviewer CLI spawns its own
/// children, and an orphaned child that keeps running is a reviewer that never really failed.
/// </summary>
public sealed class ProcessLauncher : IProcessLauncher
{
    /// <summary>
    /// How much of a stream is taken per read.
    /// </summary>
    /// <remarks>
    /// Two of these per launch, against a launch that starts an operating-system process — a cost
    /// three orders of magnitude larger — so it is a plain array rather than a pooled one. A rented
    /// buffer would also have to be returned around a read the drain grace is entitled to ABANDON,
    /// which is a use-after-return rather than a saving.
    /// </remarks>
    private const int DrainBufferChars = 8192;

    /// <summary>
    /// How long a child whose start time could not be read is given to end before it is called "alive". The reaping of a
    /// child that has JUST exited is the runtime's own later step, so one <see cref="Process.HasExited"/> read at that
    /// moment can still say false (code gate of epic 1, 2026-10-19).
    /// </summary>
    private static readonly TimeSpan EndedProbe = TimeSpan.FromMilliseconds(100);

    /// <summary>Win32's <c>ERROR_FILE_NOT_FOUND</c>.</summary>
    private const int FileNotFound = 2;

    private readonly IProcessTracker _tracker;

    private readonly Func<Process, DateTime> _startTimeOf;

    /// <param name="tracker">
    /// Where a long-running child is written down while it runs, so a later server can collect it if this one dies.
    /// Defaults to recording nothing, which is what every test and every git command wants.
    /// </param>
    public ProcessLauncher(IProcessTracker? tracker = null)
        : this(tracker ?? NoProcessTracking.Instance, static process => process.StartTime)
    {
    }

    /// <summary>
    /// The seam: how a started child's start time is read for the tracker. The public constructor reads
    /// <see cref="Process.StartTime"/>; a test makes the read fail AFTER the child has exited, which is what macOS does to
    /// a child that answers fast — a race no test can win on purpose with a real clock. Internal, so production code
    /// cannot swap it and no nullable parameter rides the public signature.
    /// </summary>
    internal ProcessLauncher(IProcessTracker tracker, Func<Process, DateTime> startTimeOf)
    {
        _tracker = tracker;
        _startTimeOf = startTimeOf;
    }

    public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
    {
        using var process = Started(request);
        var stdout = new BoundedText(request.MaxOutputChars);
        var stderr = new BoundedText(request.MaxOutputChars);

        // Recorded as soon as it exists and forgotten however this method leaves — returned,
        // timed out, cancelled or thrown. The record is what a LATER server reads: the kill below
        // is performed by this process, so it cannot happen if this process is the one that dies,
        // which is exactly how a reviewer ends up outliving its round by ten hours.
        var tracked = request.TrackAs.Length > 0;
        if (tracked)
        {
            await RecordedAsync(process, request);
        }

        try
        {
            return await RunToCompletionAsync(process, request, stdout, stderr, tracked, ct);
        }
        finally
        {
            if (tracked)
            {
                _tracker.Forget(process.Id);
            }
        }
    }

    /// <summary>
    /// The ONE place a child process is built and started — <see cref="RunAsync"/> and the ACP transport's long-lived
    /// duplex pipe alike — with all three streams redirected. Throws what <see cref="Process.Start()"/> throws.
    /// </summary>
    /// <remarks>
    /// Extracted for the code gate of epic 4 of the "vibe and kimi runtimes" plan (2026-10-12): the ACP
    /// transport had its own copy of the resolver and the encodings and none of the environment rule, so a launch
    /// policy written here would have reached every runtime but Kimi. <c>OnlyTheLauncherStartsAProcessTests</c> keeps it
    /// the only one.
    /// </remarks>
    internal static Process Started(ProcessRequest request)
    {
        // Resolved here, at the one place a process is started, so every caller — reviewers, git,
        // the creds probe — gets the npm-shim fix without knowing it exists.
        var info = new ProcessStartInfo(Resolved(request.Executable))
        {
            WorkingDirectory = request.WorkingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            // UTF-8 on every stream, explicitly. Without this .NET decodes a child's output with
            // the console's ANSI code page, and on Windows that turns every non-ASCII character
            // into '?' — silently. Found by a translation test whose Ukrainian came back as
            // "??? ?????", but it was never only translation: a finding written in any language
            // but English was being corrupted on its way in.
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
            // UTF-8 WITHOUT the byte-order mark, and the difference is not cosmetic.
            // `Encoding.UTF8` carries a preamble, and .NET flushes it into the child's stdin
            // inside Process.Start() — which means every prompt this product has ever sent began
            // with three stray bytes, and a child that exited quickly (git, mostly) took the whole
            // launch down with a broken pipe from INSIDE Start. Found in WSL, where the race is
            // lost reliably rather than once in a hundred runs: five tests, all in Process.Start.
            StandardInputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };
        foreach (var argument in request.Arguments)
        {
            info.ArgumentList.Add(argument);
        }

        ApplyEnvironment(info.Environment, request);

        var process = new Process { StartInfo = info };
        try
        {
            process.Start();
        }
        catch
        {
            process.Dispose();
            throw;
        }

        return process;
    }

    /// <summary>
    /// What to start for <paramref name="executable"/>. On Windows a name that the resolver did not find is refused here, with the
    /// exception a missing file gives: <c>CreateProcess</c> would look for it by its own rules, this process's current folder included.
    /// </summary>
    private static string Resolved(string executable)
    {
        var resolved = ExecutableResolver.Resolve(executable);

        return OperatingSystem.IsWindows() && ExecutableResolver.IsBareName(resolved)
            ? throw new System.ComponentModel.Win32Exception(FileNotFound, $"'{executable}' was not found in the absolute folders of PATH; add its folder there by its full path, or name the program by its full path")
            : resolved;
    }

    /// <summary>
    /// Records the child's identity — and a child that CANNOT be recorded is ended before the failure travels.
    /// </summary>
    /// <remarks>
    /// <see cref="ProcessTracking.Record"/> never throws; a tracker that writes a slot's reader marker can (a disk, a
    /// permission). A child alive with its identity on nobody's disk is the one state the containment of story 6.1a
    /// of the "every round is counted" plan has no answer to — a marker still saying "spawning" would then be read as
    /// "nothing was spawned" — so the launcher closes that door itself: a record that fails is a child that is killed,
    /// its tree with it, and waited for, before the exception reaches the caller.
    /// <para><b>A child that is already gone is not a child that could not be recorded.</b> A reviewer that answers at once
    /// can exit — and on macOS be reaped — before its start time is read, and there <see cref="Process.StartTime"/> throws.
    /// There is nothing left for an orphan sweep to find, so <see cref="IProcessTracker.Record"/> is NOT called and the
    /// launch goes on to collect what the child said. What the tracker's owner then holds is exactly what it held between
    /// <see cref="Started"/> and <c>Record</c> in every launch: the Team server's reader marker stays "spawning" and is
    /// cleared by the capture's own end (<c>GaugeCapture.ReadAsync</c>, <c>ClearReader</c>). That window FAILS CLOSED: a
    /// "spawning" marker with no live child does NOT reconcile as "nothing to kill" — <c>ReaderMarkerDto.Unidentified</c> is
    /// true for every phase but Running and <c>ReaderReconcile</c> answers Blocked(ReaderIdentityMissing), a slot that needs a
    /// person. It is the same window that exists today between <c>MarkReaderExpected</c> and <c>Record</c> in every launch,
    /// not a new one: a server that crashes inside it leaves the slot blocked until a person acts. The <c>finally</c> of
    /// <see cref="RunAsync"/> still tells the tracker to forget the pid. A child that is still ALIVE when the read fails is
    /// the case above: ended, waited for, and the exception rethrown.</para>
    /// </remarks>
    private async Task RecordedAsync(Process process, ProcessRequest request)
    {
        try
        {
            if (TryStartedAt(process, out var startedUtc))
            {
                _tracker.Record(process.Id, startedUtc, request.TrackAs);
            }
        }
        catch (Exception)
        {
            await EndAndConfirmAsync(process, request with { EndsWhen = ProcessRequest.Never }, new TreeWatch(_tracker, request.TrackAs, tracked: false));
            throw;
        }
    }

    /// <summary>
    /// The child's start time, or <c>false</c> when the read failed BECAUSE the child has already exited — the one failure
    /// that is not a failure. Both spellings are covered: macOS throws <see cref="System.ComponentModel.Win32Exception"/>
    /// ("Unable to retrieve the specified information about the process or thread"), and .NET's own "process has exited"
    /// is an <see cref="InvalidOperationException"/>. The same exception for a child that is still alive is not caught.
    /// "Has exited" is decided by <see cref="HasEnded"/>, which gives a child that is ending a moment to finish.
    /// </summary>
    private bool TryStartedAt(Process process, out DateTime startedUtc)
    {
        try
        {
            startedUtc = _startTimeOf(process).ToUniversalTime();

            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException && HasEnded(process))
        {
            startedUtc = default;

            return false;
        }
    }

    /// <summary>
    /// Whether the child has ended: true when it exits within <see cref="EndedProbe"/>, or when there is no process left to
    /// ask (<see cref="InvalidOperationException"/> — "No process is associated with this object" — from either
    /// <see cref="Process.HasExited"/> or <see cref="Process.WaitForExit(TimeSpan)"/>). A live child costs the probe's
    /// wait on the failure path and nothing on any other.
    /// </summary>
    internal static bool HasEnded(Process process)
    {
        try
        {
            return process.WaitForExit(EndedProbe);
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    /// <summary>How the wait for the child ended.</summary>
    private enum WaitEnd
    {
        /// <summary>The child exited by itself.</summary>
        Exited,

        /// <summary>The request's deadline, or the caller's token, fired first.</summary>
        Deadline,

        /// <summary>The request's <see cref="ProcessRequest.EndsWhen"/> said the child had answered.</summary>
        Answered,
    }

    /// <summary>
    /// The child's environment: the parent's whole one, or the allowlist alone — and then the
    /// request's own names on top, last, either way.
    /// </summary>
    /// <remarks>
    /// The order is the contract. A caller that hands over <c>HOME</c> or a sign-in token on the
    /// request gets it in the child whichever mode it chose, and a caller that hands over nothing
    /// gets exactly the mode it named. <see cref="ProcessStartInfo.Environment"/> arrives already
    /// filled from this process, which is what a confined launch has to undo before it adds
    /// anything — clearing it AFTER the request's names were applied would drop those too.
    /// </remarks>
    private static void ApplyEnvironment(IDictionary<string, string?> environment, ProcessRequest request)
    {
        if (!request.InheritsEnvironment)
        {
            Confine(environment, request.Passthrough);
        }

        foreach (var (name, value) in request.Environment)
        {
            environment[name] = value;
        }

        WithoutPoolKeys(environment);
        WithoutCurrentFolderSearch(environment);
    }

    /// <summary>Adds <see cref="ProcessEnvironment.NoCurrentFolderSearch"/> on Windows, after the allowlist and the request's names; a value the child already has stays.</summary>
    private static void WithoutCurrentFolderSearch(IDictionary<string, string?> environment)
    {
        if (OperatingSystem.IsWindows() && (!environment.TryGetValue(ProcessEnvironment.NoCurrentFolderSearch, out var value) || value is null))
        {
            environment[ProcessEnvironment.NoCurrentFolderSearch] = "1";
        }
    }

    /// <summary>
    /// No variable of the key pool's sources reaches ANY child, whatever it inherits or is passed (epoch 3 E2 s7, the security judgement's finding 1): the keys of the environment source are for the pool and for the ONE chosen key a role launch hands its own claude
    /// as <c>CLAUDE_CODE_OAUTH_TOKEN</c> — never for a gate reviewer, a consultation, git or the role runner. Applied last, so no later line of this method can put one back.
    /// </summary>
    private static void WithoutPoolKeys(IDictionary<string, string?> environment)
    {
        foreach (var name in environment.Keys.Where(ProcessEnvironment.IsPoolKey).ToList())
        {
            environment.Remove(name);
        }
    }

    /// <summary>Keeps only the names in the request's allowlist — <see cref="ProcessEnvironment.Passthrough"/> unless the request named another.</summary>
    /// <remarks>
    /// Read into a copy before the clear, because the dictionary being pruned is the one being read.
    /// The comparison is the dictionary's own — .NET builds it case-insensitive on Windows and
    /// case-sensitive elsewhere, the same rule <see cref="ProcessEnvironment.NameComparer"/> follows,
    /// so a Windows <c>Path</c> matches the list's <c>PATH</c> and a Linux <c>path</c> does not.
    /// </remarks>
    private static void Confine(IDictionary<string, string?> environment, IReadOnlySet<string> passthrough)
    {
        var kept = environment.Where(entry => passthrough.Contains(entry.Key)).ToArray();
        environment.Clear();
        foreach (var (name, value) in kept)
        {
            environment[name] = value;
        }
    }

    /// <summary>
    /// One deadline over the WHOLE operation — the write, the wait and the reading alike.
    /// </summary>
    /// <remarks>
    /// <para><b>The write used to happen before the clock started, and that was the defect.</b> A
    /// pipe holds about 4 KiB on Windows and 64 KiB on Linux; a review prompt is a shaped diff of up
    /// to 192 KiB, so every reviewer launch writes past the buffer and blocks until the child reads.
    /// A child that never reads — a sign-in prompt, a TTY check, a CLI that died before its first
    /// read — held the launch for as long as it lived, with no timeout started and the caller's
    /// token unconsulted. Measured 2026-09-09: a ten-second child, a 300 ms budget, and a call that
    /// returned after ten seconds saying <c>TimedOut=false</c>, because by the time the clock was
    /// created the process had already gone.</para>
    /// <para>So everything below runs under ONE linked, timed token created before a byte is
    /// written, and the three concurrent halves — writing, reading, waiting — are all ended by it.
    /// The kill is what actually frees a blocked write: it closes the child's end of the pipe, so a
    /// write that ignored its token (an anonymous pipe on Windows does) still fails at once, with
    /// the <c>IOException</c> this class has always treated as the child's decision.</para>
    /// </remarks>
    private async Task<ProcessResult> RunToCompletionAsync(
        Process process,
        ProcessRequest request,
        BoundedText stdout,
        BoundedText stderr,
        bool tracked,
        CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(request.Timeout);

        // A token of its own, because the drain must OUTLIVE the deadline: the output of a child
        // that was just killed is the evidence of why it was killed, and cancelling the read with
        // the same token would throw that away at the one moment it matters.
        using var draining = new CancellationTokenSource();

        // Set the moment the stdout so far satisfies the request's own predicate — for a child that is
        // a server and answers before it ends. Checked on the stdout drain alone: an answer arrives there.
        var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var onStdOut = OnStdOut(request, stdout, answered);

        // Started before the write, because a child may answer before it has finished reading — and
        // one that fills ITS pipe while nobody drains ours is a deadlock made of two blocked writes.
        var reading = Task.WhenAll(
            DrainAsync(process.StandardOutput, stdout, draining.Token, onStdOut),
            DrainAsync(process.StandardError, stderr, draining.Token, static () => { }));
        var writing = WriteStdInAsync(process, request.StdIn, closeAfter: !request.EndsEarly, deadline.Token);

        // A request that ends its child itself lists the child's tree WHILE it runs: a root that exits by itself can no
        // longer name its children, and the one listing before a kill never happens for it (see TreeWatch).
        var watch = new TreeWatch(_tracker, request.TrackAs, tracked);
        if (request.EndsEarly)
        {
            watch.Start(process.Id, request.ListingStep);
        }

        var end = await WaitStoppingTheLegAsync(process, answered.Task, deadline.Token, watch);
        var ending = end == WaitEnd.Exited
            ? await ExitedByItselfAsync(process, watch)
            : await EndAndConfirmAsync(process, request, watch);

        // The child is gone, so the streams should end now. The grace is what bounds the case where
        // they do not — and it CANCELS the read rather than walking away from it, so no suspended
        // task is left to fault against a disposed process or to append to text somebody is already
        // reading. (codex and gemini, code round, from three directions.)
        draining.CancelAfter(request.DrainGrace);
        await Task.WhenAll(SettledAsync(writing), SettledAsync(reading));

        // Raised only now: the tree is ended and confirmed, and no read or write is left suspended (epic 6's code round).
        if (PartialTree(ending, HeldByAnUnlisted(end, request, tracked, stdout, stderr)) is { } partial)
        {
            throw partial;
        }

        return ResultOf(process.ExitCode, stdout, stderr, end, ct.IsCancellationRequested, ending);
    }

    /// <summary>The root exited by itself, and a stream of a tracked request was still open when the drain grace cut it: something it never listed holds its pipes.</summary>
    private static bool HeldByAnUnlisted(WaitEnd end, ProcessRequest request, bool tracked, BoundedText stdout, BoundedText stderr) =>
        end == WaitEnd.Exited && request.EndsEarly && tracked && new[] { stdout, stderr }.Any(stream => stream.HeldOpen);

    /// <summary>What each chunk of stdout does: nothing, or — for a request that ends its child itself — asks its predicate.</summary>
    private static Action OnStdOut(ProcessRequest request, BoundedText stdout, TaskCompletionSource answered) =>
        request.EndsEarly
            ? () => AnsweredIf(request, stdout, answered)
            : static () => { };

    /// <summary>
    /// The tree the caller must treat as only partly named, or nothing: a descendant that would not record, or — when the
    /// root exited by itself and a stream was still open at the drain grace — something never listed that holds its pipes.
    /// </summary>
    /// <remarks>
    /// The second is EVIDENCE, not suspicion: an exit with its streams closed and nothing seen is an ordinary one, and
    /// failing it would block every slot for a human on a benign early exit.
    /// </remarks>
    private static ProcessTreeNotRecordedException? PartialTree(Ending ending, bool unlisted)
    {
        Exception? inner = ending.Unrecorded
            ?? (unlisted ? new ProcessTreeUnlistedException("the root exited by itself while an unlisted process still held its pipes") : null);

        return inner is null ? null : new ProcessTreeNotRecordedException(ending.Survivors, inner);
    }

    private static ProcessResult ResultOf(
        int exitCode, BoundedText stdout, BoundedText stderr, WaitEnd end, bool callerCancelled, Ending ending)
    {
        var timedOut = end == WaitEnd.Deadline;

        return new ProcessResult(
            exitCode,
            stdout.ToString(),
            stderr.ToString(),
            timedOut,
            // The token's STATE, never the exception's type — the two arrive as the same
            // OperationCanceledException and mean opposite things. A budget that ran out is a vendor
            // too slow for it; a caller that cancelled is a job somebody withdrew, and retrying that
            // is spending money on an answer nobody is waiting for.
            Cancelled: timedOut && callerCancelled,
            Truncated: stdout.Truncated || stderr.Truncated,
            Ended: end == WaitEnd.Answered,
            Survivors: ending.Survivors);
    }

    /// <summary>The wait for exit or answer, with the listing leg stopped however it ends — a leg must never outlive the wait it belongs to.</summary>
    private static async Task<WaitEnd> WaitStoppingTheLegAsync(Process process, Task answered, CancellationToken deadline, TreeWatch watch)
    {
        try
        {
            return await UntilExitOrAnswerAsync(process, answered, deadline);
        }
        finally
        {
            await watch.StopAsync();
        }
    }

    /// <summary>The root left on its own: nothing to kill — but whatever the watch saw is ended and confirmed, as for an ended tree.</summary>
    private static async Task<Ending> ExitedByItselfAsync(Process process, TreeWatch watch)
    {
        // An EndsWhen request keeps our end of stdin open; a write blocked on a full pipe whose read end an unlisted
        // process inherited would otherwise hold the drain for ever.
        Close(process.StandardInput);

        return new Ending(await watch.ConfirmAsync(), watch.Unrecorded);
    }

    /// <summary>Asks the request's predicate of the stdout so far, and marks the launch answered once it says yes.</summary>
    /// <remarks>
    /// The predicate is given the text at every chunk, which is quadratic in the child's output — and that is fine for
    /// the one caller this exists for, whose child says a few kilobytes and is then ended. Guarded against a predicate
    /// that throws: a reader's parse error is "not answered yet", never a launch that faults mid-drain.
    /// </remarks>
    private static void AnsweredIf(ProcessRequest request, BoundedText stdout, TaskCompletionSource answered)
    {
        try
        {
            if (request.EndsWhen(stdout.ToString()))
            {
                answered.TrySetResult();
            }
        }
        catch (Exception)
        {
            // Not answered yet, as far as this launcher can tell; the deadline still bounds the wait.
        }
    }

    /// <summary>Waits for the first of: the child exiting, the request's answer, the deadline — and says which.</summary>
    /// <remarks>
    /// The exit wait is given a token of its own, cancelled when the answer wins, and then settled, so no wait is left
    /// suspended against a process about to be killed and disposed. The deadline's own cancellation arrives as the
    /// exit wait throwing, which is read as the deadline and nothing else.
    /// </remarks>
    private static async Task<WaitEnd> UntilExitOrAnswerAsync(Process process, Task answered, CancellationToken deadline)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(deadline);
        var exit = process.WaitForExitAsync(stop.Token);
        var first = await Task.WhenAny(exit, answered);
        if (first == answered)
        {
            await stop.CancelAsync();
            await SettledAsync(exit);

            return WaitEnd.Answered;
        }

        try
        {
            await exit;

            return WaitEnd.Exited;
        }
        catch (OperationCanceledException)
        {
            return WaitEnd.Deadline;
        }
    }

    /// <summary>
    /// Ends a child that outlived its deadline — or answered, for a request that ends its child itself — and waits for
    /// it to actually be gone.
    /// </summary>
    /// <remarks>
    /// <para>Its own method because the doctrine's complexity bound is four and the loop it was
    /// written inside already spends all four on the paths that matter; a recovery with a nested
    /// catch inside it made five. (CodeRabbit, on the pull request.) Extracting it is the better
    /// shape anyway — what the caller has to know here is "the child is gone", and that is the whole
    /// of this name.</para>
    /// <para><b>Stdin closes BEFORE the kill</b>, and that order is the finding that made it
    /// explicit: a write blocked on a full pipe does not honour its token on every platform, and a
    /// descendant that survived the tree kill still holding the read end would leave that write
    /// blocked for ever — with the launcher awaiting it, and on the Team server an account locked
    /// behind it. Closing our own end fails the write at once, whoever else is holding theirs.
    /// (codex, code round.)</para>
    /// <para><b>A request that ends its child itself owns the tree it ends</b> (story 6.1a of
    /// the "every round is counted" plan): the descendants are listed BEFORE the kill — a killed parent's children
    /// are reparented and cannot be found afterwards — and written to the tracker before the signal is sent, so a
    /// crash in the middle of this still leaves every member named on disk; after the kill each member is checked by
    /// pid and start time, and the ones still there at the bound come back as survivors. A request without a
    /// predicate takes the old path exactly: kill the tree, wait for the root, list nothing.</para>
    /// <para><b>A record that fails does not stop the end</b> (epic 6's code round). A tracker that writes a slot's marker
    /// can throw on a descendant — a state file that will not take the write — and the end used to stop right there: no
    /// stdin closed, no kill, a descendant outliving the recorded root. The failure is now held, the tree is ended and
    /// confirmed exactly as before (nothing forgotten — the identity on disk is partial, and the caller decides how to
    /// stay fail-closed), and the caller raises it once the drain has settled.</para>
    /// </remarks>
    /// <returns>The tree members still alive after the confirmation — empty for a request that lists none — and the record failure, if any.</returns>
    private async Task<Ending> EndAndConfirmAsync(Process process, ProcessRequest request, TreeWatch watch)
    {
        // The leg is stopped first, so nothing lists or records beside this final listing — taken while the root is alive.
        await watch.StopAsync();
        if (request.EndsEarly)
        {
            watch.ListOnce(process.Id);
        }

        await EndItAsync(process);

        return new Ending(await watch.ConfirmAsync(), watch.Unrecorded);
    }

    /// <summary>
    /// The launcher's one tree kill: stdin closed, the tree killed, the root waited for — shared with the ACP transport.
    /// </summary>
    /// <remarks>
    /// <para>Stdin closes BEFORE the kill, for the reason given on <see cref="EndAndConfirmAsync"/>: a write blocked on a full
    /// pipe is failed at once by closing our own end, whoever else holds theirs.</para>
    /// <para>Internal rather than private since the ACP transport (<c>Acp/AcpTransport</c>) ends its
    /// agent through the same parts — in the other order, <see cref="EndTreeFirstAsync"/>: the one tree
    /// kill of this repository, widened rather than copied.</para>
    /// </remarks>
    internal static async Task EndItAsync(Process process)
    {
        Close(process.StandardInput);
        KillTree(process);

        // No token: this is the wait for a process we have already killed, and a cancelled one would
        // return before the handle is free.
        await process.WaitForExitAsync(CancellationToken.None);
    }

    /// <summary>
    /// Ends a child whose stdin is a CONVERSATION: the tree killed first, while the child still lives to name its
    /// children, then stdin closed, then the wait.
    /// </summary>
    /// <remarks>
    /// The launcher's own order (<see cref="EndItAsync"/>: stdin first) is right for a child that was handed one
    /// prompt and closed: nothing of it exits on EOF. An ACP agent DOES exit on EOF — that is how a well-behaved one
    /// leaves — and a process that has exited can no longer name its children: on Linux they are reparented to init
    /// the moment it goes, and the kill that follows finds an empty tree (finding G of the risk consultations,
    /// 2026-10-12). Only the ACP transport takes this road; every other caller keeps the launcher's order, whose own
    /// reason (a write blocked on a full pipe, failed by the close) the <see cref="Close"/> after the kill still serves.
    /// </remarks>
    internal static async Task EndTreeFirstAsync(Process process)
    {
        KillTree(process);
        Close(process.StandardInput);
        await process.WaitForExitAsync(CancellationToken.None);
    }

    /// <summary>The whole tree, by this handle; a child that exited between the deadline and the kill is fine either way.</summary>
    private static void KillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It exited between the deadline and the kill; the race loser is fine either way.
        }
    }

    /// <summary>How an end came out: the members still alive, and the tracker's failure when a descendant would not record.</summary>
    private sealed record Ending(IReadOnlyList<ProcessIdentity> Survivors, Exception? Unrecorded);

    /// <summary>
    /// Closes our end of the child's stdin, even with a write still blocked inside it.
    /// </summary>
    /// <remarks>
    /// <para><b>The HANDLE, not the writer.</b> <c>StreamWriter.Close()</c> refuses outright while an
    /// async write is in flight — <c>InvalidOperationException: The stream is currently in use by a
    /// previous operation</c> — which is exactly and only the state this is called in. Measured on
    /// the first run of the test that asked for it. Disposing the underlying pipe stream closes the
    /// handle, and the blocked write then fails at once with the <c>IOException</c> that has always
    /// meant "the child is not listening any more".</para>
    /// <para>Every one of these is an ordinary way for it to already be gone, so none of them is an
    /// error here: the point is that after this call nothing is holding our end open.</para>
    /// </remarks>
    internal static void Close(StreamWriter stream)
    {
        try
        {
            stream.BaseStream.Dispose();
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Nothing to do and nothing to report: each of these means our end is already closed,
            // which is the state this method exists to reach.
        }
    }

    /// <summary>Reads one stream to its end, keeping at most what <paramref name="into"/> allows.</summary>
    /// <remarks>
    /// Character by chunk rather than line by line. The line-based reader this replaced could not
    /// enforce a ceiling at all — it delivers nothing until a newline arrives, so a child writing two
    /// hundred megabytes without one had already been buffered by the framework before any callback
    /// ran. It also APPENDED a newline to every line, so a vendor's answer came back with a line
    /// ending it had not written; the raw reader hands over exactly what the child produced.
    /// </remarks>
    /// <param name="ct">
    /// Cancelled at the drain grace, not at the request's deadline — see the caller for why the two
    /// are different clocks. Its cancellation is CAUGHT here, so the launch still returns everything
    /// that did arrive and the text says the rest was dropped.
    /// </param>
    /// <param name="onChunk">Told after every chunk lands — how a request that ends its child on an answer gets to look.</param>
    private static async Task DrainAsync(StreamReader stream, BoundedText into, CancellationToken ct, Action onChunk)
    {
        var buffer = new char[DrainBufferChars];
        try
        {
            while (await stream.ReadAsync(buffer, ct) is var read && read > 0)
            {
                into.Append(buffer, read);
                onChunk();
            }
        }
        catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or IOException)
        {
            // Something outlived the tree kill and is still holding this pipe. What arrived is kept
            // and the stream says it is a head rather than the whole — an abandoned reader would
            // have said nothing at all, and would still have been suspended when the process it
            // reads from was disposed.
            into.CutShort();
        }
    }

    /// <summary>
    /// Awaits a half of the operation, treating the child's own departure as an ordinary end.
    /// </summary>
    /// <remarks>
    /// These three are what a dead child leaves behind: a broken pipe, a stream disposed under a
    /// write in flight, and the deadline that ended the write itself. None of them is a failure of
    /// the LAUNCH — the child's exit code and its own words are the answer — and letting one travel
    /// out of here failed a whole round rather than one reviewer with a named outcome, which is a
    /// flake this class has already paid for once.
    /// </remarks>
    private static async Task SettledAsync(Task half)
    {
        try
        {
            await half;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // The child's own departure, in its three spellings. Not a failure of the LAUNCH — its
            // exit code and its own words are the answer — and the remarks above say why letting one
            // out of here cost a whole round once.
        }
    }

    /// <summary>
    /// Feeds the child its input, and treats a closed pipe as the child's decision rather than
    /// our failure.
    /// </summary>
    /// <remarks>
    /// A process that exits before reading — a git command that needed no input, a CLI that
    /// refused at once, one that read the first line and stopped — closes its end of the pipe, and
    /// the write then throws. Left unguarded that exception came out of the launcher instead of a
    /// <see cref="ProcessResult"/>, so an early exit failed the whole ROUND rather than one
    /// reviewer with a named outcome. It surfaced as a rare cross-platform test flake for exactly
    /// as long as it took the race to be lost twice.
    /// <para>Nothing is hidden: the child's exit code, stdout and stderr are still returned, so a
    /// CLI that exited early because it was broken is still reported as broken.</para>
    /// <para>The CLOSE is what a child waiting for EOF is waiting for, so it happens on every path
    /// including a write the deadline ended — otherwise a child that read everything would sit
    /// waiting for an end-of-file that never came.</para>
    /// </remarks>
    /// <param name="closeAfter">
    /// False for a child that is SPOKEN TO rather than fed — a request that ends its child itself: a stdio server exits
    /// on the end of its input, and an exit that outran its own answer would skip the tree discipline the answer path
    /// takes. Our end stays open until the launcher ends the child, which closes it before the kill as always.
    /// </param>
    private static async Task WriteStdInAsync(Process process, string text, bool closeAfter, CancellationToken ct)
    {
        try
        {
            if (text.Length > 0)
            {
                await process.StandardInput.WriteAsync(text.AsMemory(), ct);
                // Flushed here, because the close that used to flush it is what a held-open end does not do.
                await process.StandardInput.FlushAsync(ct);
            }
        }
        finally
        {
            if (closeAfter)
            {
                Close(process.StandardInput);
            }
        }
    }
}
