using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace CoaiMcp.Core.GateVariants;

/// <summary>
/// What <see cref="MarkupRebuild"/> made of one screen's markup or one diagram: the rebuilt text and what was left out.
/// </summary>
/// <param name="Html">The rebuilt markup: only allowed elements and attributes, every text and value escaped again.</param>
/// <param name="Dropped">How many elements and attributes were left out.</param>
/// <param name="DroppedNames">The distinct names of what was left out (at most 10), never a value.</param>
/// <param name="ChangeMarks">How many kept elements carry a <c>data-change</c> mark.</param>
/// <param name="FlowsWithoutExplain">Arrows (<c>data-flow</c>) with no <c>data-explain</c> — a warning, not a refusal.</param>
/// <param name="Problems">Why the markup is refused (not well-formed, a block without an explanation, a bad mark, bad CSS…);
/// empty when it is usable.</param>
public sealed record RebuiltMarkup(
    string Html,
    int Dropped,
    IReadOnlyList<string> DroppedNames,
    int ChangeMarks,
    int FlowsWithoutExplain,
    IReadOnlyList<string> Problems);

/// <summary>
/// The allow-list rebuild of a mockup's markup and a diagram's SVG (issue #1174, plan section 6.1): the text the agent wrote
/// is parsed as XML and a NEW document is written from what the lists allow. Nothing the agent wrote is copied through as
/// text, so nothing it wrote can run.
/// </summary>
/// <remarks>
/// <para><b>Parsed as XML, written as HTML.</b> The page parses a screen as HTML (it is a <c>srcdoc</c>), and HTML does not
/// honour <c>&lt;div/&gt;</c>: an empty <c>&lt;textarea/&gt;</c> would swallow the rest of the screen, the kit's script
/// included. So only the HTML void elements are written without an end tag, and every other HTML element gets one. Inside
/// <c>&lt;svg&gt;</c> the HTML parser does honour self-closing tags, so SVG is written as SVG.</para>
/// <para><b>No raw-text element is allowed</b> (<c>script</c>, <c>style</c>, <c>iframe</c>, <c>noscript</c>, <c>xmp</c>…),
/// so escaping <c>&amp; &lt; &gt;</c> in text and <c>&amp; " &lt; &gt;</c> in values is always enough.</para>
/// <para><b>Links:</b> <c>href</c> and <c>xlink:href</c> only as a <c>#fragment</c> (an SVG <c>image</c> only a data: image),
/// <c>src</c> only on <c>img</c> and only a data: PNG, JPEG or WebP. A <c>data:image/svg+xml</c> is not an image here: it
/// is a document that can carry script.</para>
/// <para>The reader is safe by settings: DTDs prohibited, no resolver, comments and processing instructions ignored. It
/// is iterative, so a deep document cannot overflow the stack; <see cref="MaxDepth"/> refuses one that is absurd.</para>
/// </remarks>
public static partial class MarkupRebuild
{
    /// <summary>The deepest nesting a mockup may use.</summary>
    public const int MaxDepth = 200;

    private const string SvgNamespace = "http://www.w3.org/2000/svg";
    private const string XlinkNamespace = "http://www.w3.org/1999/xlink";

    /// <summary>One screen of a design mockup: an XHTML fragment, which may hold inline <c>&lt;svg&gt;</c> icons.</summary>
    public static RebuiltMarkup Screen(string markup) => Rebuild(markup, diagram: false);

    /// <summary>An architecture diagram: exactly one <c>&lt;svg&gt;</c> element.</summary>
    public static RebuiltMarkup Diagram(string svg) => Rebuild(svg, diagram: true);

    private sealed record Open(string Name, bool Svg);

    private sealed class State
    {
        public StringBuilder Out { get; } = new();
        public Stack<Open> Stack { get; } = new();
        public int Dropped { get; set; }
        public List<string> DroppedNames { get; } = [];
        public int ChangeMarks { get; set; }
        public int FlowsWithoutExplain { get; set; }
        public List<string> Problems { get; } = [];
        public int RootElements { get; set; }

        public void Drop(string what)
        {
            Dropped++;
            if (DroppedNames.Count < 10 && !DroppedNames.Contains(what, StringComparer.Ordinal))
            {
                DroppedNames.Add(what);
            }
        }

        public void Problem(string what)
        {
            if (Problems.Count < 10 && !Problems.Contains(what, StringComparer.Ordinal))
            {
                Problems.Add(what);
            }
        }
    }

