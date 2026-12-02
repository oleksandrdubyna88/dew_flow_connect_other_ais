using System.Diagnostics;

namespace CoaiMcp.Tests;

/// <summary>
/// Whether this machine has a systemd USER manager a test can start units on — the condition the systemd cases of the detached-runner tests are skipped on, with the reason a person can act on. Asked by running the
/// product's own road: <c>systemd-run --user --collect</c> of a program that exits at once, exit code 0 or not (a missing manager is a fast non-zero exit of <c>systemd-run</c> itself, <c>v2/spikes/RESULTS_detach.md</c> §2).
/// </summary>
internal static class SystemdUser
{
    private static readonly Lazy<(bool Works, string Why)> Answer = new(() => Ask(sandbox: false));

    private static readonly Lazy<(bool Works, string Why)> SandboxAnswer = new(() => Ask(sandbox: true));

    internal static bool Works(out string why)
    {
        (var works, why) = Answer.Value;

        return works;
    }

    /// <summary>
    /// Whether a user manager can start a unit with a MOUNT NAMESPACE — the property set the check unit and the coder unit rely on (<c>ProtectSystem</c>, <c>TemporaryFileSystem</c>). A user manager that starts a plain unit can still
    /// refuse such a unit with exit 226 (NAMESPACE): a CI runner whose kernel limits unprivileged user namespaces does exactly that, and the boundary tests there must skip with this reason, as on any host the boundary cannot be made on
    /// (<c>RESULTS_coder_proof.md</c> "Still open"). The detached-runner tests need only <see cref="Works"/>.
    /// </summary>
    internal static bool WorksWithASandbox(out string why)
    {
        (var works, why) = SandboxAnswer.Value;

        return works;
    }

    /// <summary>The text <c>systemctl --user show</c> prints for the properties of a unit, or the sentence that says it could not be asked.</summary>
    internal static string Show(string unit, params string[] properties)
    {
        var info = new ProcessStartInfo("systemctl") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        info.ArgumentList.Add("--user");
        info.ArgumentList.Add("show");
        info.ArgumentList.Add(unit + ".service");
        foreach (var property in properties)
        {
            info.ArgumentList.Add("-p");
            info.ArgumentList.Add(property);
        }

        using var show = Process.Start(info)!;
        var text = show.StandardOutput.ReadToEnd();
        show.WaitForExit(10_000);

        return text;
    }

    /// <summary>True while a unit of that name is loaded and not finished.</summary>
    internal static bool IsActive(string unit) => Show(unit, "ActiveState").Contains("ActiveState=active", StringComparison.Ordinal);

    private static (bool Works, string Why) Ask(bool sandbox)
    {
        if (!OperatingSystem.IsLinux())
        {
            return (false, "systemd units exist on Linux only");
        }

        try
        {
            var info = new ProcessStartInfo("systemd-run") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            // The sandbox probe asks for the unit properties that need a mount namespace, the ones the boundary units set.
            string[] properties = sandbox ? ["-p", "ProtectSystem=strict", "-p", "TemporaryFileSystem=/run/user"] : [];
            string[] arguments = ["--user", "--quiet", "--collect", "--wait", .. properties, "/bin/true"];
            foreach (var arg in arguments)
            {
                info.ArgumentList.Add(arg);
            }

            using var probe = Process.Start(info)!;
            var said = probe.StandardError.ReadToEnd().Trim();
            probe.WaitForExit(10_000);

            return probe.ExitCode == 0 ? (true, string.Empty) : (false, sandbox
                ? $"no mount namespace for a systemd user unit here: `systemd-run --user` with ProtectSystem exited {probe.ExitCode} ({said})"
                : $"no systemd user manager here: `systemd-run --user` exited {probe.ExitCode} ({said})");
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            return (false, $"no systemd-run on this machine ({e.Message})");
        }
    }
}
