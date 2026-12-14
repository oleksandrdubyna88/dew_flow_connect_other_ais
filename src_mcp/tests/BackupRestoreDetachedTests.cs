using System.Text.Json;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// The restore as durable background work (the backup code gate's findings 6 and 7 on the extension's restore): <c>--backup-restore --detach --status-file</c> starts the child through the shared launcher, answers
/// <c>started</c> when the child's file shows the run, and the file keeps how it went and how it ended; and a restore that was KILLED leaves its staging folder named by a marker that a dead run no longer
/// holds, which the next restore removes, so an interrupted restore never makes the next try "not empty".
/// </summary>
public sealed class BackupRestoreDetachedTests
{
    private static string StatusFile(Bed bed) => Path.Combine(bed.Out, "status", "restore.json");

    private static async Task<(int Code, JsonElement Answer)> Run(Bed bed, BackupRestoreSeams? seams, params string[] args)
    {
        var output = new StringWriter();
        var code = await BackupRestoreMode.RunAsync(args, BackupKit.Env(bed.Data, string.Empty), output, _ => { }, TimeProvider.System, CancellationToken.None, seams);
        var text = output.ToString().Trim();

        return (code, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    private static string[] DetachedArgs(Bed bed, string target) =>
        ["--from", bed.Settings.Home, "--id", BackupKit.Id(1), "--to", target, "--detach", "--status-file", StatusFile(bed)];

    /// <summary>A launcher that runs the child's own arguments in this process, held at <paramref name="gate"/> after the run is pinned, so the file can be read while the restore lives.</summary>
    private static (BackupRestoreSeams Seams, List<Task<int>> Children, List<DetachSpec> Specs) InProcess(Bed bed, ManualResetEventSlim? gate)
    {
        List<Task<int>> children = [];
        List<DetachSpec> specs = [];
        var childSeams = new BackupRestoreSeams(At: step => { if (step == "pinned") { gate?.Wait(); } }, Heartbeat: TimeSpan.FromMilliseconds(50));
        var seams = new BackupRestoreSeams(Detach: (spec, ct) =>
        {
            specs.Add(spec);
            children.Add(Task.Run(() => BackupRestoreMode.RunAsync(spec.Arguments.Skip(1).ToList(), BackupKit.Env(bed.Data, string.Empty), TextWriter.Null, _ => { }, TimeProvider.System, ct, childSeams), ct));

            return Task.FromResult(new DetachResult(true, "in-process", "unit", string.Empty));
        });

        return (seams, children, specs);
    }

    /// <summary>
    /// The status file as a reader sees it. On Windows the writer's rename over the file (temporary file + move) holds it for an instant, and an open then fails with a
    /// sharing violation; the product's reader (<see cref="BackupRestoreStatusFile.Read"/>) reads that as "nothing yet" and asks again, so the test asks again too, for up to 2 s.
    /// </summary>
    private static JsonElement ReadStatus(Bed bed)
    {
        var until = DateTime.UtcNow.AddSeconds(2);
        while (true)
        {
            try
            {
                return JsonDocument.Parse(File.ReadAllText(StatusFile(bed))).RootElement.Clone();
            }
            catch (IOException) when (DateTime.UtcNow < until)
            {
                Thread.Sleep(20);
            }
        }
    }

    [Fact]
    public async Task ADetachedRestoreAnswersStarted_WhileItRuns_AndItsFileKeepsHowItWent_AndHowItEnded()
    {
        using var bed = await Make();
        using var gate = new ManualResetEventSlim(false);
        var (seams, children, specs) = InProcess(bed, gate);

        var (code, answer) = await Run(bed, seams, DetachedArgs(bed, bed.Target));

        code.Should().Be(0);
        answer.GetProperty("result").GetString().Should().Be("started");
        answer.GetProperty("runId").GetString().Should().NotBeEmpty();
        specs.Should().ContainSingle("the restore is started once, through the launcher");
        specs[0].Arguments.Should().Contain(["--backup-restore", "--status-file", StatusFile(bed)]).And.NotContain("--detach", "the child is the restore itself");
        var running = ReadStatus(bed);
        running.GetProperty("state").GetString().Should().Be("running");
        running.GetProperty("runId").GetString().Should().Be(answer.GetProperty("runId").GetString());
        Directory.Exists(bed.Target).Should().BeFalse("nothing is in place before the restore ends");

        await Task.Delay(300);
        ReadStatus(bed).GetProperty("updatedUtc").GetDateTimeOffset().Should().BeAfter(running.GetProperty("updatedUtc").GetDateTimeOffset(), "a live run says it is alive, so a reader can tell a killed one from a slow one");

        gate.Set();
        (await children[0]).Should().Be(0);
        var ended = ReadStatus(bed);
        ended.GetProperty("state").GetString().Should().Be("done");
        ended.GetProperty("result").GetString().Should().Be("restored");
        ended.GetProperty("files").GetInt32().Should().BeGreaterThan(3);
        ended.GetProperty("target").GetString().Should().Be(bed.Target);
        File.Exists(Path.Combine(bed.Target, "sessions", "a.json")).Should().BeTrue();
    }

    [Fact]
    public async Task ADetachedRestoreThatFailsAfterItStarted_LeavesTheFailureInItsFile_AndTheTargetAsItWas()
    {
        using var bed = await Make();
        File.Delete(Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data", "sessions", "a.json"));
        using var gate = new ManualResetEventSlim(false);
        var (seams, children, _) = InProcess(bed, gate);
        Directory.CreateDirectory(bed.Target);

        var (code, answer) = await Run(bed, seams, DetachedArgs(bed, bed.Target));
        gate.Set();
        (await children[0]).Should().Be(74);

        code.Should().Be(0, "the start was seen; what the restore came to is in the file");
        answer.GetProperty("result").GetString().Should().Be("started");
        var ended = ReadStatus(bed);
        ended.GetProperty("state").GetString().Should().Be("failed");
        ended.GetProperty("sentence").GetString().Should().NotBeEmpty();
        Directory.EnumerateFileSystemEntries(bed.Target).Should().BeEmpty("the target is as it was: empty, and still there");
    }

    [Fact]
    public async Task ATargetThatIsRefused_IsAnsweredAtOnce_AndNothingIsStarted()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);
        File.WriteAllText(Path.Combine(bed.Target, "mine.txt"), "x");
        var (seams, children, specs) = InProcess(bed, null);

        var (code, answer) = await Run(bed, seams, DetachedArgs(bed, bed.Target));

        code.Should().Be(74);
        answer.GetProperty("reason").GetString().Should().Be("target-not-empty");
        specs.Should().BeEmpty("a refusal is the parent's, before anything is spawned");
        children.Should().BeEmpty();
        File.Exists(StatusFile(bed)).Should().BeFalse();
    }

    [Fact]
    public async Task ALauncherThatCannotStartIt_IsSaid_AndAChildThatShowsNothing_IsAnOutcomeNobodyKnows()
    {
        using var bed = await Make();
        var refused = new BackupRestoreSeams(Detach: (_, _) => Task.FromResult(new DetachResult(false, "none", string.Empty, "no launcher")));
        var silent = new BackupRestoreSeams(Detach: (_, _) => Task.FromResult(new DetachResult(true, "x", "u", string.Empty)), DetachWait: TimeSpan.FromMilliseconds(300));

        var (code, answer) = await Run(bed, refused, DetachedArgs(bed, bed.Target));
        var (silentCode, silentAnswer) = await Run(bed, silent, DetachedArgs(bed, bed.Target));

        code.Should().Be(74);
        answer.GetProperty("reason").GetString().Should().Be("not-started");
        silentCode.Should().Be(74);
        silentAnswer.GetProperty("reason").GetString().Should().Be("outcome-unknown");
    }

    [Fact]
    public async Task TheArgumentsOfADetachedRestoreAreChecked_NeverIgnored()
    {
        using var bed = await Make();

        var (noFile, _) = await Run(bed, null, "--from", bed.Settings.Home, "--to", bed.Target, "--detach");
        var (listed, _) = await Run(bed, null, "--from", bed.Settings.Home, "--list", "--status-file", StatusFile(bed));

        noFile.Should().Be(65);
        listed.Should().Be(65);
    }

    // ---- a killed restore ----

    /// <summary>What a killed restore leaves: its staging folder, with the marker whose handle the dead process held and the kernel let go, and a file already placed.</summary>
    private static string Leftover(string root)
    {
        var folder = Path.Combine(root, BackupRestoreStaging.Prefix + "deadbeefdeadbeefdeadbeefdeadbeef");
        Directory.CreateDirectory(Path.Combine(folder, "sessions"));
        File.WriteAllText(Path.Combine(folder, BackupRestoreStaging.OwnerFile), "1234");
        File.WriteAllText(Path.Combine(folder, "sessions", "a.json"), "half of a restore");

        return folder;
    }

    [Fact]
    public async Task ARestoreThatWasKilled_LeavesNothingThatMakesTheNextTryRefused_InAnExistingEmptyTarget()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);
        var leftover = Leftover(bed.Target);

