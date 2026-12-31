using System.Globalization;
using System.Text;

namespace CoaiMcp.Core.GateVariants;

/// <summary>What the page says around the variants: where they come from and what the review found.</summary>
/// <param name="Repository">The repository's name (shown, never a path the page opens).</param>
/// <param name="Branch">The branch.</param>
/// <param name="Reason">The plan's one-sentence reason for this gate (its <c>UI change</c> or <c>Architecture change</c> line).</param>
/// <param name="ReviewLines">The review result in plain lines (findings per variant, which were fixed); empty before a review.</param>
public sealed record GatePageInfo(string Repository, string Branch, string Reason, IReadOnlyList<string> ReviewLines);

/// <summary>A built gate page and the two script hashes its CSP allows (they go into the file's <c>meta.json</c>).</summary>
public sealed record GatePageResult(string Html, string PageScriptHash, string FrameScriptHash);

/// <summary>
/// Builds the one HTML file a gate shows (issue #1174, plan sections 6 and 7): layout A for the design gate, layout B for
/// the architecture gate, every mockup and diagram in a sandboxed <c>srcdoc</c> frame, the kit's two scripts allowed by
/// hash and nothing else.
/// </summary>
/// <remarks>
/// <para>Only a <see cref="GateVariantsFile"/> reaches this builder, so every markup and diagram it writes was rebuilt by
/// <see cref="MarkupRebuild"/> and every CSS passed <see cref="CssCheck"/>. Every text field is escaped here.</para>
/// <para>The frames are kept in <c>#coai-docs</c> as attributes and loaded by the page script into the panes, so a pane can
/// show any view. A <c>srcdoc</c> frame inherits the page's CSP, and each frame document repeats it.</para>
/// <para>The page carries no choice buttons. In VS Code the panel draws them outside the frame (plan section 6.5) and tells
/// the page <c>embedded</c>; a saved copy says where the choice is made.</para>
/// </remarks>
public static class GatePage
{
    /// <summary>The CSP of a page whose two scripts hash to <paramref name="pageHash"/> and <paramref name="frameHash"/>.</summary>
    public static string Csp(string pageHash, string frameHash) =>
        "default-src 'none'; script-src '" + pageHash + "' '" + frameHash + "'; style-src 'unsafe-inline'; img-src data:; base-uri 'none'; form-action 'none'";

    /// <summary>Builds the page of <paramref name="file"/>.</summary>
    public static GatePageResult Build(GateVariantsFile file, GatePageInfo info, GateKit kit)
    {
        var pageScript = kit.PageScript(file.Gate);
        var pageHash = GateKit.Hash(pageScript);
        var frameHash = GateKit.Hash(kit.FrameScript);
        var csp = Csp(pageHash, frameHash);
        var views = Views(file);
        var design = file.Gate == GateKind.Design;

        var html = new StringBuilder(64 * 1024);
        html.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n")
            .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"").Append(Attr(csp)).Append("\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<title>").Append(Text((design ? "Design gate · " : "Architecture gate · ") + file.Title)).Append("</title>\n")
            .Append("<style>").Append(kit.ViewerCss).Append("</style>\n</head>\n")
            .Append("<body class=\"coai-gate ").Append(design ? "coai-design" : "coai-arch").Append("\">\n");

        Header(html, file, info);
        if (design)
        {
            DesignLayout(html, file, info, views);
        }
        else
        {
            ArchitectureLayout(html, file, info, views);
        }

        html.Append("<div id=\"coai-docs\" hidden>\n");
        foreach (var view in views)
        {
            var screens = "[" + string.Join(",", view.Screens.Select(s => Json(s.Name))) + "]";
            html.Append("<div data-view=\"").Append(Attr(view.Id)).Append("\" data-name=\"").Append(Attr(Label(view)))
                .Append("\" data-screens=\"").Append(Attr(screens))
                .Append("\" data-srcdoc=\"").Append(Attr(FrameDocument(view, file.Gate, csp, kit))).Append("\"></div>\n");
        }

