using System.Text;
using System.Text.Json;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s6 t1 (SPEC D and the loop's order): after turn 0 and after every fix turn the branch holds the turn's commit and, when the formatter changed something, ONE <c>style: format (coai)</c> commit after it; the restore step runs before the format step; the build, the typecheck and the
/// test run on the LAST commit, and the envelope's <c>headSha</c> and <c>filesChanged</c> are of that head. F6: the generation is compared before the format commit as before any commit. A model switch puts the worktree back to the last commit coai made, the format commit included. The envelope's
/// <c>format</c> is told for EACH round, and the heartbeat says <c>format</c> while the formatter runs. The real coder rig, real git, real units; the formatter is a <c>sed</c> that turns <c>BAD</c> into <c>GOOD</c>.
/// </summary>
[Collection("fakecli-env")]
public sealed class ATurnHasItsFormatCommitTests
{
    private const string Ignore = "node_modules/\n";

    private const string Sed = "sed -i 's/BAD/GOOD/g' \"$@\"";

    private static string Toolchain(string format = Sed, string restore = "") =>
        new StringBuilder("version: 1\nprojects:\n  - path: \".\"\n    adapter: node\n")
            .Append($"    format:\n      - \"/bin/sh\"\n      - \"-c\"\n      - {ToolchainFixture.Quote(format)}\n      - \"fmt\"\n      - \"{{file}}\"\n")
            .Append(restore.Length > 0 ? $"    restore:\n      - \"/bin/sh\"\n      - \"-c\"\n      - {ToolchainFixture.Quote(restore)}\n" : string.Empty)
            .Append("    build:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"echo built\"\n")
            .Append("    test:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"if grep -rq 'state: red' src 2>/dev/null; then echo FAILED the state is red; exit 1; fi; echo tested\"\n").ToString();

    private static Dictionary<string, string> Extra() => new() { [".gitignore"] = Ignore };

    private static CoderRig.Launch Writes(params (string Path, string Text)[] files) =>
        new(files.ToDictionary(file => file.Path, file => file.Text), CoderRig.Report());

    private static string Branch(RoleJobRecord job) => $"refs/heads/coder/{job.JobId}";

    private static JsonElement[] Rounds(JsonElement envelope) => [.. envelope.GetProperty("rounds").EnumerateArray()];

    // ---------- d1: the order, and the head ----------

    [Fact]
    public async Task D1_AfterTurnZeroAndAfterAFixTurn_TheBranchHoldsTheTurnsCommitAndItsFormatCommit_TheChecksRunOnTheLastOne_AndTheEnvelopeIsOfThatHead()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(), extra: Extra());
        rig.Says("sonnet", Writes(("a.js", "const x = BAD;\n"), (CoderRig.StateFile, CoderRig.Red + "\n")), Writes(("b.js", "const y = BAD;\n"), (CoderRig.StateFile, CoderRig.Green + "\n")));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var turn = $"coder {job.JobId}: {CoderRig.TaskId}";
        (await rig.GitAsync(rig.Repo, "log", "--format=%s", "--reverse", $"{rig.Base}..{Branch(job)}")).Split('\n').Should().Equal(turn, "style: format (coai)", $"{turn} fix 1", "style: format (coai)");
        var head = await rig.GitAsync(rig.Repo, "rev-parse", Branch(job));
        var envelope = rig.Envelope(job);
        envelope.GetProperty("headSha").GetString().Should().Be(head, "the envelope's head is the format commit of the last turn");
        var changed = (await rig.GitAsync(rig.Repo, "diff", "--name-status", rig.Base, head)).Split('\n').Select(line => line.Replace('\t', ' ')).Order().ToArray();
        envelope.GetProperty("filesChanged").EnumerateArray().Select(entry => $"{entry.GetProperty("status").GetString()} {entry.GetProperty("path").GetString()}").Order().Should().Equal(changed, "filesChanged is read from the base to that head");
        changed.Should().Contain("A a.js").And.Contain("A b.js");
        (await rig.GitAsync(rig.Repo, "show", $"{head}:b.js")).Should().Be("const y = GOOD;", "the formatted file is in the head the checks ran on");
        var rounds = Rounds(envelope);
        rounds.Should().HaveCount(2);
        rounds.Select(round => round.GetProperty("headSha").GetString()).Should().Equal([await rig.GitAsync(rig.Repo, "rev-parse", $"{head}~2"), head], "each round ran on the format commit of its turn");
    }

    [Fact]
    public async Task D1_TheRestoreStepRunsBeforeTheFormatStep_AndOnceInEachOfTheTwoPhasesOfARound_TheBuildAndTheTestFollow()
    {
        var restore = "mkdir -p node_modules && echo restored > node_modules/runner.js";
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(restore: restore), extra: Extra());
        rig.Says("sonnet", Writes(("a.js", "const x = BAD;\n"), (CoderRig.StateFile, CoderRig.Green + "\n")));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var steps = rig.Envelope(job).GetProperty("checks").EnumerateArray().Select(step => step.GetProperty("step").GetString()).ToArray();
        steps.Should().Equal("restore", "format", "restore", "build", "test");
        steps.TakeWhile(step => step != "format").Should().Equal("restore");
    }

    // ---------- d2: F6 and the model switch ----------

    [Fact]
    public async Task D2_F6_AStaleRunner_WritesNoFormatCommit_AndNoResult_AndExits75()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(), extra: Extra());
        rig.Says("sonnet", Writes(("a.js", "const x = BAD;\n"), (CoderRig.StateFile, CoderRig.Green + "\n")));
        var job = rig.NewJob();
        var commits = 0;

        var (exit, ended) = await rig.RunAsync(job, boundary: point =>
        {
            if (point == "before-commit" && ++commits == 2)
            {
                rig.World.Store.BumpGeneration(job.JobId);
            }
        });

        commits.Should().Be(2, "CONTROL: the second commit road of the job is the format commit");
        exit.Should().Be(RoleRunner.NotTheWriter);
        ended.State.Should().Be(RoleJobStates.Running, "the stale runner wrote no terminal state");
        File.Exists(rig.World.Store.FolderOf(job.JobId)!.ResultFile).Should().BeFalse();
        (await rig.GitAsync(rig.Repo, "log", "--format=%s", $"{rig.Base}..{Branch(job)}")).Should().Be($"coder {job.JobId}: {CoderRig.TaskId}", "the turn's commit was made before the generation changed; the format commit never was");
    }

    [Fact]
    public async Task D2_AModelSwitch_PutsTheWorktreeBackToTheLastCommitCoaiMade_TheFormatCommitIncluded()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(), extra: Extra());
        rig.Says("sonnet",
            Writes(("a.js", "const x = BAD;\n"), (CoderRig.StateFile, CoderRig.Red + "\n")),
            new CoderRig.Launch(new Dictionary<string, string> { ["a.js"] = "const x = BAD AGAIN;\n", ["stray.txt"] = "half\n" }, string.Empty, Exit: 1, Stderr: "the CLI fell over: boom"));
        rig.Says("opus", Writes(("b.js", "const y = BAD;\n"), (CoderRig.StateFile, CoderRig.Green + "\n")));
        var job = rig.NewJob(route: ["claude/sonnet", "claude/opus"]);

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var worktree = rig.WorktreeOf(job);
        File.ReadAllText(Path.Combine(worktree, "a.js")).Should().Be("const x = GOOD;\n", "the worktree went back to the format commit of the first model's turn 0, not to the turn's commit before it and not to what the crashed turn wrote");
        File.Exists(Path.Combine(worktree, "stray.txt")).Should().BeFalse();
        (await rig.GitAsync(rig.Repo, "log", "--format=%s", "--reverse", $"{rig.Base}..{Branch(job)}")).Split('\n').Should().Equal($"coder {job.JobId}: {CoderRig.TaskId}", "style: format (coai)", $"coder {job.JobId}: {CoderRig.TaskId} attempt 2", "style: format (coai)");
    }

    // ---------- d3: the envelope's format, per round, and the heartbeat ----------

    [Fact]
    public async Task D3_TheEnvelopeTellsTheFormatOfEachRound_StateFilesCommitAndNote()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(), extra: Extra());
        rig.Says("sonnet", Writes(("a.js", "const x = BAD;\n"), (CoderRig.StateFile, CoderRig.Red + "\n")), Writes(("notes.txt", "BAD text\n"), (CoderRig.StateFile, CoderRig.Green + "\n")));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var envelope = rig.Envelope(job);
        var rounds = Rounds(envelope);
        rounds.Should().HaveCount(2);
        rounds.Select(round => round.GetProperty("format").GetProperty("state").GetString()).Should().Equal("formatted", "unchanged");
        rounds[0].GetProperty("format").GetProperty("files").GetInt32().Should().Be(1);
        rounds[0].GetProperty("format").GetProperty("commit").GetString().Should().Be(rounds[0].GetProperty("headSha").GetString(), "the format commit is the head the round ran on");
        rounds[0].GetProperty("format").GetProperty("note").GetString().Should().NotBeEmpty();
        rounds[1].GetProperty("format").GetProperty("commit").GetString().Should().BeEmpty("no change is no commit");
        envelope.GetProperty("format").GetProperty("state").GetString().Should().Be("unchanged", "the top-level format is the last round's");
    }

    [Fact]
    public async Task D3_TheHeartbeatSaysFormat_WhileTheFormatterRuns()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(Sed + "; sleep 20"), extra: Extra());
        rig.Says("sonnet", Writes(("a.js", "const x = BAD;\n"), (CoderRig.StateFile, CoderRig.Green + "\n")));
        var job = rig.NewJob();

        var running = Task.Run(() => rig.RunAsync(job), TestContext.Current.CancellationToken);
        var seen = new HashSet<string>();
        RoleJobWorld.WaitFor(
            () =>
            {
                seen.Add(rig.World.Store.FolderOf(job.JobId)!.ReadHeartbeat()?.Phase ?? string.Empty);

                return seen.Contains("format") || running.IsCompleted;
            },
            "the heartbeat to say format");
        var (_, ended) = await running;

        seen.Should().Contain("format", "the formatter turn is named while it runs");
        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
    }
}
