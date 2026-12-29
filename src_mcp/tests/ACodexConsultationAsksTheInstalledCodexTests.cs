using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A codex consultation asks the installed codex its release before every turn, and an Off row on a release that refuses
/// the standard tier is sent no tier at all (research/PLAN_codex_tier_floor.md, build step 4): the first turn and the resumed
/// one, through the real <c>consult</c> flow — the shape <c>CodexConsultant.PrepareAsync</c> exists for.
/// </summary>
/// <remarks>
/// Against the fake CLI answering <c>codex-cli 0.120.0</c> (in the refusing range) and <c>codex-cli 0.160.0</c> (outside
/// it, told <c>service_tier=default</c> exactly as before). The consultant check's twin is
/// <c>ConsultantCheckTests.ACheckOfACodexConsultant_TellsItOnlyWhatItsReleaseTakes</c>.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ACodexConsultationAsksTheInstalledCodexTests : ConsultScenarioBase
{
    private static IEnumerable<string> Tiers(string[] argv) =>
        argv.Zip(argv.Skip(1)).Where(pair => pair.First == "-c" && pair.Second.StartsWith("service_tier=", StringComparison.Ordinal)).Select(pair => pair.Second);
}
