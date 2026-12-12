namespace CoaiMcp.Server;

/// <summary>
/// <c>--backup-restore</c> (D16 of <c>todo/PLAN_data_folder_backup.md</c>): restores a restore point of a backup home into a NEW folder, lists the restore points of a home, or only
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

        return parsed.Value.List ? ListAnswer(parsed.Value, output, note) : await RestoreAnswerAsync(parsed.Value, env, output, note, clock, ct, seams);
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
        var result = await BackupRestore.RunAsync(request, clock, seams, ct);

        return Answer(output, note, BackupRestoreAnswer.Of(result), result.Ok ? Done : Failed);
    }

    private static int Answer(TextWriter output, Action<string> note, BackupRestoreAnswer answer, int exit)
    {
        output.WriteLine(answer.ToJson());
        if (answer.Sentence is { Length: > 0 } sentence)
        {
            note(sentence);
        }

        return exit;
    }
}
