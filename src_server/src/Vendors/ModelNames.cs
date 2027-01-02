using System.Text.RegularExpressions;
using CoaiMcp.Core.Roles;

namespace CoaiServer;

/// <summary>Which names a model list may hold when it is changed from outside the machine.</summary>
/// <remarks>
/// A name ends as the value after <c>--model</c> of a CLI that runs on somebody's paid account, so it can never look like an option and never
/// carry a space or a control character. Stricter than what the file itself may say: whoever edits that is on the machine already.
/// </remarks>
public static partial class ModelNames
{
    public const int MostModels = 50;

    /// <summary>Why this list cannot be saved for <paramref name="vendor"/>, or empty.</summary>
    public static string Refusal(VendorConfig vendor, IReadOnlyList<string> models) =>
        models.Count is 0 or > MostModels ? $"a vendor offers 1 to {MostModels} models, and this list has {models.Count}"
        : models.Any(m => m is null || !Shape().IsMatch(m))
            ? $"'{Shown(models.First(m => m is null || !Shape().IsMatch(m)))}' is no model name: that is 1 to 100 letters, digits and . _ - : / that begins with a letter or a digit, and may end in [1m]"
        : Twice(models) is { } twice ? $"'{twice}' is in the list twice"
        : models.Select(m => VendorRouting.Refusal(m, Cli(vendor.Runtime))).FirstOrDefault(r => r.Length > 0) ?? string.Empty;

    private static string Shown(string? name) => name is null ? string.Empty : name.Length > 100 ? $"{name[..100]}…" : name;

    private static string? Twice(IReadOnlyList<string> models) =>
        models.GroupBy(m => m, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1)?.Key;

    /// <summary>The routing rule speaks of CLIs; this server calls Google's by its runtime.</summary>
    private static string Cli(string runtime) => string.Equals(runtime, "antigravity", StringComparison.OrdinalIgnoreCase) ? "agy" : runtime;

    [GeneratedRegex(@"\A(?=.{1,100}\z)[A-Za-z0-9][A-Za-z0-9._:/-]*(\[[A-Za-z0-9]{1,8}\])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();
}
