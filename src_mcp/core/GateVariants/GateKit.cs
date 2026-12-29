using System.Security.Cryptography;
using System.Text;

namespace CoaiMcp.Core.GateVariants;

/// <summary>
/// coai's own viewer kit (<c>shared/gate-kit/</c>, issue #1174 plan section 7): the CSS and the two scripts every gate page
/// carries. The page's CSP allows exactly these two scripts by their SHA-256, so nothing else on the page can run.
/// </summary>
/// <remarks>
/// <para><b>Line ends are LF before anything is hashed.</b> A browser hashes the script text it parsed. A checkout with
/// CRLF line ends would embed CRLF text, and if the hash were taken of anything but the exact text written into the page,
/// every hash would miss and the whole viewer would be dead under its own CSP. So the texts are normalised once, here,
/// and the page writes and hashes the same strings.</para>
/// <para>The page script is the shared viewer part followed by the layout of the gate (A for design, B for architecture),
/// inside one function: one script element, one hash.</para>
/// </remarks>
public sealed class GateKit
{
    private const string Prefix = "CoaiMcp.Core.gate-kit.";

    private GateKit(string frameScript, string frameCss, string viewerScript, string viewerCss, string designScript, string architectureScript)
    {
        FrameScript = frameScript;
        FrameCss = frameCss;
        ViewerCss = viewerCss;
        DesignPageScript = Page(viewerScript, designScript);
        ArchitecturePageScript = Page(viewerScript, architectureScript);
    }

    /// <summary>The kit shipped inside this binary.</summary>
    public static GateKit Embedded { get; } = Load();

    /// <summary>The script inside every frame.</summary>
    public string FrameScript { get; }

    /// <summary>The style inside every frame, before the drawer's CSS.</summary>
    public string FrameCss { get; }

    /// <summary>The style of the page around the frames.</summary>
    public string ViewerCss { get; }

    /// <summary>The page script of a design gate page (layout A).</summary>
    public string DesignPageScript { get; }

    /// <summary>The page script of an architecture gate page (layout B).</summary>
    public string ArchitecturePageScript { get; }

    /// <summary>The page script for <paramref name="gate"/>.</summary>
    public string PageScript(GateKind gate) => gate == GateKind.Design ? DesignPageScript : ArchitecturePageScript;

    /// <summary>A kit from its six texts, as they are on disk: line ends are made LF here.</summary>
    /// <exception cref="ArgumentException">A script contains <c>&lt;/script</c>, which would end its element early.</exception>
    public static GateKit FromTexts(string frameScript, string frameCss, string viewerScript, string viewerCss, string designScript, string architectureScript)
    {
        foreach (var script in new[] { frameScript, viewerScript, designScript, architectureScript })
        {
            if (script.Contains("</script", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("a gate kit script contains '</script'", nameof(frameScript));
            }
        }

        foreach (var css in new[] { frameCss, viewerCss })
        {
            if (css.Contains("</style", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("a gate kit style contains '</style'", nameof(frameCss));
            }
        }

        return new GateKit(Lf(frameScript), Lf(frameCss), Lf(viewerScript), Lf(viewerCss), Lf(designScript), Lf(architectureScript));
    }

    /// <summary>The CSP source of one script: <c>'sha256-…'</c> without the quotes.</summary>
    public static string Hash(string script) => "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));

    private static string Page(string viewer, string layout) =>
        "(function () {\n  'use strict';\n" + viewer.TrimEnd('\n') + "\n\n" + layout.TrimEnd('\n') + "\n})();\n";

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static GateKit Load() => FromTexts(
        Read("frame.js"), Read("frame.css"), Read("viewer.js"), Read("viewer.css"), Read("design.js"), Read("architecture.js"));

    private static string Read(string name)
    {
        using var stream = typeof(GateKit).Assembly.GetManifestResourceStream(Prefix + name)
            ?? throw new InvalidOperationException("the gate kit file " + name + " is not embedded in this build");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
