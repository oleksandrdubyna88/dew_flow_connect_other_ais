using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>review_plan(featureFolder)</c> over a REAL <c>coai-mcp</c> on real stdio with a FakeCli reviewer (epoch 3 E3 s3 t5): a valid folder launches the reviewer with the pack and its source line; an invalid one is refused with no launch, no round row, no
/// stage change and no worktree (P2); the working tree guard names an edited, a staged or an untracked plan file when HEAD is the commit, and says it did not compare when HEAD is another (P4). No model is called.
/// </summary>
[Collection("fakecli-env")]
public sealed class APlanRoundOverAFeatureFolderTests : IDisposable
{
    private const string Clean = """{"findings": []}""";

    private const string Branch = "feature";

    private const string Task = $"plan/{WorkPlan.StoryFile}";

    private readonly TempDir _data = TempDir.For("coai-folder-stdio-data-");
    private readonly TempDir _home = TempDir.For("coai-folder-stdio-home-");
    private readonly TempDir _record = TempDir.For("coai-folder-stdio-record-");
    private readonly IDisposable _steering;

    public APlanRoundOverAFeatureFolderTests()
    {
        _steering = FakeCliSteering.Write(new Dictionary<string, string>
        {
            ["FAKECLI_MODE"] = "vendor",
            ["FAKECLI_STDOUT"] = Clean,
            ["FAKECLI_OUTFILE_TEXT"] = Clean,
            ["FAKECLI_EXIT"] = "0",
            ["FAKECLI_RECORD_DIR"] = _record.Path,
        });
    }

    public void Dispose()
    {
        _steering.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    }

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private static void Lay(TempGitRepo repo, Dictionary<string, string> files)
    {
        foreach (var (path, text) in files)
        {
            var file = Path.Combine(repo.Path, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text, new UTF8Encoding(false));
        }
    }

    /// <summary>A repository on branch <c>feature</c> that holds the plan folder <c>plan</c> (a valid one by default), committed.</summary>
    private static async Task<TempGitRepo> RepoAsync(Dictionary<string, string>? plan = null)
    {
        var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-folder-stdio-repo-");
        await repo.GitAsync("config", "core.autocrlf", "false");
        Lay(repo, new() { ["app.cs"] = "v1\n" });
        await repo.CommitAsync("base");
        await repo.GitAsync("checkout", "-b", Branch);
        var files = plan ?? WorkPlan.Base();
        files["feature.yaml"] = files["feature.yaml"] + "plan: PLAN.md\n";
        files["PLAN.md"] = "# The plan\n\nWhat the feature is, in a few words.\n";
        Lay(repo, files.ToDictionary(pair => $"plan/{pair.Key}", pair => pair.Value));
        await repo.CommitAsync("the plan folder");

        return repo;
    }

    private System.Diagnostics.Process Server() => StdioServer.Start(
        _data.Path,
        logLevel: "warning",
        alsoInTheEnvironment:
        [
            ("HOME", _home.Path),
            ("COAI_CONS_MANDATORY", "0"), // the consultations of a plan have tests of their own
            ("COAI_VENDORS", JsonSerializer.Serialize(new[] { new Dictionary<string, string> { ["id"] = "codex", ["runtime"] = "codex", ["executablePath"] = FakeCliExe } })),
            ("FAKECLI_MODE", "vendor"),
            ("FAKECLI_STDOUT", Clean),
            ("FAKECLI_OUTFILE_TEXT", Clean),
            ("FAKECLI_EXIT", "0"),
            ("FAKECLI_RECORD_DIR", _record.Path),
        ]);

    private static async Task<JsonElement> OpenAsync(System.Diagnostics.Process server, TempGitRepo repo, string branch = Branch)
    {
        await StdioServer.InitializeAsync(server);

        return await StdioServer.Call(server, 2, "open", $$"""{"repoPath":{{JsonSerializer.Serialize(repo.Path)}},"branch":"{{branch}}"}""");
    }

    private static Task<JsonElement> ReviewAsync(System.Diagnostics.Process server, TempGitRepo repo, string branch = Branch, int id = 3) =>
        StdioServer.Call(server, id, "review_plan", $$"""{"repoPath":{{JsonSerializer.Serialize(repo.Path)}},"branch":"{{branch}}","featureFolder":"plan"}""", timeoutSeconds: 120);

    private string[] Prompts() => [.. Directory.GetFiles(_record.Path, "*.argv").Select(file => LaunchRecords.Read(file).Split('\0')[^1])];

    private long RoundRows()
    {
        var file = Path.Combine(_data.Path, Store.RoundsDb.FileName);
        if (!File.Exists(file))
        {
            return 0;
        }

        using var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False;Mode=ReadOnly");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = "SELECT COUNT(*) FROM rounds";

        return (long)read.ExecuteScalar()!;
    }

    private bool AnyWorktree() => Directory.Exists(Path.Combine(_data.Path, "worktrees")) && Directory.EnumerateFileSystemEntries(Path.Combine(_data.Path, "worktrees")).Any();

