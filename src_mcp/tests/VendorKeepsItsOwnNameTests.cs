using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A vendor's reviewer reports the VENDOR's id, not the runtime's name.
/// </summary>
/// <remarks>
/// <para><b>The defect.</b> The built-in runtimes hard-coded their <c>Provider</c>: <c>CodexRuntime</c>
/// said "codex", <c>ClaudeRuntime</c> said "claude", whatever the vendor that selected them was
/// called. So two vendors on one runtime — <c>claude</c> and <c>my-claude</c>, or <c>codex</c> and
/// a <c>local</c> row that an older parser had rewritten to codex — produced two invocations
/// with the SAME provider/role key, and <c>LiveRound</c>'s dictionary threw on the duplicate before
/// any model was reached. Reported from a colleague's machine as "every round dies on a duplicate
/// reviewer key". And a lone <c>my-claude</c> did not crash: it quietly recorded its usage, its
/// findings and its vault-key lookup under <c>claude</c>, the name of a different row.</para>
///
/// <para><c>LocalRuntime</c> and <c>CustomCodexRuntime</c> already took the id. The built-ins now do
/// too, defaulting to their own name so <see cref="ReviewerRuntimeSelector.Default"/> and every
/// existing call site are unchanged.</para>
/// </remarks>
public class VendorKeepsItsOwnNameTests
{
    private static ProviderSettings Vendor(string id, string runtime, string baseUrl = "") =>
        new(id) { Enabled = true, Runtime = runtime, BaseUrl = baseUrl };

    [Theory]
    [InlineData("my-claude", "claude")]
    [InlineData("second-codex", "codex")]
    [InlineData("agy-two", "antigravity")]
    [InlineData("gem", "gemini")]
    public void ARenamedVendorReportsItsOwnId(string id, string runtime)
    {
        var reviewer = PanelService.RuntimeFor(Vendor(id, runtime));

        reviewer.Should().NotBeNull();
        reviewer!.Provider.Should().Be(id, "the id names the row, its history and its vault key");
    }
}
