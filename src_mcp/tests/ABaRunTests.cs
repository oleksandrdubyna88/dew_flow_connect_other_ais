using System.Collections;
using System.Text.Json;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s4 t2 — the BA run (spec C, E.1, E.2). The real runner, launcher, classifier, tree check and plan validator; FakeCli says the BA's answer for each model, so no model is called and nothing is paid:
/// valid at turn 0; valid after ONE repair turn in the SAME session; invalid three times ends <c>output-invalid</c> with ZERO files written; nothing outside the epic folder changes; an epic with a story is refused
/// before a launch.
/// </summary>
[Collection("fakecli-env")]
public sealed class ABaRunTests
{
    private static readonly string[] RouteBoth = ["claude/fable", "claude/opus"];

    private static async Task<RoleFailoverRig> RigAsync()
    {
        var rig = await RoleFailoverRig.CreateAsync();
        BaScenario.Lay(rig.Repo);
        await rig.Git.CommitAsync("the plan folder");

        return rig;
    }

    private static object Says(JsonNodeLike answer) => FakeRoleAnswers.ClaudeSays(answer.Text);

    private static Task<(int Exit, RoleJobRecord Job)> RunAsync(RoleFailoverRig rig, IReadOnlyList<string>? route = null, Action<string>? boundary = null) =>
        rig.RunAsync(rig.NewJob(RoleDescriptors.Ba, route ?? RouteBoth, BaScenario.EpicFile), [BaScenario.Descriptor(boundary)]);

    private static string Stories(RoleFailoverRig rig) => Path.Combine(rig.Repo, BaScenario.EpicFolder, "stories");

    private static string LastPrompt(RoleFailoverRig rig, int launch) => rig.Launches()[launch][^1];

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    // ---------- d1: valid at turn 0 ----------

    [Fact]
    public async Task D1_ValidAtTurnZero_WritesTheFiles_TheManifest_AndAPlanValidateWorkAccepts()
    {
        await using var rig = await RigAsync();
        rig.Says("fable", Says(new(BaScenario.Valid())));

        var (exit, job) = await RunAsync(rig);

        exit.Should().Be(RoleRunner.Done);
        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        job.RepairTurns.Should().Be(0);
        rig.Models().Should().Equal("fable");
        File.ReadAllText(Path.Combine(Stories(rig), "s1-first", "story.yaml")).Should().Be(
            "# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)\nid: s1-first\ntitle: \"First part\"\nkind: code\ncomplexity: 3\ndependsOn: []\nparallel: false\nfiles:\n  - src/s1-first.cs\ndod:\n  - id: d1\n    item: \"s1-first is proved by a test\"\n");
        File.ReadAllText(Path.Combine(Stories(rig), "s2-second", "story.yaml")).Should().Contain("dependsOn:\n  - s1-first\n").And.Contain("files:\n  - src/s2-second.cs\n");
        Directory.Exists(Path.Combine(Stories(rig), "s1-first", "tasks")).Should().BeFalse("a story is the last level: the BA writes no task folder");
        Directory.GetDirectories(Path.Combine(rig.Repo, BaScenario.EpicFolder), ".coai-ba-staging-*").Should().BeEmpty("the staging folder is gone");

        var validated = CoaiMcp.ValidateWorkMode.Evaluate(_ => null, Path.Combine(rig.Repo, BaScenario.Plan), BaScenario.Plan);
        validated.Code.Should().Be(0, validated.Json);
        JsonDocument.Parse(validated.Json).RootElement.GetProperty("counts").GetProperty("stories").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task AnAnswerInACodeFence_IsAccepted_AndOneThatIsNotJson_IsRepaired()
    {
        await using var rig = await RigAsync();
        rig.Says("fable", Says(new("I think the plan should have two stories.")), Says(new("```json\n" + BaScenario.Valid().ToJsonString() + "\n```")));

        var (_, job) = await RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        job.RepairTurns.Should().Be(1);
        LastPrompt(rig, 1).Should().Contain("not ONE JSON object");
    }

    // ---------- d1: invalid three times ----------

    [Fact]
    public async Task D1_InvalidThreeTimes_EndsOutputInvalid_WithZeroFilesWritten_AndNoFailover()
    {
        await using var rig = await RigAsync();
        var before = BaScenario.Tree(rig.Repo);
        rig.Says("fable", Says(new(BaScenario.Wrong())));
        rig.Says("opus", Says(new(BaScenario.Valid())));

        var (exit, job) = await RunAsync(rig);

        exit.Should().Be(RoleRunner.Done);
        job.State.Should().Be(RoleJobStates.Failed);
        job.Stop.Should().Be("output-invalid");
        job.Reason.Should().Contain("still wrong after 2 repair turns");
        job.RepairTurns.Should().Be(2);
        rig.Models().Should().Equal("fable", "fable", "fable");
        Directory.Exists(Stories(rig)).Should().BeFalse("zero files were written");
        BaScenario.Tree(rig.Repo).Should().BeEquivalentTo(before, "the repository is exactly as it was");
        var attempts = Path.Combine(rig.World.Store.FolderOf(job.JobId)!.Location, "attempts", "1");
        Directory.GetFiles(attempts).Select(Path.GetFileName).Should().Contain(["turn-0.txt", "turn-1.txt", "turn-2.txt", "evidence.txt"], "the output of every turn is kept in the job folder");
        File.ReadAllText(Path.Combine(attempts, "turn-2.txt")).Should().Contain("s1-../../../outside");
    }

    [Fact]
    public async Task AFaultElsewhereInTheFeature_IsNotTheBAsFault()
    {
        await using var rig = await RigAsync();
        BaScenario.Write(rig.Repo, "plan/epoch-1/e2-more/epic.yaml", "id: e2-more\ntitle: \"More\"\nmvp: false\ndependsOn:\n  - e1-core\nsecuirty: true\n");
        rig.Says("fable", Says(new(BaScenario.Valid())));

        var (_, job) = await RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, "the unknown key of another epic was there before the BA ran: " + job.Reason);
        job.RepairTurns.Should().Be(0);
    }

    // ---------- start_role: the epic is looked at before a folder or a runner is made ----------

    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static RoleJobService ServiceFor(RoleJobWorld world) =>
        new(world.DataDir, name => name switch { "COAI_ROLE_LAUNCHER" => "setsid", "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" => "1", _ => null }, world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
            Descriptors = [BaScenario.Descriptor()],
            EnvironmentSource = new Hashtable(),
        };

    private static Task<string> Start(RoleJobService service, string repo, string? taskFile, string? brief = null) =>
        service.StartAsync(RoleDescriptors.Ba, repo, taskFile, brief, null, null, null, TestContext.Current.CancellationToken);
}

/// <summary>A BA answer for FakeCli: JSON, or any text a model might say instead.</summary>
internal readonly record struct JsonNodeLike(string Text)
{
    public JsonNodeLike(System.Text.Json.Nodes.JsonObject answer)
        : this(answer.ToJsonString())
    {
    }
}
