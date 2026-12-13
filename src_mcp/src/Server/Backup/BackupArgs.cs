using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>What <c>--backup</c> was asked to do (D13 of <c>research/PLAN_data_folder_backup.md</c>).</summary>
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
        var scanned = Scan(args);
        if (!scanned.Ok)
        {
            return Outcome<BackupArgs>.Refuse(scanned.Why);
        }

        var parsed = Build(scanned.Value);

        return Contradiction(parsed) is { Length: > 0 } wrong ? Outcome<BackupArgs>.Refuse(wrong) : Outcome<BackupArgs>.Of(parsed);
    }

    private const string WorkerFlag = BackupProcessHost.WorkerFlag;

    private const string RunIdFlag = BackupProcessHost.RunIdFlag;

    private static readonly string[] Known = [IfDueFlag, DetachFlag, StartNewFlag, AllowSameFlag, AdoptFlag, DataDirFlag, ToFlag, WorkerFlag, RunIdFlag];

    private static readonly HashSet<string> Valued = [DataDirFlag, ToFlag, RunIdFlag];

    /// <summary>What the scan of the arguments found: each flag that was given, the value of each flag that takes one, and the flags a worker is handed, in the order given.</summary>
    private sealed record Scanned(HashSet<string> Seen, Dictionary<string, string> Values, List<string> Passed);

    private static Outcome<Scanned> Scan(IReadOnlyList<string> args)
    {
        var scanned = new Scanned([], [], []);
        for (var at = 0; at < args.Count; at++)
        {
            if (TakeOne(scanned, args, ref at) is { } problem)
            {
                return Outcome<Scanned>.Refuse(problem);
            }
        }

        return Outcome<Scanned>.Of(scanned);
    }

    /// <summary>Takes the flag at <paramref name="at"/> (and its value, moving <paramref name="at"/> past it); the sentence when it is wrong.</summary>
    private static string? TakeOne(Scanned scanned, IReadOnlyList<string> args, ref int at)
    {
        var flag = args[at];
        if (FlagProblem(scanned, flag) is { } bad)
        {
            return bad;
        }

        if (!Valued.Contains(flag))
        {
            return null;
        }

        if (ValueProblem(args, at, flag) is { } missing)
        {
            return missing;
        }

        scanned.Values[flag] = args[++at];
        Remember(scanned, flag, args[at]);

        return null;
    }

    private static string? FlagProblem(Scanned scanned, string flag)
    {
        if (!Known.Contains(flag))
        {
            return $"'{flag}' is not an argument of --backup. Use {string.Join(", ", Known)}.";
        }

        return scanned.Seen.Add(flag) ? null : $"{flag} is given twice.";
    }

    private static string? ValueProblem(IReadOnlyList<string> args, int at, string flag) => NoValue(args, at) ? $"{flag} needs a value." : null;

    private static bool NoValue(IReadOnlyList<string> args, int at) => at + 1 >= args.Count || IsNotAValue(args[at + 1]);

    private static bool IsNotAValue(string text) => text.StartsWith("--", StringComparison.Ordinal) || text.Trim().Length == 0;

    /// <summary>A flag the supervisor hands its worker, spelled as given; the run id is the worker's own and is not handed on.</summary>
    private static void Remember(Scanned scanned, string flag, string value)
    {
        if (flag != RunIdFlag)
        {
            scanned.Passed.AddRange([flag, value]);
        }
    }

    private static BackupArgs Build(Scanned scanned) => new(
        scanned.Seen.Contains(IfDueFlag),
        scanned.Seen.Contains(DetachFlag),
        scanned.Seen.Contains(StartNewFlag),
        scanned.Seen.Contains(AllowSameFlag),
        scanned.Seen.Contains(AdoptFlag),
        scanned.Seen.Contains(WorkerFlag),
        scanned.Values.GetValueOrDefault(RunIdFlag, string.Empty),
        scanned.Values.GetValueOrDefault(DataDirFlag, string.Empty),
        scanned.Values.GetValueOrDefault(ToFlag, string.Empty),
        scanned.Passed);

    private static readonly Func<BackupArgs, string?>[] Rules =
    [
        a => When(a.StartNew && a.Adopt, $"{StartNewFlag} and {AdoptFlag} are two different presses; give one."),
        a => When(a.AllowSameVolume && !a.StartNew, $"{AllowSameFlag} goes with {StartNewFlag} only."),
        a => When(a.IsSeriesPress && (a.IfDue || a.Detach || a.Worker), $"{StartNewFlag} and {AdoptFlag} stand alone: they take no {IfDueFlag}, {DetachFlag} or {WorkerFlag}."),
        a => When(a.Worker && (a.IfDue || a.Detach), $"{WorkerFlag} is what the supervisor starts; it takes no {IfDueFlag} or {DetachFlag}."),
        a => When(a.Worker && a.RunId.Length == 0, $"{WorkerFlag} needs {RunIdFlag}."),
        a => When(!a.Worker && a.RunId.Length > 0, $"{RunIdFlag} goes with {WorkerFlag} only."),
        a => When(a.Worker && !BackupIds.IsId(a.RunId), $"'{a.RunId}' is not the id of a run."),
    ];

    private static string? When(bool wrong, string sentence) => wrong ? sentence : null;

    private static string Contradiction(BackupArgs a) => Rules.Select(rule => rule(a)).FirstOrDefault(sentence => sentence is not null) ?? string.Empty;
}
