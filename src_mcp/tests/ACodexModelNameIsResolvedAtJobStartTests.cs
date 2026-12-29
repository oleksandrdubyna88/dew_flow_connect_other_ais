using System.Text.Json;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.CodexScript;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s2 t5 (V30, V32, V34; <c>SPEC_CHANGES.md</c> section Q; ledger entry 2.1): a codex name with no version is resolved to the newest model the installed CLI lists when the job reaches the entry, once; a name that cannot be used ends the entry <c>model-unavailable</c> with nothing launched, and the failover goes on.
/// FakeCli is codex: its <c>debug models</c> answers from the recording of the real command, or from a list a test names (<c>slugs:…</c>); every call is a sidecar of the record folder, and no call of it is a launch of a model. No paid call, no real home.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACodexModelNameIsResolvedAtJobStartTests
{
    private static IReadOnlyList<string[]> ModelCalls(string folder) =>
        Directory.Exists(Path.Combine(folder, "sidecars")) ? [.. Directory.EnumerateFiles(Path.Combine(folder, "sidecars"), "*.models").Select(File.ReadAllLines)] : [];

    // ---------- V30: the name, a read-only role ----------

    [Fact]
    public async Task V30_AFamilyIsResolvedOnce_WhenTheJobReachesTheEntry_AndTheLaunchUsesTheResolvedName_NotTheFamily()
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "the fake records its folder by its real path, and the temp root of macOS is behind a link (/var is /private/var)");
        await using var rig = await RoleFailoverRig.CreateAsync();
        rig.Setting("COAI_ROLE_CODEX_CLI", RoleJobWorld.FakeCli).Says("gpt-6.1-terra", FakeRoleAnswers.CodexSays(FakeRoleAnswers.Ok));
        var job = rig.NewJob(["codex/terra"]);

        var (_, after) = await rig.RunAsync(job);

        after.State.Should().Be(RoleJobStates.Succeeded, after.Reason);
        rig.Models().Should().Equal("gpt-6.1-terra");
        after.Attempts.Should().ContainSingle().Which.Should().Match<RoleAttempt>(attempt => attempt.Model == "terra" && attempt.ResolvedModel == "gpt-6.1-terra");
        var calls = ModelCalls(rig.RecordFolder);
        calls.Should().ContainSingle("the list is asked once, for the entry");
        calls[0][0].Should().Be(rig.Repo, "the list is asked from the folder the launch that follows runs in");
        rig.LedgerLines().Should().ContainSingle().Which.GetProperty("model").GetString().Should().Be("gpt-6.1-terra", "the usage line names the resolved name");
    }

    // ---------- V30, V32, V34: a coder ----------

    private static readonly string[] Two = ["codex/terra", "codex/astra"];

    private static string ModelOf(string[] launch) => launch[Array.IndexOf(launch, "-m") + 1];

    private static IReadOnlyList<string> WithoutStopTimeout(IReadOnlyList<string> arguments)
    {
        var list = arguments.ToList();
        var at = list.FindIndex(argument => argument.StartsWith("TimeoutStopSec=", StringComparison.Ordinal));
        if (at > 0)
        {
            list.RemoveRange(at - 1, 2);
        }

        return list;
    }

    [Fact]
    public async Task V33_ANewToolOnAFixTurn_EndsTheJobCoderBoundary_AndTheNextEntryIsNeverLaunched()
    {
        await using var world = await CodexRigWorld.CreateAsync();
        var rig = world.Rig.Steering(("FAKECLI_CODEX_TOOLS", "late-tool"));
        // The model map holds the family names too: this test is a guard that holds on the code before the family rule, where the CLI is asked for the name as written.
        rig.SaysRaw("gpt-6.1-terra", Turn(Writes(CoderRig.Red + " a"), Report()), Turn(Writes(CoderRig.Green), Report())).SaysRaw("gpt-6.2-astra", Turn(Writes(CoderRig.Green), Report(), OtherThread, rollout: Rollout(OtherThread)))
            .SaysRaw("terra", Turn(Writes(CoderRig.Red + " a"), Report()), Turn(Writes(CoderRig.Green), Report())).SaysRaw("astra", Turn(Writes(CoderRig.Green), Report(), OtherThread, rollout: Rollout(OtherThread)));
        var job = rig.NewJob(route: Two);

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "coder-boundary"), ended.Reason);
        rig.Launches(job).Should().ContainSingle("the fix turn was refused before it was launched, and the next entry never started: after the first launch every boundary stop is terminal");
        ended.Attempts.Should().ContainSingle();
        var notice = rig.World.Notices.Single(item => item.Code == "coder-tool-unknown");
        notice.Detail.Should().Contain("ran earlier turns").And.NotContain("The coder was not started", "S82: on a fix turn the coder ran before");
        notice.Cure.Should().Contain("The job ended").And.NotContain("the job goes on with the next model", "S82: a boundary stop ends the job");
    }

    // ---------- A4-M3: the run that reads the list of models ----------

    [Fact]
    public async Task V30_TheListRead_HasTheArgvDebugModelsOnly_AnEmptyFolderMadeByCoai_AndNoRepositoryFolderAboveIt()
    {
        await using var world = await CodexRigWorld.CreateAsync();
        var rig = world.Rig;
        rig.SaysRaw("gpt-6.1-terra", Turn(Writes(CoderRig.Green), Report()));
        var job = rig.NewJob(route: ["codex/terra"]);

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var call = ModelCalls(rig.LaunchFolder(job)).Should().ContainSingle().Subject;
        call[3].Should().Be("debug models", "the argv is debug models and nothing else");
        call[4].Should().BeEmpty("the folder is empty");
        var cover = rig.JobFolder(job); // on this machine the unit covers the job folder itself (a job folder under /tmp): nothing above it is shown
        for (var above = Path.GetDirectoryName(call[0]); !string.IsNullOrEmpty(above); above = Path.GetDirectoryName(above))
        {
            Directory.Exists(Path.Combine(above, ".git")).Should().BeFalse($"no folder above the working folder is a folder of a repository ({above})");
            File.Exists(Path.Combine(above, ".git")).Should().BeFalse(above);
            if (above == cover)
            {
                break;
            }
        }

        call[0].Should().NotContain(Path.GetFileName(rig.WorktreeOf(job)), "never a folder inside the worktree, the main checkout or a mount");
    }

    public static TheoryData<string> StreamBoundaries => ["web_search", "collab_tool_call", "an-item-type-nobody-measured"];
}
