using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CoaiMcp.Core.Toolchain;

/// <summary>
/// What defines the checks of a commit: the tree of the commit, the tree of the base that the resolution of the checks read, the digest of the step plan the resolution made, and the version of the id's own format (epoch 3 E5 s3 t2; plan gate F0).
/// </summary>
/// <param name="CommitTree">The tree id of the commit that was (or is to be) checked.</param>
/// <param name="BaseTree">The tree id of the base commit whose toolchain file and manifests the resolution read.</param>
/// <param name="PlanDigest">The digest of the resolved step plan (<see cref="CheckId.PlanDigest"/>).</param>
/// <param name="Version">The version of the format of the id (<see cref="CheckId.FormatVersion"/>).</param>
public sealed record CheckIdInputs(string CommitTree, string BaseTree, string PlanDigest, int Version);

/// <summary>
/// The check id (epoch 3 E5 s3 t2; <c>v2/epoch-3/e5-work-scheduler/SPEC.md</c> section E; plan gate F0): <b>one hash</b> over the tree of a commit and every input that defines its checks. A tree alone does not say that its checks were the same checks, so a green record is for an id, never for a tree.
/// Pure: no process, no disk, no environment is read here.
/// </summary>
/// <remarks>
/// <para><b>The four inputs.</b> The tree id of the commit; the tree id of the base that the resolution of the checks read (the toolchain file and the manifests at the base); the digest of the resolved step plan — for each step its project, its adapter, its name, its argv <i>before</i> <c>{jobs}</c> is filled, its working folder, its network state, its timeout, where it came from, what it is about and the
/// switches it sets — and the version of the format of the id. Any change of any input is another id, so no record is found and the checks run.</para>
/// <para><b>Nothing is resolved a second way.</b> The plan is made by <see cref="StepPlan.Of"/> from the <see cref="ResolvedToolchain"/> that <see cref="ToolchainResolve"/> gave — the pair the checks themselves run on. So the toolchain file at the head (a changed test command), a file added or removed (a file against detection),
/// the manifests, the defaults of <c>shared/toolchains.json</c> (the table) and the setting of detection (which decides whether there is a resolution at all) reach the id through the plan, and through nothing else.</para>
/// <para><b>{jobs} is not an input.</b> The plan is made with a marker number that is turned back into <c>{jobs}</c> in the text that is hashed, so how many jobs a round runs with changes no id. A plan with no build, typecheck or test step, a <c>not_configured</c> and a <c>toolchain_refused</c> have no id: only a round that could be green is recorded.</para>
/// </remarks>
public static partial class CheckId
{
    /// <summary>The version of the format of the id. A change of what the id hashes is a new number, so every old record stops being found.</summary>
    public const int FormatVersion = 1;

    /// <summary>The number the plan is made with: <c>{jobs}</c> becomes it, and the text that is hashed turns it back into <c>{jobs}</c>.</summary>
    private const int JobsMarker = 2_147_483_001;

    private const char FieldMark = '\u001f';

