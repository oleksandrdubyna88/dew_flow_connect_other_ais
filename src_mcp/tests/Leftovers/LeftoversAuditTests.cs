using System.Diagnostics;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>The end-of-run audit (S4 scenarios 7 and 7a): it names only what THIS run claimed, it sees an undisposed folder under
/// any parent and a disposal that gave up, and its message carries each group under its own words. Every scenario that lists a
/// temp root passes a PRIVATE one; the kernel-owner seam stands in for the OS so the answers are the same on an elevated runner.</summary>
public sealed class LeftoversAuditTests : IDisposable
{
    private static readonly Func<string, bool> Mine = _ => true;

    /// <summary>No <c>TESTSTODELETE_RUN</c>: this process writes its own record, whatever the environment of the run that started it.</summary>
    private static readonly Func<string, string?> NoEnv = _ => null;

    private readonly OwnedScope _owned = DarwinLayout.FreshOwnedScope();

    public void Dispose() => _owned.Dispose();

    private static string Other => OwnerFixtures.Other;

    [Fact]
    public void A_symlinked_folder_is_not_followed()
    {
        var tmp = _owned.Dir("audit-link-tmp");
        var elsewhere = _owned.Dir("audit-link-target");
        var me = Owner.This;
        var name = Owned.NameFor("linked");
        File.WriteAllText(Path.Combine(tmp, name) + ".owner", me.Format() + "\n");
        DirectoryLinks.CreateOrSkip(Path.Combine(tmp, name), elsewhere); // a junction on Windows where symlinks need a privilege

        LeftoversAudit.ClaimedBy(tmp, me, Mine, NoEnv).Should().BeEmpty("a link is not a folder this run made");
    }

    private static string Plant(string tmp, string name, Owner? claim)
    {
        var dir = Path.Combine(tmp, name);
        Directory.CreateDirectory(dir);
        if (claim is not null) File.WriteAllText(dir + ".owner", claim.Format() + "\n");
        return dir;
    }

    /// <summary>A live process of this user that is not this one (a sibling child of the run): <c>sleep</c>, or <c>ping</c> on Windows.</summary>
    private sealed class LiveProcess : IDisposable
    {
        private readonly Process _process;

        private LiveProcess(Process process) => _process = process;

        public static LiveProcess Start()
        {
            var start = OperatingSystem.IsWindows()
                ? new ProcessStartInfo("ping") { ArgumentList = { "-n", "120", "127.0.0.1" } }
                : new ProcessStartInfo("sleep") { ArgumentList = { "120" } };
            start.UseShellExecute = false;
            start.RedirectStandardOutput = true;
            start.CreateNoWindow = true;
            return new LiveProcess(Process.Start(start) ?? throw new InvalidOperationException("the process did not start"));
        }

        /// <summary>The owner record of that process, as a run hands it down.</summary>
        public Owner Record() => Owner.This with { Pid = _process.Id, Start = OperatingSystem.IsLinux() ? Liveness.ReadLinuxStart(_process.Id) : null };

        public void Dispose()
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit();
            _process.Dispose();
        }
    }
}
