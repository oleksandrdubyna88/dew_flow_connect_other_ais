using CoaiMcp.Core.GateVariants;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The extension's DOM-shim suite (<c>theGateKitWorksInItsPage.test.ts</c>) runs the gate pages exactly as this builder writes
/// them (issue #1174, plan test 2, its second half): these are those pages, committed under
/// <c>src_vs_code/src/test/fixtures/</c>. A change to the kit or to the builder changes them, and this test says so — write them
/// again with <c>COAI_WRITE_GATE_SAMPLES=1</c>. Without it the shim suite would go on running a page nobody builds any more.
/// </summary>
public sealed class TheExtensionRunsThePagesTheBuilderWritesTests
{
    private static readonly GatePageInfo Info = new("repo", "feat/gates", "the sidebar gets two sections", ["v1: 2 findings, 2 fixed"]);

    private const string Toggle = "<button type=\"button\" data-toggle=\"more-1\">Show more</button><p id=\"more-1\" hidden=\"hidden\">The hidden part</p>";

    [Theory]
    [InlineData(GateKind.Design, "en", "gate-design.html")]
    [InlineData(GateKind.Architecture, "en", "gate-architecture.html")]
    [InlineData(GateKind.Architecture, "de", "gate-architecture-de.html")]
    public void The_committed_sample_page_is_what_the_builder_writes(GateKind gate, string language, string name)
    {
        // The design page's variant 1 has a data-toggle, so the shim suite can press it.
        var file = gate == GateKind.Design ? GateVariantsSamples.File(gate, GateVariantsSamples.Screen + Toggle) : GateVariantsSamples.File(gate);
        var check = GateVariantsReader.Read(file, gate);
        check.Errors.Should().BeEmpty();
        var html = GatePage.Build(check.File!, Info with { Language = language }, GateKit.Embedded).Html;
        var path = Path.Combine(ProductionSources.RepositoryRoot(), "src_vs_code", "src", "test", "fixtures", name);
        if (Environment.GetEnvironmentVariable("COAI_WRITE_GATE_SAMPLES") == "1")
        {
            File.WriteAllText(path, html);
        }

        File.ReadAllText(path).ReplaceLineEndings("\n").Should().Be(html,
            $"the shim suite runs {name} as the page the builder writes; write it again with COAI_WRITE_GATE_SAMPLES=1");
    }
}
