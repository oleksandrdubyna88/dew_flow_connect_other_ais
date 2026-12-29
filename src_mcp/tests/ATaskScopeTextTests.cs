using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s4 t1 d1 (spec F, P4) — the scope text of a task, made from its file at the base commit: the title, the dod items, the files, and the titles of its story and its epic. Golden text; a value that the redaction pass must hide
/// is not in it; the text is a scope the gate takes (<see cref="ReviewScope.IsSubstantial"/>).
/// </summary>
public sealed class ATaskScopeTextTests
{
    private const string TaskYaml = """
        id: t1-task-gate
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

    private const string StoryYaml = """
        id: s4-gate-and-resolver
        title: "Gate and resolver"
        dependsOn: []
        """;

    private const string EpicYaml = """
        id: e5-work-scheduler
        title: "Parallel work scheduler"
        half: server
        dependsOn: []
        """;

    private const string Golden = """
        # Scope: Make the gate start a round

        This change is one task of a work plan, made by a coder. It is judged against the task's own file as it was at the base commit: what the task must achieve, and the files it is meant to change.

        Task: Make the gate start a round (t1-task-gate)
        Story: Gate and resolver (s4-gate-and-resolver)
        Epic: Parallel work scheduler (e5-work-scheduler)

        ## What must be true when it is done

        - d1: red first: the tests are written first and seen red
        - d2: the round is started through the same method as the tool

        ## The files the task is meant to change

        - src/a.cs
        - tests/aTests.cs
        """;

    private const string TaskPath = "v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t1-task-gate/task.yaml";

    [Fact]
    public void P4_AValueThatTheRedactionPassMustHide_IsNotInTheText_InADodItemAMemberOfFilesOrATitle()
    {
        var secret = KeyWorld.Token("s");
        var bearer = "Bearer abcdefghijklmnopqrstuvwxyz0123456789";
        var task = $"""
            id: t1-task-gate
            title: "Use {secret} to log in"
            files:
              - "src/{secret}.cs"
            dod:
              - id: d1
                item: "the run sends the header Authorization: {bearer} and the key {secret}"
              - id: d2
                item: "a plain item"
            """;
        var story = $"id: s4-gate-and-resolver\ntitle: \"Story with {secret}\"\n";
        var epic = $"id: e5-work-scheduler\ntitle: \"Epic with {bearer}\"\n";

        var text = TaskScope.Make(task, story, epic);

        text.Should().NotContain(KeyWorld.Sentinel).And.NotContain("abcdefghijklmnopqrstuvwxyz0123456789").And.Contain("[redacted]");
        text.Should().Contain("a plain item", "what is not secret stays");
    }

    // ---------- the file at the base commit ----------

    [Fact]
    public async Task P4_TheText_IsMadeFromTheFilesAtTheBaseCommit_NotFromTheCheckoutOrALaterCommit()
    {
        await using var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-scope-");
        await Lay(repo, "v2/epoch-3/e5-work-scheduler", TaskYaml, StoryYaml, EpicYaml);
        await repo.CommitAsync("the plan");
        var baseCommit = await repo.HeadAsync();
        await Lay(repo, "v2/epoch-3/e5-work-scheduler", TaskYaml.Replace("the round is started", "THE ROUND IS CHANGED LATER"), StoryYaml, EpicYaml);
        await repo.CommitAsync("the coder changes the task file");

        var read = await TaskScope.ReadAtAsync(new GitHistory(new ProcessLauncher()), repo.Path, baseCommit, TaskPath, Ct);

        read.Refusal.Should().BeEmpty();
        read.Text.Should().Be(Golden.ReplaceLineEndings("\n"));
        read.Text.Should().NotContain("CHANGED LATER");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task Lay(TempGitRepo repo, string epicFolder, string task, string story, string epic)
    {
        var story1 = Path.Combine(repo.Path, epicFolder, "stories", "s4-gate-and-resolver");
        var taskFolder = Path.Combine(story1, "tasks", "t1-task-gate");
        Directory.CreateDirectory(taskFolder);
        await File.WriteAllTextAsync(Path.Combine(taskFolder, "task.yaml"), task, Ct);
        await File.WriteAllTextAsync(Path.Combine(story1, "story.yaml"), story, Ct);
        await File.WriteAllTextAsync(Path.Combine(repo.Path, epicFolder, "epic.yaml"), epic, Ct);
    }
}
