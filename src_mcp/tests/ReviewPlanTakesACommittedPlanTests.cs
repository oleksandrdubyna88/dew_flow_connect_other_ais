using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S5 of the "plan gate reads the committed plan E1" plan: <c>review_plan</c> takes <c>committedPlan</c>
/// (and <c>expectedCommit</c>), the server reads the file at ONE commit, and every refusal is answered before a round is
/// begun — so a refusal leaves the session as it was and launches nobody.
/// </summary>
/// <remarks>Real git and FakeCli: what each reviewer was launched with is the recorded prompt, the one place the text can be seen.</remarks>
[Collection("fakecli-env")]
public sealed class ReviewPlanTakesACommittedPlanTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";

    private static PlanInput Committed(string path, string expected = "") => new(string.Empty, path, expected);

    private PanelService TwoVendors(Func<string, string, Task<string>>? tip = null) =>
        new(
            Defaults() with
            {
                Providers = [new("codex") { ExecutablePath = FakeCliExe }, new("gemini") { ExecutablePath = FakeCliExe }],
            },
            VaultKeys.None("no vault in tests"), default, _launcher, Logger.None, Noticing.None)
        {
            TipResolver = tip,
        };

    /// <summary>Commits <paramref name="text"/> at <paramref name="path"/> on <paramref name="branch"/>, then returns HEAD to <c>epic-1</c>.</summary>
    private async Task<string> CommitAsync(string branch, string path, string text)
    {
        await Git("checkout", branch);
        var file = Path.Combine(_repo, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, text);
        await Git("add", path);
        await Git("commit", "-m", $"add {path}");
        var sha = await Rev("HEAD");
        await Git("checkout", Branch);

        return sha;
    }

    private async Task<string> Rev(string spec)
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", spec], _repo));
        result.ExitCode.Should().Be(0, result.StdErr);

        return result.StdOut.Trim();
    }

    private static string BigPlan(int bytes, string lastLine)
    {
        var text = new StringBuilder("# PLAN — a large committed plan\n\n");
        for (var i = 0; text.Length < bytes; i++)
        {
            text.Append($"{i:D5} the build step that comes after step {i - 1} and keeps this line a plausible length\n");
        }

        return text.Append(Declared.Lines).Append('\n').Append(lastLine).ToString();
    }

    private async Task<(JsonElement Answer, string[] Prompts)> RoundAsync(PanelService service, string branch, PlanInput input)
    {
        var record = TempDir.For("coai-committed-").Path;
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            Script(Clean);
            var answer = Parse(await service.ReviewPlanAsync(_repo, branch, input, TestContext.Current.CancellationToken));
            string[] prompts = [.. Directory.GetFiles(record, "*.argv").Select(f => LaunchRecords.Read(f).Split('\0')[^1])];

            return (answer, prompts);
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(record, recursive: true);
        }
    }

    private string RoundsColumn(string column)
    {
        using var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(_data, Store.RoundsDb.FileName)}");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = $"SELECT {column} FROM rounds WHERE stage = 'PlanReview'";

        return read.ExecuteScalar()?.ToString() ?? string.Empty;
    }

    /// <summary>The refusal must leave nothing behind: no reviewer launched, and the session reads as it did.</summary>
    private async Task AssertRefusedWithNothingSpent(PanelService service, string branch, PlanInput input, params string[] words)
    {
        await service.OpenAsync(_repo, branch);
        var before = await service.StatusAsync(_repo, branch);

        var (answer, prompts) = await RoundAsync(service, branch, input);

        answer.TryGetProperty("error", out var error).Should().BeTrue($"a refusal is an error answer, got: {answer}");
        error.GetString().Should().ContainAll(words);
        prompts.Should().BeEmpty("no reviewer was launched");
        (await service.StatusAsync(_repo, branch)).Should().Be(before, "no round number was taken and nothing was saved");
    }

    [Fact]
    public async Task A100KbCommittedPlan_ReachesEveryReviewerWhole_WithItsSourceLineAndItsEndLine()
    {
        const string last = "the very last line of this plan, unique: Q7-ZEBRA-4417";
        var plan = BigPlan(100_000, last);
        var sha = await CommitAsync(Branch, "todo/PLAN_big.md", plan);
        var oid = await Rev("HEAD:todo/PLAN_big.md");
        var service = TwoVendors();
        await service.OpenAsync(_repo, Branch);

        var (answer, prompts) = await RoundAsync(service, Branch, Committed("todo/PLAN_big.md"));

        answer.TryGetProperty("error", out var error).Should().BeFalse($"the round ran, got: {error}");
        prompts.Should().HaveCount(2);
        var id = DocumentRules.ArtifactIdOf(plan);
        foreach (var prompt in prompts)
        {
            prompt.Should().Contain(last).And.Contain($"END OF PLAN {id}");
            prompt.Should().Contain(plan, "the whole plan, byte for byte, not a pointer to it");
            prompt.Should().Contain(
                $"(read by the server from todo/PLAN_big.md at commit {sha[..12]}, blob {oid[..12]}, {Encoding.UTF8.GetByteCount(plan)} bytes)");
        }
    }

    [Fact]
    public async Task AStaleExpectedCommit_IsRefused_NamingTheTipAndTheExpected()
    {
        var first = await CommitAsync(Branch, "plan.md", "a plan\n");
        var tip = await CommitAsync(Branch, "other.md", "a peer's commit\n");

        await AssertRefusedWithNothingSpent(TwoVendors(), Branch, Committed("plan.md", first), tip[..12], first[..12], "expectedCommit",
            $"check what landed (git log {Branch}), then pass expectedCommit = {tip[..12]} or re-read the plan");
    }
}
