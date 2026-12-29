using CoaiMcp.Runners.Kimi;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The person's OAuth slot, READ from their own <c>config.toml</c> and never copied (E4.2 of
/// <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>, S2.1–S2.3): only the managed provider's own two tables are read — the
/// <c>moonshot-ai</c> row's <c>api_key</c>, the hooks and the services never leave the file.
/// </summary>
public sealed class KimiPersonsConfigTests
{
    [Fact]
    public void TheSlot_IsReadFromThePersonsConfig_AndNothingElseLeavesIt()
    {
        var read = KimiPersonsConfig.Read(KimiFixture.OwnerConfig(), "your config.toml");

        var found = read.Should().BeOfType<SlotRead.Found>(read is SlotRead.Refused refused ? $"the owner's own shape must be read, got: '{refused.Reason}'" : string.Empty).Subject;
        found.Slot.Should().Be(new KimiOauthSlot("kimi", KimiFixture.BaseUrl, "file", KimiFixture.SlotKey, KimiFixture.OauthHost));
        found.Slot.ToString().Should().NotContain(KimiFixture.ApiKeyCanary, "the moonshot-ai row's api_key never leaves the file")
            .And.NotContain("a-hook-the-person-wrote");
    }

    public static TheoryData<string, string> NotSignedIn => new()
    {
        { "no managed provider", "default_model = \"x\"\n[providers.\"moonshot-ai\"]\ntype = \"kimi\"\nbase_url = \"https://x\"\n" },
        { "no oauth table", "[providers.\"managed:kimi-code\"]\ntype = \"kimi\"\nbase_url = \"https://x\"\n" },
        { "an empty key", KimiFixture.OwnerConfig().Replace($"key = \"{KimiFixture.SlotKey}\"", "key = \"\"") },
    };
}
