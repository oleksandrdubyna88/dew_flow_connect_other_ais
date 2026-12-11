using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>What <c>--backup</c> was asked to do (D13 of <c>todo/PLAN_data_folder_backup.md</c>).</summary>
/// <param name="PassedFlags">The flags the supervisor hands its worker, spelled as they were given, so the worker reads the settings the same way.</param>
internal sealed record BackupArgs(
    bool IfDue, bool Detach, bool StartNew, bool AllowSameVolume, bool Adopt, bool Worker, string RunId, string DataDir, string To, IReadOnlyList<string> PassedFlags)
{
    public const string IfDueFlag = "--if-due";

    public const string DetachFlag = "--detach";

    public const string StartNewFlag = "--start-new-series";

    public const string AllowSameFlag = "--allow-same-volume";

    public const string AdoptFlag = "--adopt-series";

    public const string DataDirFlag = "--data-dir";

    public const string ToFlag = "--to";

    /// <summary>A transition of D3, made by a person's press: it copies no data.</summary>
    public bool IsSeriesPress => StartNew || Adopt;

    /// <summary>The environment this invocation reads its settings from: the process's own, with <c>--data-dir</c> and <c>--to</c> over it.</summary>
    public Func<string, string?> Env(Func<string, string?> env) => name => name switch
    {
        "COAI_DATA_DIR" when DataDir.Length > 0 => DataDir,
        BackupKeys.Directory when To.Length > 0 => To,
        _ => env(name),
    };

    /// <summary>The arguments after <c>--backup</c>, or the sentence that says what is wrong with them. Pure. An unknown, repeated or contradictory flag is a refusal, never ignored.</summary>
    public static Outcome<BackupArgs> Parse(IReadOnlyList<string> args)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string runId = string.Empty, dataDir = string.Empty, to = string.Empty;
        List<string> passed = [];
        for (var at = 0; at < args.Count; at++)
        {
            var flag = args[at];
            if (!Known.Contains(flag))
            {
                return Outcome<BackupArgs>.Refuse($"'{flag}' is not an argument of --backup. Use {string.Join(", ", Known)}.");
            }

            if (!seen.Add(flag))
            {
                return Outcome<BackupArgs>.Refuse($"{flag} is given twice.");
            }

            if (!Valued.Contains(flag))
            {
                continue;
            }

            if (at + 1 >= args.Count || args[at + 1].StartsWith("--", StringComparison.Ordinal) || args[at + 1].Trim().Length == 0)
            {
                return Outcome<BackupArgs>.Refuse($"{flag} needs a value.");
            }

            var value = args[++at];
            (runId, dataDir, to) = (flag == RunIdFlag ? value : runId, flag == DataDirFlag ? value : dataDir, flag == ToFlag ? value : to);
            if (flag != RunIdFlag)
            {
                passed.AddRange([flag, value]);
            }
        }

        var parsed = new BackupArgs(
            seen.Contains(IfDueFlag), seen.Contains(DetachFlag), seen.Contains(StartNewFlag), seen.Contains(AllowSameFlag), seen.Contains(AdoptFlag), seen.Contains(WorkerFlag), runId, dataDir, to, passed);

        return Contradiction(parsed) is { Length: > 0 } wrong ? Outcome<BackupArgs>.Refuse(wrong) : Outcome<BackupArgs>.Of(parsed);
    }

    private const string WorkerFlag = BackupProcessHost.WorkerFlag;

    private const string RunIdFlag = BackupProcessHost.RunIdFlag;

    private static readonly string[] Known = [IfDueFlag, DetachFlag, StartNewFlag, AllowSameFlag, AdoptFlag, DataDirFlag, ToFlag, WorkerFlag, RunIdFlag];

    private static readonly HashSet<string> Valued = [DataDirFlag, ToFlag, RunIdFlag];

    private static string Contradiction(BackupArgs a) => (a.StartNew, a.Adopt, a.Worker) switch
    {
        (true, true, _) => $"{StartNewFlag} and {AdoptFlag} are two different presses; give one.",
        _ when a.AllowSameVolume && !a.StartNew => $"{AllowSameFlag} goes with {StartNewFlag} only.",
        _ when a.IsSeriesPress && (a.IfDue || a.Detach || a.Worker) => $"{StartNewFlag} and {AdoptFlag} stand alone: they take no {IfDueFlag}, {DetachFlag} or {WorkerFlag}.",
        _ when a.Worker && (a.IfDue || a.Detach) => $"{WorkerFlag} is what the supervisor starts; it takes no {IfDueFlag} or {DetachFlag}.",
        _ when a.Worker && a.RunId.Length == 0 => $"{WorkerFlag} needs {RunIdFlag}.",
        _ when !a.Worker && a.RunId.Length > 0 => $"{RunIdFlag} goes with {WorkerFlag} only.",
        _ when a.Worker && !BackupIds.IsId(a.RunId) => $"'{a.RunId}' is not the id of a run.",
        _ => string.Empty,
    };
}
