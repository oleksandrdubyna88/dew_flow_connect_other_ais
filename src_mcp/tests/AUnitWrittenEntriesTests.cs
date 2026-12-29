using System.Diagnostics;
using CoaiMcp.Core.Roles;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.CodexScript;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3, pass 8, M19 and S55 (the probes P8_1 to P8_R1 of the security verify): the host reads of an entry in a folder that a unit can write — the sign-in copy, the agy records, a codex rollout, <c>report.txt</c>, the folder walk of <c>CodexSessions.Clear</c> — never wait on a FIFO, never follow a link, read a regular file only and
/// within a limit; and an entry of that kind that is not a regular file ends the job <c>coder-boundary</c>. Made-up folders only; the rig cases go through the product's road with a real unit.
/// </summary>
[Collection("fakecli-env")]
public sealed class AUnitWrittenEntriesTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(3);

    private static void MakeFifo(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var made = Process.Start(new ProcessStartInfo("mkfifo", [path]) { UseShellExecute = false })!;
        made.WaitForExit();
        made.ExitCode.Should().Be(0, "mkfifo makes the stand-in");
    }

    /// <summary>The answer of <paramref name="work"/>, or null when it gave none in the time — the shape of a read that waits.</summary>
    private static async Task<T?> WithinAsync<T>(Func<T> work, TimeSpan? time = null) where T : class
    {
        var task = Task.Run(work);

        return await Task.WhenAny(task, Task.Delay(time ?? Wait)) == task ? await task : null;
    }

    public static TheoryData<string> Entries => new() { "fifo", "link", "folder", "too-big", "missing", "regular" };

    [Theory]
    [MemberData(nameof(Entries))]
    public async Task TheOneRoad_NeverWaits_NeverFollowsALink_ReadsARegularFileWithinItsLimit(string kind)
    {
        Assert.SkipUnless(kind != "fifo" || OperatingSystem.IsLinux(), "the read of an entry a unit can write is the Linux road (O_NONBLOCK | O_NOFOLLOW); the coder runs on Linux only, and a FIFO there is read on the Linux legs");
        using var temp = TempDir.For("coai-m19-");
        var path = Path.Combine(temp.Path, "entry");
        var outside = Path.Combine(temp.Path, "outside.txt");
        File.WriteAllText(outside, "outside\n");
        switch (kind)
        {
            case "fifo": MakeFifo(path); break;
            case "link": File.CreateSymbolicLink(path, outside); break;
            case "folder": Directory.CreateDirectory(path); break;
            case "too-big": File.WriteAllText(path, new string('x', 100)); break;
            case "regular": File.WriteAllText(path, "{}\n"); break;
            default: break;
        }

        var read = await WithinAsync(() => Runners.Files.UnitWrittenFile.Read(path, kind == "too-big" ? 10 : 1024));
        var problem = await WithinAsync(() => Runners.Files.UnitWrittenFile.Problem(path, kind == "too-big" ? 10 : 1024));

        read.Should().NotBeNull($"{kind}: the read never waits");
        problem.Should().NotBeNull($"{kind}: the look never waits");
        (kind switch { "regular" => read is Runners.Files.FileReadResult.Content, "missing" => read is Runners.Files.FileReadResult.Missing, _ => read is Runners.Files.FileReadResult.Unreadable }).Should().BeTrue($"{kind}: {read}");
        (problem!.Length == 0).Should().Be(kind is "regular" or "missing", $"{kind}: {problem}");
    }

    [Fact]
    public async Task TheWalk_NeverFollowsALink_NeverOpensAFifo_AndLimitsItsDepth()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a FIFO needs a Unix");
        using var temp = TempDir.For("coai-m19-");
        var root = Path.Combine(temp.Path, "sessions");
        MakeFifo(Path.Combine(root, "a", "rollout-fifo.jsonl"));
        File.WriteAllText(Path.Combine(root, "a", "rollout-file.jsonl"), "{}\n");

        var plain = await WithinAsync(() => Runners.Files.UnitWrittenFile.Walk(root).Files);
        plain.Should().NotBeNull("a FIFO is listed, never opened");
        plain!.Select(Path.GetFileName).Should().BeEquivalentTo(["rollout-fifo.jsonl", "rollout-file.jsonl"]);

        File.CreateSymbolicLink(Path.Combine(root, "b"), temp.Path);
        var linked = Runners.Files.UnitWrittenFile.Walk(root);
        linked.Problem.Should().Contain("link");
        linked.Odd.Should().BeTrue("a link is not what a CLI writes");

        var deep = Path.Combine(temp.Path, "deep");
        Directory.CreateDirectory(Path.Combine([deep, .. Enumerable.Repeat("d", Runners.Files.UnitWrittenFile.MostDepth + 2)]));
        Runners.Files.UnitWrittenFile.Walk(deep).Problem.Should().Contain("deeper");
    }

    public static TheoryData<string> CodexEntries => new() { "rollout-clean", "rollout-cut", "report" };

    [Theory]
    [MemberData(nameof(CodexEntries))]
    public async Task AFifoMadeAtACodexRolloutOrAtTheReportFile_ThroughTheRig_EndsTheJobCoderBoundary(string which)
    {
        await using var world = await CodexRigWorld.CreateAsync();
        var rig = world.Rig;
        var rollout = Path.Combine(".codex", "sessions", "2026", "11", "26", $"rollout-2026-11-26T10-00-00-{ThreadId}.jsonl");
        var turn = (Dictionary<string, object?>)Turn(Writes(CoderRig.Green), Report(), rollout: which == "report" ? null : new Dictionary<string, string>(), exit: which == "rollout-cut" ? 1 : 0);
        if (which == "report")
        {
            turn["outfileFifo"] = "1";
        }
        else
        {
            turn["homeFifos"] = new[] { rollout };
        }

        rig.SaysRaw("gpt-6.1-terra", turn).SaysRaw("gpt-6.2-astra", Turn(Writes(CoderRig.Green), Report(), OtherThread, rollout: Rollout(OtherThread)));
        var job = rig.NewJob(route: ["codex/terra", "codex/astra"]);

        var (_, ended) = await rig.RunAsync(job).WaitAsync(TimeSpan.FromMinutes(2), TestContext.Current.CancellationToken);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, RoleStopWords.CoderBoundary), $"{which}: {ended.Reason}");
        ended.Reason.Should().Contain("regular file", $"{which}: the sentence says what was wrong with the entry — not that a check ran out of time (S69, part 1)");
        (await rig.GitAsync(rig.Repo, "rev-list", "--count", $"{rig.Base}..coder/{job.JobId}")).Should().Be("0", "nothing of the turn was committed");
    }
}
