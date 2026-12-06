using System.Reflection;
using System.Text;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// Role prompts: a shipped default EMBEDDED in the binary, an override layer on disk, a restore —
/// the prompt-catalog pattern, so editing a prompt is not a rebuild and restoring one is not an
/// archaeology dig.
/// </summary>
/// <remarks>
/// <para><b>Embedded, not copied beside the executable.</b> The release asset carries exactly one
/// file, and the first real run (2026-08-31) died on every `review_plan` because the prompts were
/// content files that the release never packaged — invisible in tests, where a project reference
/// copies them into the output. A default that can go missing is not a default.</para>
/// <para>Overrides live under the data dir and win while they exist; restore is deleting the
/// override. The server only READS here — editing arrives with the extension.</para>
/// </remarks>
public sealed class RolePrompts(string dataDir)
{
    private readonly Func<string, Stream> _open = OpenOverrideFile;

    /// <summary>A store whose override file is opened by <paramref name="open"/> — a seam, so a test can serve more bytes than the file had when it was looked at.</summary>
    internal RolePrompts(string dataDir, Func<string, Stream> open)
        : this(dataDir) => _open = open;

    private string OverrideDir => Path.Combine(dataDir, "prompts");

    /// <summary>
    /// The ids a person may edit: those whose real invocation reads the override through <see cref="Layered"/>, by that id. ONE list, owned here — <see cref="PromptSources"/> builds it, the page of prompts shows it, and
    /// <c>ASavedOverrideReachesTheRealInvocationTests</c> holds it equal to the ids it proved with a real invocation. Every other prompt is read-only.
    /// </summary>
    public static IReadOnlyList<string> EditableIds => PromptSources.EditableIds;

    /// <summary>The text of one prompt by its id — override first, then the shipped default.</summary>
    /// <remarks>
    /// Keyed by PROMPT id rather than by role since 2026-09-12. A role used to have exactly one
    /// prompt whose file name this class knew by a switch statement; a role a person defines has
    /// prompts this build has never heard of, and the file it wants is named by the prompt, which
    /// is what <see cref="ForChoice"/> always did underneath.
    /// </remarks>
    public string For(string promptId) => Text(promptId);

    /// <summary>
    /// One prompt from the catalog, override-first — the same layering as the role default,
    /// because a narrow lens somebody edited must survive the next release too.
    /// </summary>
    public string ForChoice(PromptChoice choice) => Text(choice.Id);

    /// <summary>
    /// Whether this prompt has any text at all — an override on disk, or a shipped default.
    /// </summary>
    /// <remarks>
    /// <para>Only a prompt a PERSON added can answer false: a shipped one's text is embedded in the
    /// binary, and a build missing one is a broken build that <see cref="Embedded"/> refuses loudly.
    /// It is a question rather than a nullable read because the caller's answer is a sentence — the
    /// round says which role it could not ask and why — not a fallback.</para>
    /// <para><b>Text, not a file.</b> This asked <c>File.Exists</c>, which made an empty file a
    /// prompt: somebody who creates the file before writing it — the ordinary order of doing that —
    /// got a reviewer launched with nothing to review by, instead of the sentence saying their role
    /// could not run. The predicate has to answer the same question the read does, or the round
    /// promises text it will not have. (codex, three times on story B2's code round.)</para>
    /// </remarks>
    public bool Has(PromptChoice choice) => choice.BuiltIn || !string.IsNullOrWhiteSpace(Override(choice.Id));

    /// <summary>What a person wrote for this id, or empty — the override layer alone, no shipped fallback.</summary>
    /// <remarks>For the gate's command texts (issue #467): their shipped layer is <c>CommandTexts</c>' in the
    /// core, so the server hands over only what is on disk, through the same id guard as every prompt.</remarks>
    public string Written(string promptId) => Override(promptId);

    /// <summary>The override file's text, or empty when there is no override.</summary>
    /// <remarks>
    /// Empty covers both "no file" and "a file that says nothing", which is what the callers mean by
    /// it: the layer below is the shipped default, and nothing is nothing either way.
    /// </remarks>
    private string Override(string promptId) => ReadOverride(promptId).Text;

