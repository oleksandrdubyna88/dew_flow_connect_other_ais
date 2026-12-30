using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace CoaiBench.Running;

/// <summary>
/// The prompt overrides of one campaign: read once, checked with the server itself, and the same text for every run.
/// </summary>
/// <remarks>
/// The server skips an override that it does not know, that has no text or that is too large, and takes the shipped prompt. The
/// campaign would then measure the wrong text and say nothing, so all three are refused before the first run.
/// </remarks>
public static class PromptOverrides
{
    /// <summary>The text of each override by prompt id, or what is wrong with them.</summary>
    public static async Task<(IReadOnlyDictionary<string, string> Texts, string Refusal)> ReadAsync(
        IReadOnlyDictionary<string, string> files, string server, CancellationToken ct)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        if (files.Count == 0)
        {
            return (texts, string.Empty);
        }

        if (await KnownAsync(server, ct) is not { } known)
        {
            return (texts, $"--prompt needs a server that lists its prompts, and '{server} --prompts-json' did not");
        }

        var wrong = new List<string>();
        foreach (var (id, file) in files)
        {
            texts[id] = File.Exists(file) ? await File.ReadAllTextAsync(file, ct) : string.Empty;
            wrong.Add(
                !known.Ids.Contains(id) ? $"--prompt {id}: the server has no prompt with this id"
                : !File.Exists(file) ? $"--prompt {id}: no file at '{file}'"
                : string.IsNullOrWhiteSpace(texts[id]) ? $"--prompt {id}: '{file}' has no text, and the server would use the shipped prompt"
                : Encoding.UTF8.GetByteCount(texts[id]) > known.CapBytes ? $"--prompt {id}: '{file}' is over the server's limit of {known.CapBytes} bytes"
                : string.Empty);
        }

        return (texts, string.Join("\n", wrong.Where(said => said.Length > 0)));
    }

    /// <summary>Writes the overrides where the server reads them, and removes those of an earlier campaign.</summary>
    /// <remarks>Only for a data directory of the bench's own, and only the prompt files in it.</remarks>
    public static void Seed(string dataDir, IReadOnlyDictionary<string, string> texts)
    {
        // A link would lead the clean-up below into somebody's real prompts.
        if (new[] { dataDir, Path.Combine(dataDir, "prompts") }.FirstOrDefault(d => new DirectoryInfo(d).LinkTarget is not null) is { } link)
        {
            throw new IOException($"'{link}' is a link, and the bench writes only in directories of its own");
        }

        // The directory itself too: the server refuses every tool while its data directory does not exist.
        var folder = Directory.CreateDirectory(Path.Combine(dataDir, "prompts")).FullName;
        foreach (var old in Directory.EnumerateFiles(folder, "*.md"))
        {
            File.Delete(old);
        }

        foreach (var (id, text) in texts)
        {
            File.WriteAllText(Path.Combine(folder, id + ".md"), text);
        }
    }

    /// <summary>One digest over the ids and texts, in a fixed order; empty without any.</summary>
    public static string Digest(IReadOnlyDictionary<string, string> texts) => texts.Count == 0
        ? string.Empty
        : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(
            texts.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}\n{p.Value.Length}\n{p.Value}")))));

    /// <summary>The prompt ids and the size limit of this server, in its own words; null when it did not answer.</summary>
    private static async Task<(HashSet<string> Ids, int CapBytes)?> KnownAsync(string server, CancellationToken ct)
    {
        var start = new ProcessStartInfo(server, "--prompts-json")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(start);
        if (process is null)
        {
            return null;
        }

        process.StandardInput.Close();
        var said = await process.StandardOutput.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        try
        {
            return JsonNode.Parse(said) is JsonObject all && all["prompts"] is JsonArray prompts
                ? ([.. prompts.Select(p => p?["id"]?.GetValue<string>() ?? string.Empty)], all["overrideCapBytes"]?.GetValue<int>() ?? 0)
                : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
