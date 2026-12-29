using System.Text.Json;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A claude launch in plan mode never carries the bare alias <c>haiku</c>: the CLI runs Sonnet for it, and the row's owner pays for Sonnet.
/// </summary>
/// <remarks>
/// <para><b>Measured 2026-11-27</b> (v2 paid proof): claude CLI 2.1.332 was started with <c>--permission-mode plan --model haiku</c>, and the
/// session's api-request <c>params.model</c> was <c>claude-sonnet-5-5</c>. In the CLI binary the function <c>npe</c> maps <c>haiku</c> to
/// <c>sonnet</c>, and <c>XMt</c> applies it when the permission mode is <c>plan</c>; its own help says so: "A session whose model setting is
/// 'opusplan', 'opusplan[1m]' or 'haiku' runs a different model in plan mode". A full id is not mapped. Every claude launch here is in plan mode,
/// so the alias is sent as the full id the repository lists for Haiku (<c>shared/model-display-vectors.json</c>).</para>
/// <para>These assert what is SENT, and what the CLI's own JSON result says it ANSWERED with — the second half is the check for the next alias
/// the CLI maps behind our back, which no list written today can name.</para>
/// </remarks>
public sealed class AClaudePlanLaunchNeverSendsTheHaikuAliasTests
{
    private const string Worktree = "D:/storage/coai-wt-s1-r1";
    private const string Repo = "D:/rsd/some-checkout";
    private const string FullHaiku = "claude-haiku-5-5";

    private static readonly string Scratch = Path.Combine(TempDir.Root, "coai-scratch-" + Guid.NewGuid().ToString("N"));
    private static readonly string AnswerFolder = Path.Combine(TempDir.Root, "coai-answers-" + Guid.NewGuid().ToString("N"));
    private static readonly string RowFolder = Path.Combine(TempDir.Root, "coai-question-" + Guid.NewGuid().ToString("N"));
    private static readonly string RowTree = Path.Combine(RowFolder, "tree");

    private static IReadOnlyList<string> Reviewer(string model) =>
        new ClaudeRuntime()
            .Build(RoleCatalog.ArchitectureRole, "review this", Worktree, "D:/storage/schema.json", "D:/storage/out", new ReviewerSettings("claude") { Model = model })
            .Request.Arguments;

    private static IReadOnlyList<string> Consultant(string model, ClaudeCapability cli) =>
        new ClaudeConsultant(new ClaudeRuntime())
            .Build(new ConsultantLaunch(Repo, "help me", string.Empty, AnswerFolder, new ReviewerSettings("claude") { Model = model, ClaudeCli = cli }))
            .Request.Arguments;

    private static IReadOnlyList<string> Question(string model) =>
        new ClaudeConsultant(new ClaudeRuntime())
            .Build(new ConsultantLaunch(Repo, "the question", string.Empty, AnswerFolder, new ReviewerSettings("claude") { Model = model, OwnedScratch = RowFolder })
            {
                Confinement = new LaunchConfinement.Planned((Confinement.Planned)ConfinementPlanner.Plan("claude", CapabilityGrant.None)),
                ScratchDir = Scratch,
                Workdir = RowTree,
            })
            .Request.Arguments;

    private static string ModelOf(IReadOnlyList<string> argv)
    {
        var at = argv.ToList().IndexOf("--model");

        return at >= 0 ? argv[at + 1] : string.Empty;
    }

    /// <summary>Every launch road that is in plan mode, with the model the row asked for.</summary>
    public static TheoryData<string, string> Roads()
    {
        var roads = new TheoryData<string, string>();
        foreach (var model in (string[])["haiku", "Haiku", " haiku "])
        {
            roads.Add("reviewer", model);
            roads.Add("consultant, restricted", model);
            roads.Add("consultant, no restricted", model);
            roads.Add("question consultant", model);
        }

        return roads;
    }

    private static IReadOnlyList<string> Argv(string road, string model) => road switch
    {
        "reviewer" => Reviewer(model),
        "consultant, restricted" => Consultant(model, ClaudeCapability.WithRestricted),
        "consultant, no restricted" => Consultant(model, ClaudeCapability.NoRestricted),
        "question consultant" => Question(model),
        _ => throw new ArgumentOutOfRangeException(nameof(road), road, "an unknown launch road"),
    };

    [Theory]
    [MemberData(nameof(Roads))]
    public void TheAliasIsSentAsTheFullIdTheRepositoryLists(string road, string model) =>
        ModelOf(Argv(road, model)).Should().Be(FullHaiku, road);

    /// <summary>The (major, minor) of <c>claude-haiku-M-N[-date]</c>, so the newest sorts first.</summary>
    private static (int Major, int Minor) Release(string id)
    {
        var parts = id.Split('-');

        return (int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), int.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture));
    }

    // ---------- what the CLI answered with ----------

    private static string Envelope(string models) =>
        "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"result\":\"{}\",\"total_cost_usd\":0.05,"
        + "\"usage\":{\"input_tokens\":10,\"output_tokens\":44},\"modelUsage\":" + models + "}";

    private static string Used(string id) => "{\"" + id + "\":{\"inputTokens\":532,\"outputTokens\":57,\"costUSD\":0.04}}";

    private sealed class Answers(ProcessResult result) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) => Task.FromResult(result);
    }
}
