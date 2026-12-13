namespace CoaiMcp.Server;

/// <summary>
/// <c>--backup-restore</c> (D16 of <c>research/PLAN_data_folder_backup.md</c>): restores a restore point of a backup home into a NEW folder, lists the restore points of a home, or only
/// verifies one. Stdout is one JSON object; a sentence for a person goes to stderr.
/// </summary>
/// <remarks>
/// <para><b>Exit codes.</b> 0 done (restored, verified, listed); 65 an argument that is wrong; 74 a refusal or a failure — the target is not empty, overlaps the data folder, the folder is
/// not a home, a file is damaged or missing. <b>Never 64</b>: a binary that knows this mode never answers like an old one.</para>
/// <para><b>Never reaches the data folder.</b> The live data folder is only named (<c>--data-dir</c> or the environment) so a target that overlaps it is refused; nothing is read from it or
/// written to it, and the mode works on a machine that has none yet. It is not a writer of the data folder (<see cref="Program.WriterModes"/>).</para>
/// </remarks>
internal static class BackupRestoreMode
{
    public const int Done = 0;

    public const int BadArgument = 65;

    public const int Failed = 74;

    /// <param name="args">The arguments AFTER <c>--backup-restore</c>.</param>
    public static async Task<int> RunAsync(
        IReadOnlyList<string> args, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupRestoreSeams? seams = null)
    {
        var parsed = BackupRestoreArgs.Parse(args);
        if (!parsed.Ok)
        {
            note(parsed.Why);

            return BadArgument;
        }

        return await DispatchAsync(parsed.Value, env, output, note, clock, ct, seams);
    }

    private static Task<int> DispatchAsync(
        BackupRestoreArgs given, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupRestoreSeams? seams) =>
        given.Repair.Length > 0 ? Task.FromResult(RepairAnswer(given.Repair, output, note))
        : given.Detach ? BackupRestoreDetach.RunAsync(given, env, output, note, clock, ct, seams)
        : given.List ? Task.FromResult(ListAnswer(given, output, note))
        : RestoreAnswerAsync(given, env, output, note, clock, ct, seams);

    public const string NotADataFolder = "not-a-data-folder";

    public const string RepairFailed = "repair-failed";

    /// <summary>The pass of D8 on a data folder that was restored by hand (<c>--repair-rounds</c>): writes the settled rounds of its session files that its database lacks. Idempotent: a round the database has is never touched.</summary>
    private static int RepairAnswer(string folder, TextWriter output, Action<string> note)
    {
        var full = Path.GetFullPath(folder);
        var repaired = File.Exists(Path.Combine(full, BackupDatabasePack.PlainName)) ? Repaired(full) : null;

        return repaired is null
            ? Answer(output, note, new BackupRestoreAnswer(BackupRestoreResult.Refused, NotADataFolder, $"The folder {full} holds no {BackupDatabasePack.PlainName}, so it is no restored data folder and there are no rounds to repair. Name the folder that was restored."), Failed)
            : Answer(output, note, repaired, repaired.Result == BackupRestoreResult.Repaired ? Done : Failed);
    }

    private static BackupRestoreAnswer Repaired(string full)
    {
        var repaired = BackupRestoreRounds.Repair(full);
        var sentence = repaired.Note.Trim().Length > 0 ? repaired.Note.Trim() : "Every settled round of the session files is in the database already; nothing was written.";

        return repaired.Failed
            ? new BackupRestoreAnswer(BackupRestoreResult.Failed, RepairFailed, sentence, Target: full)
            : new BackupRestoreAnswer(BackupRestoreResult.Repaired, null, sentence, Target: full, Rounds: repaired.Written);
    }

    private static int ListAnswer(BackupRestoreArgs given, TextWriter output, Action<string> note)
    {
        if (BackupRestoreChoice.HomeRefusal(given.From) is { } refused)
        {
            return Answer(output, note, BackupRestoreAnswer.Of(refused), Failed);
        }

        return Answer(output, note, BackupRestoreAnswer.Of(BackupRestore.List(given.From)), Done);
    }

    private static async Task<int> RestoreAnswerAsync(
        BackupRestoreArgs given, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupRestoreSeams? seams)
    {
        var live = PanelSettings.DataDirectoryFor(given.Env(env)).Path;
        var request = new BackupRestoreRequest(given.From, given.Id, given.To, live, given.VerifyOnly);
        var result = await RunRecordedAsync(given, request, note, clock, ct, seams);

        return Answer(output, note, BackupRestoreAnswer.Of(result), result.Ok ? Done : Failed);
    }

    /// <summary>The restore itself; with <c>--status-file</c> its state is written down while it runs and how it ended is written last, even when it ended by an exception (which then goes on).</summary>
    private static async Task<BackupRestoreResult> RunRecordedAsync(
        BackupRestoreArgs given, BackupRestoreRequest request, Action<string> note, TimeProvider clock, CancellationToken ct, BackupRestoreSeams? seams)
    {
        return given.StatusFile.Length == 0
            ? await BackupRestore.RunAsync(request, clock, seams, ct)
            : await RecordedAsync(new BackupRestoreStatusFile(given, clock, note), request, clock, ct, seams);
    }

    private static async Task<BackupRestoreResult> RecordedAsync(BackupRestoreStatusFile status, BackupRestoreRequest request, TimeProvider clock, CancellationToken ct, BackupRestoreSeams? seams)
    {
        status.Begin(seams?.Heartbeat);
        try
        {
            var result = await BackupRestore.RunAsync(request, clock, Counting(status, seams), ct);
            await status.EndAsync(result);

            return result;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            await status.EndAsync(BackupRestoreResult.Fail("crashed", $"The restore stopped on an unexpected error: {e.Message}"));

            throw;
        }
    }

    /// <summary>The seams the restore was given, and the status file told of every step.</summary>
    private static BackupRestoreSeams Counting(BackupRestoreStatusFile status, BackupRestoreSeams? seams)
    {
        var inner = seams?.At;

        return new BackupRestoreSeams(step => { inner?.Invoke(step); status.Seen(step); }, seams?.PinRefresh);
    }

    internal static int Answer(TextWriter output, Action<string> note, BackupRestoreAnswer answer, int exit)
    {
        output.WriteLine(answer.ToJson());
        if (answer.Sentence is { Length: > 0 } sentence)
        {
            note(sentence);
        }

        return exit;
    }
}
