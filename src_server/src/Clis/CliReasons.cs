namespace CoaiServer;

/// <summary>Why an update did not happen, as a code between this server and its updater and as a sentence for the page.</summary>
public static class CliReasons
{
    public const string NobodyAnswers = "nobody_answers";

    public const string TookTooLong = "took_too_long";

    public const string Interrupted = "interrupted";

    private const string SeeTheLog = "`journalctl -u coai-cli-updater` on the server says more.";

    private static readonly Dictionary<string, string> Sentences = new(StringComparer.Ordinal)
    {
        [NobodyAnswers] = "The updater on the server does not answer. Look at `systemctl status coai-cli-updater.path` there.",
        [TookTooLong] = $"The updater on the server did not finish in time. {SeeTheLog}",
        [Interrupted] = "The server was restarted before the update was finished.",
        ["no_space"] = "The server has less than 2 GB free for the new version.",
        ["install_failed"] = $"The vendor's installer failed or took longer than 15 minutes. {SeeTheLog}",
        ["no_program"] = $"The vendor's installer ended without the program where it was expected. {SeeTheLog}",
        ["does_not_start"] = "The new version does not start on this server.",
        ["not_prepared"] = "The new version was no longer there when it should come into use.",
        ["not_written"] = "The updater could not write into its folder.",
        ["no_previous"] = "There is no earlier version to go back to.",
        ["killed"] = $"The updater was stopped, by its time limit or because memory ran out. {SeeTheLog}",
    };

    public static string Sentence(string code) => Sentences.GetValueOrDefault(code, $"The updater on the server failed. {SeeTheLog}");
}
