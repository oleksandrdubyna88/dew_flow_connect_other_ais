using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// The one place a detached backup process is described: this same program, the arguments after <c>--backup</c>, the data folder as its working folder, and the settings it must find.
/// </summary>
/// <remarks>
/// A transient <c>systemd-run</c> unit starts from the user manager's environment and not from the caller's, so a detached run that reads <c>COAI_BACKUP_DIR</c> from its environment would find
/// none. The keys it reads travel in the spec; the other roads pass the caller's environment along on their own.
/// </remarks>
internal static class BackupLaunch
{
    public const int Megabytes = 1024;

    /// <summary>The names a backup run reads its settings from: where the data is, which side, the folder, the schedule and the speed cap.</summary>
    public static readonly IReadOnlyList<string> CarriedKeys = ["COAI_DATA_DIR", "COAI_DATA_SIDE", BackupKeys.Directory, BackupKeys.Schedule, BackupKeys.MaxKbps];

    public static DetachSpec SpecOf(IReadOnlyList<string> backupArguments, BackupSettings settings, Func<string, string?> env) =>
        SpecFor(backupArguments, settings.DataDir, env, "coai-backup");

    /// <summary>This same program with <paramref name="arguments"/> (already complete, mode included), started in <paramref name="workingDirectory"/> with the settings it reads carried along.</summary>
    public static DetachSpec SpecFor(IReadOnlyList<string> arguments, string workingDirectory, Func<string, string?> env, string unitPrefix)
    {
        var (executable, prefix) = LocalRuntime.SelfInvocation();
        var carried = CarriedKeys
            .Select(name => (Name: name, Value: env(name)))
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .ToDictionary(pair => pair.Name, pair => pair.Value!, StringComparer.Ordinal);

        return new DetachSpec(executable, [.. prefix, .. arguments], workingDirectory, $"{unitPrefix}-{Guid.NewGuid().ToString("N")[..12]}", Megabytes, carried);
    }
}
