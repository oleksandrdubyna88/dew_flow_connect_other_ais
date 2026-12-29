namespace CoaiMcp.Server;

/// <summary>
/// The two values of the gate picker settings (issue #1174) — spelled once; <c>shared/gate-picker-vectors.json</c> pins that the
/// extension writes the same words.
/// </summary>
public static class GatePickers
{
    /// <summary>The person chooses (the default).</summary>
    public const string Person = "person";

    /// <summary>GPT and agy pick; a disagreement goes to the person.</summary>
    public const string Models = "models";

    /// <summary>Whether a value is one of the two (case and spaces ignored).</summary>
    public static bool Known(string value) => value.Trim().ToLowerInvariant() is Person or Models;

    /// <summary>The value a setting means: <c>models</c> only when it says so; anything else is the person.</summary>
    public static string Of(string? value) => value?.Trim().ToLowerInvariant() == Models ? Models : Person;
}
