namespace CoaiServer;

/// <summary>What became of a wish to change a CLI.</summary>
public abstract record CliStart
{
    private CliStart()
    {
    }

    public sealed record Begun(CliOperationDto Operation) : CliStart;

    /// <summary>One at a time on a server: this is the one that runs, for the page to show instead.</summary>
    public sealed record Busy(CliOperationDto Running) : CliStart;

    public sealed record Impossible(string Why) : CliStart;
}

/// <summary>Changes the version of a vendor CLI, one operation at a time, and never stops a review for it (issue #1292).</summary>
/// <remarks>
/// <para>An update is: prepare beside the version in use, try one review with it, switch. Until the switch nothing that runs here has
/// changed, so every failure before it means the same: the old version stays. The switch is one rename made by the updater, and a review
/// that is running keeps the program it started with.</para>
/// <para><b>Whether a switch happened is read from the link, never from an answer.</b> An answer can be lost (a limit, a killed updater, a
/// restart of this server), and the link cannot.</para>
/// </remarks>
public sealed class CliUpdates
{
    public const string Update = "update";

    public const string Back = "back";

    /// <summary>The installer's fifteen minutes and what surrounds them. The unit itself ends after twenty.</summary>
    private static readonly TimeSpan Preparing = TimeSpan.FromMinutes(21);

    private static readonly Dictionary<string, string> Clis = new(StringComparer.Ordinal) { ["claude"] = "claude", ["codex"] = "codex", ["antigravity"] = "agy" };

    private readonly Lock _gate = new();
    private readonly CliMailbox _mailbox;
    private readonly CliTrial _trial;
    private readonly CliUpdatesHost _host;
    private readonly TimeSpan _quick;
    private CliOperationDto? _operation;
    private DateTimeOffset _switchedUtc = DateTimeOffset.MinValue;

    public CliUpdates(CliMailbox mailbox, CliTrial trial, CliUpdatesHost host, TimeSpan? quick = null)
    {
        (_mailbox, _trial, _host, _quick) = (mailbox, trial, host, quick ?? TimeSpan.FromMinutes(3));
        _operation = host.Load();
        NotSetUp = mailbox.NotSetUp(host.SearchPath);
        if (_operation is { EndedUtc: null } left)
        {
            _ = Task.Run(() => GuardedAsync(left, CloseAsync));
        }
    }

    public string NotSetUp { get; }

    public CliOperationDto? Operation
    {
        get
        {
            lock (_gate)
            {
                return _operation;
            }
        }
    }

    /// <summary>This server's own word for a CLI that a caller named, or nothing: what came in an address goes no further than this.</summary>
    public static string? Named(string asked) => Clis.Keys.FirstOrDefault(runtime => runtime == asked);

    /// <summary>The version that going back leads to, by runtime. A runtime without one is not in it.</summary>
    public IReadOnlyDictionary<string, string> Previous() =>
        NotSetUp.Length > 0
            ? new Dictionary<string, string>()
            : Clis.Select(c => (Runtime: c.Key, Version: _mailbox.VersionOf(_mailbox.Previous(c.Value))))
                .Where(c => c.Version.Length > 0)
                .ToDictionary(c => c.Runtime, c => c.Version, StringComparer.Ordinal);

    public CliStart Start(string runtime, string kind, string by)
    {
        if (NotSetUp.Length > 0)
        {
            return new CliStart.Impossible(NotSetUp);
        }

        var cli = Clis[runtime];
        lock (_gate)
        {
            if (_operation is { EndedUtc: null } running)
            {
                return new CliStart.Busy(running);
            }

            var id = Guid.NewGuid().ToString("N");
            // Looked up in here: the operation that ended a moment ago may have changed what "the one before" is.
            var release = kind == Back ? _mailbox.Previous(cli) : CliMailbox.ReleaseOf(id, cli);
            if (release.Length == 0)
            {
                return new CliStart.Impossible(CliReasons.Sentence("no_previous"));
            }

            var begun = new CliOperationDto(
                id, runtime, kind, by, DateTimeOffset.UtcNow, "waiting", _mailbox.VersionInUse(cli), _mailbox.VersionOf(release), Release: release);
            // On disk before anybody is told, and before the updater is asked: a server that stops now finds it again.
            _host.Save(begun);
            _operation = begun;
            _ = Task.Run(() => GuardedAsync(begun, kind == Back ? BackAsync : UpdateAsync));

            return new CliStart.Begun(begun);
        }
    }

    /// <summary>Runs one operation to an end, whatever happens in it: one that never ended would forbid every later one.</summary>
    private async Task GuardedAsync(CliOperationDto operation, Func<CliOperationDto, string, Task<string>> work)
    {
        try
        {
            End(await work(operation, Clis[operation.Runtime]));
        }
        catch (OperationCanceledException) when (_host.Stopping.IsCancellationRequested)
        {
            // Left open on disk on purpose: the next start of this server closes it, after looking at what really happened.
        }
        catch (Exception e)
        {
            _host.Report($"the {operation.Kind} of {operation.Runtime} failed outside the updater", e);
            End(Happened(operation, Clis[operation.Runtime]) ? string.Empty : "This server failed in the middle of it. Its log says more.");
        }
    }

