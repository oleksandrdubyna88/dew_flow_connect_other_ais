using System.Text;
using static CoaiMcp.Tests.CodexScript;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s5 t4 (V13, V17, V26): the fix turns of a codex coder with FakeCli as codex — the REAL <see cref="CodexCoderVendor"/> in a table that makes it launchable (the product's own table keeps the mark off until s5 t5), the real units with FakeCli's own <c>sandbox</c>, <c>debug prompt-input</c> and <c>doctor</c>
/// answering the preflight, a sign-in COPY made from a made-up file in a stand-in home, and the model map that scripts each turn's stream, report file and rollout file.
/// </summary>
/// <remarks>
/// d1: red, then green after two fix turns, <c>exec resume</c> of turn 0's thread from the worktree with the same <c>CODEX_HOME</c> and the same flags; an invalid report gets one repair turn in the same thread. d2: the recorded no-session text is a crash; the three signs of a lost sign-in and the text that is not one. d3: the turn check over the
/// stream and the rollout of every turn, before anything is committed. d4: the prompt of the codex coder. Real <c>systemd-run --user</c> units; skipped, with the reason, where there is no user manager.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ACodexCoderFixTurnsTests
{
    private static readonly string[] Two = ["codex/terra", "codex/astra"];

    private static string[] Launched(string[] argv) => argv[..^1];

    // ---------- d1: the fix turns ----------

    [Fact]
    public async Task D1_FakeCliAsCodex_GoesRedThenGreenAfterTwoFixTurns_InTheThreadOfTurnZero_FromTheWorktree_WithTheSameHomeAndTheSameFlags()
    {
        await using var world = await CodexRigWorld.CreateAsync();
        var rig = world.Rig;
        rig.SaysRaw("gpt-6.1-terra", Turn(Writes(CoderRig.Red + " a"), Report()), Turn(Writes(CoderRig.Red + " b"), Report()), Turn(Writes(CoderRig.Green), Report()));
        var job = rig.NewJob(route: ["codex/terra"]);

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var launches = rig.Launches(job);
        launches.Should().HaveCount(3);
        launches[0].Take(2).Should().Equal(["exec", "--json"], "turn 0 is a fresh exec");
        foreach (var fix in launches.Skip(1))
        {
            fix.Take(2).Should().Equal("exec", "resume");
            fix.Should().Contain(ThreadId, "a fix turn resumes the thread of turn 0");
            Launched(fix).Where(argument => argument is not ("exec" or "resume") && argument != ThreadId).Order().Should().Equal(Launched(launches[0]).Where(argument => argument != "exec").Order(), "the same flags, none dropped and none added");
        }

        var where = Directory.EnumerateFiles(Path.Combine(rig.LaunchFolder(job), "sidecars"), "*.where").Select(File.ReadAllLines).ToList();
        where.Should().HaveCount(3);
        where.Select(lines => lines[0]).Should().OnlyContain(folder => folder == rig.WorktreeOf(job), "every turn runs from the worktree");
        where.Select(lines => lines[1]).Distinct().Should().ContainSingle("every turn has the same CODEX_HOME").Which.Should().EndWith(Path.Combine("coder", "codex", "home", ".codex"));
        rig.Envelope(job).GetProperty("fixTurns").GetInt32().Should().Be(2);
        rig.Envelope(job).GetProperty("green").GetBoolean().Should().BeTrue();
    }

    private static ProcessResult Fixture(string name, Func<string, string>? stderr = null, Func<string, string>? stdout = null)
    {
        var fixture = RoleStopFixtures.Load(name);

        return new ProcessResult(fixture.ExitCode, stdout?.Invoke(fixture.StdOut) ?? fixture.StdOut, stderr?.Invoke(fixture.StdErr) ?? fixture.StdErr, TimedOut: false);
    }

    // ---------- d3: the turn check, in the loop ----------

    public static TheoryData<string, string[]> Bad => new()
    {
        { "a web search", [OfType("web_search", ",\"query\":\"\",\"results\":[]")] },
        { "an agent call", [OfType("collab_tool_call", ",\"tool\":\"wait\",\"receiver_thread_ids\":[]")] },
        { "an item type nobody measured", [OfType("reasoning", ",\"text\":\"thinking\"")] },
        { "an MCP call of another server", [OfType("mcp_tool_call", ",\"server\":\"other\",\"tool\":\"list_mcp_resources\",\"result\":null,\"error\":null")] },
        { "a read_mcp_resource that succeeded", [OfType("mcp_tool_call", ",\"server\":\"codex\",\"tool\":\"read_mcp_resource\",\"result\":{\"content\":[{\"type\":\"text\",\"text\":\"x\"}]},\"error\":null")] },
        { "a list that is not empty", [OfType("mcp_tool_call", ",\"server\":\"codex\",\"tool\":\"list_mcp_resources\",\"result\":{\"content\":[{\"type\":\"text\",\"text\":\"{\\\"resources\\\":[{\\\"uri\\\":\\\"x\\\"}]}\"}]},\"error\":null")] },
    };

    public static TheoryData<string> Rollouts => ["none", "another thread", "an agent call", "unreadable"];

    // ---------- d4: the prompt ----------

    private static string[] LinesOf(string resource) => PromptTemplate.Embedded(resource).Split('\n');
}
