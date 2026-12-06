using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CoaiMcp.Server;

namespace CoaiMcp;

/// <summary>
/// <c>coai-mcp --prompts-json</c> (epoch 4 E4 s2 t1): ONE JSON object with every prompt this build sends to another model — its id, facet and title, the shipped text, the EFFECTIVE text (what the real invocation takes, asked of the
/// same resolver, <see cref="RolePrompts.Layered"/>), the override text when a person saved one, whether it is editable and why not, the bytes of each, a token estimate and the mark <c>long</c> — for the page of prompts.
/// </summary>
/// <remarks>
/// <para><b>A reader</b>: it opens no home, no lock and no network, reads only files under <c>prompts/</c> of the data folder, and never makes that folder (<c>AReaderModeNeverMakesTheDataDirectoryTests</c> lists the mode). It
/// answers 0 with the object, 65 for any argument after the mode, 74 for an override file the disk will not read. <b>Never 64</b>: 64 is "never heard of the mode", how the extension takes an older binary.</para>
/// <para><b>Editable is the resolver's word.</b> A prompt is editable only when its real invocation reads a saved override through <see cref="RolePrompts.Layered"/> by this id — <see cref="PromptSources"/> owns the list and
/// <c>ASavedOverrideReachesTheRealInvocationTests</c> proves it. Every other prompt is listed, read-only, with its reason.</para>
/// <para><b>The row.</b> <c>effective</c> is the TEMPLATE text — the placeholders (<c>{{brief}}</c> and the like) are what the invocation fills, and the page shows them as they are. <c>override</c> is written only when
/// <c>source</c> is <c>override</c>. <c>tokensEstimate</c> is of the effective text and is an estimate (see <c>tokensEstimateNote</c> of the object).</para>
/// <para><b>The cap travels with the list.</b> <c>overrideCapBytes</c> of the object is <see cref="RolePrompts.OverrideCapBytes"/>, the most the server reads of an override file; the page refuses a longer Save before it writes, so a
/// working override is never replaced by one the server would ignore.</para>
/// </remarks>
internal static class PromptsJsonMode
{
    internal const string Usage = "--prompts-json takes no other argument";

    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static int Run(string[] args, Func<string, string?> env, TextWriter output, Action<string> note)
    {
        if (args.Length != 1)
        {
            note(Usage);

            // 65, NOT 64: this binary HAS the mode and is refusing the request.
            return 65; // EX_DATAERR
        }

        try
        {
            output.WriteLine(Answer(PanelSettings.FromEnvironment(env).DataDir));

            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note($"--prompts-json could not read the prompts of the data directory: {e.Message}");

            return 74; // EX_IOERR
        }
    }

    /// <summary>The object, on one line.</summary>
    internal static string Answer(string dataDir)
    {
        var prompts = new RolePrompts(dataDir);
        var facets = PromptFacets.Current;

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            json.WriteString("tokensEstimateNote", TextSizes.EstimateNote);
            json.WriteNumber("longBytes", TextSizes.LongBytes);
            // The most bytes the server reads of an override file: the page refuses a longer Save BEFORE it writes, so a working override is never replaced by one that is ignored.
            json.WriteNumber("overrideCapBytes", RolePrompts.OverrideCapBytes);
            json.WriteStartArray("facets");
            foreach (var (id, title) in facets.Facets)
            {
                json.WriteStartObject();
                json.WriteString("id", id);
                json.WriteString("title", title);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("prompts");
            foreach (var source in PromptSources.All())
            {
                WriteRow(json, source, prompts, facets.ForPrompt(source.Id));
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteRow(Utf8JsonWriter json, PromptSource source, RolePrompts prompts, string facet)
    {
        var shipped = source.Shipped();
        // A prompt no invocation reads an override for is shown as shipped: a saved file for it would be text nobody takes, and a page must not call that the effective text.
        var effective = source.Editable ? prompts.Layered(source.Id, () => shipped) : new PromptText(shipped, Overridden: false);
        var written = effective.Overridden ? effective.Text : string.Empty;
        var bytes = TextSizes.Bytes(effective.Text);

        json.WriteStartObject();
        json.WriteString("id", source.Id);
        json.WriteString("facet", facet);
        json.WriteString("title", source.Title);
        json.WriteString("source", effective.Overridden ? "override" : "shipped");
        json.WriteBoolean("editable", source.Editable);
        json.WriteString("reason", source.Reason);
        json.WriteString("shipped", shipped);
        json.WriteString("effective", effective.Text);
        if (effective.Overridden)
        {
            json.WriteString("override", written);
            json.WriteNumber("overrideBytes", TextSizes.Bytes(written));
        }

        var refusal = source.Editable ? prompts.OverrideRefusal(source.Id) : string.Empty;
        if (refusal.Length > 0)
        {
            json.WriteString("overrideRefused", refusal);
        }

        json.WriteNumber("shippedBytes", TextSizes.Bytes(shipped));
        json.WriteNumber("effectiveBytes", bytes);
        json.WriteNumber("tokensEstimate", TextSizes.TokensEstimate(bytes));
        json.WriteBoolean("long", TextSizes.IsLong(bytes));
        json.WriteEndObject();
    }
}