    [Fact]
    public async Task D1_AValidFolder_LaunchesTheReviewerWithThePackAndItsSourceLine()
    {
        await using var repo = await RepoAsync();
        var sha = await repo.HeadAsync();
        var server = Server();
        try
        {
            await OpenAsync(server, repo);

            var answer = await ReviewAsync(server, repo);

            answer.TryGetProperty("error", out var error).Should().BeFalse($"the round ran, got: {error}");
            answer.GetProperty("verdict").GetString().Should().Be("proceed");
            var prompts = Prompts();
            prompts.Should().ContainSingle("one reviewer row, one launch");
            prompts[0].Should().MatchRegex($@"\(packed by the server from plan at commit {sha[..12]}, approval [0-9a-f]{{64}}, \d+ files, \d+ bytes; validate_work: valid, limits default\)");
            prompts[0].Should().ContainAll("**Not sent**", "## plan/feature.yaml", "## plan/PLAN.md", "# The plan", $"## {Task}", "BEGIN OF PLAN", "END OF PLAN");
            prompts[0].IndexOf("## plan/feature.yaml", StringComparison.Ordinal).Should().BeLessThan(prompts[0].IndexOf($"## {Task}", StringComparison.Ordinal), "the pack is in order");
        }
        finally
        {
            await StdioServer.StopAsync(server);
        }
    }

    /// <summary>From the first section of the pack to the end marker — what the reviewers read of the plan.</summary>
    private static string Pack(string prompt)
    {
        var from = prompt.IndexOf("**Not sent**", StringComparison.Ordinal);

        return prompt[from..prompt.IndexOf("END OF PLAN", from, StringComparison.Ordinal)];
    }

    // ---------- d2: P2 ----------

    [Fact]
    public async Task P2_AnInvalidFolder_GivesARefusal_ZeroLaunches_NoRoundRow_TheSameStage_AndNoWorktree()
    {
        var broken = WorkPlan.Base();
        broken[WorkPlan.StoryFile] = WorkPlan.StoryText("s1-first", dependsOn: "\n  - s9-nobody");
        await using var repo = await RepoAsync(broken);
        var server = Server();
        try
        {
            await OpenAsync(server, repo);
            var before = await StdioServer.Call(server, 5, "status", $$"""{"repoPath":{{JsonSerializer.Serialize(repo.Path)}},"branch":"{{Branch}}"}""");

            var answer = await ReviewAsync(server, repo);

            answer.GetProperty("error").GetString().Should().ContainAll("unknown-dependency", "s9-nobody", "1 error", "limits source default", "No reviewer was launched");
            Prompts().Should().BeEmpty("zero reviewer launches");
            var after = await StdioServer.Call(server, 6, "status", $$"""{"repoPath":{{JsonSerializer.Serialize(repo.Path)}},"branch":"{{Branch}}"}""");
            after.GetRawText().Should().Be(before.GetRawText(), "the same stage and round count");
        }
        finally
        {
            await StdioServer.StopAsync(server);
        }

        RoundRows().Should().Be(0, "no round row was written");
        AnyWorktree().Should().BeFalse("no worktree was made");
    }

    // ---------- d3: P4 ----------

    private async Task<string> RefusedAsync(TempGitRepo repo)
    {
        var server = Server();
        try
        {
            await OpenAsync(server, repo);
            var answer = await ReviewAsync(server, repo);
            answer.TryGetProperty("error", out var error).Should().BeTrue($"the working tree differs from the commit, got: {answer}");
            Prompts().Should().BeEmpty("no reviewer was launched");

            return error.GetString()!;
        }
        finally
        {
            await StdioServer.StopAsync(server);
        }
    }

    // ---------- s3 t6: the guard compares every packed file, the context outside the scope too ----------

    private const string StoryScope = "plan/epoch-1/e1-core/stories/s1-first";

    /// <summary>A plan whose epic names a spec file, so that the context of a one-story scope holds all five kinds of file a round reads outside the story: feature.yaml, the plan file, epoch.yaml, the epic's YAML and its spec.</summary>
    private static Dictionary<string, string> PlanWithASpec()
    {
        var plan = WorkPlan.Base();
        plan[WorkPlan.Epic + "/epic.yaml"] += "spec: SPEC.md\n";
        plan[WorkPlan.Epic + "/SPEC.md"] = "# The spec of the epic\n";

        return plan;
    }

    public static TheoryData<string> ContextFiles => ["plan/feature.yaml", "plan/PLAN.md", "plan/epoch-1/epoch.yaml", "plan/epoch-1/e1-core/epic.yaml", "plan/epoch-1/e1-core/SPEC.md"];

    [Fact]
    public void P4_TheGuardTakesItsListFromThePack_EveryPackedPathIsCompared_WithoutAChangeOfTheGuard()
    {
        var files = PlanWithASpec();
        files["feature.yaml"] += "plan: PLAN.md\n";
        files["PLAN.md"] = "# The plan\n";
        var outcome = WorkPack.Build(new ListedFolder(files), new StrictYamlReader(), "plan", StoryScope);
        var pack = outcome.Should().BeOfType<PackOutcome.Packed>(outcome is PackOutcome.Refused refused ? refused.Sentence : string.Empty).Subject.Pack;

        pack.Sections.Should().HaveCountGreaterThan(5, "the pack holds the context and the story");
        foreach (var section in pack.Sections)
        {
            WorkingTreeGuard.Differing($" M {section.Path}\0", pack).Should().Equal([section.Path], $"the edit of '{section.Path}', a file the reviewers read, is compared");
        }

        WorkingTreeGuard.Differing(" M plan/epoch-1/e1-core/RESULTS_e1.md\0?? notes.txt\0 M app.cs\0", pack).Should().BeEmpty("a file the reviewers do not read is no reason to refuse");
    }

    [Fact]
    public async Task P4_AnEditedPlanFileUnderTheScope_IsRefusedAndNamed_WhenHeadIsTheCommitOfTheRound()
    {
        await using var repo = await RepoAsync();
        Lay(repo, new() { [Task] = File.ReadAllText(Path.Combine(repo.Path, Task)) + "# an edit nobody committed\n" });

        var refused = await RefusedAsync(repo);

        refused.Should().ContainAll($"'{Task}'", "differ in the working tree", "the reviewers read the commit", "commit them");
    }
}
