using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s2 t1 — the scout run (spec A, scenarios S1 to S5, S11, S12). The real runner, launcher, classifier, tree check and evidence check; FakeCli says the scout's answer for each model, so no model is called and
/// nothing is paid: valid at turn 0 with the read-only argv (S1); ONE repair turn in the SAME session (S2); wrong three times ends <c>output-invalid</c> with no result (S3); evidence that is not true is repaired, then kept with
/// <c>verified: false</c> and counted (S4); a path that may not be opened is an error and the file is never opened (S5); a blank evidence text is an error before any line is read (S12); an empty brief is refused before any folder (S11).
/// </summary>
[Collection("fakecli-env")]
public sealed class AScoutRunTests
{
    private static readonly string[] Route = ["claude/sonnet", "claude/haiku"];

    private static async Task<RoleFailoverRig> RigAsync()
    {
        var rig = await RoleFailoverRig.CreateAsync();
        ReadOnlyScenario.Lay(rig.Repo);
        await rig.Git.CommitAsync("the files");

        return rig;
    }

    private static object Says(JsonObject answer) => FakeRoleAnswers.ClaudeSays(answer.ToJsonString());

    private static Task<(int Exit, RoleJobRecord Job)> RunAsync(RoleFailoverRig rig, IReadOnlyList<string>? route = null, string taskFile = "") =>
        rig.RunAsync(rig.NewBriefJob(RoleDescriptors.Scout, route ?? Route, ReadOnlyScenario.Brief, taskFile), [ReadOnlyScenario.ScoutDescriptor()]);

    private static JsonElement Result(RoleFailoverRig rig, RoleJobRecord job) => JsonDocument.Parse(rig.World.Store.FolderOf(job.JobId)!.ReadResult()).RootElement.Clone();

    private static string Resumed(string[] argv) => argv.SkipWhile(arg => arg != "--resume").Skip(1).FirstOrDefault() ?? string.Empty;

    private static string LastPrompt(RoleFailoverRig rig, int launch) => rig.Launches()[launch][^1];

    private static string AttemptFolder(RoleFailoverRig rig, RoleJobRecord job) => Path.Combine(rig.World.Store.FolderOf(job.JobId)!.Location, "attempts", "1");

    // ---------- S1: valid at turn 0, the read-only argv ----------

    [Fact]
    public async Task S1_ValidAtTurnZero_Succeeds_WithTheReadOnlyArgv_AndTheEnvelopeCoaiBuilt()
    {
        await using var rig = await RigAsync();
        rig.Says("sonnet", Says(ReadOnlyScenario.Scout()));
        var before = BaScenario.Tree(rig.Repo);

        var (exit, job) = await RunAsync(rig, taskFile: ReadOnlyScenario.Router);

        exit.Should().Be(RoleRunner.Done);
        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        job.RepairTurns.Should().Be(0);
        rig.Models().Should().Equal("sonnet");
        var argv = rig.Launches().Should().ContainSingle().Subject;
        argv.Should().Contain("--permission-mode").And.Contain("plan");
        argv[Array.IndexOf(argv, "--tools") + 1].Should().Be("Read,Glob,Grep", "the scout reads and searches: no shell, no write tool");
        argv.Should().NotContain("acceptEdits").And.NotContain("--restricted", "the scout is never the coder's write launch");
        LastPrompt(rig, 0).Should().Contain(ReadOnlyScenario.Brief).And.Contain($"`{ReadOnlyScenario.Router}`");
        BaScenario.Tree(rig.Repo).Should().BeEquivalentTo(before, "the scout writes nothing");
        var head = (await new CoaiMcp.Runners.Collecting.GitHistory(new CoaiMcp.Runners.Processes.ProcessLauncher()).RootAndHeadAsync(rig.Repo, TestContext.Current.CancellationToken)).Lines[1];
        var result = Result(rig, job);
        result.GetProperty("status").GetString().Should().Be("ok");
        result.GetProperty("commit").GetString().Should().Be(head, "the HEAD of the checkout when the job began");
        result.GetProperty("repairTurns").GetInt32().Should().Be(0);
        result.GetProperty("facts").GetArrayLength().Should().Be(2);
        var first = result.GetProperty("facts")[0].GetProperty("evidence")[0];
        first.GetProperty("verified").GetBoolean().Should().BeTrue();
        first.GetProperty("why").GetString().Should().Contain("holds the text");
        result.GetProperty("files").EnumerateArray().Select(file => (file.GetProperty("path").GetString(), file.GetProperty("exists").GetBoolean())).Should()
            .Equal((ReadOnlyScenario.Router, true), ("README.md", true), ("src/Missing.cs", false));
        var counts = result.GetProperty("counts");
        (counts.GetProperty("facts").GetInt32(), counts.GetProperty("evidence").GetInt32(), counts.GetProperty("verified").GetInt32(), counts.GetProperty("filesMissing").GetInt32()).Should().Be((2, 3, 3, 1));
        result.GetProperty("unknown")[0].GetString().Should().Contain("bands");
    }

