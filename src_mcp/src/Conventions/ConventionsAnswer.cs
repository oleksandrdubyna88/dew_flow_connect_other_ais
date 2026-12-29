using System.Text;
using System.Text.Json;

namespace CoaiMcp.Conventions;

/// <summary>
/// Where coai's copy of the shared conventions is: the MCP tool <c>conventions</c> and the one-shot
/// <c>coai-mcp --conventions-path</c> (plan §2.3). Both only read the local copy, so both work offline.
/// </summary>
/// <remarks>
/// The tool is what the snippet names: <c>coai-mcp</c> is not on an agent's PATH (it lives in VS Code's global storage and
/// is started by absolute path), while every coai client already has the MCP server.
/// </remarks>
internal static class ConventionsAnswer
{
    /// <summary>What an agent does with the path, said in the answer so the snippet's one line is enough.</summary>
    internal const string Use =
        "Read the file at `path` once per task and apply the conventions that fit this project; "
        + "this repository's own instruction files win where they disagree.";

    /// <summary>The tool's answer: <c>{path, source, commit, revision, fetchedAt, ageNote, use}</c>, <c>{off}</c> or <c>{none, reason}</c>.</summary>
    public static string Json(ConventionsView view)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            switch (view)
            {
                case ConventionsView.Ready ready:
                    json.WriteString("path", ready.Path);
                    json.WriteString("source", ready.Source);
                    json.WriteString("commit", ready.Commit);
                    json.WriteString("revision", ready.Revision);
                    json.WriteString("fetchedAt", ConventionsCopy.Utc(ready.FetchedUtc));
                    json.WriteString("ageNote", ready.AgeNote);
                    json.WriteString("use", Use);
                    break;
                case ConventionsView.None none:
                    json.WriteBoolean("none", true);
                    json.WriteString("source", none.Source);
                    json.WriteString("reason", none.Reason);
                    break;
                default:
                    json.WriteBoolean("off", true);
                    json.WriteString("reason", "the shared conventions are switched off on this machine (COAI_CONVENTIONS_SOURCE=off)");
                    break;
            }

            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// <c>--conventions-path</c>: the copy's path on stdout and exit 0; exit 1 and the reason on stderr when there is none;
    /// 65 for any argument — never 64, which is how a caller detects a build without the mode.
    /// </summary>
    public static async Task<int> RunAsync(string[] args, ConventionsCopy copy, TextWriter output, Action<string> note)
    {
        if (args.Length > 0)
        {
            note("--conventions-path takes no arguments");
            return 65; // EX_DATAERR — this binary HAS the mode and is refusing the request
        }

        switch (await copy.ReadAsync())
        {
            case ConventionsView.Ready ready:
                output.WriteLine(ready.Path);
                return 0;
            case ConventionsView.None none:
                note($"no shared conventions copy: {none.Reason}");
                return 1;
            default:
                note("no shared conventions copy: the setting is off");
                return 1;
        }
    }
}
