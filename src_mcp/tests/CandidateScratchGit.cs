using Xunit;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Tests;

/// <summary>
/// A scratch home and an isolated git configuration for the candidate security suites (E5 s3, the security verify): every process the suite starts, but the systemd ones, gets <c>HOME</c>, <c>XDG_CONFIG_HOME</c> and <c>GIT_CONFIG_GLOBAL</c> of folders of the test and <c>GIT_CONFIG_NOSYSTEM=1</c>, so
/// the real home and the real git configuration of the machine are never read, and a test can write the "person's configuration" (a filter, a merge driver) into a file of its own.
/// </summary>
/// <remarks>
/// <para>The only program a test configures is a marker program (<see cref="Program"/>): a shell script of the test's folder that writes one marker file and nothing else. A test asks <see cref="Ran"/> after the code under test.</para>
/// <para>The configuration file is written AFTER the test's own set-up commits, so the set-up does not run the programs it names.</para>
/// </remarks>
internal sealed class CandidateScratchGit : IDisposable
{
    private readonly TempDir _dir = TempDir.For("candscratch-");

    public CandidateScratchGit()
    {
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Markers);
        Directory.CreateDirectory(Programs);
    }

    /// <summary>The scratch home.</summary>
    public string Home => _dir.At("home");

    /// <summary>The folder the marker programs write into.</summary>
    public string Markers => _dir.At("markers");

    /// <summary>The folder of the marker programs.</summary>
    public string Programs => _dir.At("programs");

    /// <summary>The "global" git configuration of the test.</summary>
    public string ConfigFile => _dir.At("gitconfig");

    /// <summary>A folder of the scratch for a test's own use.</summary>
    public string Folder(string name) => _dir.At(name);

    /// <summary>The launcher that adds the scratch environment to every process it starts but systemd's.</summary>
    public IProcessLauncher Wrap(IProcessLauncher inner) => new Launcher(inner, this);

    /// <summary>Writes the person's configuration (replaces the file).</summary>
    public void WriteConfig(string text) => File.WriteAllText(ConfigFile, text);

    /// <summary>
    /// A marker program: a script that writes the marker <paramref name="name"/> and then does what <paramref name="tail"/> says (<c>cat</c> for a filter, <c>exit 0</c> for a merge driver, <c>exit 1</c> for an ssh command). Answers the script's path, to be named in a configuration as <c>sh &lt;path&gt;</c>.
    /// </summary>
    public string Program(string name, string tail)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the marker program is an sh script named in a git configuration by a Windows path (backslashes and a drive colon), which git reads as escapes, so the program could never run and a test that finds no marker would pass without proving anything");
        var path = Path.Combine(Programs, name + ".sh");
        File.WriteAllText(path, $"#!/bin/sh\ntouch '{Marker(name)}'\n{tail}\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }

    /// <summary>The path of the marker file of <paramref name="name"/>.</summary>
    public string Marker(string name) => Path.Combine(Markers, name);

    /// <summary>Whether the marker program <paramref name="name"/> ran.</summary>
    public bool Ran(string name) => File.Exists(Marker(name));

    /// <summary>The names of the markers that exist.</summary>
    public IReadOnlyList<string> Ran() => [.. Directory.GetFiles(Markers).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];

    /// <summary>Takes every marker away (after a positive control).</summary>
    public void ClearMarkers()
    {
        foreach (var file in Directory.GetFiles(Markers))
        {
            File.Delete(file);
        }
    }

    public void Dispose() => _dir.Dispose();

    private sealed class Launcher(IProcessLauncher inner, CandidateScratchGit scratch) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            if (request.Executable is "systemd-run" or "systemctl")
            {
                return inner.RunAsync(request, ct);
            }

            var environment = new Dictionary<string, string?>(request.Environment, StringComparer.Ordinal);
            environment.TryAdd("HOME", scratch.Home);
            environment.TryAdd("XDG_CONFIG_HOME", scratch.Home);
            environment.TryAdd("GIT_CONFIG_GLOBAL", scratch.ConfigFile);
            environment.TryAdd("GIT_CONFIG_NOSYSTEM", "1");

            return inner.RunAsync(request with { Environment = environment }, ct);
        }
    }
}
