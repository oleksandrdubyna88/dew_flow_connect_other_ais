using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Install;

namespace CoaiMcp.Tests;

/// <summary>Where the Claude mod lives in an <see cref="InstallWorld"/>, and the few reads the mod scenarios share. Every path is asked of the installer's own host, never spelled twice.</summary>
internal static class ModWorld
{
    internal static InstallHost Host(this InstallWorld world) => InstallHost.From(name => world.Env.GetValueOrDefault(name), OperatingSystem.IsWindows());

    internal static string ModsDir(this InstallWorld world) => world.Host().ClaudeModsDir;

    internal static string ModDir(this InstallWorld world) => world.Host().ClaudeModDir;

    /// <summary>The install record of a run: present only while a run is open or was stopped.</summary>
    internal static string Record(this InstallWorld world) => ModRecord.FileOf(world.Host());

    /// <summary>Everything in the mods folder (names only), one level: the mod folder, and any aside or temporary folder.</summary>
    internal static IReadOnlyList<string> ModsFolderNames(this InstallWorld world) =>
        Directory.Exists(world.ModsDir()) ? [.. Directory.GetFileSystemEntries(world.ModsDir()).Select(Path.GetFileName).Order(StringComparer.Ordinal)!] : [];

    /// <summary>One hash over a folder's file names and bytes — "the old folder is in place byte for byte" is a comparison. Empty for a folder that is not there.</summary>
    internal static string TreeHash(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return string.Empty;
        }

        var text = string.Concat(Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => $"{Path.GetRelativePath(folder, file).Replace('\\', '/')}={Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))};"));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>The hash a folder holding exactly the embedded files has.</summary>
    internal static string EmbeddedHash()
    {
        var withMarker = ClaudeMod.EmbeddedFiles.Append(new KeyValuePair<string, byte[]>(ClaudeMod.MarkerName, Encoding.UTF8.GetBytes(ClaudeMod.MarkerText)));
        var text = string.Concat(withMarker.OrderBy(one => one.Key, StringComparer.Ordinal)
            .Select(one => $"{one.Key}={Convert.ToHexString(SHA256.HashData(one.Value))};"));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>The mod folder of a world made to look like an OLDER install: one file changed, one extra file, and a sub folder the new files do not have.</summary>
    internal static void MakeOldFolder(InstallWorld world)
    {
        var folder = world.ModDir();
        foreach (var (relative, bytes) in ClaudeMod.EmbeddedFiles)
        {
            var path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }

        File.WriteAllText(Path.Combine(folder, ClaudeMod.MarkerName), ClaudeMod.MarkerText);
        File.AppendAllText(Path.Combine(folder, "hooks", "band.ts"), "\n// an older version\n");
        Directory.CreateDirectory(Path.Combine(folder, "old-sub"));
        File.WriteAllText(Path.Combine(folder, "old-sub", "gone.txt"), "this file is not in the new mod");
    }
}

/// <summary>
/// The skip of a mod scenario on native Windows: the mod target plans nothing there (SPEC decision 3, <see cref="ClaudeMod.WindowsSkip"/>), so a test that installs, stops or removes the mod has nothing to run. The skip itself is
/// tested on every OS (<c>TheClaudeModTargetTests.OnNativeWindows_TheModIsSkipped_AndSaysWhy_AndARestorePutsNothingThere</c>).
/// </summary>
public static class NativeWindows
{
    public const string Reason = "the coai band mod is not installed on native Windows (the target plans nothing there); this scenario runs on Linux and macOS";

    public static bool Is => OperatingSystem.IsWindows();
}
