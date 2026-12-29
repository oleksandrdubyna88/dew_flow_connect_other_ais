using System.Collections.Immutable;
using System.Text;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Outlining;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The outline section of a feature review: changed members marked, the D22 member hunks attached to the
/// innermost changed member, and — whatever the input — never a byte over the budget, with every file
/// and every member hunk either shown or named.
/// </summary>
public sealed class OutlineComposerTests
{
    private const int Budget = 168 * 1024;

    private static OutlineEntry Entry(int depth, string signature, int start, int end) =>
        new(depth, "member", signature, signature, start, end);

    private static OutlinedFile File(
        string path, FileChange change, int added, int deleted, ImmutableArray<OutlineEntry> entries,
        IReadOnlyList<LineSpan>? changed = null, IReadOnlyList<DiffLine>? hunks = null) =>
        new(new ChangedFile(path, change == FileChange.Renamed ? "old/" + path : string.Empty, change, added, deleted, false),
            SourceOutline.Of(OutlineLanguage.CSharp, 1000, entries),
            changed ?? [],
            hunks ?? []);

    private static DiffLine Line(int hunk, char kind, int at, string text) => new(hunk, kind, at, $"{kind}{text}");

    /// <summary>
    /// The S8 notices, reproduced: an outline that alone overfills the budget (322 KB against 168 KB,
    /// S0.2) and hundreds of small changed members. Before the hunk reserve the outline took the whole
    /// budget and NO hunk fitted — the hybrid collapsed back to the outline-only arm the feature-pack
    /// trial found worse. With the reserve the hunks are placed first, the smallest change first, and the
    /// outline takes what is left — and the section still never passes its budget.
    /// </summary>
    [Fact]
    public void ANoticesShapedFeature_WhoseOutlineAloneFillsTheBudget_StillShowsItsHunks()
    {
        var files = Enumerable.Range(0, 220).Select(NoticesFile).ToList();
        var unbounded = OutlineComposer.Compose(files, 20 * Budget, FeatureBudget.CollapseAboveBytes).Section;
        var outlineAlone = Encoding.UTF8.GetByteCount(unbounded[..unbounded.IndexOf(MemberHunks.Heading, StringComparison.Ordinal)]);
        outlineAlone.Should().BeGreaterThan(Budget, "the fixture must be notices-shaped: its outline alone overfills the budget");

        var composed = OutlineComposer.Compose(files, Budget, FeatureBudget.CollapseAboveBytes);

        Encoding.UTF8.GetByteCount(composed.Section).Should().BeLessThanOrEqualTo(Budget);
        var shown = composed.Section.Split('\n').Count(l => l.StartsWith("#### ", StringComparison.Ordinal));
        shown.Should().BeGreaterThanOrEqualTo(20, "the reserve gives the small changes their hunks even when the outline alone is over");
        HunkBytes(composed.Section).Should().BeGreaterThanOrEqualTo(
            (56 * 1024) - (4 * 1024), "the hunks fill the 56 KB reserve, give or take the unit that did not fit");
        composed.Dropped.Should().NotBeEmpty("the outline takes the remainder — files drop, and are named");
        composed.Outlined.Should().BeGreaterThan(0, "and the outline is still there, beside the hunks");
    }

    /// <summary>The bytes of the hunk section — from its heading to the end.</summary>
    private static int HunkBytes(string section)
    {
        var at = section.IndexOf(MemberHunks.Heading, StringComparison.Ordinal);

        return at < 0 ? 0 : Encoding.UTF8.GetByteCount(section[at..]);
    }

    /// <summary>One file of the notices shape: ~1.7 KB of outline over 30 members, one of them changed in five lines.</summary>
    private static OutlinedFile NoticesFile(int index)
    {
        var entries = ImmutableArray.CreateRange(new[] { Entry(0, $"public sealed class Notice{index:000}", 1, 200) }
            .Concat(Enumerable.Range(0, 30).Select(i => Entry(1, $"public string Member{i:00}(string notice, int attempt)", 3 + (i * 6), 8 + (i * 6)))));
        var hunks = Enumerable.Range(0, 5).Select(i => Line(0, '+', 10 + i, $"        var step{i} = notice.Length + attempt;")).ToList();

        return File($"src/notices/Notice{index:000}.cs", FileChange.Modified, 5, 0, entries, changed: [new LineSpan(10, 14)], hunks: hunks);
    }
}
