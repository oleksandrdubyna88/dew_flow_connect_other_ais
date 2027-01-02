using System.Globalization;
using System.Text;

namespace CoaiMcp.Core.GateVariants;

/// <summary>What the page says around the variants: where they come from and what the review found.</summary>
/// <param name="Repository">The repository's name (shown, never a path the page opens).</param>
/// <param name="Branch">The branch.</param>
/// <param name="Reason">The plan's one-sentence reason for this gate (its <c>UI change</c> or <c>Architecture change</c> line).</param>
/// <param name="ReviewLines">The review result in plain lines (findings per variant, which were fixed); empty before a review.</param>
public sealed record GatePageInfo(string Repository, string Branch, string Reason, IReadOnlyList<string> ReviewLines)
{
    /// <summary>The language of coai's own words on the page and of the texts of the file, one of <see cref="GateLanguages.All"/>.</summary>
    public string Language { get; init; } = GateLanguages.English;
}

/// <summary>A built gate page and the two script hashes its CSP allows (they go into the file's <c>meta.json</c>).</summary>
public sealed record GatePageResult(string Html, string PageScriptHash, string FrameScriptHash);

/// <summary>
/// Builds the one HTML file a gate shows (issue #1174, plan sections 6 and 7): one layout for both gates (issue #1248), a row
/// of tools over the drawings and the texts at the right, every mockup and diagram in a sandboxed <c>srcdoc</c> frame, the
/// kit's two scripts allowed by hash and nothing else.
/// </summary>
/// <remarks>
/// <para>Only a <see cref="GateVariantsFile"/> reaches this builder, so every markup and diagram it writes was rebuilt by
/// <see cref="MarkupRebuild"/> and every CSS passed <see cref="CssCheck"/>. Every text field is escaped here.</para>
/// <para>The frames are kept in <c>#coai-docs</c> as attributes and loaded by the page script into the panes, so a pane can
/// show any view. A <c>srcdoc</c> frame inherits the page's CSP, and each frame document repeats it.</para>
/// <para>The page carries no choice buttons. In VS Code the panel draws them outside the frame (plan section 6.5) and tells
/// the page <c>embedded</c>; a saved copy says where the choice is made. <c>data-layout</c> on the body says which rows the page
/// has, so a panel knows what it must not draw a second time; a page without it is of coai 3.3 or older.</para>
/// </remarks>
public static class GatePage
{
    /// <summary>The CSP of a page whose two scripts hash to <paramref name="pageHash"/> and <paramref name="frameHash"/>.</summary>
    public static string Csp(string pageHash, string frameHash) =>
        "default-src 'none'; script-src '" + pageHash + "' '" + frameHash + "'; style-src 'unsafe-inline'; img-src data:; base-uri 'none'; form-action 'none'";

    /// <summary>Builds the page of <paramref name="file"/>.</summary>
    public static GatePageResult Build(GateVariantsFile file, GatePageInfo info, GateKit kit)
    {
        var pageScript = kit.PageScript;
        var pageHash = GateKit.Hash(pageScript);
        var frameHash = GateKit.Hash(kit.FrameScript);
        var csp = Csp(pageHash, frameHash);
        var views = Views(file);
        var design = file.Gate == GateKind.Design;
        var say = GateLabels.In(info.Language);

        var html = new StringBuilder(64 * 1024);
        html.Append("<!DOCTYPE html>\n<html lang=\"").Append(say.Language).Append("\">\n<head>\n<meta charset=\"utf-8\">\n")
            .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"").Append(Attr(csp)).Append("\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<title>").Append(Text(GateName(file.Gate, say) + " · " + file.Title)).Append("</title>\n")
            .Append("<style>").Append(kit.ViewerCss).Append("</style>\n</head>\n")
            .Append("<body class=\"coai-gate ").Append(design ? "coai-design" : "coai-arch").Append("\" data-layout=\"2\" data-first=\"")
            .Append(design ? Attr(file.Variants[0].Id) : "all").Append("\">\n");

        Header(html, file, info, say);
        Tools(html, views, say);
        Drawings(html, views, design ? (960, 600) : (320, 200), say);
        Notes(html, file, info, say);

