using System.Text.Json;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 follow-up, the code checkpoint's findings 1 to 6: the record of each check unit is written the moment its step has ended (a cancel in a later step keeps it), carries the step number the runner gave the step, and a record that cannot be written
/// is one warning line in the runner's log and nothing else. The real runner, worktree and units, FakeCli as the coder; skipped, with the reason, where there is no user manager.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderCheckRecordsTests
{
    private static CoderRig.Launch Green() => new(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report());

    private static string Round(CoderRig rig, RoleJobRecord job) => Path.Combine(rig.World.Store.FolderOf(job.JobId)!.Location, "checks", "round-0");
}
