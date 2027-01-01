using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Install;
using CoaiMcp.Runners.Files;
using CoaiMcp.Store;

namespace CoaiMcp.Server.Rounds;

/// <summary>
/// The reads of the rounds for a window that has more than one folder to show: with <c>--claude-folder</c> they read the folder of Claude Code's server here, whatever side the window is on and whatever its own setting says.
/// </summary>
/// <remarks>
/// <b>The reads after the log are bound to its folder.</b> The entry may be changed between the list and a round's findings, and a round of one folder must never be shown or exported under the name of another. So the caller
/// sends <see cref="StoreFlag"/> with the id it was given, and another folder is <see cref="Changed"/> before anything is read.
/// </remarks>
internal static class ClaudeStore
{
    public const string StoreFlag = "--store";

    /// <summary>The same answer for the folder that this run was given (<c>COAI_DATA_DIR</c>, else the default one): a window's own folder, or an old one that it kept.</summary>
    public const string GivenFlag = "--given-folder";

    /// <summary>The folder is not the one that the caller listed: list again.</summary>
    public const int Changed = 75;

    /// <summary>The folder cannot be known or is not there.</summary>
    public const int NotRead = 74;

    private const int BadRequest = 65;

    /// <summary>What a read starts with: the store it is about, none without the flag, or the exit code and the sentence of a refusal.</summary>
    internal sealed record Entered(LoggedStore? Store, int Code, string Why)
    {
        public static readonly Entered Here = new(null, 0, string.Empty);
    }

    /// <summary>Makes the folder that <paramref name="args"/> ask for the data folder of this process; without a flag nothing changes.</summary>
    public static Entered Enter(IReadOnlyList<string> args, Func<string, string?> env)
    {
        var bound = BoundTo(args);
        if (args.Contains(DataFolder.ClaudeFlag) || args.Contains(GivenFlag))
        {
            return AsListed(Open(args.Contains(DataFolder.ClaudeFlag), env), bound);
        }

        return bound is null ? Entered.Here : new(null, BadRequest, $"{StoreFlag} goes with {DataFolder.ClaudeFlag} or {GivenFlag}");
    }

    private static Entered Open(bool ofClaude, Func<string, string?> env)
    {
        var (hasClient, refusal) = ofClaude ? DataFolder.EnterClaude(env) : (false, PanelSettings.NamedRootMissing(env, File.GetAttributes));
        if (refusal.Length > 0)
        {
            return new(null, NotRead, refusal);
        }

        var dataDir = PanelSettings.FromEnvironment(env).DataDir;
        var place = PlaceOf(dataDir);
        // From here on the run reads the very place that the id is of: a link that is turned to another folder now changes nothing.
        new DataFolder(place, string.Empty).IntoThisProcess();

        return new(new LoggedStore(IdOf(place), dataDir, hasClient ? "claude" : "none"), 0, string.Empty);
    }

    /// <summary>The folder must be the one that the caller listed, when it names one.</summary>
    private static Entered AsListed(Entered opened, string? bound) =>
        bound is null || opened.Store is null || bound == opened.Store.Id ? opened : new(null, Changed, "the data folder changed since the rounds were listed; list them again");

    /// <summary>Where a folder really is: two spellings of one place, a link and its target, are one store. A folder that is not there yet is its own place.</summary>
    private static string PlaceOf(string dataDir)
    {
        var real = RealPath.Resolve(Path.GetFullPath(dataDir));

        return Path.TrimEndingDirectorySeparator(real.Ok ? real.Path : Path.GetFullPath(dataDir));
    }

    private static string IdOf(string place) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? place.ToUpperInvariant() : place)))[..16];

    /// <summary>The store a caller names, empty when the flag has no value: that is no store, so it never fits.</summary>
    private static string? BoundTo(IReadOnlyList<string> args)
    {
        for (var at = 1; at < args.Count; at++)
        {
            if (args[at] == StoreFlag)
            {
                return args.ElementAtOrDefault(at + 1) ?? string.Empty;
            }
        }

        return null;
    }
}

/// <summary>The keys of <c>--findings-many</c>: a file, or stdin for <c>-</c>, because a path of the caller's side means nothing on this one.</summary>
internal static class RoundKeysInput
{
    /// <summary>A thousand keys are about 100 KB.</summary>
    public const int MaxBytes = 1024 * 1024;

    public static string Read(string keysFile)
    {
        if (keysFile != "-")
        {
            return File.ReadAllText(keysFile);
        }

        using var stdin = Console.OpenStandardInput();
        var buffer = new byte[MaxBytes + 1];
        var read = stdin.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);

        return read > MaxBytes ? throw new IOException($"more than {MaxBytes} bytes of keys") : Encoding.UTF8.GetString(buffer, 0, read);
    }
}