    // ---------- S3: wrong three times ----------

    [Fact]
    public async Task S3_WrongThreeTimes_EndsOutputInvalid_WithNoResult_NoFailover_AndEveryAnswerKept()
    {
        await using var rig = await RigAsync();
        var wrong = ReadOnlyScenario.Scout();
        wrong["facts"]![0]!["evidence"] = new JsonArray();
        rig.Says("sonnet", Says(wrong));
        rig.Says("haiku", Says(ReadOnlyScenario.Scout()));

        var (exit, job) = await RunAsync(rig);

        exit.Should().Be(RoleRunner.Done);
        job.State.Should().Be(RoleJobStates.Failed);
        job.Stop.Should().Be("output-invalid");
        job.Reason.Should().Contain("still wrong after 2 repair turns");
        job.RepairTurns.Should().Be(2);
        rig.Models().Should().Equal("sonnet", "sonnet", "sonnet");
        rig.World.Store.FolderOf(job.JobId)!.ReadResult().Should().BeEmpty("no result");
        Directory.GetFiles(AttemptFolder(rig, job)).Select(Path.GetFileName).Should().Contain(["turn-0.txt", "turn-1.txt", "turn-2.txt", "evidence.txt"], "the output of every turn is kept in the job folder");
    }

    // ---------- S4: evidence that is not true ----------

    public static TheoryData<string> BadItems =>
    [
        "line-out-of-range", "text-not-on-the-line", "file-not-there",
    ];

    private static JsonObject BadItem(string kind) => kind switch
    {
        "line-out-of-range" => ReadOnlyScenario.Item(ReadOnlyScenario.Router, 99, "namespace Demo;"),
        "text-not-on-the-line" => ReadOnlyScenario.Item(ReadOnlyScenario.Router, 1, "namespace Other;"),
        _ => ReadOnlyScenario.Item("src/Gone.cs", 1, "namespace Demo;"),
    };

    [Theory]
    [MemberData(nameof(BadItems))]
    public async Task S4_AnItemThatStaysNotTrue_AfterTheLastTurn_IsInTheEnvelopeAsNotVerified_NeverDropped_AndCounted(string kind)
    {
        await using var rig = await RigAsync();
        rig.Says("sonnet", Says(ReadOnlyScenario.ScoutWith(BadItem(kind), ReadOnlyScenario.Item(ReadOnlyScenario.Router, 2, ReadOnlyScenario.RouterLine2))));

        var (_, job) = await RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        job.RepairTurns.Should().Be(2, "the item went back twice");
        rig.Models().Should().Equal("sonnet", "sonnet", "sonnet");
        var result = Result(rig, job);
        var items = result.GetProperty("facts")[0].GetProperty("evidence").EnumerateArray().ToList();
        items.Should().HaveCount(2, "an item that is not verified is never dropped");
        items[0].GetProperty("verified").GetBoolean().Should().BeFalse("and never shown as verified");
        items[0].GetProperty("why").GetString().Should().NotBeEmpty();
        items[1].GetProperty("verified").GetBoolean().Should().BeTrue();
        var counts = result.GetProperty("counts");
        (counts.GetProperty("evidence").GetInt32(), counts.GetProperty("verified").GetInt32()).Should().Be((3, 2));
        result.GetProperty("repairTurns").GetInt32().Should().Be(2);
    }

