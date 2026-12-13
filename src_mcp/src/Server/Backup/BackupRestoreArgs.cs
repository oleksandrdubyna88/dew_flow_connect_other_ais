using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>
/// The arguments of <c>--backup-restore</c> (D13, D16): <c>--from &lt;home&gt;</c> with <c>--list</c>; or with <c>--verify-only</c> and an optional <c>--id</c>; or with <c>--to
/// &lt;new or empty folder&gt;</c> and an optional <c>--id</c> for a restore; or <c>--repair-rounds &lt;data folder&gt;</c> alone, the pass of D8 on a folder that was restored by hand. <c>--data-dir</c> names the data folder in use, only so a target inside it or around it is refused. An unknown,
/// repeated or contradictory flag is a refusal, never ignored.
/// </summary>
internal sealed record BackupRestoreArgs(bool List, bool VerifyOnly, string From, string Id, string To, string DataDir, string Repair = "", bool Detach = false, string StatusFile = "")
{
    public const string DetachFlag = "--detach";

    public const string StatusFileFlag = "--status-file";

    public const string ListFlag = "--list";

    public const string VerifyFlag = "--verify-only";

    public const string FromFlag = "--from";

    public const string IdFlag = "--id";

    public const string ToFlag = "--to";

    public const string DataDirFlag = "--data-dir";

    public const string RepairFlag = "--repair-rounds";

    private static readonly string[] Known = [ListFlag, VerifyFlag, FromFlag, IdFlag, ToFlag, DataDirFlag, RepairFlag, DetachFlag, StatusFileFlag];

    private static readonly HashSet<string> Valued = [FromFlag, IdFlag, ToFlag, DataDirFlag, RepairFlag, StatusFileFlag];

    /// <summary>The environment of this invocation: the process's own, with <c>--data-dir</c> over it.</summary>
    public Func<string, string?> Env(Func<string, string?> env) => name => name == "COAI_DATA_DIR" && DataDir.Length > 0 ? DataDir : env(name);

    /// <summary>The arguments after <c>--backup-restore</c>, or the sentence that says what is wrong with them. Pure.</summary>
    public static Outcome<BackupRestoreArgs> Parse(IReadOnlyList<string> args)
    {
        var scanned = Scan(args);
        if (!scanned.Ok)
        {
            return Outcome<BackupRestoreArgs>.Refuse(scanned.Why);
        }

        var parsed = Build(scanned.Value);

        return Contradiction(parsed) is { Length: > 0 } wrong ? Outcome<BackupRestoreArgs>.Refuse(wrong) : Outcome<BackupRestoreArgs>.Of(parsed);
    }

    private sealed record Scanned(HashSet<string> Seen, Dictionary<string, string> Values);

    private static Outcome<Scanned> Scan(IReadOnlyList<string> args)
    {
        var scanned = new Scanned([], []);
        for (var at = 0; at < args.Count; at++)
        {
            if (TakeOne(scanned, args, ref at) is { } problem)
            {
                return Outcome<Scanned>.Refuse(problem);
            }
        }

        return Outcome<Scanned>.Of(scanned);
    }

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

        if (NoValue(args, at))
        {
            return $"{flag} needs a value.";
        }

        scanned.Values[flag] = args[++at];

        return null;
    }

    private static string? FlagProblem(Scanned scanned, string flag)
    {
        if (!Known.Contains(flag))
        {
            return $"'{flag}' is not an argument of --backup-restore. Use {string.Join(", ", Known)}.";
        }

        return scanned.Seen.Add(flag) ? null : $"{flag} is given twice.";
    }

    private static bool NoValue(IReadOnlyList<string> args, int at) =>
        at + 1 >= args.Count || args[at + 1].StartsWith("--", StringComparison.Ordinal) || args[at + 1].Trim().Length == 0;

    private static BackupRestoreArgs Build(Scanned scanned) => new(
        scanned.Seen.Contains(ListFlag),
        scanned.Seen.Contains(VerifyFlag),
        scanned.Values.GetValueOrDefault(FromFlag, string.Empty),
        scanned.Values.GetValueOrDefault(IdFlag, string.Empty),
        scanned.Values.GetValueOrDefault(ToFlag, string.Empty),
        scanned.Values.GetValueOrDefault(DataDirFlag, string.Empty),
        scanned.Values.GetValueOrDefault(RepairFlag, string.Empty),
        scanned.Seen.Contains(DetachFlag),
        scanned.Values.GetValueOrDefault(StatusFileFlag, string.Empty));

    private static readonly Func<BackupRestoreArgs, string?>[] Rules =
    [
        a => When(a.From.Length == 0, $"{FromFlag} <the backup home> is needed."),
        a => When(a.List && a.VerifyOnly, $"{ListFlag} and {VerifyFlag} are two different things; give one."),
        a => When(a.List && (a.To.Length > 0 || a.Id.Length > 0), $"{ListFlag} shows the restore points of a home; it takes no {ToFlag} or {IdFlag}."),
        a => When(a.VerifyOnly && a.To.Length > 0, $"{VerifyFlag} places nothing; it takes no {ToFlag}."),
        a => When(!a.List && !a.VerifyOnly && a.To.Length == 0, $"A restore needs {ToFlag} <a new or empty folder>; or give {ListFlag} or {VerifyFlag}."),
        a => When(a.Detach && a.StatusFile.Length == 0, $"{DetachFlag} needs {StatusFileFlag} <a file>: the detached restore writes how it is going there, and ended."),
        a => When(a.StatusFile.Length > 0 && (a.List || a.VerifyOnly), $"{StatusFileFlag} belongs to a restore; {ListFlag} and {VerifyFlag} take none."),
        a => When(a.Id.Length > 0 && !BackupIds.IsId(a.Id), $"'{a.Id}' is not the id of a restore point (the name of a dated folder, like 2026-12-11T04-12-08Z)."),
    ];

    private static string? When(bool wrong, string sentence) => wrong ? sentence : null;

    private static string Contradiction(BackupRestoreArgs a) =>
        a.Repair.Length > 0 ? RepairContradiction(a) : Rules.Select(rule => rule(a)).FirstOrDefault(sentence => sentence is not null) ?? string.Empty;

    private static string RepairContradiction(BackupRestoreArgs a) =>
        new[] { a.List, a.VerifyOnly, a.From.Length > 0, a.Id.Length > 0, a.To.Length > 0, a.DataDir.Length > 0, a.Detach, a.StatusFile.Length > 0 }.Any(given => given)
            ? $"{RepairFlag} <data folder> is a mode of its own: it brings the rounds of a restored data folder up to date and takes no other argument."
            : string.Empty;
}