    private static RebuiltMarkup Rebuild(string text, bool diagram)
    {
        var state = new State();
        var settings = new XmlReaderSettings
        {
            ConformanceLevel = ConformanceLevel.Fragment,
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = false,
            MaxCharactersInDocument = 4L * 1024 * 1024,
        };

        try
        {
            using var reader = XmlReader.Create(new StringReader(text), settings);
            reader.Read();
            while (!reader.EOF)
            {
                if (Step(reader, state, diagram))
                {
                    reader.Read();
                }
            }
        }
        catch (XmlException e)
        {
            state.Problem(string.Create(CultureInfo.InvariantCulture, $"not well-formed XML at line {e.LineNumber}, column {e.LinePosition}: {FirstSentence(e.Message)}"));
        }

        if (diagram && state.RootElements != 1)
        {
            state.Problem("a diagram must be exactly one <svg> element");
        }

        return new RebuiltMarkup(
            state.Problems.Count == 0 ? state.Out.ToString() : string.Empty,
            state.Dropped,
            state.DroppedNames,
            state.ChangeMarks,
            state.FlowsWithoutExplain,
            state.Problems);
    }

    /// <summary>One node; false when the reader already moved past it (a skipped subtree).</summary>
    private static bool Step(XmlReader reader, State state, bool diagram)
    {
        switch (reader.NodeType)
        {
            case XmlNodeType.Element:
                return Element(reader, state, diagram);

            case XmlNodeType.EndElement:
                var open = state.Stack.Pop();
                state.Out.Append("</").Append(open.Name).Append('>');
                return true;

            case XmlNodeType.Text:
            case XmlNodeType.CDATA:
            case XmlNodeType.Whitespace:
            case XmlNodeType.SignificantWhitespace:
                if (diagram && state.Stack.Count == 0 && !string.IsNullOrWhiteSpace(reader.Value))
                {
                    state.Problem("a diagram must be exactly one <svg> element");
                }

                EscapeText(state.Out, reader.Value);
                return true;

            default:
                return true;
        }
    }

    private static bool Element(XmlReader reader, State state, bool diagram)
    {
        var inSvg = state.Stack.Count > 0 && state.Stack.Peek().Svg;
        var name = inSvg ? reader.Name : reader.Name.ToLowerInvariant();
        var svg = inSvg || name == "svg";

        if (state.Stack.Count == 0)
        {
            state.RootElements++;
            if (diagram && name != "svg")
            {
                state.Problem("a diagram must be exactly one <svg> element");
            }
        }

        if (state.Stack.Count >= MaxDepth)
        {
            state.Problem(string.Create(CultureInfo.InvariantCulture, $"nested deeper than {MaxDepth} elements"));
            reader.Skip();
            return false;
        }

        var allowed = reader.Prefix.Length == 0 && (svg ? SvgElements.Contains(name) : HtmlElements.Contains(name));
        if (!allowed)
        {
            state.Drop("<" + reader.Name + ">");
            reader.Skip();
            return false;
        }

        state.Out.Append('<').Append(name);
        Attributes(reader, state, name, svg);
        reader.MoveToElement();

        var htmlVoid = !svg && VoidElements.Contains(name);
        if (htmlVoid)
        {
            state.Out.Append('>');
            if (!reader.IsEmptyElement)
            {
                state.Drop("content of <" + name + ">");
                reader.Skip();
                return false;
            }

            return true;
        }

        if (reader.IsEmptyElement)
        {
            state.Out.Append(svg ? "/>" : "></" + name + ">");
            return true;
        }

        state.Out.Append('>');
        state.Stack.Push(new Open(name, svg));
        return true;
    }

