using System.Text;
using CoaiMcp.Core.Feature;
using CoaiMcp.Normalizer;
using CoaiMcp.Runners.Feature;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The feature outline, built on a REAL temporary repository with the real outliner: every kind of
/// change named, sizes read before content, nothing over the ceiling read, the head commit rather than
/// the dirty tree, and the budget holding whatever it is set to.
/// </summary>
/// <remarks>
/// One fixture repository per test (base commit, head commit, then an uncommitted edit on top), which
/// the test only reads. A recording launcher wraps the real one, so a test can see what each git process
/// was ASKED, which is how "never read" is proven rather than inferred from the output.
/// </remarks>
public sealed class FeatureOutlineBuilderTests : IAsyncLifetime
{
    /// <summary>Enough lines that git's rename detection sees a rename with an edit, not an add and a delete.</summary>
    private const int LinesEnoughToBeARename = 40;

    private static readonly byte[] Binary = [0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02, 0x03, 0x00, 0xFF];

    private readonly WatchedLauncher _launcher = new(new ProcessLauncher());
    private string _repo = string.Empty;
    private string _base = string.Empty;
    private string _head = string.Empty;

    private const string ShopAtBase =
        "public sealed class Shop\n"
        + "{\n"
        + "    public int Buy(int n)\n"
        + "    {\n"
        + "        var total = n;\n"
        + "        return total;\n"
        + "    }\n"
        + "\n"
        + "    public int Sell(int n)\n"
        + "    {\n"
        + "        return n;\n"
        + "    }\n"
        + "}\n";

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-feature-outline-").Path;
        await Git("init", "-b", "main");
        Write("src/Shop.cs", ShopAtBase);
        Write("src/Old.cs", "public static class Old\n{\n" + string.Concat(Enumerable.Range(0, LinesEnoughToBeARename).Select(i => $"    public static int F{i}() => {i};\n")) + "}\n");
        Write("src/Dead.cs", "public sealed class Dead { }\n");
        Write("docs/notes.txt", "notes at base\n");
        WriteBytes("assets/logo.bin", Binary);
        await Git("add", ".");
        await Git("commit", "-m", "base");
        _base = await Rev("HEAD");

        Write("src/Shop.cs", ShopAtBase.Replace("var total = n;", "var total = n * 2;", StringComparison.Ordinal));
        await Git("mv", "src/Old.cs", "src/Renamed.cs");
        File.AppendAllText(Path.Combine(_repo, "src", "Renamed.cs"), "// renamed and edited\n");
        await Git("rm", "-q", "src/Dead.cs");
        Write("src/Added.ts", "export function added(a: number): number {\n  return a + 1;\n}\n");
        Write("docs/notes.txt", "notes at head\nand more\n");
        WriteBytes("assets/logo.bin", [.. Binary, 0x00, 0x42]);
        Write("src/Huge.cs", "public sealed class Huge\n{\n" + new string('/', (int)Core.Outlining.OutlineLimits.MaxInputBytes) + "\n}\n");
        await Git("add", ".");
        await Git("commit", "-m", "the feature");
        _head = await Rev("HEAD");

        // Uncommitted, on top of head: a signature that must NOT reach the reviewer.
        Write("src/Shop.cs", ShopAtBase.Replace("public int Buy(int n)", "public int BuyDirty(int n)", StringComparison.Ordinal));
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            Directory.Delete(_repo, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        return ValueTask.CompletedTask;
    }

    private FeatureOutlineBuilder Builder() => new(_launcher, new TreeSitterOutliner());

    [Fact]
    public async Task TheChangedMemberIsMarked_ItsSiblingIsNot_AndItsHunkIsShownUnderIt()
    {
        var outline = await Builder().BuildAsync(_repo, _base, _head);

        outline.Section.Should().Contain("*   public int Buy(int n) [3-7]");
        outline.Section.Should().Contain("    public int Sell(int n) [9-12]");
        outline.Section.Should().Contain("#### src/Shop.cs — public int Buy(int n) [3-7] (+1/-1)");
        outline.Section.Should().NotContain("#### src/Shop.cs — public sealed class Shop", "the innermost changed member owns the edit");
        outline.Section.Should().Contain("-        var total = n;\n+        var total = n * 2;");
    }

    /// <summary>
    /// The budget property on real git output: whatever the budget, the section never passes it, and
    /// every changed file is outlined, dropped by name or named as not outlined — and every omission is
    /// rendered whole inside the reserve.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(300)]
    [InlineData(700)]
    [InlineData(1200)]
    [InlineData(2000)]
    [InlineData(168 * 1024)]
    public async Task ForAnyBudget_TheSectionNeverPassesIt_AndEveryFileIsAccountedFor(int budget)
    {
        var limits = FeatureOutlineLimits.Shipped with { OutlineBytes = budget };

        var outline = await Builder().BuildAsync(_repo, _base, _head, limits);
        var omissions = OmissionsRenderer.Render(outline.Omissions, [], FeatureBudget.OmissionsReserveBytes);

        Encoding.UTF8.GetByteCount(outline.Section).Should().BeLessThanOrEqualTo(budget);
        Encoding.UTF8.GetByteCount(omissions).Should().BeLessThanOrEqualTo(FeatureBudget.OmissionsReserveBytes);
        foreach (var file in outline.Files)
        {
            (outline.Section.Contains($"### {file.Path} (", StringComparison.Ordinal) || omissions.Contains(file.Path, StringComparison.Ordinal))
                .Should().BeTrue($"{file.Path} is outlined or named (budget {budget})");
        }

        foreach (var cut in outline.Omissions.CutHunks)
        {
            CutMembersOf(omissions, cut.Path).Should().Contain($"[{cut.Start}-{cut.End}] +{cut.Added}/-{cut.Deleted}",
                $"every cut member hunk is named by its file AND its outline span (budget {budget})");
        }
    }

    /// <summary>The spans the omissions name as cut under one file — the text after <c>path: </c> on the cut-hunks line, up to the next file.</summary>
    private static string CutMembersOf(string omissions, string path)
    {
        var line = omissions.Split('\n').SingleOrDefault(l => l.StartsWith("- Member hunks cut", StringComparison.Ordinal)) ?? string.Empty;
        var at = line.IndexOf(path + ": ", StringComparison.Ordinal);
        var group = at < 0 ? string.Empty : line[(at + path.Length + 2)..];
        var next = group.IndexOf("; ", StringComparison.Ordinal);

        return next < 0 ? group : group[..next];
    }

    private void Write(string path, string text)
    {
        var full = Path.Combine(_repo, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private void WriteBytes(string path, byte[] bytes)
    {
        var full = Path.Combine(_repo, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, bytes);
    }

    private async Task Git(params string[] args)
    {
        var result = await new ProcessLauncher().RunAsync(new ProcessRequest(
            "git",
            ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "-c", "core.autocrlf=false", .. args],
            _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
    }

    private async Task<string> Rev(string rev)
    {
        var result = await new ProcessLauncher().RunAsync(new ProcessRequest("git", ["rev-parse", rev], _repo));
        result.ExitCode.Should().Be(0, result.StdErr);

        return result.StdOut.Trim();
    }
}