    private async Task<string> UpdateAsync(CliOperationDto operation, string cli)
    {
        var prepared = await _mailbox.AskAsync(operation.Id, "prepare", cli, Preparing, OnStep, _host.Stopping);
        if (!prepared.Done)
        {
            return prepared.Reason == CliReasons.NobodyAnswers
                ? CliReasons.Sentence(prepared.Reason)
                : await ThrownAwayAsync(operation, cli, CliReasons.Sentence(prepared.Reason), after: prepared);
        }

        Move(o => o with { Step = "trying", To = prepared.Version });
        if (prepared.Version == operation.From)
        {
            await DiscardAsync(operation, cli);

            return string.Empty;
        }

        return await _trial.RunAsync(operation.Runtime, _mailbox.EntryOf(operation.Id, cli), prepared.Version, operation.By, _host.Stopping) is { Length: > 0 } why
            ? await ThrownAwayAsync(operation, cli, why)
            : await SwitchAsync(operation, cli, "switch");
    }

    private Task<string> BackAsync(CliOperationDto operation, string cli) => SwitchAsync(operation, cli, "back");

    private async Task<string> SwitchAsync(CliOperationDto operation, string cli, string action)
    {
        Move(o => o with { Step = "switching" });
        var answer = await _mailbox.AskAsync(operation.Id, action, cli, _quick, null, _host.Stopping);
        if (!answer.Done)
        {
            // Not "it failed": a lost answer may hide a switch that was made. Throwing away is done after it, and never touches a version
            // in use, so when this returns the link has its last word.
            await DiscardAsync(operation, cli, answer);
        }

        if (!Happened(operation, cli))
        {
            return CliReasons.Sentence(answer.Reason);
        }

        var switchedBefore = _switchedUtc;
        Switched(operation.Runtime);
        await CleanAsync(operation, cli, switchedBefore);

        return string.Empty;
    }

    private bool Happened(CliOperationDto operation, string cli) => _mailbox.InUse(cli) == operation.Release;

    /// <summary>An operation of the server before this one: nothing is tried again, it is only brought to a true end.</summary>
    private async Task<string> CloseAsync(CliOperationDto operation, string cli)
    {
        // Whatever the set-up looks like now: what nobody took yet must not run later.
        var untaken = _mailbox.WithdrawAll();
        // With a set-up that is incomplete now there is nobody to ask, and the link still says what happened.
        if (NotSetUp.Length == 0)
        {
            // What was still waiting was the operation's last request, unless it was a discard: that one follows a request which may be at work.
            var nothingAtWork = untaken.Any(name => name.StartsWith($"{operation.Id}.", StringComparison.Ordinal) && !name.EndsWith(".discard", StringComparison.Ordinal));
            await DiscardAsync(operation, cli, nothingAtWork ? null : CliAnswer.Not(CliReasons.TookTooLong));
        }

        if (!Happened(operation, cli))
        {
            return CliReasons.Sentence(CliReasons.Interrupted);
        }

        // The updater may have switched after this server began to answer: a review may run with the old version, and the old number may be remembered.
        Switched(operation.Runtime);

        return string.Empty;
    }

    private async Task<string> ThrownAwayAsync(CliOperationDto operation, string cli, string why, CliAnswer? after = null)
    {
        await DiscardAsync(operation, cli, after);

        return why;
    }

    /// <summary>Throws the prepared version away, unless it is in use, and is the last thing the updater does for this operation.</summary>
    /// <param name="after">
    /// The answer before this one. When that request was taken and never answered it may still be at work: the updater does one thing after
    /// another, so this waits behind it for as long as systemd lets it run. Ending sooner would say "failed" of a switch that is still coming.
    /// </param>
    private Task<CliAnswer> DiscardAsync(CliOperationDto operation, string cli, CliAnswer? after = null) =>
        _mailbox.AskAsync(operation.Id, "discard", cli, _quick, null, _host.Stopping, after?.Reason == CliReasons.TookTooLong ? Preparing : null);

    /// <summary>
    /// Removes what is neither in use nor one press away. Going back leaves nothing of that kind. Not while a review runs that began before the switch BEFORE this one: it may use
    /// a version from back then. Nothing is lost by leaving it, the next update cleans up after both.
    /// </summary>
    private async Task CleanAsync(CliOperationDto operation, string cli, DateTimeOffset switchedBefore)
    {
        if (operation.Kind == Update && !_host.ReviewsRunSinceBefore(switchedBefore))
        {
            await _mailbox.AskAsync(operation.Id, "clean", cli, _quick, null, _host.Stopping);
        }
    }

    private void Switched(string runtime)
    {
        _switchedUtc = DateTimeOffset.UtcNow;
        _host.Forget(runtime);
    }

    private void OnStep(string step)
    {
        if (step is "downloading" or "checking" && Operation?.Step != step)
        {
            Move(o => o with { Step = step });
        }
    }

    private void End(string failure)
    {
        Move(o => o with { Step = failure.Length == 0 ? "done" : "failed", Reason = failure, EndedUtc = DateTimeOffset.UtcNow });
        if (Operation is { } o)
        {
            _host.Log($"{o.Kind} of {o.Runtime} by {o.By}: {o.Step}, {o.From} -> {o.To}{(failure.Length > 0 ? $" ({failure})" : string.Empty)}");
        }
    }

    private void Move(Func<CliOperationDto, CliOperationDto> change)
    {
        lock (_gate)
        {
            _operation = change(_operation!);
            _host.Save(_operation);
        }
    }
}
