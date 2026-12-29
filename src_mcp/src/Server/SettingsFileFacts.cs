namespace CoaiMcp.Server;

/// <summary>
/// Which settings file the running service was built from, who wrote it and when — the facts a person needs when a value set
/// in VS Code is not in force (issue #1153).
/// </summary>
/// <remarks>
/// <para><b>Why it exists.</b> The extension writes <c>settings.json</c> into the data folder the WINDOW chose; the server
/// reads the one under <c>COAI_DATA_DIR</c>/<c>COAI_DATA_SIDE</c> of the client config that started it. When those two
/// part — a data folder moved by editing the client config alone — every change lands in a file no server reads, and the
/// server ran for weeks on a copy stamped by an extension three releases older, with nothing saying so. These facts make
/// the split visible where it bites: the health probe and the cap refusals.</para>
/// <para>Path, writer stamp and time only — never a setting's value, so nothing in it can carry a secret. The effective
/// value of a setting is NOT attributed to the file: the client's environment outranks it key by key.</para>
/// </remarks>
/// <param name="Path">The settings file this service looked for.</param>
/// <param name="State"><c>read</c>, <c>missing</c> or <c>unreadable</c>.</param>
/// <param name="WrittenBy">The file's <c>COAI_WRITTEN_BY</c> — empty when it has none.</param>
/// <param name="WrittenUtc">The file's last write, ISO-8601 UTC — empty when there is no file.</param>
/// <param name="Why">Why an unreadable file gave nothing — empty otherwise.</param>
public sealed record SettingsFileFacts(string Path, string State, string WrittenBy, string WrittenUtc, string Why = "")
{
    public const string Read = "read";
    public const string Missing = "missing";
    public const string Unreadable = "unreadable";

    /// <summary>The key the extension stamps its build into (<c>serverSettingsFile.ts</c>, <c>WRITTEN_BY</c>).</summary>
    public const string WrittenByKey = "COAI_WRITTEN_BY";

    /// <summary>Nothing known — a service built without a settings read (tests, a bare <see cref="PanelSettings"/>).</summary>
    public static readonly SettingsFileFacts None = new(string.Empty, string.Empty, string.Empty, string.Empty);

    /// <summary>
    /// The facts of the read that built a layer: its state and writer come from THAT read, and the time from the stamp the
    /// caller decided on, so the facts cannot describe a file that replaced the one read (plan round, codex).
    /// </summary>
    /// <param name="writtenUtc">The file's last write as the caller stamped it; <c>default</c> when there was no file.</param>
    internal static SettingsFileFacts Of(string path, SettingsLayer.Layered layer, DateTime writtenUtc)
    {
        var state = layer.Unread.Length > 0 ? Unreadable : layer.FileState.Length > 0 ? layer.FileState : Missing;
        var time = state == Missing || writtenUtc == default || writtenUtc == DateTime.MaxValue
            ? string.Empty
            : DateTime.SpecifyKind(writtenUtc, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);

        return new SettingsFileFacts(path, state, layer.WrittenBy, time, layer.Unread);
    }

    /// <summary>The file's last write as a stat answers it — <c>default</c> when it is not there or cannot be asked.</summary>
    internal static DateTime WrittenAt(string path)
    {
        try
        {
            var file = new FileInfo(path);

            return file.Exists ? file.LastWriteTimeUtc : default;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return default;
        }
    }

    /// <summary>
    /// One sentence for a refusal: which file, its writer and time, and what to compare when a value is not in force. Empty
    /// when nothing is known, so a caller appends it unconditionally.
    /// </summary>
    public string Sentence()
    {
        if (Path.Length == 0)
        {
            return string.Empty;
        }

        var file = State switch
        {
            Missing => $"no settings file at {Path}, so every setting not in this client's environment is at its default",
            Unreadable => $"the settings file {Path} could not be read ({Why}), so every setting not in this client's environment is at its default",
            _ => $"settings file {Path}{Writer()}",
        };

        return file
            + ". If a value set in VS Code is not in force, either this client's MCP config sets it in its environment (which wins over the file),"
            + " or the window writes another data folder: compare the window's data folder with COAI_DATA_DIR / COAI_DATA_SIDE in this client's MCP config";
    }

    private string Writer()
    {
        var by = WrittenBy.Length > 0 ? $", written by extension {WrittenBy}" : ", with no writer stamp";

        return WrittenUtc.Length > 0 ? $"{by} at {WrittenUtc}" : by;
    }
}
