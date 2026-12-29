using System.Text.RegularExpressions;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s2 t4 — the scenarios of the read-only roles with FakeCli (spec A): a declared refusal goes to the next model with one switch line and one notice, an exhausted list ends <c>failed</c> with every attempt named, and a tree
/// that changes during an attempt ends <c>tree-changed</c> with no failover and no answer (S6, S7); with a codex row and an agy row as scout and as judge the recorded argv is the read-only one of each CLI and agy's read-only folder is
/// prepared, and no scout or judge launch can carry the coder case of <c>LaunchConfinement</c> (S10).
/// </summary>
/// <remarks>The agy row runs with a temp <c>XDG_DATA_HOME</c> and <c>HOME</c>, so its read-only folder is made there and never in the real home. In the serial <c>fakecli-env</c> collection.</remarks>
[Collection("fakecli-env")]
public sealed partial class AScoutAndJudgeScenariosTests
{
    /// <summary>What differs between the two roles: the route, the answers and the descriptor.</summary>
    public sealed record Kind(string Role, string First, string Second, string FirstModel, string SecondModel)
    {
        public override string ToString() => Role;

        internal RoleDescriptor Descriptor => Role == "scout" ? ReadOnlyScenario.ScoutDescriptor() : JudgeScenario.JudgeDescriptor();

        internal string Valid => (Role == "scout" ? ReadOnlyScenario.Scout() : JudgeScenario.Judge()).ToJsonString();

        internal IReadOnlyList<string> Route => [First, Second];
    }

    private static readonly Kind[] AllKinds =
    [
        new("scout", "claude/sonnet", "claude/haiku", "sonnet", "haiku"),
        new("judge", "claude/fable", "codex/astra", "fable", "astra"),
    ];

    public static TheoryData<Kind> Kinds => [.. AllKinds];

    private static Kind Of(string role) => AllKinds.Single(kind => kind.Role == role);

    private static async Task<RoleFailoverRig> RigAsync()
    {
        var rig = await RoleFailoverRig.CreateAsync();
        ReadOnlyScenario.Lay(rig.Repo);
        await rig.Git.CommitAsync("the files");

        return rig;
    }

    private static object Says(Kind kind, string model, string text) => kind.Role == "judge" && model == kind.SecondModel ? FakeRoleAnswers.CodexSays(text) : FakeRoleAnswers.ClaudeSays(text);

    private static Task<(int Exit, RoleJobRecord Job)> RunAsync(RoleFailoverRig rig, Kind kind, IReadOnlyList<string>? route = null) =>
        rig.RunAsync(rig.NewBriefJob(kind.Role, route ?? kind.Route, ReadOnlyScenario.Brief), [kind.Descriptor]);

    // ---------- S10: a codex row and an agy row ----------

    private static readonly string[] NeverInAReadOnlyArgv =
    [
        "workspace-write", "danger-full-access", "--dangerously-bypass-approvals-and-sandbox", "--dangerously-bypass-hook-trust", "--dangerously-skip-permissions",
        "--add-dir", "--worktree", "--trust", "--remote-agent", "--remote-control", "acceptEdits", "accept-edits", "--restricted", "--continue",
    ];

    [Theory]
    [InlineData("scout", "terra")]
    [InlineData("judge", "astra")]
    public async Task S10_OnACodexRow_TheRecordedArgvIsCodexsReadOnlyOne(string role, string model)
    {
        await using var rig = await RigAsync();
        var kind = Of(role);
        rig.Says(model == "terra" ? "gpt-6.1-terra" : "gpt-6.2-astra", FakeRoleAnswers.CodexSays(kind.Valid));

        var (_, job) = await RunAsync(rig, kind, [$"codex/{model}"]);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        var argv = rig.Launches().Should().ContainSingle().Subject;
        argv.Should().Contain("exec").And.Contain("-s").And.Contain("read-only");
        argv[Array.IndexOf(argv, "-s") + 1].Should().Be("read-only");
        argv.Should().NotContain(NeverInAReadOnlyArgv);
        argv[Array.IndexOf(argv, "-C") + 1].Should().Be(rig.Repo, "codex runs in the repository, read-only");
    }

    [Theory]
    [InlineData("scout")]
    [InlineData("judge")]
    public async Task S10_OnAnAgyRow_TheRecordedArgvIsAgysReadOnlyOne_AndTheReadOnlyFolderIsPrepared(string role)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the read-only folder of agy lies under LocalApplicationData, which HOME and XDG_DATA_HOME move on Linux only (macOS: Library/Application Support of the real home; Windows: AppData)");
        await using var rig = await RigAsync();
        using var home = TempDir.For("coai-agy-home-");
        Directory.CreateDirectory(home.At(".local", "share"));
        var kind = Of(role);
        rig.Setting("COAI_ROLE_AGY_CLI", RoleJobWorld.FakeCli);
        rig.Says("gemini-3.8-flash-low", FakeRoleAnswers.AgySays(kind.Valid));
        var savedHome = Environment.GetEnvironmentVariable("HOME");
        var savedData = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        Environment.SetEnvironmentVariable("HOME", home);
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", home.At(".local", "share"));
        try
        {
            var (_, job) = await RunAsync(rig, kind, ["agy/gemini-3.8-flash-low"]);

            job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
            var argv = rig.Launches().Should().ContainSingle().Subject;
            argv.Should().Contain("--print=").And.Contain("--mode");
            argv[Array.IndexOf(argv, "--mode") + 1].Should().Be("plan");
            argv.Should().Contain("--agent").And.Contain(AntigravityReadOnly.AgentName, "the reader agent and its hook are what make agy read-only");
            argv.Should().NotContain(NeverInAReadOnlyArgv.Where(word => word != "--add-dir"), "agy may be given the checkout through --add-dir, as every read-only consult is");
            Directory.Exists(Path.Combine(home, ".local", "share", "coai-agy")).Should().BeTrue($"the read-only folder of agy was prepared, in the temp home (the application-data folder is {Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)})");
        }
        finally
        {
            Environment.SetEnvironmentVariable("HOME", savedHome);
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", savedData);
        }
    }
}
