using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>WorkPack</c> (epoch 3 E3 s3 t3): the pack of a scope as a pure function — feature.yaml, the plan file, the ancestors, then the stories and tasks so that every node comes after the nodes it depends on, with its limits, its fences,
/// its line Not sent and the approval lines. The vectors are <c>shared/work-pack-vectors.json</c>.
/// </summary>
public sealed class AWorkPackIsTopologicalTests
{
    private const string Feature = "plan";

    private static readonly StrictYamlReader Reader = new();

    public static TheoryData<string> VectorNames => [.. PackVectors.All().Select(vector => vector.Name)];

    private static PackOutcome Build(IReadOnlyDictionary<string, string> files, string scope = "") =>
        WorkPack.Build(new ListedFolder(files), Reader, Feature, scope.Length == 0 ? Feature : $"{Feature}/{scope}");

    private static Pack Packed(IReadOnlyDictionary<string, string> files, string scope = "")
    {
        var outcome = Build(files, scope);

        return outcome.Should().BeOfType<PackOutcome.Packed>(outcome is PackOutcome.Refused refused ? refused.Sentence : string.Empty).Subject.Pack;
    }

    private static string Refused(IReadOnlyDictionary<string, string> files, string scope = "") =>
        Build(files, scope).Should().BeOfType<PackOutcome.Refused>().Subject.Sentence;

    private static Dictionary<string, string> Plan() => new(PackVectors.All().Single(vector => vector.Name.StartsWith("a story scope holds", StringComparison.Ordinal)).Files);

    [Fact]
    public void P5_APackOverTheLimit_IsRefusedWithItsSizeAndTheThreeLargestSections_AndAPackUnderItIsNeverCut()
    {
        var vector = PackVectors.All().Single(one => one.Refused == "three largest");
        var sentence = Refused(vector.Files, vector.Scope);

        sentence.Should().Contain("262144").And.Contain("three largest");
        var largest = vector.Files.Where(file => file.Key.EndsWith("task.yaml", StringComparison.Ordinal)).OrderByDescending(file => file.Value.Length).Take(3).ToList();
        largest.Should().OnlyContain(file => sentence.Contains($"{Feature}/{file.Key}", StringComparison.Ordinal));
        sentence.Should().Contain($"{largest[0].Value.Length} bytes");

        var under = vector.Files.ToDictionary(file => file.Key, file => file.Value);
        under.Remove(under.Keys.Single(key => key.Contains("t5-e", StringComparison.Ordinal)));
        var pack = Packed(under, vector.Scope);
        pack.Bytes.Should().BeLessThan(WorkPack.PackBytes);
        pack.Text.Should().Contain(under.Single(file => file.Key.Contains("t4-d", StringComparison.Ordinal)).Value, "a pack under the limit holds every file whole");
    }

    [Theory]
    [InlineData("plain text\n", "```")]
    [InlineData("a ``` run\n", "````")]
    [InlineData("a ````` run of five\nand END OF PLAN abc\n```\n", "``````")]
    public void D3_EachFile_IsInAFenceOneLongerThanTheLongestBacktickRunInIt_SoItCannotEndItsOwnSection(string spec, string fence)
    {
        var files = Plan();
        files["epoch-1/e2-more/SPEC.md"] = spec;

        var text = Packed(files, "epoch-1/e2-more").Text;

        text.Should().Contain($"## {Feature}/epoch-1/e2-more/SPEC.md\n\n{fence}\n{spec}{(spec.EndsWith('\n') ? string.Empty : "\n")}{fence}\n");
    }

    [Theory]
    [InlineData("epoch-1/e2-more/stories/s1-more/tasks/t1-m/task.yaml", true)]
    [InlineData("epoch-1/e2-more/stories/s1-more/story.yaml", true)]
    [InlineData("feature.yaml", true)]
    [InlineData("PLAN.md", true)]
    [InlineData("epoch-1/epoch.yaml", true)]
    [InlineData("epoch-1/e2-more/epic.yaml", true)]
    [InlineData("epoch-1/e2-more/SPEC.md", true)]
    [InlineData("epoch-1/e1-core/stories/s1-first/story.yaml", true)]
    [InlineData("epoch-1/e1-core/epic.yaml", false)]
    [InlineData("epoch-1/e2-more/stories/s2-other/tasks/t1-o/task.yaml", false)]
    [InlineData("epoch-1/e2-more/stories/s2-other/story.yaml", false)]
    [InlineData("epoch-1/e1-core/SPEC.md", false)]
    [InlineData("architecture/design.md", false)]
    public void D4_TheApprovalId_ChangesWithWhatTheReviewersRead_AndOnlyWithThat(string changed, bool breaks)
    {
        var files = Plan();
        files["architecture/design.md"] = "# Design\n";
        var scope = "epoch-1/e2-more/stories/s1-more";
        var before = Packed(files, scope).ApprovalId;
        files[changed] = changed.EndsWith(".yaml", StringComparison.Ordinal)
            ? files[changed] + "# a comment\n"
            : files.GetValueOrDefault(changed, string.Empty) + "one more line\n";
        if (changed == "epoch-1/e1-core/stories/s1-first/story.yaml")
        {
            files[changed] = files[changed].Replace("Story s1-first", "Story s1-first, renamed", StringComparison.Ordinal);
        }

        var after = Packed(files, scope).ApprovalId;

        (after != before).Should().Be(breaks, changed);
    }

