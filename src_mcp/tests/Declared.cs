using CoaiMcp.Core.GateVariants;

namespace CoaiMcp.Tests;

/// <summary>
/// A plan text as the plan gate takes it since issue #1174: with its two declaration lines. A text that already declares them is
/// returned as it is; any other gets "no" to both, so a test that is not about the gates runs the stages it always ran.
/// </summary>
internal static class Declared
{
    /// <summary>The two lines a test plan that is not about the gates carries.</summary>
    internal const string Lines =
        "UI change: no — this test plan changes nothing a person sees.\n"
        + "Architecture change: no — this test plan adds no part and no data flow.";

    /// <summary><paramref name="plan"/>, declared.</summary>
    /// <summary>The two lines as YAML comments, for a test feature folder's <c>feature.yaml</c>.</summary>
    internal const string YamlLines =
        "# UI change: no — this test plan changes nothing a person sees.\n"
        + "# Architecture change: no — this test plan adds no part and no data flow.\n";

    internal static string Plan(string plan) =>
        PlanDeclarationReader.Read(plan).Declarations is not null ? plan : plan + "\n\n" + Lines + "\n";
}
