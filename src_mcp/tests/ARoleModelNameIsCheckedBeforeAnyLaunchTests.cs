using System.Collections;
using System.Text.Json;
using CoaiMcp.Core.Roles;
using CoaiMcp.Roles;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s4 (from the real finding of s3, <c>SIGNALS.md</c> section 6): claude 2.1.330 does NOT refuse an unknown model name — it runs the default model and bills it. So no name reaches a launch unless
/// <c>shared/role-model-names.json</c> says a CLI accepts it: for claude the four aliases and the full ids of the verified list (never an id by its shape: a typo of a real id has the same shape); for codex and agy the names of their lists. A refusal names the setting that holds the
/// name. No test here makes a paid call: the launches that would happen are counted by FakeCli, and the count is zero.
/// </summary>
[Collection("fakecli-env")]
public sealed class ARoleModelNameIsCheckedBeforeAnyLaunchTests
{
    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static readonly RoleDescriptor Routed = new(FailoverProbeWork.Role, "a test-only role that asks its route's models", () => new FailoverProbeWork(TimeSpan.FromSeconds(1), []), RouteAs: "ba");

    private static RoleJobService ServiceFor(RoleJobWorld world, Dictionary<string, string?> settings)
    {
        settings.TryAdd("COAI_ROLE_LAUNCHER", "setsid");

        return new RoleJobService(world.DataDir, name => name == "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" ? settings.GetValueOrDefault(name) ?? "1" : settings.GetValueOrDefault(name), world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
            Descriptors = [Routed],
            EnvironmentSource = new Hashtable(),
        };
    }

    private static Task<string> Start(RoleJobService service, string repo, string? model = null) =>
        service.StartAsync(FailoverProbeWork.Role, repo, null, "write the plan", model, null, null, TestContext.Current.CancellationToken);

    private static string ErrorOf(string answer) => JsonDocument.Parse(answer).RootElement.GetProperty("error").GetString()!;

    [Theory]
    [InlineData("sonet")]
    [InlineData("opuss")]
    [InlineData("Sonnet")]
    [InlineData("OPUS")]
    [InlineData("claude")]
    [InlineData("claude-")]
    [InlineData("Claude-opus-5")]
    [InlineData("claude-opus 5")]
    [InlineData("claude-OPUS-5")]
    [InlineData("claude-opus-5\n")]
    [InlineData("claude-ópus-5")]
    [InlineData("no-such-model-xyz")]
    [InlineData("claude-opuss-5-5")]
    [InlineData("claude-sonet-5-5")]
    [InlineData("claude-opus-5-55")]
    [InlineData("claude-opus-4.8")]
    [InlineData("claude-opus-5-5-2026")]
    [InlineData("")]
    public void AClaudeTypo_IsRefused_NamingTheKey_AndSayingWhyItMatters(string model)
    {
        var refusal = RoleModelNames.Refusal(model, "claude", "COAI_ROLES_MODELS");

        refusal.Should().Contain($"model '{model}'").And.Contain("COAI_ROLES_MODELS").And.Contain("opus, sonnet, haiku, fable").And.Contain("verified").And.Contain("shared/role-model-names.json").And.Contain("bills it");
    }

    [Fact]
    public void EveryShippedDefault_PassesTheCheck_SoAFreshInstallIsNeverRefused()
    {
        foreach (var vendor in RoleDefaults.Current.MainAi.Values)
        {
            foreach (var (role, models) in vendor.Roles)
            {
                models.Where(model => RoleModelNames.Refusal(model.Model, model.Vendor, "defaults").Length > 0).Should().BeEmpty($"role {role}");
            }

            vendor.Bands.Where(band => RoleModelNames.Refusal(band.Model, band.Vendor, "defaults").Length > 0).Should().BeEmpty();
        }
    }

    // ---- the runner: a route that holds a bad name launches nothing ----

    [Theory]
    [InlineData("sonet")]
    [InlineData("claude-opuss-5-5")]
    [InlineData("claude-sonet-5-5")]
    [InlineData("claude-opus-5-55")]
    public async Task AJobWhoseRouteHoldsATypo_LaunchesNothing_AndFailsNamingTheName(string typo)
    {
        await using var rig = await RoleFailoverRig.CreateAsync();
        rig.Says(typo, FakeRoleAnswers.ClaudeSays(FakeRoleAnswers.Ok)).Says("opus", FakeRoleAnswers.ClaudeSays(FakeRoleAnswers.Ok));
        var job = rig.NewJob(["claude/opus", $"claude/{typo}"]);

        var (exit, after) = await rig.RunAsync(job);

        exit.Should().Be(RoleRunner.Done);
        after.State.Should().Be(RoleJobStates.Failed);
        after.Stop.Should().Be("route-invalid");
        after.Reason.Should().Contain($"model '{typo}'").And.Contain("nothing was launched");
        rig.Launches().Should().BeEmpty("not even the valid model before the typo was started: the route is checked whole, before the first launch");
        rig.LedgerLines().Should().BeEmpty();
    }
}