        html.Append("<div id=\"coai-docs\" hidden>\n");
        foreach (var view in views)
        {
            var screens = "[" + string.Join(",", view.Screens.Select(s => Json(s.Name))) + "]";
            html.Append("<div data-view=\"").Append(Attr(view.Id)).Append("\" data-name=\"").Append(Attr(Label(view, say)))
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

    private static string GateName(GateKind gate, GateLabels say) => gate == GateKind.Design ? say.DesignGate : say.ArchitectureGate;

    private static string Label(GateView view, GateLabels say) =>
        view.Id == "today" ? say.Today : say.Variant + " " + view.Id[1..] + " · " + view.Name;

    /// <summary>The title row. A panel that shows the title itself says so, and the page hides this row.</summary>
    private static void Header(StringBuilder html, GateVariantsFile file, GatePageInfo info, GateLabels say) =>
        html.Append("<header class=\"coai-top\"><h1 title=\"").Append(Attr(file.Title)).Append("\">").Append(Text(file.Title)).Append("</h1>")
            .Append("<span class=\"coai-pill\">").Append(GateName(file.Gate, say)).Append("</span>")
            .Append("<span class=\"coai-where\">").Append(Text(info.Repository)).Append(" · ").Append(Text(info.Branch)).Append("</span>")
            .Append("<span class=\"coai-spacer\"></span>")
            .Append("<button type=\"button\" id=\"coai-full\" hidden>").Append(say.FullScreen).Append("</button></header>\n");

    /// <summary>The one row over the drawings: what is shown, its screen, the mouse, the marks, the zoom and the texts.</summary>
    private static void Tools(StringBuilder html, IReadOnlyList<GateView> views, GateLabels say)
    {
        html.Append("<div class=\"coai-tools\"><nav class=\"coai-tabs\" role=\"tablist\">");
        foreach (var view in views)
        {
            Tab(html, view.Id, view.Id == "today" ? say.Today : view.Id[1..], Label(view, say));
        }

        Tab(html, "compare", say.Compare, say.Compare);
        Tab(html, "all", say.All, say.AllTip);
        html.Append("</nav><select id=\"coai-screens\" aria-label=\"").Append(say.Screen).Append("\" title=\"").Append(say.Screen).Append("\" hidden></select>")
            .Append("<span class=\"coai-seg\" role=\"group\" aria-label=\"").Append(say.Mouse).Append("\"><button type=\"button\" data-mode=\"use\" class=\"on\">")
            .Append(say.Interact).Append("</button><button type=\"button\" data-mode=\"move\" title=\"").Append(say.MoveTip).Append("\">").Append(say.Move)
            .Append("</button></span><label title=\"").Append(say.MarksTip).Append(": ").Append(say.Added).Append(", ").Append(say.Changed).Append(", ").Append(say.Removed)
            .Append("\"><input type=\"checkbox\" id=\"coai-marks\" checked> ").Append(say.Marks).Append(' ');
        Legend(html, say);
        html.Append("</label><span class=\"coai-spacer\"></span>")
            .Append("<button type=\"button\" data-zoom=\"out\" aria-label=\"").Append(say.ZoomOut).Append("\">−</button>")
            .Append("<button type=\"button\" data-zoom=\"reset\" id=\"coai-zoom-value\" title=\"").Append(say.ZoomReset).Append("\">100%</button>")
            .Append("<button type=\"button\" data-zoom=\"in\" aria-label=\"").Append(say.ZoomIn).Append("\">+</button>")
            .Append("<button type=\"button\" data-zoom=\"fit\">").Append(say.Fit).Append("</button>")
            .Append("<span class=\"coai-seg\" role=\"group\" aria-label=\"").Append(say.Texts).Append("\" title=\"").Append(say.TextsTip).Append("\">");
        Width(html, "narrow", say.Narrow, on: true);
        Width(html, "wide", say.Wide, on: false);
        html.Append("</span>");
        Settings(html, say);
        html.Append("</div>\n<div class=\"coai-screen-row\" id=\"coai-screen-buttons\" role=\"group\" aria-label=\"").Append(say.Screen).Append("\" hidden></div>\n");
    }

    /// <summary>One width of the texts. A saved copy opens with the narrow ones.</summary>
    private static void Width(StringBuilder html, string width, string label, bool on) =>
        html.Append("<button type=\"button\" data-texts=\"").Append(width).Append(on ? "\" class=\"on\" aria-pressed=\"true\"" : "\" aria-pressed=\"false\"")
            .Append(" aria-controls=\"coai-notes\">").Append(label).Append("</button>");

    /// <summary>The gear and its menu (issue #1263): hidden until the panel around the page says that it keeps a choice.</summary>
    private static void Settings(StringBuilder html, GateLabels say)
    {
        html.Append("<span class=\"coai-settings\"><button type=\"button\" id=\"coai-gear\" hidden aria-expanded=\"false\" aria-controls=\"coai-menu\" aria-label=\"")
            .Append(say.PageSettings).Append("\" title=\"").Append(say.PageSettings).Append("\">\u2699\uFE0E</button><div id=\"coai-menu\" hidden>");
        Question(html, "texts", say.TextsAtOpening, [("hidden", say.Hidden), ("narrow", say.Narrow), ("wide", say.Wide)]);
        Question(html, "screens", say.ScreensAs, [("list", say.AsList), ("buttons", say.AsButtons)]);
        html.Append("<p class=\"coai-small\">").Append(say.KeptNote).Append("</p></div></span>");
    }

    /// <summary>One question of the menu, with a name of its own: a choice in one clears nothing in the other.</summary>
    private static void Question(StringBuilder html, string name, string legend, (string Value, string Label)[] answers)
    {
        html.Append("<fieldset><legend>").Append(legend).Append("</legend>");
        foreach (var (value, label) in answers)
        {
            html.Append("<label><input type=\"radio\" name=\"coai-keep-").Append(name).Append("\" data-keep=\"").Append(name).Append("\" value=\"").Append(value)
                .Append("\"> ").Append(label).Append("</label>");
        }

        html.Append("</fieldset>");
    }

    private static void Tab(StringBuilder html, string id, string label, string tip) =>
        html.Append("<button type=\"button\" role=\"tab\" data-tab=\"").Append(Attr(id)).Append("\" title=\"").Append(Attr(tip))
            .Append("\" aria-label=\"").Append(Attr(tip)).Append("\">").Append(Text(label)).Append("</button>");

    private static void Legend(StringBuilder html, GateLabels say) =>
        html.Append("<span class=\"coai-legend\"><span class=\"a\">").Append(say.Added).Append("</span><span class=\"c\">").Append(say.Changed)
            .Append("</span><span class=\"d\">").Append(say.Removed).Append("</span></span>");

    /// <summary>A pane for every view; the first two can be the two sides of Compare, so each of them has a list to pick from.</summary>
    private static void Drawings(StringBuilder html, IReadOnlyList<GateView> views, (int Width, int Height) size, GateLabels say)
    {
        html.Append("<main class=\"coai-main\"><section class=\"coai-stage\"><div class=\"coai-panes\">\n");
        for (var i = 0; i < views.Count; i++)
        {
            html.Append("<div class=\"coai-pane\" data-width=\"").Append(size.Width.ToString(CultureInfo.InvariantCulture))
                .Append("\" data-height=\"").Append(size.Height.ToString(CultureInfo.InvariantCulture)).Append("\"><div class=\"coai-pane-head\">")
                .Append(i < 2 ? "<select class=\"coai-pick\" aria-label=\"" + say.View + "\"></select>" : string.Empty)
                .Append("<span class=\"coai-cap\"></span></div>")
                .Append("<div class=\"coai-viewport\"><div class=\"coai-zoom\"><iframe sandbox=\"allow-scripts\" title=\"\"></iframe>")
                .Append("<div class=\"coai-shield\"></div></div></div></div>\n");
        }

        html.Append("</div></section>\n");
    }

    /// <summary>Where the file belongs, why it was drawn, and that there is nothing to compare with when the thing is new.</summary>
    private static void About(StringBuilder html, GateVariantsFile file, GatePageInfo info, GateLabels say)
    {
        html.Append("<p class=\"coai-small\">").Append(Text(info.Repository)).Append(" · ").Append(Text(info.Branch)).Append("</p>\n");
        if (info.Reason.Length > 0)
        {
            html.Append("<p class=\"coai-small\">").Append(Text(info.Reason)).Append("</p>\n");
        }

        if (file.Today is null)
        {
            html.Append("<p class=\"coai-small\">").Append(say.NoToday).Append("</p>\n");
        }
    }

    /// <summary>
    /// The texts, beside the drawings: everything the file says in words. Three blocks in the order they are read; the wide view
    /// puts the second one, the variants and their comparison, in a column of its own (issue #1263).
    /// </summary>
    private static void Notes(StringBuilder html, GateVariantsFile file, GatePageInfo info, GateLabels say)
    {
        html.Append("<aside class=\"coai-notes\" id=\"coai-notes\">\n<div class=\"coai-said\">\n<p class=\"coai-small coai-choice\">").Append(say.WhereToChoose).Append("</p>\n");
        About(html, file, info, say);
        if (file.Problem.Length > 0) // a file from before issue #1254 does not say it
        {
            Section(html, say.Problem, file.Problem);
        }

        Section(html, say.WhatChanges, file.WhatChanges);
        Section(html, say.How, file.How);
        Section(html, say.Affects, file.Affects);
        html.Append("</div>\n<div class=\"coai-options\">\n<h2>").Append(say.Variants).Append("</h2>\n");
        foreach (var variant in file.Variants)
        {
            Card(html, variant, file.Recommended == variant.Id ? file.RecommendedWhy : null, say);
        }

        html.Append("<h2>").Append(say.Comparison).Append("</h2>\n");
        ComparisonTable(html, file.Comparison, say);
        html.Append("</div>\n<div class=\"coai-more\">\n");
        Review(html, info, say);
        html.Append("<h2>").Append(say.Marks).Append("</h2>\n");
        Legend(html, say);
        html.Append("<p class=\"coai-small\">").Append(file.Gate == GateKind.Design ? say.DesignHint : say.DiagramHint).Append("</p>\n</div>\n</aside></main>\n");
    }

    /// <summary>One variant. The recommended one says so beside its name, and why, in its own card: there is no section for it.</summary>
    private static void Card(StringBuilder html, GateView variant, string? recommendedWhy, GateLabels say)
    {
        html.Append("<div class=\"coai-card\" data-card=\"").Append(Attr(variant.Id)).Append("\"><h3>")
            .Append(Text(Label(variant, say))).Append(recommendedWhy is not null ? "<span class=\"coai-badge\">" + say.Recommended + "</span>" : string.Empty)
            .Append("</h3><p>").Append(Text(variant.Summary)).Append("</p>");
        if (recommendedWhy is not null)
        {
            html.Append("<p class=\"coai-text\"><b>").Append(say.Why).Append(":</b> ").Append(Text(recommendedWhy)).Append("</p>");
        }

        List(html, "coai-good", variant.Good);
        List(html, "coai-bad", variant.Bad);
        html.Append("<p class=\"coai-meta\">").Append(say.Effort).Append(": ").Append(Text(say.Size(variant.Effort))).Append(" · ").Append(say.Risk).Append(": ")
            .Append(Text(say.RiskWord(variant.Risk))).Append("</p></div>\n");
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

    private static void ComparisonTable(StringBuilder html, GateComparison comparison, GateLabels say)
    {
        html.Append("<table class=\"coai-cmp\">");
        foreach (var (label, value) in new[]
                 {
                     (say.Difference, comparison.Difference), (say.Better, comparison.Better), (say.Worse, comparison.Worse),
                     (say.TradeOffs, comparison.TradeOffs), (say.Why, comparison.Why),
                 })
        {
            html.Append("<tr><th>").Append(label).Append("</th><td class=\"coai-text\">").Append(Text(value)).Append("</td></tr>");
        }

        html.Append("</table>\n");
    }

    private static void Review(StringBuilder html, GatePageInfo info, GateLabels say)
    {
        if (info.ReviewLines.Count == 0)
        {
            return;
        }

        html.Append("<h2>").Append(say.Review).Append("</h2><ul>");
        foreach (var line in info.ReviewLines)
        {
            html.Append("<li>").Append(Text(line)).Append("</li>");
        }

        html.Append("</ul>\n");
    }

    private static void Section(StringBuilder html, string title, string text) =>
        html.Append("<h2>").Append(title).Append("</h2><p class=\"coai-text\">").Append(Text(text)).Append("</p>\n");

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
