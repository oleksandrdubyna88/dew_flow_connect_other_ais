using System.Text.Json;

namespace CoaiMcp.Hooks;

/// <summary>
/// The shipped capability record <c>claude.askHook</c> of <c>shared/install-clients.json</c> (epoch 4 E1 s1 t2), read once from the copy inside the binary.
/// </summary>
/// <remarks>
/// <para>The record is the result of the real-session spike of story 1: what Claude Code does with <c>updatedInput.answers</c>, with a hook that fails, and in each
/// permission mode. <see cref="Status"/> is <c>measured</c> only when EVERY permission mode fails open and at least one mode answers (SPEC A); in every other case
/// the hook and the installer are OFF: no mode answers, no multiSelect format.</para>
/// <para>The Claude Code version of the record is history (ledger entry 1.8). Nothing here reads it, and nothing may decide by it.</para>
/// <para>A record that is missing, broken, or says <c>measured</c> with no mode, never throws: it reads as OFF (<c>Status</c> is <c>failed</c> or <c>missing</c>), so the hook fails open and the
/// installer writes nothing.</para>
/// </remarks>
internal sealed record AskHookCapability(string Status, IReadOnlyList<string> AnswerModes, string? MultiSelectSeparator)
{
    /// <summary>The name of the embedded copy of <c>shared/install-clients.json</c>.</summary>
    public const string Resource = "CoaiMcp.install-clients.json";

    public const string Measured = "measured";

    public const string Failed = "failed";

    public const string Missing = "missing";

    public bool IsMeasured => Status == Measured;

    /// <summary>The hook is off: no mode answers and no multiSelect format is known.</summary>
    public static AskHookCapability Off(string status) => new(status, [], null);

    /// <summary>The record inside the binary. A binary without it reads as <see cref="Missing"/>.</summary>
    public static AskHookCapability FromBinary()
    {
        try
        {
            using var stream = typeof(AskHookCapability).Assembly.GetManifestResourceStream(Resource);
            if (stream is null)
            {
                return Off(Missing);
            }

            using var memory = new MemoryStream();
            stream.CopyTo(memory);

            return Read(memory.ToArray());
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            return Off(Missing);
        }
    }

    /// <summary>Reads the record from the text of <c>install-clients.json</c>. Pure; anything that is not a clean measured record is OFF.</summary>
    public static AskHookCapability Read(byte[] utf8)
    {
        try
        {
            using var document = JsonDocument.Parse(utf8);

            return Read(document.RootElement);
        }
        catch (JsonException)
        {
            return Off(Missing);
        }
    }

    private static AskHookCapability Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("claude", out var claude) || claude.ValueKind != JsonValueKind.Object
            || !claude.TryGetProperty("askHook", out var record) || record.ValueKind != JsonValueKind.Object)
        {
            return Off(Missing);
        }

        if (!record.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String)
        {
            return Off(Missing);
        }

        if (status.GetString() != Measured)
        {
            return Off(Failed);
        }

        var modes = Modes(record);

        return modes.Count == 0 ? Off(Failed) : new AskHookCapability(Measured, modes, Separator(record));
    }

    /// <summary>The answer modes: a non-empty list of non-empty words. One bad member makes the whole list empty (the hook is off).</summary>
    private static List<string> Modes(JsonElement record)
    {
        var modes = new List<string>();
        if (!record.TryGetProperty("answerModes", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return modes;
        }

        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(item.GetString()))
            {
                return [];
            }

            modes.Add(item.GetString()!);
        }

        return modes;
    }

    /// <summary>The measured join text of a multiSelect answer, or null (not measured): then every multiSelect call is refused.</summary>
    private static string? Separator(JsonElement record)
    {
        if (!record.TryGetProperty("multiSelect", out var multi) || multi.ValueKind != JsonValueKind.Object
            || !multi.TryGetProperty("measured", out var measured) || measured.ValueKind != JsonValueKind.True
            || !multi.TryGetProperty("separator", out var separator) || separator.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return separator.GetString() is { Length: > 0 } text ? text : null;
    }
}
