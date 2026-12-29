using Xunit;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// A vendor reviews the stages it is set to review, and a stage with nobody left is refused.
/// </summary>
/// <remarks>
/// <para>Asked for by a measurement rather than by taste. Fourteen judged runs over two cases
/// (<c>research/RESULTS_vendor_overlap_2026-09-06.md</c>): the local model was <b>19 % useful on a
/// plan and 3 % on code</b>, while writing more findings than codex and gemini together. So the
/// setting somebody wants is not "local on or off" — it is on for the plan and off for the code, and
/// until these flags existed there was nowhere to say it.</para>
/// <para>The dangerous half is the second test. A stage that no vendor serves used to build an empty
/// work list, run no reviewer, merge no findings, and pass the gate — a round that reported
/// <c>proceed</c> having reviewed nothing at all.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class VendorStagesTests
{
    private static PanelService Service(params ProviderSettings[] providers) =>
        Service(Path.Combine(TempDir.Root, $"coai-stages-{Guid.NewGuid():N}"), providers);

    /// <summary>Two services over one data directory is how a second round reads the first's session.</summary>
    private static PanelService Service(string dataDir, params ProviderSettings[] providers) =>
        new(
            new PanelSettings
            {
                DataDir = dataDir,
                Providers = providers,
            },
            VaultKeys.None("no vault"),
            default,
            new Runners.Processes.ProcessLauncher(),
            Serilog.Core.Logger.None, Noticing.None);

    private static string Scratch()
    {
        var path = Path.Combine(TempDir.Root, $"coai-stages-wt-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        return path;
    }

    private static ProviderSettings Local(bool plan, bool code) =>
        new("local") { Enabled = true, Runtime = "local", Model = "qwen", Plan = plan, Code = code };

    [Fact]
    public void AVendorNarrowedToPlans_IsNotLaunchedForACodeRound()
    {
        var work = Service(Local(plan: true, code: false))
            .Roster.BuildWork([RoleCatalog.ArchitectureRole], Scratch(), "ctx", round: 1, stage: Stage.CodeReview, readsCheckout: true, codexTiers: CodexTiers.None).Reviewers;

        work.Should().BeEmpty("the only vendor configured does not review code");
    }

    [Fact]
    public async Task AStageNoVendorServes_IsRefused_NotPassedWithNothingReviewed()
    {
        // The dangerous half. An empty work list ran no reviewer, merged no findings and passed the
        // gate, so the round answered `proceed` having reviewed nothing at all. That was unreachable
        // until a vendor could be narrowed to one stage; now it is one checkbox away. Asked of the
        // PLAN stage, because that is the one a fresh session can run.
        using var repo = await Repository();
        var service = Service(Local(plan: false, code: true));
        await service.OpenAsync(repo, "feature");

        var answer = await service.ReviewPlanAsync(repo, "feature", "PLAN - something to judge");

        answer.Should().Contain("nothing could review").And.Contain("reviewed nothing");
        answer.Should().Contain("Otherwise every configured vendor is disabled",
            "the vendor advice stays actionable, and is worded as a check rather than a diagnosis: "
            + "a healthy Team server rejecting one custom role would make the assertion false");
        answer.Should().NotContain("proceed");
    }

    /// <summary>
    /// A real git repository with a branch, which is the least a round will accept.
    /// </summary>
    /// <remarks>
    /// It hands the directory's OWNERSHIP back — <c>using var repo = await Repository();</c> — rather
    /// than disposing one it is about to return. A `using` on a value that escapes its scope deletes
    /// the thing the caller was given, which is what the first mechanical pass of this conversion did
    /// here: the round then found no repository and answered an empty object.
    /// </remarks>
    private static async Task<TempDir> Repository()
    {
        var path = TempDir.For("coai-stages-repo-");
        await Git(path, "init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(path, "app.cs"), "v1" + Environment.NewLine);
        await Git(path, "add", ".");
        await Git(path, "-c", "user.email=t@t", "-c", "user.name=t", "commit", "-m", "base");
        await Git(path, "checkout", "-b", "feature");
        // A REAL change on the branch. Without one the code round had nothing to review, and since an
        // empty diff is refused before any reviewer is looked for, the refusal this file is about —
        // no vendor serves code — would never be reached (research/PLAN_a_failed_round_can_be_retried.md, S1).
        await File.WriteAllTextAsync(Path.Combine(path, "app.cs"), "v2" + Environment.NewLine);
        await Git(path, "add", ".");
        await Git(path, "-c", "user.email=t@t", "-c", "user.name=t", "commit", "-m", "the change");

        return path;
    }

    private static async Task Git(string repo, params string[] args)
    {
        var start = new System.Diagnostics.ProcessStartInfo("git")
        {
            WorkingDirectory = repo,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in args)
        {
            start.ArgumentList.Add(argument);
        }

        using var git = System.Diagnostics.Process.Start(start)!;
        await git.WaitForExitAsync();
    }
}
