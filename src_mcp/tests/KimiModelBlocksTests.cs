using CoaiMcp.Runners.Kimi;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The model block coai writes into an owned Kimi home (E4.2 brief sections 1 and 6, S2.7–S2.10): the person's own
/// <c>[models."id"]</c> block when they have one and it is whole and on the Kimi Code plan, else the pinned entry of
/// <c>shared/kimi-model-blocks.json</c> — one source for the curated list as well.
/// </summary>
public sealed class KimiModelBlocksTests
{
    private const string Persons = "kimi-code/kimi-for-coding";

    private static KimiModelBlocks Pinned() =>
        KimiModelBlocks.Builtin.Should().BeOfType<BlocksLoad.Loaded>("the embedded table must load").Subject.Blocks;

    public static TheoryData<string, string> Broken => new()
    {
        { "another provider", KimiFixture.OwnerConfig().Replace("provider = \"managed:kimi-code\"\nmodel = \"kimi-for-coding\"", "provider = \"moonshot-ai\"\nmodel = \"kimi-for-coding\"") },
        { "a multi-line capabilities", KimiFixture.OwnerConfig().Replace("capabilities = [ \"tool_use\", \"thinking\", \"image_in\" ]", "capabilities = [\n  \"tool_use\",\n  \"thinking\",\n]") },
        { "no max_context_size", KimiFixture.OwnerConfig().Replace("max_context_size = 1048576\n", string.Empty) },
    };

    [Theory]
    [MemberData(nameof(Broken))]
    public void APersonsBlockOnAnotherProvider_OrUnreadable_IsRefused(string row, string config)
    {
        var read = KimiModelBlocks.For(Persons, config, Pinned());

        var reason = read.Should().BeOfType<BlockRead.Refused>($"{row}: a silent fall to the pinned table would write a home for other values than the person's own").Subject.Reason;
        if (row == "another provider")
        {
            reason.Should().Contain($"routes '{Persons}' through 'moonshot-ai'").And.Contain("not the Kimi Code plan").And.Contain("D10");
        }
        else
        {
            reason.Should().Contain($"[models.\"{Persons}\"] block coai cannot read whole").And.Contain("max_context_size");
        }

        reason.Should().NotContain(KimiFixture.ApiKeyCanary, "a refusal names the key and the cure, never a line of the file");
    }
}
