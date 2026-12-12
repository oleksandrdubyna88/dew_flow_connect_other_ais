using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Runners.Detach;

/// <summary>
/// The <c>--setenv</c> options of a <c>systemd-run</c> unit: one for every variable the caller has and the spec names, each by NAME ONLY. A transient unit starts from the user manager's environment, so what the program must find from the
/// caller's own would be lost; <c>--setenv=NAME</c> without a value makes <c>systemd-run</c> copy the value from its own environment — which is the caller's with the spec's values applied (the launcher's request) — so no value, a secret among
/// them, is ever in an argument a process list shows. A value reaches the unit as a property of it, readable by the same user the way <c>/proc/&lt;pid&gt;/environ</c> is.
/// </summary>
internal static class SystemdEnvironment
{
    /// <summary>The names systemd itself sets on a unit it starts: a caller that is a unit has them, and they would be wrong on another unit.</summary>
    private static readonly HashSet<string> Owned = new(StringComparer.Ordinal)
    {
        "INVOCATION_ID", "JOURNAL_STREAM", "NOTIFY_SOCKET", "LISTEN_FDS", "LISTEN_PID", "LISTEN_FDNAMES", "MAINPID", "MANAGERPID", "WATCHDOG_PID", "WATCHDOG_USEC", "SYSTEMD_EXEC_PID", "FDSTORE", "TRIGGER_UNIT", "TRIGGER_PATH", "TRIGGER_TIMER_REALTIME_USEC", "TRIGGER_TIMER_MONOTONIC_USEC", "MONITOR_SERVICE_RESULT", "MONITOR_EXIT_CODE", "MONITOR_EXIT_STATUS", "MONITOR_UNIT",
    };

    /// <summary>The <c>--setenv=NAME</c> options for every distinct name of <paramref name="callerNames"/> and of the spec's own environment that a unit can take, in a stable order.</summary>
    public static IEnumerable<string> Options(IEnumerable<string> callerNames, IEnumerable<string> specNames) =>
        callerNames.Concat(specNames).Where(Takes).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(name => $"--setenv={name}");

    /// <summary>A name a unit can take and may have: the key pool's variables are never passed (<see cref="ProcessLauncher.PoolKeyPrefix"/>: no child of this server gets one), nor are the names of <see cref="Owned"/>.</summary>
    private static bool Takes(string name) => IsAName(name) && !Owned.Contains(name) && !name.StartsWith(ProcessLauncher.PoolKeyPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Letters, digits and underscores, not starting with a digit — what a unit's environment accepts (a bash function exported as <c>BASH_FUNC_f%%</c> is not one).</summary>
    private static bool IsAName(string name) =>
        name.Length > 0 && !char.IsAsciiDigit(name[0]) && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '_');
}