    private static void Attributes(XmlReader reader, State state, string element, bool svg)
    {
        var explained = false;
        var block = string.Empty;
        var flow = false;

        while (reader.MoveToNextAttribute())
        {
            var name = reader.Name;
            var value = reader.Value;
            var lower = name.ToLowerInvariant();

            switch (lower)
            {
                case "data-explain":
                    explained = value.Trim().Length > 0;
                    break;
                case "data-block":
                    block = value.Trim().Length > 0 ? value.Trim() : "(no id)";
                    break;
                case "data-flow":
                    flow = true;
                    break;
                case "data-change":
                    if (!ChangeValues.Contains(value))
                    {
                        state.Problem("data-change=\"" + Shorten(value) + "\" is not added, changed, removed or same");
                    }
                    else
                    {
                        state.ChangeMarks++;
                    }

                    break;
            }

            if (lower.StartsWith("xmlns", StringComparison.Ordinal))
            {
                // A namespace declaration is not content. The two an inline SVG needs are kept on <svg>; any other is left
                // out without counting, because XHTML's own default namespace is ordinary and harmless.
                if (element == "svg" && ((lower == "xmlns" && value == SvgNamespace) || (lower == "xmlns:xlink" && value == XlinkNamespace)))
                {
                    WriteAttribute(state.Out, name, value);
                }

                continue;
            }

            var reason = Refusal(element, svg, name, lower, value);
            if (reason.Length > 0)
            {
                state.Drop(reason);
                continue;
            }

            WriteAttribute(state.Out, name, value);
        }

        if (block.Length > 0 && !explained)
        {
            state.Problem("block \"" + Shorten(block) + "\" has no data-explain (every block needs one: what it is and what it is for)");
        }

        if (flow && !explained)
        {
            state.FlowsWithoutExplain++;
        }
    }

    /// <summary>Why one attribute is left out — its NAME, never its value — or empty when it is kept.</summary>
    private static string Refusal(string element, bool svg, string name, string lower, string value)
    {
        if (lower.StartsWith("on", StringComparison.Ordinal))
        {
            return name;
        }

        if (DataName().IsMatch(name) || AriaName().IsMatch(name))
        {
            return string.Empty;
        }

        if (lower is "href" or "xlink:href")
        {
            var ok = element switch
            {
                "a" or "use" => FragmentUrl().IsMatch(value),
                "image" => svg && DataImage().IsMatch(value),
                _ => false,
            };
            return ok ? string.Empty : name + " (only a #fragment" + (element == "image" ? " or a data: image)" : ")");
        }

        if (lower == "src")
        {
            return element == "img" && DataImage().IsMatch(value) ? string.Empty : "src (only a data: image on <img>)";
        }

        if (lower == "style")
        {
            return CssCheck.Problem(value).Length == 0 ? string.Empty : "style (" + CssCheck.Problem(value) + ")";
        }

        var known = GlobalAttributes.Contains(lower)
            || (svg ? SvgAttributes.Contains(name) : HtmlAttributes.Contains(element + "." + lower));
        if (!known)
        {
            return name;
        }

        // An SVG presentation attribute is CSS to the browser: a backslash escape or a comment could spell url( without the
        // letters this check looks for, as in the style attribute (CssCheck).
        if (svg && (value.Contains('\\') || value.Contains("/*", StringComparison.Ordinal)))
        {
            return name + " (a backslash or a comment)";
        }

        if (value.Contains("url(", StringComparison.OrdinalIgnoreCase) && !FragmentFunction().IsMatch(value))
        {
            return name + " (url( other than url(#id))";
        }

        return string.Empty;
    }

    private static void WriteAttribute(StringBuilder output, string name, string value)
    {
        output.Append(' ').Append(name).Append("=\"");
        foreach (var c in value)
        {
            output.Append(c switch
            {
                '&' => "&amp;",
                '"' => "&quot;",
                '<' => "&lt;",
                '>' => "&gt;",
                _ => c.ToString(),
            });
        }

        output.Append('"');
    }

