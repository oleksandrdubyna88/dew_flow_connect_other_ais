using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1161 — a story is the last level of a plan, and a plan written before that keeps reading: a story whose <c>story.yaml</c> has none of the work keys and whose folder holds old
/// <c>tasks/tN-x/task.yaml</c> files is valid, and is read as ONE unit folded from those files (the rules of <c>shared/work-method.md</c>, "Old task folders"), with a note. Every repository
/// that ran coai before the change has such folders, so a fold that failed or lost a field would stop their runs or send a coder a story with no definition of done.
/// </summary>
public sealed class AnOldStoryIsFoldedFromItsTasksTests
{
    private const string OldStory = "id: s1-first\ntitle: First\ndependsOn: []\n";

    private static Dictionary<string, string> OldPlan(params (string Id, string Text)[] tasks)
    {
        var files = WorkPlan.Base();
        files[WorkPlan.StoryFile] = OldStory;
        foreach (var (id, text) in tasks)
        {
            files[WorkPlan.LegacyTaskPath(WorkPlan.Story, id)] = text;
        }

        return files;
    }

    private static (WorkReport Report, WorkStory Story) Read(Dictionary<string, string> files)
    {
        var read = new WorkPlanValidator(new StrictYamlReader()).Read(new InMemoryWorkFolder(files), WorkPlan.Defaults);

        return (read.Report, read.Feature!.AllStories.Single());
    }

    [Fact]
    public void AnOldStory_IsValid_AndIsFoldedFromItsTasks_IntoOneUnitWithEveryFieldAndANote()
    {
        var (report, story) = Read(OldPlan(
            ("t1-one", WorkPlan.LegacyTask("t1-one", kind: "test", complexity: 3, files: "\n  - src/a.cs\n  - src/shared.cs", extra: "status: done\n")),
            ("t2-two", WorkPlan.LegacyTask("t2-two", kind: "docs", complexity: 7, files: "\n  - src/shared.cs\n  - docs/b.md", extra: "security: true\n"))));

        report.Valid.Should().BeTrue(string.Join("; ", report.Errors.Select(error => $"{error.Code} {error.Path}: {error.Message}")));
        story.Loaded.Should().BeTrue();
        story.Kind.Should().Be("code", "two kinds fold to code");
        story.Complexity.Should().Be(7, "the highest complexity");
        story.Parallel.Should().BeFalse();
        story.Files.Should().Equal("src/a.cs", "src/shared.cs", "docs/b.md");
        story.Dod.Should().Equal(new WorkDod("d1", "t1-one: it works"), new WorkDod("d2", "t2-two: it works"));
        story.Security.Should().Be(SecurityFlag.True, "one task says security: true");
        story.Status.Should().Be("in-progress", "one task is done, one declares nothing");
        story.LegacyTaskPaths.Should().Equal(WorkPlan.LegacyTaskPath(WorkPlan.Story, "t1-one"), WorkPlan.LegacyTaskPath(WorkPlan.Story, "t2-two"));
        report.Notes.Should().Contain(note => note.Contains("old task folders", StringComparison.Ordinal));
        report.Important.Should().ContainSingle(item => item.Node == story.Node, "a folded security story runs on the important models");
    }

    [Theory]
    [InlineData("security: false\n", "security: false\n", SecurityFlag.False)]
    [InlineData("security: false\n", "", SecurityFlag.Absent)]
    [InlineData("", "", SecurityFlag.Absent)]
    public void TheSecurityFlag_IsFalseOnlyWhenEveryTaskSaysFalse_SoAFoldNeverContradictsItself(string first, string second, SecurityFlag folded)
    {
        var (report, story) = Read(OldPlan(("t1-one", WorkPlan.LegacyTask("t1-one", extra: first)), ("t2-two", WorkPlan.LegacyTask("t2-two", files: "\n  - src/y.txt", extra: second))));

        report.Valid.Should().BeTrue(string.Join("; ", report.Errors.Select(error => error.Code)));
        story.Security.Should().Be(folded);
    }

    [Fact]
    public void AKindSecurityTask_MakesTheStoryASecurityStory_EvenBesideASecurityFalseTask()
    {
        var (report, story) = Read(OldPlan(("t1-one", WorkPlan.LegacyTask("t1-one", extra: "security: false\n")), ("t2-two", WorkPlan.LegacyTask("t2-two", kind: "security", files: "\n  - src/y.txt"))));

        report.Valid.Should().BeTrue(string.Join("; ", report.Errors.Select(error => error.Code)));
        story.Kind.Should().Be("security");
        story.Security.Should().Be(SecurityFlag.True, "no security-contradiction from a fold");
    }
}
