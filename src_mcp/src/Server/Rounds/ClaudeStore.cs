using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Install;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server.Rounds;

/// <summary>
/// Which data folder an answer of <c>--log</c> was read from (issue #1256): there only with <c>--claude-folder</c> or <c>--given-folder</c>, so a caller tells a server that understood the flag from an older one that passed it over.
/// </summary>
/// <param name="Id">The start of the SHA-256 of the folder's real path: what the reads after this one are bound to.</param>
/// <param name="Client"><c>claude</c>, or <c>none</c> when Claude Code has no <c>coai</c> entry here (then the folder is the one a server without any entry would use) or was not asked about.</param>
/// <param name="NewestRound">When the newest round of the folder started, in UTC; absent when it has none.</param>
public sealed record LoggedStore(string Id, string DataDir, string Client, string? NewestRound = null);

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

    /// <summary>Makes the folder of Claude Code the data folder of this process when <paramref name="args"/> ask for it.</summary>
    public static Entered Enter(IReadOnlyList<string> args, Func<string, string?> env)
    {
        var bound = BoundTo(args);
        var ofClaude = args.Contains(DataFolder.ClaudeFlag);
        if (!ofClaude && !args.Contains(GivenFlag))
        {
            return bound is null ? Entered.Here : new(null, BadRequest, $"{StoreFlag} goes with {DataFolder.ClaudeFlag} or {GivenFlag}");
        }

        var (hasClient, refusal) = ofClaude ? DataFolder.EnterClaude(env) : (false, PanelSettings.NamedRootMissing(env, File.GetAttributes));
        if (refusal.Length > 0)
        {
            return new(null, NotRead, refusal);
        }

        var dataDir = PanelSettings.FromEnvironment(env).DataDir;
        var store = new LoggedStore(IdOf(dataDir), dataDir, hasClient ? "claude" : "none");

        return bound is null || bound == store.Id
            ? new(store, 0, string.Empty)
            : new(null, Changed, "the data folder changed since the rounds were listed; list them again");
    }

    /// <summary>The id of a folder. Two spellings of one place, a link and its target, are one store.</summary>
    internal static string IdOf(string dataDir)
    {
        var real = RealPath.Resolve(Path.GetFullPath(dataDir));
        var path = Path.TrimEndingDirectorySeparator(real.Ok ? real.Path : Path.GetFullPath(dataDir));

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path)))[..16];
    }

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

    public static string Read(string keysFile, Func<Stream> input)
    {
        if (keysFile != "-")
        {
            return File.ReadAllText(keysFile);
        }

        using var stdin = input();
        var buffer = new byte[MaxBytes + 1];
        var read = stdin.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);

        return read > MaxBytes ? throw new IOException($"more than {MaxBytes} bytes of keys") : Encoding.UTF8.GetString(buffer, 0, read);
    }
}
