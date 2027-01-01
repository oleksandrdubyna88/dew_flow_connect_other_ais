using System.Net;
using System.Text.RegularExpressions;
using CoaiMcp.Core.GateVariants;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A gate page is opened inside VS Code, so nothing the agent wrote into a variants file may run there or reach the network
/// (issue #1174, plan section 6, test 1).
/// </summary>
/// <remarks>
/// When an agent (or a page it copied) puts a script, an event handler, a <c>javascript:</c> or outside link, an
/// <c>iframe</c>, a <c>foreignObject</c> or a fetching CSS rule into a mockup, the allow-list rebuild could let it through,
/// and the editor would run agent code or load an outside address. These tests put each into a real variants file, build
/// the real page, decode every frame document and look for it in what the page would show. The second half checks the
/// other side of the same rebuild: what IS allowed comes out unchanged, and an empty element keeps its end tag, because a
/// self-closed <c>&lt;textarea/&gt;</c> parsed as HTML swallows the rest of the screen, kit script included.
/// </remarks>
public sealed partial class AGatePageRunsNothingTheAgentWroteTests
{
    public static TheoryData<string, GateKind, string, string> Hostile => new()
    {
        { "script element", GateKind.Design, "<div>ok<script>alert(1)</script></div>", "alert(1)" },
        { "event handler", GateKind.Design, "<button onclick=\"alert(2)\">x</button>", "alert(2)" },
        { "javascript link", GateKind.Design, "<a href=\"javascript:alert(3)\">x</a>", "javascript:" },
        { "outside link", GateKind.Design, "<a href=\"https://evil.example/a\">x</a>", "evil.example" },
        { "iframe", GateKind.Design, "<div><iframe src=\"https://evil.example/f\"></iframe></div>", "evil.example" },
        { "svg data image", GateKind.Design, "<img src=\"data:image/svg+xml;base64,PHN2Zz4=\" alt=\"x\"/>", "svg+xml" },
        { "style attribute fetch", GateKind.Design, "<div style=\"background:url(https://evil.example/a.png)\">x</div>", "evil.example" },
        { "css escape in style", GateKind.Design, "<div style=\"background:u\\72l(https://evil.example/b.png)\">x</div>", "evil.example" },
        { "form action", GateKind.Design, "<form action=\"https://evil.example/post\"><input type=\"submit\"/></form>", "evil.example" },
        {
            "foreignObject", GateKind.Architecture,
            "<svg viewBox=\"0 0 10 10\"><foreignObject><div onclick=\"alert(4)\">x</div></foreignObject>"
            + "<g data-block=\"a\" data-change=\"same\" data-explain=\"A block.\"><rect width=\"5\" height=\"5\"/></g></svg>",
            "alert(4)"
        },
        {
            "svg animation to javascript", GateKind.Architecture,
            "<svg viewBox=\"0 0 10 10\"><g data-block=\"a\" data-change=\"same\" data-explain=\"A block.\"><set attributeName=\"href\" to=\"javascript:alert(5)\"/><rect width=\"5\" height=\"5\"/></g></svg>",
            "javascript:"
        },
        {
            "svg outside image", GateKind.Architecture,
            "<svg viewBox=\"0 0 10 10\"><image href=\"https://evil.example/i.png\"/><g data-block=\"a\" data-change=\"same\" data-explain=\"A block.\"><rect width=\"5\" height=\"5\"/></g></svg>",
            "evil.example"
        },
        {
            "svg fill from outside", GateKind.Architecture,
            "<svg viewBox=\"0 0 10 10\"><g data-block=\"a\" data-change=\"same\" data-explain=\"A block.\"><rect fill=\"url(https://evil.example/p#g)\" width=\"5\" height=\"5\"/></g></svg>",
            "evil.example"
        },
        {
            "svg fill escaped", GateKind.Architecture,
            "<svg viewBox=\"0 0 10 10\"><g data-block=\"a\" data-change=\"same\" data-explain=\"A block.\"><rect fill=\"u\\72l(https://evil.example/q#g)\" stroke=\"url/**/(https://evil.example/r#g)\" width=\"5\" height=\"5\"/></g></svg>",
            "evil.example"
        },
    };

    [Theory]
    [MemberData(nameof(Hostile))]
    public void What_the_agent_wrote_never_reaches_the_page(string name, GateKind gate, string picture, string forbidden)
    {
        var check = GateVariantsReader.Read(GateVariantsSamples.File(gate, picture), gate);
        check.Errors.Should().BeEmpty(name + " is left out by the allow-list, not refused");

        var page = GatePage.Build(check.File!, new GatePageInfo("repo", "feat/x", "the sidebar changes", []), GateKit.Embedded);

        foreach (var frame in FrameDocuments(page.Html))
        {
            var withoutKit = frame.Replace("<script>" + GateKit.Embedded.FrameScript + "</script>", string.Empty, StringComparison.Ordinal);
            withoutKit.Should().NotContainEquivalentOf(forbidden, name);
            withoutKit.Should().NotContainEquivalentOf("<script", name + ": the kit's own script is the only one in a frame");
            withoutKit.Should().NotContainEquivalentOf("<iframe", name);
        }

        page.Html.Should().NotContainEquivalentOf(forbidden, name);
    }

