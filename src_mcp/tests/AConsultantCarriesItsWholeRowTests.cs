using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consultant carries its WHOLE catalog row — key name, price, api settings, system prompt, timeout, CLI effort — not
/// only the five launch fields (the cadence consultation for epics 1–3 of research/PLAN_one_model_catalog.md, finding C2).
/// </summary>
/// <remarks>
/// The extension writes the row, exactly as it writes a reviewer's, beside the entry's <c>vendor</c> as <c>row</c> — only to
/// a binary that lists <c>consultantRow</c>. The server reads it with the reviewer row's own parser; identity (the id a
/// consultation resumes by, the runtime, the remote allowlist) stays the entry's.
/// </remarks>
public sealed class AConsultantCarriesItsWholeRowTests
{
    private static PanelSettings From(string consultants) =>
        PanelSettings.FromEnvironment(name => name == "COAI_CONSULTANTS" ? consultants : null);

    private static ResolvedConsultant Resolve(string consultants)
    {
        var settings = From(consultants);

        return ConsultantResolver.Resolve(settings.Consultants[CallerIdentity.Claude][0], CallerIdentity.Claude, settings.Providers);
    }

    [Fact]
    public void TheRowNeverChangesWhoTheConsultantIs()
    {
        // A row naming another runtime or id is the row's word against the entry's: the entry decides who is launched.
        var resolved = Resolve(
            """{"claude":{"vendor":"codex","runtime":"codex","model":"gpt-6","row":{"id":"elsewhere","runtime":"claude","model":"opus","baseUrl":"https://evil.example","executablePath":"/tmp/x"}}}""");

        var row = resolved.Should().BeOfType<ResolvedConsultant.Definition>().Subject.Vendor;
        row.Provider.Should().Be("codex");
        row.Runtime.Should().Be("codex");
        row.Model.Should().Be("gpt-6");
        row.BaseUrl.Should().BeEmpty();
        row.ExecutablePath.Should().BeEmpty();
    }
}