    /// <summary>The most bytes an override file may hold: a bigger one is refused, not read. ONE number: <c>--prompts-json</c> hands it to the page (<c>overrideCapBytes</c>), whose Save refuses a longer text before it writes anything.</summary>
    public const int OverrideCapBytes = 64 * 1024;

    /// <summary>
    /// Why the override file of <paramref name="promptId"/> is NOT used although it is there — a symbolic link, a file that is not a regular file (a FIFO, a socket, a device, a folder), or a file over <see cref="OverrideCapBytes"/> — or empty when it is used or absent. A refused file is read as no
    /// override (the shipped text stays in force), and this is the sentence the prompts reader shows beside it.
    /// </summary>
    public string OverrideRefusal(string promptId) => ReadOverride(promptId).Refusal;

    /// <summary>
    /// The override file, OPENED ONCE and judged by what was opened: on Linux and macOS it is opened without following a final link and without
    /// waiting (<see cref="RegularFiles.OpenRegularNoFollow"/>), its kind is asked of the open descriptor, and the cap is counted on the bytes read
    /// from that descriptor \u2014 never on a length or a link asked of the path, which a swap between the look and the read would make stale.
    /// </summary>
    /// <remarks>
    /// <para><b>The residual, stated where the code reads it.</b> The FOLDER is judged by its path before the open: a folder replaced by a link
    /// between that look and the open is followed. The folder is the person's own data folder, and whoever can swap it can write the override
    /// itself. On Windows there is no FIFO to wait on and no no-follow open in .NET: the final link is judged by its path and the file opened
    /// with <see cref="File.OpenRead"/>, so a link swapped in between them is followed there; the cap is still counted on the bytes read.</para>
    /// </remarks>
    private (string Text, string Refusal) ReadOverride(string promptId)
    {
        var path = Path.Combine(OverrideDir, FileOf(promptId));
        if (new DirectoryInfo(OverrideDir).LinkTarget is not null || (OperatingSystem.IsWindows() && new FileInfo(path).LinkTarget is not null))
        {
            return (string.Empty, "the override file or its folder is a symbolic link, and a link is never read");
        }

        if (OperatingSystem.IsWindows() && !File.Exists(path))
        {
            return (string.Empty, string.Empty);
        }

        try
        {
            using var stream = _open(path);

            return RegularFiles.Capped(stream, OverrideCapBytes) switch
            {
                FileReadResult.Content content => (Encoding.UTF8.GetString(content.Bytes).TrimStart('\uFEFF'), string.Empty),
                _ => (string.Empty, TooLarge),
            };
        }
        catch (NotRegularFileException e)
        {
            // A link (refused by the open itself), a FIFO, a socket, a device, a directory: no override, and the reason in our own words.
            return (string.Empty, $"the override file is {e.Message}, so it is not read");
        }
        catch (FileNotFoundException)
        {
            // No override file, or one deleted between the person's Restore and this read: the shipped text, with nothing to explain.
            return (string.Empty, string.Empty);
        }
    }

    /// <summary>The one open of an override file: no-follow and non-blocking where there is a descriptor to judge, a plain read on Windows.</summary>
    private static Stream OpenOverrideFile(string path) =>
        OperatingSystem.IsWindows() ? File.OpenRead(path) : RegularFiles.OpenRegularNoFollow(path);

    private static readonly string TooLarge = $"the override file is larger than {OverrideCapBytes / 1024} KiB, so it is not read";

    /// <summary>Where a person writes the text for a prompt this build does not ship.</summary>
    /// <remarks>
    /// The round names it when a role has no text, because the DIRECTORY leaves somebody guessing
    /// both the file name and the extension — and the id is not always the file name, since it is
    /// sanitised on the way. (gemini, story B2's code round.)
    /// </remarks>
    public string FileToWrite(string promptId) => Path.Combine(OverrideDir, FileOf(promptId));