    private static void EscapeText(StringBuilder output, string text)
    {
        foreach (var c in text)
        {
            output.Append(c switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                _ => c.ToString(),
            });
        }
    }

    private static string Shorten(string value) => value.Length <= 40 ? value : value[..40] + "…";

    private static string FirstSentence(string message)
    {
        var dot = message.IndexOf(". ", StringComparison.Ordinal);
        return dot < 0 ? message : message[..(dot + 1)];
    }

    private static readonly HashSet<string> ChangeValues = new(StringComparer.Ordinal) { "added", "changed", "removed", "same" };

    /// <summary>HTML elements written without an end tag; of these only the ones in <see cref="HtmlElements"/> are kept.</summary>
    private static readonly HashSet<string> VoidElements = new(StringComparer.Ordinal) { "br", "hr", "img", "input", "col", "wbr" };

    private static readonly HashSet<string> HtmlElements = new(StringComparer.Ordinal)
    {
        "a", "abbr", "article", "aside", "b", "blockquote", "br", "button", "caption", "code", "col", "colgroup", "dd", "del",
        "details", "dfn", "div", "dl", "dt", "em", "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3",
        "h4", "h5", "h6", "header", "hr", "i", "img", "input", "ins", "kbd", "label", "legend", "li", "main", "mark", "menu",
        "meter", "nav", "ol", "optgroup", "option", "output", "p", "pre", "progress", "q", "s", "samp", "section", "select",
        "small", "span", "strong", "sub", "summary", "sup", "table", "tbody", "td", "textarea", "tfoot", "th", "thead",
        "time", "tr", "u", "ul", "var", "wbr", "svg",
    };

    private static readonly HashSet<string> GlobalAttributes = new(StringComparer.Ordinal)
    {
        "id", "class", "title", "hidden", "tabindex", "role", "lang", "dir",
    };

    /// <summary>Element-bound HTML attributes, as <c>element.attribute</c>. No action, method, target or formaction anywhere.</summary>
    private static readonly HashSet<string> HtmlAttributes = new(StringComparer.Ordinal)
    {
        "img.alt", "img.width", "img.height",
        "input.type", "input.value", "input.placeholder", "input.name", "input.checked", "input.disabled", "input.readonly",
        "input.min", "input.max", "input.step", "input.size", "input.maxlength",
        "select.name", "select.multiple", "select.disabled", "select.size",
        "option.value", "option.selected", "option.disabled", "option.label", "optgroup.label", "optgroup.disabled",
        "textarea.name", "textarea.rows", "textarea.cols", "textarea.placeholder", "textarea.disabled", "textarea.readonly",
        "textarea.maxlength", "label.for", "button.type", "button.disabled", "button.name", "button.value",
        "td.colspan", "td.rowspan", "th.colspan", "th.rowspan", "th.scope", "col.span", "colgroup.span",
        "details.open", "ol.start", "ol.reversed", "ol.type", "li.value", "progress.value", "progress.max",
        "meter.value", "meter.min", "meter.max", "meter.low", "meter.high", "meter.optimum", "time.datetime",
        "fieldset.disabled", "output.for",
    };

    private static readonly HashSet<string> SvgElements = new(StringComparer.Ordinal)
    {
        "svg", "g", "defs", "title", "desc", "symbol", "use", "rect", "circle", "ellipse", "line", "polyline", "polygon",
        "path", "text", "tspan", "marker", "linearGradient", "radialGradient", "stop", "clipPath", "mask", "pattern", "image",
    };

    private static readonly HashSet<string> SvgAttributes = new(StringComparer.Ordinal)
    {
        "x", "y", "x1", "y1", "x2", "y2", "cx", "cy", "r", "rx", "ry", "fx", "fy", "width", "height", "d", "points",
        "transform", "viewBox", "preserveAspectRatio", "fill", "fill-opacity", "fill-rule", "stroke", "stroke-width",
        "stroke-dasharray", "stroke-dashoffset", "stroke-linecap", "stroke-linejoin", "stroke-miterlimit", "stroke-opacity",
        "opacity", "font-family", "font-size", "font-weight", "font-style", "text-anchor", "dominant-baseline",
        "alignment-baseline", "letter-spacing", "word-spacing", "text-decoration", "dx", "dy", "rotate", "textLength",
        "lengthAdjust", "markerWidth", "markerHeight", "refX", "refY", "orient", "markerUnits", "marker-start",
        "marker-mid", "marker-end", "offset", "stop-color", "stop-opacity", "gradientUnits", "gradientTransform",
        "spreadMethod", "clip-path", "clip-rule", "clipPathUnits", "mask", "maskUnits", "maskContentUnits", "patternUnits",
        "patternContentUnits", "patternTransform", "visibility", "display", "vector-effect", "pointer-events",
        "shape-rendering", "text-rendering", "focusable", "version",
    };

    [GeneratedRegex(@"^data-[a-z0-9][a-z0-9\-_.]*$")]
    private static partial Regex DataName();

    [GeneratedRegex(@"^aria-[a-z]+$")]
    private static partial Regex AriaName();

    [GeneratedRegex(@"^#[A-Za-z0-9_\-.:]*$")]
    private static partial Regex FragmentUrl();

    [GeneratedRegex(@"^\s*url\(\s*#[A-Za-z0-9_\-.:]+\s*\)\s*$")]
    private static partial Regex FragmentFunction();

    [GeneratedRegex(@"^data:image/(png|jpeg|webp);base64,[A-Za-z0-9+/=]+$")]
    private static partial Regex DataImage();
}