        html.Append("</div>\n<script>").Append(pageScript).Append("</script>\n</body>\n</html>\n");
        return new GatePageResult(html.ToString(), pageHash, frameHash);
    }

    private static List<GateView> Views(GateVariantsFile file)
    {
        var views = new List<GateView>();
        if (file.Today is not null)
        {
            views.Add(file.Today);
        }

        views.AddRange(file.Variants);
        return views;
    }

    private static string Label(GateView view) =>
        view.Id == "today" ? "Today" : "Variant " + view.Id[1..] + " · " + view.Name;

    private static void Header(StringBuilder html, GateVariantsFile file, GatePageInfo info)
    {
        html.Append("<header class=\"coai-top\"><h1>").Append(Text(file.Title)).Append("</h1>")
            .Append("<span class=\"coai-pill\">").Append(file.Gate == GateKind.Design ? "Design gate" : "Architecture gate").Append("</span>")
            .Append("<span class=\"coai-where\">").Append(Text(info.Repository)).Append(" · ").Append(Text(info.Branch)).Append("</span>")
            .Append("<span class=\"coai-spacer\"></span>")
            .Append("<button type=\"button\" id=\"coai-full\" hidden>Full screen</button></header>\n");
        if (info.Reason.Length > 0)
        {
            html.Append("<p class=\"coai-reason\">").Append(Text(info.Reason)).Append("</p>\n");
        }
    }

    private static void Tools(StringBuilder html, bool design, IReadOnlyList<GateView> views)
    {
        html.Append("<div class=\"coai-tools\">");
        if (!design)
        {
            html.Append("Show <span class=\"coai-seg\" role=\"group\" aria-label=\"Show\">");
            foreach (var (key, label) in ShowChoices(views))
            {
                html.Append("<button type=\"button\" data-show=\"").Append(Attr(key)).Append("\">").Append(Text(label)).Append("</button>");
            }

            html.Append("</span>");
        }

        html.Append("<span class=\"coai-seg\" role=\"group\" aria-label=\"Mouse\"><button type=\"button\" data-mode=\"use\" class=\"on\">Interact</button>")
            .Append("<button type=\"button\" data-mode=\"move\">Move and zoom</button></span>")
            .Append("<label><input type=\"checkbox\" id=\"coai-marks\" checked> Show change marks</label>")
            .Append("<span class=\"coai-legend\"><span class=\"a\">added</span><span class=\"c\">changed</span><span class=\"d\">removed</span></span>")
            .Append("<span class=\"coai-spacer\"></span>Zoom ")
            .Append("<button type=\"button\" data-zoom=\"out\" aria-label=\"Zoom out\">−</button><span id=\"coai-zoom-value\">100%</span>")
            .Append("<button type=\"button\" data-zoom=\"in\" aria-label=\"Zoom in\">+</button>")
            .Append("<button type=\"button\" data-zoom=\"fit\">Fit</button><button type=\"button\" data-zoom=\"reset\">100%</button></div>\n");
    }

    /// <summary>Layout B's "Show" switch: everything first, then Today with each variant, then each pair of variants.</summary>
    private static List<(string Key, string Label)> ShowChoices(IReadOnlyList<GateView> views)
    {
        static string Short(GateView view) => view.Id == "today" ? "Today" : view.Id[1..];
        var choices = new List<(string, string)>
        {
            (string.Join(' ', views.Select(v => v.Id)), string.Join(" + ", views.Select(Short))),
        };
        var today = views.FirstOrDefault(v => v.Id == "today");
        var variants = views.Where(v => v.Id != "today").ToList();
        if (today is not null)
        {
            choices.AddRange(variants.Select(v => ("today " + v.Id, "Today | " + Short(v))));
        }

        for (var i = 0; i < variants.Count; i++)
        {
            for (var j = i + 1; j < variants.Count; j++)
            {
                choices.Add((variants[i].Id + " " + variants[j].Id, Short(variants[i]) + " | " + Short(variants[j])));
            }
        }

        // By key: with no Today and two variants, "everything" and "the pair" are the same two panes.
        return choices.DistinctBy(c => c.Item1).ToList();
    }

    private static void Pane(StringBuilder html, bool picker, int width, int height)
    {
        html.Append("<div class=\"coai-pane\" data-width=\"").Append(width.ToString(CultureInfo.InvariantCulture))
            .Append("\" data-height=\"").Append(height.ToString(CultureInfo.InvariantCulture)).Append("\">")
            .Append("<div class=\"coai-pane-head\">");
        if (picker)
        {
            html.Append("<select class=\"coai-pick\" aria-label=\"View\" hidden></select>");
        }

        html.Append("<span class=\"coai-cap\"></span><span class=\"coai-screens\"></span></div>")
            .Append("<div class=\"coai-viewport\"><div class=\"coai-zoom\"><iframe sandbox=\"allow-scripts\" title=\"\"></iframe>")
            .Append("<div class=\"coai-shield\"></div></div></div></div>\n");
    }

    private static void DesignLayout(StringBuilder html, GateVariantsFile file, GatePageInfo info, IReadOnlyList<GateView> views)
    {
        html.Append("<nav class=\"coai-tabs\" role=\"tablist\">");
        foreach (var view in views)
        {
            html.Append("<button type=\"button\" role=\"tab\" data-tab=\"").Append(Attr(view.Id)).Append("\">").Append(Text(Label(view))).Append("</button>");
        }

        html.Append("<button type=\"button\" role=\"tab\" data-tab=\"compare\">Compare</button></nav>\n");
        Tools(html, design: true, views);
        html.Append("<main class=\"coai-main\"><section class=\"coai-stage\"><div class=\"coai-panes\">\n");
        Pane(html, picker: true, 960, 600);
        Pane(html, picker: true, 960, 600);
        html.Append("</div></section>\n<aside class=\"coai-notes\">\n");
        if (file.Today is null)
        {
            html.Append("<p class=\"coai-small\">This page does not exist yet, so there is no Today.</p>\n");
        }

        Section(html, "h2", "What changes", file.WhatChanges);
        Section(html, "h2", "How", file.How);
        Section(html, "h2", "What it affects", file.Affects);
        html.Append("<h2>Variants</h2>\n");
        foreach (var variant in file.Variants)
        {
            Card(html, variant, file.Recommended == variant.Id);
        }

        html.Append("<h2>Comparison</h2>\n");
        ComparisonTable(html, file.Comparison);
        Recommendation(html, file, "h2");
        Review(html, info, "h2");
        html.Append("<p class=\"coai-small\">The mockups are drawn by an AI from markup; nobody rendered them for the reviewers. Data in them is made up.</p>\n")
            .Append("</aside></main>\n")
            .Append("<footer class=\"coai-choice\">The choice is made in the coai panel in VS Code (one button per variant, or \"Neither\" with a note).</footer>\n");
    }

    private static void ArchitectureLayout(StringBuilder html, GateVariantsFile file, GatePageInfo info, IReadOnlyList<GateView> views)
    {
        html.Append("<div class=\"coai-body\">\n<aside class=\"coai-rail\">\n")
            .Append("<div class=\"coai-status\">The choice is made in the coai panel in VS Code.</div>\n<h2>Variants</h2>\n");
        foreach (var variant in file.Variants)
        {
            Card(html, variant, file.Recommended == variant.Id);
        }

        if (file.Today is null)
        {
            html.Append("<p class=\"coai-small\">This system does not exist yet, so there is no Today.</p>\n");
        }

        html.Append("</aside>\n<div class=\"coai-main\">\n");
        Tools(html, design: false, views);
        html.Append("<section class=\"coai-stage\"><div class=\"coai-cols\">\n");
        for (var i = 0; i < views.Count; i++)
        {
            Pane(html, picker: false, 320, 200);
        }

        html.Append("</div></section>\n<div class=\"coai-explain\">\n");
        Box(html, "What changes", file.WhatChanges);
        Box(html, "How", file.How);
        Box(html, "What it affects", file.Affects);
        html.Append("<div><h3>Comparison</h3>");
        ComparisonTable(html, file.Comparison);
        html.Append("</div>\n<div>");
        Recommendation(html, file, "h3");
        Review(html, info, "h3");
        html.Append("<p class=\"coai-small\">Hover over a block or an arrow, or move to it with Tab, to read what it is.</p></div>\n")
            .Append("</div>\n</div>\n</div>\n");
    }

    private static void Card(StringBuilder html, GateView variant, bool recommended)
    {
        html.Append("<div class=\"coai-card\" data-card=\"").Append(Attr(variant.Id)).Append("\"><h3>")
            .Append(Text(Label(variant))).Append(recommended ? "<span class=\"coai-badge\">Recommended</span>" : string.Empty)
            .Append("</h3><p>").Append(Text(variant.Summary)).Append("</p>");
        List(html, "coai-good", variant.Good);
        List(html, "coai-bad", variant.Bad);
        html.Append("<p class=\"coai-meta\">Effort: ").Append(Text(variant.Effort)).Append(" · Risk: ").Append(Text(variant.Risk)).Append("</p></div>\n");
    }

    private static void List(StringBuilder html, string kind, IReadOnlyList<string> items)
    {
        html.Append("<ul class=\"").Append(kind).Append("\">");
        foreach (var item in items)
        {
            html.Append("<li>").Append(Text(item)).Append("</li>");
        }

        html.Append("</ul>");
    }

    private static void ComparisonTable(StringBuilder html, GateComparison comparison)
    {
        html.Append("<table class=\"coai-cmp\">");
        foreach (var (label, value) in new[]
                 {
                     ("Difference", comparison.Difference), ("Better", comparison.Better), ("Worse", comparison.Worse),
                     ("Trade-offs", comparison.TradeOffs), ("Why", comparison.Why),
                 })
        {
            html.Append("<tr><th>").Append(label).Append("</th><td class=\"coai-text\">").Append(Text(value)).Append("</td></tr>");
        }

        html.Append("</table>\n");
    }

    private static void Recommendation(StringBuilder html, GateVariantsFile file, string heading)
    {
        var variant = file.Variants.FirstOrDefault(v => v.Id == file.Recommended);
        html.Append('<').Append(heading).Append(">Recommendation</").Append(heading).Append("><p class=\"coai-text\"><b>")
            .Append(Text(variant is null ? file.Recommended : Label(variant))).Append("</b> — ").Append(Text(file.RecommendedWhy)).Append("</p>\n");
    }

    private static void Review(StringBuilder html, GatePageInfo info, string heading)
    {
        if (info.ReviewLines.Count == 0)
        {
            return;
        }

        html.Append('<').Append(heading).Append(">Review</").Append(heading).Append("><ul>");
        foreach (var line in info.ReviewLines)
        {
            html.Append("<li>").Append(Text(line)).Append("</li>");
        }

        html.Append("</ul>\n");
    }

    private static void Section(StringBuilder html, string heading, string title, string text) =>
        html.Append('<').Append(heading).Append('>').Append(title).Append("</").Append(heading).Append("><p class=\"coai-text\">")
            .Append(Text(text)).Append("</p>\n");

    private static void Box(StringBuilder html, string title, string text) =>
        html.Append("<div><h3>").Append(title).Append("</h3><p class=\"coai-text\">").Append(Text(text)).Append("</p></div>\n");

    /// <summary>One view's frame document: the kit's style, the drawer's CSS, the rebuilt markup or diagram, the frame script.</summary>
    private static string FrameDocument(GateView view, GateKind gate, string csp, GateKit kit)
    {
        var doc = new StringBuilder();
        doc.Append("<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\">")
            .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"").Append(Attr(csp)).Append("\">")
            .Append("<style>").Append(kit.FrameCss).Append("</style>");
        var css = string.Join("\n", view.Screens.Select(s => s.Css).Where(c => c.Length > 0));
        if (css.Length > 0)
        {
            doc.Append("<style>").Append(css).Append("</style>");
        }

        doc.Append("</head><body class=\"coai-frame coai-marks ").Append(gate == GateKind.Design ? "coai-design" : "coai-arch").Append("\">\n");
        if (gate == GateKind.Design)
        {
            foreach (var screen in view.Screens)
            {
                doc.Append("<section class=\"coai-screen\" data-screen=\"").Append(Attr(screen.Name)).Append("\">")
                    .Append(screen.Html).Append("</section>\n");
            }
        }
        else
        {
            doc.Append("<div class=\"coai-diagram\">").Append(view.Diagram).Append("</div>\n");
        }

        doc.Append("<div id=\"coai-tip\" role=\"tooltip\" hidden></div>\n<script>").Append(kit.FrameScript).Append("</script>\n</body></html>\n");
        return doc.ToString();
    }

    private static string Text(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    private static string Attr(string text) => Text(text).Replace("\"", "&quot;", StringComparison.Ordinal);

    private static string Json(string text)
    {
        var json = new StringBuilder("\"");
        foreach (var c in text)
        {
            json.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                < ' ' => "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture),
                _ => c.ToString(),
            });
        }

        return json.Append('"').ToString();
    }
}
