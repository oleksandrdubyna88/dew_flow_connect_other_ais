using System.Diagnostics;
using CoaiMcp.Server;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>What the tests of the by-hand restore (E3.S2 and the plan gate's fixes) share: where the scripts are, whether the tools they need are there, and one way to run a program with a shaped path.</summary>
internal static class BackupByHandKit
{
    internal static string Scripts => Path.Combine(RepoPaths.Root(), "scripts", "backup");

    internal static bool OnPath(string tool) =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator).Any(folder => folder.Length > 0 && File.Exists(Path.Combine(folder, tool)));

    internal static void NeedShell()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the sh script runs where there is a sh; the PowerShell script has its own test");
        Assert.SkipUnless(OnPath("jq") && OnPath("gzip") && OnPath("sha256sum"), "the script needs jq, gzip and sha256sum");
    }

    /// <summary>Runs <paramref name="program"/> with <paramref name="args"/>; <paramref name="path"/>, when given, replaces the <c>PATH</c> of the child.</summary>
    internal static (int Code, string Out, string Err) RunOn(string? path, string program, params string[] args)
    {
        var info = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        if (path is not null)
        {
            info.Environment["PATH"] = path;
        }

        return OneShotProcess.Run(info, TimeSpan.FromMinutes(2));
    }

    internal static (int Code, string Out, string Err) Run(string program, params string[] args) => RunOn(null, program, args);

    internal static (int Code, string Out, string Err) Script(string home, string id, string target, string? path = null) =>
        RunOn(path ?? PathWithoutCoai(), "/bin/sh", Path.Combine(Scripts, "restore-by-hand.sh"), home, id, target);

    /// <summary>The shell script with extra variables in the environment of the child (the progress interval, say).</summary>
    internal static (int Code, string Out, string Err) ScriptWith(string home, string id, string target, IReadOnlyDictionary<string, string> environment, string? path = null)
    {
        var info = new ProcessStartInfo("/bin/sh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in new[] { Path.Combine(Scripts, "restore-by-hand.sh"), home, id, target })
        {
            info.ArgumentList.Add(arg);
        }

        info.Environment["PATH"] = path ?? PathWithoutCoai();
        foreach (var (name, value) in environment)
        {
            info.Environment[name] = value;
        }

        return OneShotProcess.Run(info, TimeSpan.FromMinutes(10));
    }

    /// <summary>The PowerShell script, run the way the tests of it run it.</summary>
    internal static (int Code, string Out, string Err) PowerShell(string home, string id, string target) =>
        RunOn(PathWithoutCoai(), "pwsh", "-NoProfile", "-File", Path.Combine(Scripts, "restore-by-hand.ps1"), "-BackupHome", home, "-Id", id, "-To", target);

    /// <summary>The PowerShell script with extra variables in the environment of the child.</summary>
    internal static (int Code, string Out, string Err) PowerShellWith(string home, string id, string target, IReadOnlyDictionary<string, string> environment)
    {
        var info = new ProcessStartInfo("pwsh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in new[] { "-NoProfile", "-File", Path.Combine(Scripts, "restore-by-hand.ps1"), "-BackupHome", home, "-Id", id, "-To", target })
        {
            info.ArgumentList.Add(arg);
        }

        info.Environment["PATH"] = PathWithoutCoai();
        foreach (var (name, value) in environment)
        {
            info.Environment[name] = value;
        }

        return OneShotProcess.Run(info, TimeSpan.FromMinutes(10));
    }

    /// <summary>Makes a folder read-only for its owner (a drive's root, a share's mount point); the tests that need it skip where a read-only folder is not one.</summary>
    internal static void ReadOnly(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }
    }

    internal static void Writable(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>The real <c>PATH</c> without any folder that holds a <c>coai-mcp</c>, so that a script finds none.</summary>
    internal static string PathWithoutCoai() =>
        string.Join(Path.PathSeparator, (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator).Where(folder => folder.Length > 0 && !File.Exists(Path.Combine(folder, "coai-mcp"))));

    /// <summary>That <c>PATH</c> with <paramref name="bin"/> first, holding a <c>coai-mcp</c> that runs the binary under test.</summary>
    internal static string PathWithCoai(TempDir bin)
    {
        var wrapper = Path.Combine(bin, "coai-mcp");
        File.WriteAllText(wrapper, $"#!/bin/sh\nexec \"{ServerBinary.Path}\" \"$@\"\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(wrapper, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return bin.Path + Path.PathSeparator + PathWithoutCoai();
    }
}
