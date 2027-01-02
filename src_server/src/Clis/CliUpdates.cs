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

    private static readonly TimeSpan Quick = TimeSpan.FromMinutes(3);

    private static readonly Dictionary<string, string> Clis = new(StringComparer.Ordinal) { ["claude"] = "claude", ["codex"] = "codex", ["antigravity"] = "agy" };

    private readonly Lock _gate = new();
    private readonly CliMailbox _mailbox;
    private readonly CliTrial _trial;
    private readonly CliUpdatesHost _host;
    private CliOperationDto? _operation;
    private DateTimeOffset _switchedUtc = DateTimeOffset.MinValue;

    public CliUpdates(CliMailbox mailbox, CliTrial trial, CliUpdatesHost host)
    {
        (_mailbox, _trial, _host) = (mailbox, trial, host);
        _operation = host.Load();
        NotSetUp = mailbox.NotSetUp(host.SearchPath);
        if (_operation is { EndedUtc: null } left)
        {
            // With the updater taken away meanwhile there is nobody to ask, and the version in use is what the PATH leads to.
            Running = Task.Run(() => GuardedAsync(left, NotSetUp.Length == 0 ? CloseAsync : (_, _) => Task.FromResult(CliReasons.Sentence(CliReasons.Interrupted))));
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

    /// <summary>The work in hand, for a test to wait for.</summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    public static bool Knows(string runtime) => Clis.ContainsKey(runtime);

    /// <summary>The version that going back leads to, by runtime. A runtime without one is not in it.</summary>
    public IReadOnlyDictionary<string, string> Previous() =>
        NotSetUp.Length > 0
            ? new Dictionary<string, string>()
            : Clis.Select(c => (Runtime: c.Key, Version: _mailbox.PreviousVersion(c.Value)))
                .Where(c => c.Version.Length > 0)
                .ToDictionary(c => c.Runtime, c => c.Version, StringComparer.Ordinal);

    public CliStart Start(string runtime, string kind, string by)
    {
        if (NotSetUp.Length > 0)
        {
            return new CliStart.Impossible(NotSetUp);
        }

        var cli = Clis[runtime];
        var to = kind == Back ? _mailbox.PreviousVersion(cli) : string.Empty;
        if (kind == Back && to.Length == 0)
        {
            return new CliStart.Impossible(CliReasons.Sentence("no_previous"));
        }

        lock (_gate)
        {
            if (_operation is { EndedUtc: null } running)
            {
                return new CliStart.Busy(running);
            }

            var begun = new CliOperationDto(Guid.NewGuid().ToString("N"), runtime, kind, by, DateTimeOffset.UtcNow, "waiting", _mailbox.VersionInUse(cli), to);
            // On disk before anybody is told, and before the updater is asked: a server that stops now finds it again.
            _host.Save(begun);
            _operation = begun;
            Running = Task.Run(() => GuardedAsync(begun, kind == Back ? BackAsync : UpdateAsync));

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
            End("This server failed in the middle of it. Its log says more; the version shown above is the one in use.");
        }
    }

    private async Task<string> UpdateAsync(CliOperationDto operation, string cli)
    {
        var prepared = await _mailbox.AskAsync(operation.Id, "prepare", cli, Preparing, OnStep, _host.Stopping);
        if (!prepared.Done)
        {
            return prepared.Reason == CliReasons.NobodyAnswers
                ? CliReasons.Sentence(prepared.Reason)
                : await ThrownAwayAsync(operation, cli, CliReasons.Sentence(prepared.Reason));
        }

        Move(o => o with { Step = "trying", To = prepared.Version });
        if (prepared.Version == operation.From)
        {
            await DiscardAsync(operation, cli);

            return string.Empty;
        }

        return await _trial.RunAsync(operation.Runtime, _mailbox.EntryOf(operation.Id, cli), prepared.Version, operation.By, _host.Stopping) is { Length: > 0 } why
            ? await ThrownAwayAsync(operation, cli, why)
            : await SwitchAsync(operation, cli);
    }

    private async Task<string> SwitchAsync(CliOperationDto operation, string cli)
    {
        Move(o => o with { Step = "switching" });
        var answer = await _mailbox.AskAsync(operation.Id, "switch", cli, Quick, null, _host.Stopping);
        if (!answer.Done)
        {
            // Not "it failed": a lost answer may hide a switch that was made. Throwing away is done after it, and never touches a version
            // in use, so when this returns the link has its last word.
            await DiscardAsync(operation, cli);
        }

        if (_mailbox.InUse(cli) != CliMailbox.ReleaseOf(operation.Id, cli))
        {
            return CliReasons.Sentence(answer.Reason);
        }

        await CleanAsync(operation, cli);
        Switched(operation.Runtime);

        return string.Empty;
    }

    private async Task<string> BackAsync(CliOperationDto operation, string cli)
    {
        Move(o => o with { Step = "switching" });
        var answer = await _mailbox.AskAsync(operation.Id, "back", cli, Quick, null, _host.Stopping);
        if (_mailbox.VersionInUse(cli) != operation.To)
        {
            return CliReasons.Sentence(answer.Reason);
        }

        Switched(operation.Runtime);

        return string.Empty;
    }

    /// <summary>An operation of the server before this one: nothing is tried again, it is only brought to a true end.</summary>
    private async Task<string> CloseAsync(CliOperationDto operation, string cli)
    {
        _mailbox.WithdrawAll();
        // The updater does one thing after another, so once this is done nothing of that operation is at work any more.
        await _mailbox.AskAsync(operation.Id, "discard", cli, Preparing, null, _host.Stopping, wait: Preparing);
        var finished = operation.Kind == Back
            ? _mailbox.VersionInUse(cli) == operation.To
            : _mailbox.InUse(cli) == CliMailbox.ReleaseOf(operation.Id, cli);

        return finished ? string.Empty : CliReasons.Sentence(CliReasons.Interrupted);
    }

    private async Task<string> ThrownAwayAsync(CliOperationDto operation, string cli, string why)
    {
        await DiscardAsync(operation, cli);

        return why;
    }

    private Task<CliAnswer> DiscardAsync(CliOperationDto operation, string cli) =>
        _mailbox.AskAsync(operation.Id, "discard", cli, Quick, null, _host.Stopping);

    /// <summary>
    /// Removes what is neither in use nor one press away. Not while a review runs that began before the switch BEFORE this one: it may use
    /// a version from back then. Nothing is lost by leaving it, the next update cleans up after both.
    /// </summary>
    private async Task CleanAsync(CliOperationDto operation, string cli)
    {
        if (!_host.ReviewsRunSinceBefore(_switchedUtc))
        {
            await _mailbox.AskAsync(operation.Id, "clean", cli, Quick, null, _host.Stopping);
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