    [GeneratedRegex(@"^[0-9a-f]{64}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex IdShape { get; }

    [GeneratedRegex(@"^[0-9a-f]{40}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TreeShape { get; }

    /// <summary>True only for a check id: 64 lower-case hex characters, nothing trimmed, nothing folded.</summary>
    public static bool IsId(string? text) => text is not null && IdShape.IsMatch(text);

    /// <summary>True only for a tree id of git: 40 lower-case hex characters.</summary>
    public static bool IsTreeId(string? text) => text is not null && TreeShape.IsMatch(text);

    /// <summary>The hash of the inputs: SHA-256 of the format word, the version, the two trees and the digest, hex, lower case.</summary>
    public static string Hash(CheckIdInputs inputs) =>
        Hex($"coai-check-id\n{inputs.Version.ToString(CultureInfo.InvariantCulture)}\n{inputs.CommitTree}\n{inputs.BaseTree}\n{inputs.PlanDigest}\n");

    /// <summary>The id of the current format for two trees and a digest.</summary>
    public static string Of(string commitTree, string baseTree, string planDigest) => Hash(new CheckIdInputs(commitTree, baseTree, planDigest, FormatVersion));

    /// <summary>One canonical line for each planned step of <paramref name="toolchain"/>, in the order the steps run: what the digest is made of.</summary>
    public static IReadOnlyList<string> PlanLines(ResolvedToolchain toolchain, ToolchainDefaults table) => Lines(PlanOf(toolchain, table));

    /// <summary>The digest of the plan: SHA-256 over the format version and <see cref="PlanLines"/>, hex, lower case.</summary>
    public static string PlanDigest(ResolvedToolchain toolchain, ToolchainDefaults table) => DigestOf(Lines(PlanOf(toolchain, table)));

    /// <summary>
    /// The inputs of the id for a resolution, or null when there is none: the resolution is not <see cref="ToolchainResolution.Resolved"/> (<c>not_configured</c>, <c>toolchain_refused</c>), its plan has no build, typecheck or test step, or a tree is not a tree id.
    /// </summary>
    public static CheckIdInputs? InputsOf(ToolchainResolution resolution, ToolchainDefaults table, string commitTree, string baseTree)
    {
        if (resolution is not ToolchainResolution.Resolved resolved || !IsTreeId(commitTree) || !IsTreeId(baseTree))
        {
            return null;
        }

        var plan = PlanOf(resolved.Toolchain, table);

        return StepPlan.Checks(plan) ? new CheckIdInputs(commitTree, baseTree, DigestOf(Lines(plan)), FormatVersion) : null;
    }

    /// <summary>The id for a resolution (<see cref="InputsOf"/>), or null when there is none.</summary>
    public static string? ForResolution(ToolchainResolution resolution, ToolchainDefaults table, string commitTree, string baseTree) =>
        InputsOf(resolution, table, commitTree, baseTree) is { } inputs ? Hash(inputs) : null;

    private static IReadOnlyList<PlannedStep> PlanOf(ResolvedToolchain toolchain, ToolchainDefaults table) =>
        StepPlan.Of(toolchain, table, JobsMarker, null, new RoundFacts { FullFailedBefore = true });

    private static string[] Lines(IReadOnlyList<PlannedStep> plan) => [.. plan.Select(Line)];

    private static string Line(PlannedStep step)
    {
        var marker = JobsMarker.ToString(CultureInfo.InvariantCulture);
        var text = new StringBuilder();
        Field(text, step.Project);
        Field(text, step.Adapter);
        Field(text, step.Step.Wire());
        Field(text, step.Argv.Count.ToString(CultureInfo.InvariantCulture));
        foreach (var item in step.Argv)
        {
            Field(text, item.Replace(marker, "{jobs}", StringComparison.Ordinal));
        }

        Field(text, step.WorkingFolder);
        Field(text, step.Network is null ? "job" : step.Network.Mode == DefaultNetwork.Host ? "host" : "none");
        Field(text, ((long)step.Timeout.TotalSeconds).ToString(CultureInfo.InvariantCulture));
        Field(text, step.Origin);
        Field(text, step.Subject);
        foreach (var (name, value) in step.Switches.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            Field(text, name + "=" + (value ?? "(unset)"));
        }

        return text.ToString();
    }

    /// <summary>A field with its length in front, so no two different lists of fields give the same text.</summary>
    private static void Field(StringBuilder text, string value) => text.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value).Append(FieldMark);

    private static string DigestOf(IReadOnlyList<string> lines) =>
        Hex($"coai-check-plan\n{FormatVersion.ToString(CultureInfo.InvariantCulture)}\n{lines.Count.ToString(CultureInfo.InvariantCulture)}\n{string.Join('\n', lines)}\n");

    private static string Hex(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
