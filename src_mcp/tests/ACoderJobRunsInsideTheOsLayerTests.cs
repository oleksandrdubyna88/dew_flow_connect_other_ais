using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Roles;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2, the s2/s3 integration: the coder job of <see cref="CoderWork"/> — turn 0, the repair turn — launches claude INSIDE the OS layer (<see cref="CoderTurns"/>, the one road), keeping the failover's model order, classification, ledger and
/// notices. The real runner, worktree, hardened git, launcher and a real <c>systemd-run --user</c> unit; FakeCli stands in for claude, so no model is called. The decision it carries is decision 8 (<c>v2/architecture/server.md</c> § 16): a change of the main
/// checkout during a coder job is EVIDENCE in the envelope and never fails the job, while the read-only roles keep <c>tree-changed</c>; and a stop by the layer — a write refused, a boundary that does not hold — ends the job failed, never green.
/// </summary>
/// <remarks>
/// <para>The cases that need a real unit are skipped, with the reason, without a systemd user manager (<see cref="CoderRig.CreateAsync"/>); the cases of a machine with no boundary at all (<c>/bin/false</c> for <c>systemd-run</c>, native Windows) need none.</para>
/// <para>Every case that says "never" also has its control: the worktree write of the same coder DID land, the person's edit DID show in the evidence, the preflight DID say no — so an assertion of an absence is not a coder that did nothing.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ACoderJobRunsInsideTheOsLayerTests
{
    private static JsonElement MainCheckout(CoderRig rig, RoleJobRecord job) => rig.Envelope(job).GetProperty("mainCheckout");

    private static string[] Drop(IReadOnlyList<string> arguments, string what, string with)
    {
        var at = arguments.ToList().IndexOf(what);
        at.Should().BeGreaterThan(-1, $"the degrade must find '{what}' in the real argument list, or it proves nothing");

        return [.. arguments.Take(at), with, .. arguments.Skip(at + 1)];
    }

    // ---------- the one road: a coder is never launched outside the layer ----------

    [Fact]
    public async Task ACoderLaunch_WithNoLayerGiven_IsRefusedBeforeAnythingStarts()
    {
        await using var rig = await CoderRig.CreateAsync(needsLayer: false);
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());
        var launcher = new RoleModelLauncher(name => name == RoleModelLauncher.CliKey("claude") ? RoleJobWorld.FakeCli : null, NoProcessTracking.Instance) { Coder = new LaunchConfinement.Coder("r20261123000000-aabbccdd", rig.Root) };

        var launched = await launcher.LaunchAsync(new ModelRef("sonnet", "claude"), "write it", rig.Repo, Path.Combine(rig.Root, "out"), TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        launched.Launch.Should().BeNull("nothing was launched");
        launched.Refused.Should().BeOfType<ConsultFailure.LaunchRefused>().Which.Said.Should().Contain("only inside the OS layer");
        Directory.GetFiles(rig.Root).Should().BeEmpty();
    }
}
