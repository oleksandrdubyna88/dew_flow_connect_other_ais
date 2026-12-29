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
}
