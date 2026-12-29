using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s6 t3 (SPEC H): one wall clock — the job's <c>timeoutMinutes</c>, with ONE default for each role in ONE table (60 for the coder, the owner's answer of 2026-11-25 to question 1; 30 for every other role); a given value is used as given; the tool text and the refusal sentence read the table; no second
/// constant of a default (a scan, and a companion that shows the scan sees one). Before a fix turn the loop compares the time left with the duration of the last round of checks: with less left the job ends <c>timeout</c> at once, no model is started, and the sentence says both numbers. The envelope has <c>caps</c>.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderJobHasOneClockTests
{
    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static RoleJobService ServiceFor(CoderRig rig) =>
        new(rig.World.DataDir, name => name switch { "COAI_ROLE_LAUNCHER" => "setsid", "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" => "1", _ => null }, rig.World.Log, _ => true)
        {
            Clock = rig.World.Clock,
            Launcher = new DetachedLauncher(new NothingStarted()),
        };

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
}