    public static TheoryData<string, GateKind, string, string> Refused => new()
    {
        { "css import", GateKind.Design, "@import url(https://evil.example/a.css);", "@import" },
        { "css outside url", GateKind.Design, "div{background:url(http://evil.example/a.png)}", "url(" },
        { "css escape", GateKind.Design, "div{background:u\\72l(http://evil.example/a.png)}", "backslash" },
        { "css closes the style", GateKind.Design, "div{}</style><script>alert(6)</script>", "</" },
        { "css image-set", GateKind.Design, "div{background:image-set(\"https://evil.example/a.png\" 1x)}", "image-set" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_screen_css_that_could_fetch_or_break_out_is_refused(string name, GateKind gate, string css, string reason)
    {
        var check = GateVariantsReader.Read(GateVariantsSamples.File(gate, GateVariantsSamples.Screen, css), gate);

        check.File.Should().BeNull(name);
        check.Errors.Should().ContainSingle(e => e.Contains(".css", StringComparison.Ordinal) && e.Contains(reason, StringComparison.Ordinal), name);
    }

    [Fact]
    public void A_lone_surrogate_in_a_name_or_a_string_is_a_refusal_not_a_crash()
    {
        var inValue = GateVariantsSamples.File(GateKind.Design).Replace("\"Two lists or one.\"", "\"\\uD800\"", StringComparison.Ordinal);
        var inName = GateVariantsSamples.File(GateKind.Design).Replace("\"title\"", "\"\\uDC00title\"", StringComparison.Ordinal);

        foreach (var json in (string[])[inValue, inName])
        {
            json.Should().Contain("\\uD", "the sample still has the text this test replaces");
            var check = GateVariantsReader.Read(json, GateKind.Design);

            check.File.Should().BeNull();
            check.Errors.Should().ContainSingle(e => e.Contains("lone surrogate", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void A_document_type_with_an_entity_is_refused_and_nothing_is_read()
    {
        var picture = "<!DOCTYPE d [<!ENTITY e SYSTEM \"file:///etc/hostname\">]><div>&e;</div>";

        var check = GateVariantsReader.Read(GateVariantsSamples.File(GateKind.Design, picture), GateKind.Design);

        check.File.Should().BeNull();
        check.Errors.Should().ContainSingle(e => e.Contains("not well-formed XML", StringComparison.Ordinal));
    }

    [Fact]
    public void A_diagram_block_without_an_explanation_is_refused()
    {
        var picture = GateVariantsSamples.Svg.Replace(" data-explain=\"The new folder that keeps the gate files.\"", string.Empty, StringComparison.Ordinal);

        var check = GateVariantsReader.Read(GateVariantsSamples.File(GateKind.Architecture, picture), GateKind.Architecture);

        check.File.Should().BeNull();
        check.Errors.Should().ContainSingle(e => e.Contains("block \"gates\" has no data-explain", StringComparison.Ordinal));
    }

    public static TheoryData<string, string, string> Kept => new()
    {
        {
            "allowed markup is unchanged",
            "<div class=\"row\" data-change=\"added\" data-note=\"A new section &amp; its list\"><span title=\"t\">Design gates</span><a href=\"#top\">up</a> <details open=\"\"><summary>More</summary><select name=\"s\"><option value=\"1\" selected=\"\">One</option></select></details></div>",
            "<div class=\"row\" data-change=\"added\" data-note=\"A new section &amp; its list\"><span title=\"t\">Design gates</span><a href=\"#top\">up</a> <details open=\"\"><summary>More</summary><select name=\"s\"><option value=\"1\" selected=\"\">One</option></select></details></div>"
        },
        {
            "empty elements keep their end tag",
            "<div><textarea name=\"n\"/><div/><p>after</p><br/><input type=\"text\"/></div>",
            "<div><textarea name=\"n\"></textarea><div></div><p>after</p><br><input type=\"text\"></div>"
        },
        {
            "inline svg stays svg",
            "<span><svg viewBox=\"0 0 4 4\"><rect width=\"4\" height=\"4\" fill=\"url(#g)\"/></svg></span>",
            "<span><svg viewBox=\"0 0 4 4\"><rect width=\"4\" height=\"4\" fill=\"url(#g)\"/></svg></span>"
        },
    };

    [Theory]
    [MemberData(nameof(Kept))]
    public void Allowed_markup_comes_out_as_it_went_in(string name, string markup, string expected)
    {
        var rebuilt = MarkupRebuild.Screen(markup);

        rebuilt.Problems.Should().BeEmpty(name);
        rebuilt.Dropped.Should().Be(0, name);
        rebuilt.Html.Should().Be(expected, name);
    }

    private static IEnumerable<string> FrameDocuments(string html) =>
        SrcDoc().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups["doc"].Value));

    [GeneratedRegex("data-srcdoc=\"(?<doc>[^\"]*)\"")]
    private static partial Regex SrcDoc();

    /// <summary>Issue #1254: without it the person sees two drawings and not why there is a choice at all.</summary>
    [Fact]
    public void A_file_that_does_not_say_the_problem_is_refused()
    {
        var file = System.Text.Json.Nodes.JsonNode.Parse(GateVariantsSamples.File(GateKind.Design))!.AsObject();
        file.Remove("problem").Should().BeTrue();

        GateVariantsReader.Read(file.ToJsonString(), GateKind.Design).Errors.Should().ContainSingle().Which.Should().StartWith("problem: ");
    }
}
