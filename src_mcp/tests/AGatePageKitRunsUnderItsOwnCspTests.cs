using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CoaiMcp.Core.GateVariants;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The page's CSP allows scripts only by hash, so a hash that misses the text the browser parses leaves the whole viewer
/// dead: no tabs, no zoom, no change marks, no hover text (issue #1174, plan section 6.3, test 2).
/// </summary>
/// <remarks>
/// When the kit is checked out with CRLF line ends (a Windows checkout), a builder that hashed one text and wrote another
/// would publish hashes for scripts that are not on the page. This builds a page from a CRLF copy of the shipped kit files,
/// takes every inline script out of the page and out of every decoded frame document, hashes it here with SHA-256, and
/// requires each hash in the page's CSP, in each frame's CSP and in the hashes the builder reports for <c>meta.json</c>.
/// </remarks>
public sealed partial class AGatePageKitRunsUnderItsOwnCspTests
{
    [Theory]
    [InlineData(GateKind.Design)]
    [InlineData(GateKind.Architecture)]
    public void Every_script_on_the_page_is_allowed_by_its_own_hash(GateKind gate)
    {
        var kit = CrlfCopyOfTheKit();
        var check = GateVariantsReader.Read(GateVariantsSamples.File(gate), gate);
        check.Errors.Should().BeEmpty();

        var page = GatePage.Build(check.File!, new GatePageInfo("repo", "feat/x", "the sidebar changes", ["v1: 2 findings, 2 fixed"]), kit);

        var pageScripts = Scripts(page.Html).ToList();
        pageScripts.Should().ContainSingle("the page has the kit's one page script");
        var pageCsp = Csp(page.Html);
        var frames = SrcDoc().Matches(page.Html).Select(m => WebUtility.HtmlDecode(m.Groups["doc"].Value)).ToList();
        frames.Should().HaveCount(3, "Today and two variants");

        var pageHash = Sha256(pageScripts[0]);
        pageCsp.Should().Contain("'" + pageHash + "'");
        page.PageScriptHash.Should().Be(pageHash);
        pageScripts[0].Should().NotContain("\r", "the browser hashes what it parsed, and the CSP was computed over LF text");

        foreach (var frame in frames)
        {
            var frameScripts = Scripts(frame).ToList();
            frameScripts.Should().ContainSingle("a frame has only the kit's frame script");
            var frameHash = Sha256(frameScripts[0]);
            page.FrameScriptHash.Should().Be(frameHash);
            pageCsp.Should().Contain("'" + frameHash + "'", "a srcdoc frame inherits the page's CSP");
            Csp(frame).Should().Contain("'" + frameHash + "'");
        }

        var german = GatePage.Build(check.File!, new GatePageInfo("repo", "feat/x", "the sidebar changes", []) { Language = "de" }, kit);
        (german.PageScriptHash, german.FrameScriptHash).Should().Be((page.PageScriptHash, page.FrameScriptHash), "no word of a language is in a script");

        pageCsp.Should().StartWith("default-src 'none'").And.Contain("img-src data:").And.NotContain("unsafe-eval").And.NotContain("script-src 'unsafe-inline'");
    }

    private static GateKit CrlfCopyOfTheKit()
    {
        string Crlf(string name) => File.ReadAllText(Path.Combine(ProductionSources.RepositoryRoot(), "shared", "gate-kit", name))
            .Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
        return GateKit.FromTexts(Crlf("frame.js"), Crlf("frame.css"), Crlf("viewer.js"), Crlf("viewer.css"), Crlf("layout.js"));
    }

    private static IEnumerable<string> Scripts(string html) =>
        Script().Matches(html).Select(m => m.Groups["body"].Value);

    private static string Csp(string html) =>
        WebUtility.HtmlDecode(CspMeta().Match(html).Groups["policy"].Value);

    private static string Sha256(string text) =>
        "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [GeneratedRegex("<script(?<attrs>[^>]*)>(?<body>.*?)</script>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Script();

    [GeneratedRegex("<meta http-equiv=\"Content-Security-Policy\" content=\"(?<policy>[^\"]*)\">")]
    private static partial Regex CspMeta();

    [GeneratedRegex("data-srcdoc=\"(?<doc>[^\"]*)\"")]
    private static partial Regex SrcDoc();
}
