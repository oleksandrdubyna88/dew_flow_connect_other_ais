using System.Collections;
using System.Text.Json;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s3 t3 — <c>start_role</c> answers the REAL <c>route[]</c> the router made, writes it (and the task's complexity and security flag) into <c>job.json</c>, and refuses — naming <c>COAI_ROLES_MODELS</c> — a role
/// that has no model before any folder is made. And the runner of a real binary writes its notices where the server writes them.
/// </summary>
/// <remarks>In the serial <c>fakecli-env</c> collection: the real-binary test reads the environment the runner restores.</remarks>
[Collection("fakecli-env")]
public sealed class ARoleStartsWithItsRouteTests
{
    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static readonly RoleDescriptor Routed = new(FailoverProbeWork.Role, "a test-only role that asks its route's models", () => new FailoverProbeWork(TimeSpan.FromSeconds(1), []), RouteAs: "ba");

    private static RoleJobService ServiceFor(RoleJobWorld world, Dictionary<string, string?>? settings = null, IReadOnlyList<RoleDescriptor>? descriptors = null)
    {
        var values = settings ?? [];
        values.TryAdd("COAI_ROLE_LAUNCHER", "setsid");

        return new RoleJobService(world.DataDir, name => name == "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" ? values.GetValueOrDefault(name) ?? "1" : values.GetValueOrDefault(name), world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new DetachedLauncher(new NothingStarted(), NoRunnerStarted.Succeeds),
            Descriptors = descriptors ?? [Routed, .. RoleDescriptors.Shipped],
        };
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string[] Route(JsonElement answer) => [.. answer.GetProperty("route").EnumerateArray().Select(entry => entry.GetString()!)];

    private static Task<string> Start(RoleJobService service, string repo, string? model = null, string? taskFile = null, string? brief = "write the plan") =>
        service.StartAsync(FailoverProbeWork.Role, repo, taskFile, taskFile is null ? brief : null, model, null, null, TestContext.Current.CancellationToken);
}