    [Fact]
    public void ThePlanAndSpecNames_AreChecked_AsAPathOfTheFolder()
    {
        var files = Plan();
        files["feature.yaml"] = files["feature.yaml"].Replace("plan: PLAN.md", "plan: ../outside.md", StringComparison.Ordinal);
        Refused(files, "epoch-1/e2-more").Should().Contain("plan").And.Contain("..");

        files = Plan();
        files["epoch-1/e2-more/epic.yaml"] = files["epoch-1/e2-more/epic.yaml"].Replace("SPEC.md", "missing.md", StringComparison.Ordinal);
        Refused(files, "epoch-1/e2-more").Should().Contain("spec").And.Contain("missing.md").And.Contain("not a file of the commit");

        files = Plan();
        files["PLAN.md"] = new string('x', WorkPack.FileBytes + 1);
        Refused(files, "epoch-1/e2-more").Should().Contain("PLAN.md").And.Contain("65537");

        files = Plan();
        files["feature.yaml"] = files["feature.yaml"].Replace("plan: PLAN.md", "plan: .env", StringComparison.Ordinal);
        files[".env"] = "SECRET=1\n";
        Refused(files, "epoch-1/e2-more").Should().Contain(".env");
    }

    /// <summary>
    /// The golden vectors of the pack FORMAT (the re-review of 2026-11-26, F1): for each vector the sha256 of the pack text and the approval id, pinned to <see cref="WorkPack.FormatVersion"/>. A change of what the text or the approval lines hold, without raising the constant and pinning the new
    /// numbers under it, fails here; raising the constant without pinning fails too.
    /// </summary>
    private static readonly Dictionary<int, Dictionary<string, (string Text, string Approval)>> Golden = new()
    {
        [2] = new()
        {
            ["ties go by the number in the id, not by the letters"] = ("a19d0baba78094abd23dea73e711dc503051934dfe1897c6014a004c3d448953", "0da97cf0010c96e2edb895ae8473c75477a9ea98855c85b8c4d6b5de45041c39"),
            ["a story comes after the story it depends on, whatever its number"] = ("99a8909948f8089e4a818fea585c119a3caf9810d5f72e01a481007a9ebf4dff", "d86d3380a6e13b1db753a0e1abf8e107586253886fa88ded11a213a04b2661f6"),
            ["in a story a task comes after the task it depends on"] = ("4ee06ccac2b8ee426615b6d4d4f55bf2d2269f00d0b0ae2be1a074d7908edd44", "37155927937e93237301eb9597293e0513a52833aca53292c77729e71b99d413"),
            ["a story that depends on a story of another epic comes after it, though its epic comes first"] = ("c955b5be77b9b80598f7e42a03f2a7890cda73d5b2b6632e812d5765829726d8", "8c442ea7d26329debc0c4f960ac4cdf1b32747a9d29e70c16f03745af3db9cce"),
            ["a story scope holds feature.yaml, the plan file, the ancestors and the spec of its epic, then its own tasks, and one line for each outside dependency"] = ("91eed240c07816691f3ccd8d1be68718d48b1dbfe24936a76d7fed737b70886d", "0e720400027b04d91c32b33389b6d530132cd9ab7e3fdd365b2069d47db58fa6"),
            ["an epic scope holds the epoch above it and its own stories; a node of a sibling story is not in the pack"] = ("6d09b59e514e0ee54191f85552cb496c520d831af729949663b791d9a5f32d97", "cda97d627b2aa9042bf3fd1138ee3f1e6e8be4d5d3858d13831b95bcba63fef9"),
        },
    };
}
