using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>featureFolder</c> as the third plan input of <c>review_plan</c> (epoch 3 E3 s3 t2): exactly one input, the branch tip resolved once and the commit of the round, the whole feature validated with the device's limits BEFORE any round,
/// and the whole preparation inside one deadline. Real git and FakeCli reviewers: what was launched is the recorded argv, and "nothing was written" is the session read back and the rounds table counted.
/// </summary>
[Collection("fakecli-env")]
public sealed class AFeatureFolderPlanIsValidatedFirstTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";

    private const string Feature = "plan";

    private static PlanInput Folder(string folder = Feature, string expected = "", string workItem = "") => new(string.Empty, string.Empty, expected) { FeatureFolder = folder, WorkItem = workItem };

    private PanelService Service(Func<string, string, Task<string>>? tip = null, Func<string, string?>? environment = null) =>
        new(
            Defaults() with { Providers = [new("codex") { ExecutablePath = FakeCliExe }, new("gemini") { ExecutablePath = FakeCliExe }] },
            VaultKeys.None("no vault in tests"), default, _launcher, Logger.None, Noticing.None, environment)
        {
            TipResolver = tip,
        };

    private async Task<string> CommitFilesAsync(Dictionary<string, string> files, string message = "the plan")
    {
        await Git("checkout", Branch);
        foreach (var (path, text) in files)
        {
            var file = Path.Combine(_repo, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, text, new UTF8Encoding(false));
        }

        await Git("add", "-A");
        await Git("commit", "-m", message);

        return (await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", "HEAD"], _repo))).StdOut.Trim();
    }

    private static Dictionary<string, string> Under(Dictionary<string, string> files) => files.ToDictionary(pair => $"{Feature}/{pair.Key}", pair => pair.Value);

    private async Task<(JsonElement Answer, string[] Prompts)> RoundAsync(PanelService service, PlanInput input, string branch = Branch)
    {
        var record = TempDir.For("coai-folder-").Path;
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            Script(Clean);
            var answer = Parse(await service.ReviewPlanAsync(_repo, branch, input, TestContext.Current.CancellationToken));
            string[] prompts = [.. Directory.GetFiles(record, "*.argv").Select(file => LaunchRecords.Read(file).Split('\0')[^1])];

            return (answer, prompts);
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(record, recursive: true);
        }
    }

    private long RoundRows()
    {
        var file = Path.Combine(_data, Store.RoundsDb.FileName);
        if (!File.Exists(file))
        {
            return 0;
        }

        using var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = "SELECT COUNT(*) FROM rounds";

        return (long)read.ExecuteScalar()!;
    }

    private string RoundsColumn(string column)
    {
        using var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(_data, Store.RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = $"SELECT {column} FROM rounds WHERE stage = 'PlanReview'";

        return read.ExecuteScalar()?.ToString() ?? string.Empty;
    }

    [Fact]
    public async Task P3_TheTipIsResolvedOnce_AndIsTheCommitOfTheRound()
    {
        var a = await CommitFilesAsync(Under(WorkPlan.Base()));
        var b = await CommitFilesAsync(Under(new() { ["feature.yaml"] = "id: demo\ntitle: \"A broken one\"\nepochs: []\n" }), "the plan, changed after");
        b.Should().NotBe(a);
        var resolved = 0;
        var service = Service((_, _) =>
        {
            resolved++;

            return Task.FromResult(a);
        });
        await service.OpenAsync(_repo, Branch);

        var (answer, prompts) = await RoundAsync(service, Folder());

        answer.TryGetProperty("error", out var error).Should().BeFalse($"the folder was read at A, which is valid; got: {error}");
        resolved.Should().Be(1, "one resolve for the preparation; the engine takes the commit it is given");
        prompts.Should().HaveCount(2).And.OnlyContain(prompt => prompt.Contains("Demo plan") && !prompt.Contains("A broken one"));
        RoundsColumn("head_sha").Should().Be(a);
    }
}
