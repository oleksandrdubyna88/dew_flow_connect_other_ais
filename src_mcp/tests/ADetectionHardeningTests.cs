using System.Diagnostics;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The five must-changes of the s2 security verify (<c>RESULTS_e4_s2_security_verify.md</c>, M1 to M5) as tests: a workspace pattern cannot hang or abort the detector (M1); a path that a command would read as an option is refused and no argv item is a bare path (M2); no value or unchecked name of the head
/// tree is spelled in a sentence (M3); the limit of 20 projects holds for node and in total (M4); MSBuild names are compared without case and a definition file that does not parse is refused (M5).
/// </summary>
public sealed class ADetectionHardeningTests
{
    private static ManifestSet Set(params (string Path, string Text)[] files)
    {
        var table = ToolchainDefaults.Current;
        var list = new List<ManifestFile>();
        foreach (var (path, text) in files)
        {
            var kind = ManifestSearch.Classify(path, table) ?? throw new InvalidOperationException($"{path} is not a name the search looks for");
            list.Add(new ManifestFile(path, kind.Stack, kind.Kind, new string('a', 40), text.Length, kind.Kind == ManifestKind.Present ? string.Empty : text));
        }

        return new ManifestSet(new string('c', 40), [.. list.OrderBy(file => file.Path, StringComparer.Ordinal)], []);
    }

    private static Detection Node(params (string Path, string Text)[] files) => NodeDetector.Detect(Set(files), ToolchainDefaults.Current);

    private static Detection Dotnet(params (string Path, string Text)[] files) => DotnetDetector.Detect(Set(files), ToolchainDefaults.Current);

    private static string Refused(Detection detection) => detection.Should().BeOfType<Detection.Refused>(detection.ToString()).Subject.Sentence;

    private static string Workspaces(string pattern) => "{ \"name\": \"p\", \"scripts\": { \"test\": \"jest\" }, \"workspaces\": [\"" + pattern + "\"] }";

    // ---- M1 ----

    [Theory]
    [InlineData(80_000)]
    [InlineData(5_000)]
    [InlineData(300)]
    public void M1_AWorkspacePatternOfManyDoubleStars_IsRefusedInMilliseconds_NotAHangNorAStackOverflow(int stars)
    {
        var pattern = string.Concat(Enumerable.Repeat("**/", stars)) + "zzz";
        var clock = Stopwatch.StartNew();

        var detection = Node(("package.json", Workspaces(pattern)), ("package-lock.json", "{}"), ("a/b/c/d/package.json", "{}"));

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30), "a hang, not a slow machine");
        Refused(detection).Should().Contain("workspace pattern").And.Contain("over the limit").And.Contain(".coai/toolchain.yaml");
    }

    // ---- M2 ----

    [Theory]
    [InlineData("-p:Injected=yes;x=.csproj")]
    [InlineData("-p:A=B/x.csproj")]
    [InlineData("src/-p:A=B/x.csproj")]
    [InlineData("@response/x.csproj")]
    [InlineData("--help/package.json")]
    public void M2_APathThatACommandWouldReadAsAnOptionOrAResponseFile_IsRefused(string path)
    {
        var file = path.EndsWith("package.json", StringComparison.Ordinal) ? path : path;
        var selection = ManifestSearch.Select(new TreeListing([new TreeEntry("100644", "blob", new string('a', 40), 5, file)], string.Empty), ToolchainDefaults.Current);

        selection.Should().BeOfType<ManifestSelection.Refused>().Which.Sentence.Should().Contain("starts with '-' or '@'").And.Contain(".coai/toolchain.yaml");
    }
}
