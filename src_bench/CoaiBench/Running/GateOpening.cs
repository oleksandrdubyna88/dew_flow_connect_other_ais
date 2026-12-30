using System.Text.Json.Nodes;
using CoaiBench.Cli;
using CoaiBench.Model;

namespace CoaiBench.Running;

/// <summary>
/// Brings a variants case's session from the plan stage to its gate, without paying for a plan review.
/// </summary>
/// <remarks>
/// <c>review_variants</c> is refused until a plan round advanced, and the vendors that review variants are the ones that review
/// plans, so the arm's own server would spend a paid plan round per run on a plan this case does not measure. A FIRST server is
/// given one reviewer whose program does not exist: nobody answers, the verdict is <c>not_reviewed</c>, <c>resolve</c> advances, and
/// the session waits at the gate for the arm's server. The protocol is the product's own; only the reviewer is missing.
/// </remarks>
public static class GateOpening
{
    private const string NoReviewer = """[{"id":"nobody","runtime":"codex","executablePath":"/nonexistent/coai-bench-no-reviewer","enabled":true}]""";

    /// <summary>Empty when the session is at the gate, else what stopped it.</summary>
    public static async Task<string> OpenAsync(
        Options options, Case work, string dataDir, IReadOnlyDictionary<string, string> env, string branch, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(options.Timeout);
        var alone = new Dictionary<string, string>(env, StringComparer.Ordinal)
        {
            ["COAI_PROVIDERS"] = "nobody",
            ["COAI_VENDORS"] = NoReviewer,
        };
        try
        {
            var plan = await File.ReadAllTextAsync(Path.Combine(options.Repo, work.PlanFile), deadline.Token);
            await using var client = new GateClient(options.Executable, dataDir, alone);
            await client.HandshakeAsync(deadline.Token);
            await client.CallAsync("open", Args(options.Repo, branch), deadline.Token);
            var (round, _) = await client.CallAsync("review_plan", Args(options.Repo, branch, ("planText", plan)), deadline.Token);
            var verdict = round?["verdict"]?.GetValue<string>() ?? string.Empty;
            if (verdict != "not_reviewed")
            {
                return $"the plan round that opens the gate ended '{verdict}', not 'not_reviewed': {round?.ToJsonString()}";
            }

            var (resolved, _) = await client.CallAsync("resolve", Args(options.Repo, branch, ("decisions", "[]")), deadline.Token);

            if (RoundRunner.RefusalIn(resolved) is { Length: > 0 } refused)
            {
                return refused;
            }

            // A plan that declares both changes opens the architecture gate first, and a design case would measure a refusal.
            var stage = resolved?["stage"]?.GetValue<string>() ?? string.Empty;

            return stage.Equals(work.Gate + "Gate", StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : $"the plan opened '{stage}', not the {work.Gate} gate that this case measures";
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or InvalidOperationException)
        {
            return $"the gate did not open: {e.GetType().Name}: {e.Message}";
        }
    }

    private static JsonObject Args(string repo, string branch, params (string Name, string Value)[] more)
    {
        var arguments = new JsonObject { ["repoPath"] = repo, ["branch"] = branch };
        foreach (var (name, value) in more)
        {
            arguments[name] = value;
        }

        return arguments;
    }
}
