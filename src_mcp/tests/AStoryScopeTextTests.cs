using CoaiMcp.Core.Rounds;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s4 t1 d1 (spec F, P4) — the scope text of a story (the unit of work, issue #1161), made from the plan at the base commit: the title, the dod items, the files, and the title of its epic. Golden text; a value that the redaction pass must hide
/// is not in it; the text is a scope the gate takes (<see cref="ReviewScope.IsSubstantial"/>).
/// </summary>
public sealed class AStoryScopeTextTests
{
    private const string StoryYaml = """
        id: s4-gate-and-resolver
        title: "Make the gate start a round"
        kind: code
        complexity: 6
        dependsOn: []
        parallel: true
        files:
          - src/a.cs
          - tests/aTests.cs
        dod:
          - id: d1
            item: "red first: the tests are written first and seen red"
          - id: d2
            item: "the round is started through the same method as the tool"
        """;

    private const string EpicYaml = """
        id: e5-work-scheduler
        title: "Parallel work scheduler"
        half: server
        dependsOn: []
        """;

    private const string Golden = """
        # Scope: Make the gate start a round

        This change is one story of a work plan, made by a coder. It is judged against the story as the plan held it at the base commit: what the story must achieve, and the files it is meant to change.

        Story: Make the gate start a round (s4-gate-and-resolver)
        Epic: Parallel work scheduler (e5-work-scheduler)

        ## What must be true when it is done

        - d1: red first: the tests are written first and seen red
        - d2: the round is started through the same method as the tool

        ## The files the story is meant to change

        - src/a.cs
        - tests/aTests.cs
        """;

    private const string StoryPath = "v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/story.yaml";

    [Fact]
    public void P4_AValueThatTheRedactionPassMustHide_IsNotInTheText_InADodItemAMemberOfFilesOrATitle()
    {
        var secret = KeyWorld.Token("s");
        var bearer = "Bearer abcdefghijklmnopqrstuvwxyz0123456789";
        var story = new WorkStory("s4-gate-and-resolver", "epoch-3/e5-work-scheduler/s4-gate-and-resolver", "epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/story.yaml", true, $"Use {secret} to log in", [], "code", 3, false,
            [$"src/{secret}.cs"], [new WorkDod("d1", $"the run sends the header Authorization: {bearer} and the key {secret}"), new WorkDod("d2", "a plain item")], SecurityFlag.Absent);
        var epic = new WorkEpic("e5-work-scheduler", "epoch-3/e5-work-scheduler", "epoch-3/e5-work-scheduler/epic.yaml", true, false, [], [], $"Epic with {bearer}");

        var text = TaskScope.Make(story, epic);

        text.Should().NotContain(KeyWorld.Sentinel).And.NotContain("abcdefghijklmnopqrstuvwxyz0123456789").And.Contain("[redacted]");
        text.Should().Contain("a plain item", "what is not secret stays");
    }

    // ---------- the file at the base commit ----------

    [Fact]
    public async Task P4_TheText_IsMadeFromTheFilesAtTheBaseCommit_NotFromTheCheckoutOrALaterCommit()
    {
        await using var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-scope-");
        await Lay(repo, StoryYaml);
        await repo.CommitAsync("the plan");
        var baseCommit = await repo.HeadAsync();
        await Lay(repo, StoryYaml.Replace("the round is started", "THE ROUND IS CHANGED LATER"));
        await repo.CommitAsync("the coder changes the story file");

        var read = await TaskScope.ReadAtAsync(new GitHistory(new ProcessLauncher()), repo.Path, baseCommit, StoryPath, Ct);

        read.Refusal.Should().BeEmpty();
        read.Text.Should().Be(Golden.ReplaceLineEndings("\n"));
        read.Text.Should().NotContain("CHANGED LATER");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task Lay(TempGitRepo repo, string story)
    {
        var epicFolder = Path.Combine(repo.Path, "v2", "epoch-3", "e5-work-scheduler");
        var storyFolder = Path.Combine(epicFolder, "stories", "s4-gate-and-resolver");
        Directory.CreateDirectory(storyFolder);
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "v2", "feature.yaml"), "id: v2\ntitle: \"v2\"\nepochs:\n  - epoch-3\n", Ct);
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "v2", "epoch-3", "epoch.yaml"), "id: epoch-3\ntitle: Three\ndependsOn: []\nepics:\n  - e5-work-scheduler\n", Ct);
        await File.WriteAllTextAsync(Path.Combine(storyFolder, "story.yaml"), story, Ct);
        await File.WriteAllTextAsync(Path.Combine(epicFolder, "epic.yaml"), EpicYaml, Ct);
    }
}