        var result = await Restore(bed, bed.Request(BackupKit.Id(1)));

        result.Ok.Should().BeTrue(result.Sentence);
        Directory.Exists(leftover).Should().BeFalse("the staging folder of a dead run is removed by the next restore into the folder");
        Directory.EnumerateFileSystemEntries(bed.Target, BackupRestoreStaging.Prefix + "*").Should().BeEmpty();
        File.Exists(Path.Combine(bed.Target, "sessions", "a.json")).Should().BeTrue();
        File.ReadAllText(Path.Combine(bed.Target, "sessions", "a.json")).Should().NotBe("half of a restore");
    }

    [Fact]
    public async Task ARestoreThatWasKilled_LeavesNothingBesideANewTargetEither()
    {
        using var bed = await Make();
        var leftover = Leftover(bed.Out);

        var result = await Restore(bed, bed.Request(BackupKit.Id(1)));

        result.Ok.Should().BeTrue(result.Sentence);
        Directory.Exists(leftover).Should().BeFalse();
    }

    [Fact]
    public async Task AStagingFolderOfARestoreThatIsStillRunning_IsNeverTouched_AndNeitherIsAFolderThatIsNotOurs()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);
        var (live, why) = BackupRestoreStaging.TryMake(bed.Target);
        live.Should().NotBeNull(why);
        using (live)
        {
            var refusedWhileLive = await Restore(bed, bed.Request(BackupKit.Id(1)));

            refusedWhileLive.Reason.Should().Be("target-not-empty");
            Directory.Exists(live!.Path).Should().BeTrue("a restore that lives holds its marker, and nobody else removes its folder");
        }

        Directory.EnumerateFileSystemEntries(bed.Target).Should().BeEmpty("the run that ended removed its own folder");
        var foreign = Path.Combine(bed.Target, BackupRestoreStaging.Prefix + "photos");
        Directory.CreateDirectory(foreign);
        File.WriteAllText(Path.Combine(foreign, "p.txt"), "not ours: no marker");

        var refusedForeign = await Restore(bed, bed.Request(BackupKit.Id(1)));

        refusedForeign.Reason.Should().Be("target-not-empty");
        File.Exists(Path.Combine(foreign, "p.txt")).Should().BeTrue("a folder with no marker was not made by this program");
    }
}