    /// <summary>
    /// One prompt's text: the override file if there is one, else what the binary ships.
    /// </summary>
    /// <remarks>
    /// The id becomes a FILE NAME, and since roles became data it is a person's text rather than a
    /// compiled constant. Composition refuses an id that is not <c>^[a-z0-9][a-z0-9-]*$</c> and
    /// refuses the basenames Windows reserves for devices, so nothing shaped like a path should
    /// arrive — this is the second lock, in the place that actually opens the file. Raised on the
    /// code round of the story that removed the enum, alongside the same guard in the adapters.
    /// </remarks>
    /// <remarks>
    /// An override that says NOTHING is not an override. It used to win on existing alone, so a
    /// half-written edit to a shipped prompt handed the reviewer an empty file where the binary had
    /// the real text — and for a shipped prompt the way to go back is deleting the file, which this
    /// now treats an empty one as. (Found beside the same defect in <see cref="Has"/>.)
    /// </remarks>
    private string Text(string promptId, bool optional = false) => Layered(promptId, () => Embedded(FileOf(promptId), optional)).Text;

    /// <summary>
    /// THE effective-text resolver (epoch 4 E4 s2): the person's override of <paramref name="promptId"/> when it has text, else <paramref name="shipped"/>. Every invocation of a prompt that a person can edit asks it, and
    /// <c>--prompts-json</c> asks it for the same id — so what the page shows is what the invocation takes. An override with no text is no override, as in <see cref="Has"/>.
    /// </summary>
    /// <remarks>
    /// <paramref name="shipped"/> is a delegate, so a prompt whose shipped text is not in <c>prompts/</c> (a coder's, a scout's, a question's) names its own source and the override layer is still this one. The delegate is called only
    /// when there is no override, so a missing resource still fails where it always did — at the invocation that needs it.
    /// </remarks>
    public PromptText Layered(string promptId, Func<string> shipped) =>
        Override(promptId) is var written && !string.IsNullOrWhiteSpace(written) ? new PromptText(written, Overridden: true) : new PromptText(shipped(), Overridden: false);

    /// <summary>
    /// <see cref="For"/> for a prompt the binary may not ship — a person's own security prompt —
    /// answering empty instead of throwing when there is neither an override with text nor shipped text.
    /// </summary>
    public string ForOptional(string promptId) => Text(promptId, optional: true);

    /// <summary>
    /// The one place a prompt id becomes a file name — read, write and restore alike.
    /// </summary>
    /// <remarks>
    /// It guarded the READ only, which was the seam codex found on story B1's second code round: an
    /// editor calling <c>Override("../../settings", text)</c> would have written outside the prompts
    /// directory while <c>For</c> sanitised the same id. Composition refuses an id that is not
    /// <c>^[a-z0-9][a-z0-9-]*$</c>, so nothing shaped like a path should arrive — but the prompt
    /// store is about to gain a caller in the extension, and a boundary only half of a type honours
    /// is not a boundary.
    /// </remarks>
    private static string FileOf(string promptId) => $"{FileName.Safe(promptId ?? string.Empty)}.md";

    /// <summary>The text compiled into this binary. Static: it depends on nothing on disk.</summary>
    public static string ShippedDefaultFor(string promptId, bool optional = false) => Embedded(FileOf(promptId), optional);

    private static string Embedded(string file, bool optional = false)
    {
        var name = $"CoaiMcp.prompts.{file}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream is null)
        {
            if (optional) return string.Empty;
            throw new InvalidOperationException(
                $"the prompt '{name}' is not embedded in this build — check the EmbeddedResource item in CoaiMcp.csproj");
        }
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public void Override(string promptId, string text)
    {
        Directory.CreateDirectory(OverrideDir);
        File.WriteAllText(Path.Combine(OverrideDir, FileOf(promptId)), text);
    }

    public void RestoreDefault(string promptId)
    {
        var overridePath = Path.Combine(OverrideDir, FileOf(promptId));
        if (File.Exists(overridePath))
        {
            File.Delete(overridePath);
        }
    }
}

/// <summary>The effective text of a prompt and whether it is a person's (<see cref="RolePrompts.Layered"/>).</summary>
public readonly record struct PromptText(string Text, bool Overridden);