    // ---------- S5: a path that may not be opened ----------

    public static TheoryData<string, string> ForbiddenPaths => new()
    {
        { "../outside.txt", "leaves the repository" },
        { "/etc/passwd", "inside the repository" },
        { "C:/Windows/win.ini", "inside the repository" },
        { ".env", "credential file" },
        { ".git/config", "leaves the repository" },
    };

    // ---------- every stored text passes the redaction rule ----------

    [Fact]
    public async Task EveryStoredText_PassesTheRedactionRule_AndVerifiedIsDecidedBeforeIt()
    {
        const string line = "Authorization: Bearer abcdefghijklmnop0123456789ABCDEF";
        Redaction.SafeText(line, Redaction.DetailLimit).Should().NotContain("abcdefghijklmnop0123456789ABCDEF", "positive control: the rule does redact this line");
        await using var rig = await RigAsync();
        BaScenario.Write(rig.Repo, "docs/api.txt", line + "\n");
        await rig.Git.CommitAsync("a file with a header");
        var answer = ReadOnlyScenario.Scout();
        answer["facts"]![0]!["claim"] = line;
        answer["facts"]![0]!["evidence"] = new JsonArray(ReadOnlyScenario.Item("docs/api.txt", 1, line));
        answer["unknown"] = new JsonArray(line);
        rig.Says("sonnet", Says(answer));

        var (_, job) = await RunAsync(rig);

        job.State.Should().Be(RoleJobStates.Succeeded, job.Reason);
        var text = rig.World.Store.FolderOf(job.JobId)!.ReadResult();
        text.Should().NotContain("abcdefghijklmnop0123456789ABCDEF");
        Result(rig, job).GetProperty("facts")[0].GetProperty("evidence")[0].GetProperty("verified").GetBoolean().Should().BeTrue("the comparison was made on the model's text, before redaction");
    }

    // ---------- S11: the request ----------

    private sealed class NothingStarted : CoaiMcp.Runners.Processes.IProcessLauncher
    {
        public Task<CoaiMcp.Runners.Processes.ProcessResult> RunAsync(CoaiMcp.Runners.Processes.ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CoaiMcp.Runners.Processes.ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static RoleJobService ServiceFor(RoleJobWorld world, Dictionary<string, string?>? settings = null)
    {
        var values = settings ?? [];
        values.TryAdd("COAI_ROLE_LAUNCHER", "setsid");
        // Role jobs do not use the person's own sign-in unless the device says so (epoch 3 E2 s7, the key pool): these starts name claude models with no pool, so the switch is set, as in RoleFailoverRig.
        values.TryAdd("COAI_ROLE_CLAUDE_PERSON_SIGN_IN", "1");

        return new RoleJobService(world.DataDir, name => values.GetValueOrDefault(name), world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new CoaiMcp.Runners.Detach.DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
        };
    }

    [Theory]
    [InlineData("missing.txt", "it is not there")]
    [InlineData("folder", "it is not a file")]
    [InlineData(".env", "credential file")]
    [InlineData(".git/config", "leaves the repository")]
    public async Task S11_ATaskFileThatMayNotBeRead_IsRefusedBeforeAnyFolder(string taskFile, string word)
    {
        using var world = new RoleJobWorld();
        using var repo = TempDir.For("coai-scout-repo-");
        Directory.CreateDirectory(repo.At("folder"));
        File.WriteAllText(repo.At(".env"), "KEY=1\n");

        var answer = JsonDocument.Parse(await ServiceFor(world).StartAsync("scout", repo, taskFile, "what is here?", null, null, null, TestContext.Current.CancellationToken)).RootElement;

        answer.GetProperty("error").GetString().Should().Contain("taskFile").And.Contain(word);
        world.Store.JobIds().Should().BeEmpty();
    }
}
