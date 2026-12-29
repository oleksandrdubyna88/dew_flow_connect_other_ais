using System.Text.Json;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s4 t2 — the pending resolutions of a run (spec F). d1: the file of a round that awaits its resolve, its shape, the strict task name and the temporary file with its rename; d2 (P3): the file is on the disk before anything
/// waits, and a run that is over or lost is listed all the same; d3: the texts go through the redaction pass; d4 (plan gate F4): the resolution record is written, with a temporary file and a rename, BEFORE the pending file goes; d5 (P8): a process
/// that ends between the two leaves both, and the restart resolves and counts the round once. A job folder and its files only: no model, no data folder of the person.
/// </summary>
public sealed class APendingResolutionIsPersistedTests : IDisposable
{
    private const string Task1 = "epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task-gate";
    private const string Task2 = "epoch-3/e5-work-scheduler/s4-gate-and-resolver/t2-pending-resolutions";
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    private static readonly DateTimeOffset Start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly TempDir _run = TempDir.For("coai-pending-run-");
    private readonly ManualClock _clock = new(Start);

    public void Dispose() => _run.Dispose();

    private PendingResolutions Pending(Action<string>? step = null) => new(_run.Path, _clock) { Step = step ?? (_ => { }) };

    private static IReadOnlyList<PendingFinding> Findings() =>
    [
        new("f1", "major", "The null case is not handled"),
        new("f2", "minor", "A name is unclear"),
    ];

    private static PendingResolution Round(string task = Task1, int round = 1, IReadOnlyList<PendingFinding>? findings = null) =>
        new(task, "coder/r20261201080000-0a1b2c3d", Sha, "s-1234", round, "revise", findings ?? Findings(), Start.ToString("O"), ResolverState.None, "Scope: make the gate");

    private static ResolvedDecision[] Decisions() => [new("f1", "accept", "the null check is missing"), new("f2", "reject", "a style choice")];

    private string PendingDir => Path.Combine(_run.Path, "work", "pending");

    private string ResolvedDir => Path.Combine(_run.Path, "work", "resolved");

    private sealed class ProcessEnded(string where) : Exception($"the process ended at {where}");

    [Theory]
    [InlineData("")]
    [InlineData("t1-task-gate")]
    [InlineData("../t1-task-gate")]
    [InlineData("epoch-3/e5-work-scheduler/s4-gate-and-resolver/../../../x")]
    [InlineData("epoch-3/e5-work-scheduler/s4-gate-and-resolver/T1-Task")]
    [InlineData("epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task\n")]
    [InlineData("/epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task")]
    [InlineData("epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task/")]
    [InlineData("epoch-3\\e5-work-scheduler\\s4-gate-and-resolver\\t1-task")]
    [InlineData("epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task.json")]
    [InlineData("epoch-x/e5-work-scheduler/s4-gate-and-resolver/t1-task")]
    [InlineData("epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task/extra")]
    public void D1_TheTaskNameInThePath_HasTheStrictShape_AndAnotherIsRefusedBeforeAnyFile(string task)
    {
        var pending = Pending();

        PendingResolutions.IsTask(task).Should().BeFalse();
        pending.Write(Round(task)).Should().NotBeEmpty("a task of another shape is refused with a sentence");
        pending.Read(task).Should().BeNull();
        pending.Close(task, ResolvedBy.Main, [], []).Should().BeOfType<CloseResult.Refused>();
        Directory.Exists(Path.Combine(_run.Path, "work")).Should().BeFalse("nothing was made for a name that is not a task");
        new Func<string>(() => pending.PendingFile(task)).Should().Throw<ArgumentException>();
    }

    // ---------- d2: P3, the file is there before anything waits ----------

    [Fact]
    public async Task P3_TheFile_IsOnTheDisk_BeforeTheFirstWait_AndAProcessThatEndsThereLosesNothing()
    {
        var first = Pending();
        var seen = false;

        var ended = async () => await first.WaitingAsync<int>(Round(), () =>
        {
            seen = File.Exists(first.PendingFile(Task1));
            throw new ProcessEnded("the first wait");
        });
        (await ended.Should().ThrowAsync<ProcessEnded>()).Which.Message.Should().Contain("first wait");

        seen.Should().BeTrue("the wait began with the file on the disk");
        var afterRestart = Pending().List();
        afterRestart.Pending.Should().ContainSingle().Which.Round.Should().Be(1);
        afterRestart.Pending[0].Findings.Select(f => f.Id).Should().Equal("f1", "f2");
    }

    // ---------- d3: the redaction pass ----------

    [Fact]
    public void D3_TheTexts_GoThroughTheRedactionPass_BeforeTheWrite_ANoteOfTheClaudePoolIsNotInAnyFile()
    {
        var token = KeyWorld.Token("p");
        var findings = new PendingFinding[] { new("f1", "major", "The key is printed: " + token), new("f2", "minor", $"Authorization: Bearer {token} is logged") };
        var pending = Pending();
        pending.Write(Round(findings: findings) with { Scope = "The scope names " + token, Resolver = new ResolverState([], "answer " + token, string.Empty) }).Should().BeEmpty();
        pending.Close(Task1, ResolvedBy.Resolver, [new("f1", "accept", "the key " + token + " is real"), new("f2", "reject", "no")], []).Should().BeOfType<CloseResult.Closed>();
        pending.Write(Round(Task2, findings: findings)).Should().BeEmpty();
        pending.Close(Task2, ResolvedBy.GoodEnough, [], findings).Should().BeOfType<CloseResult.Closed>();
        pending.Write(Round(Task2, 2, findings)).Should().BeEmpty();

        foreach (var file in Directory.EnumerateFiles(_run.Path, "*", SearchOption.AllDirectories))
        {
            File.ReadAllText(file).Should().NotContain(KeyWorld.Sentinel, $"{Path.GetFileName(file)} is written from findings that hold a key of the pool");
        }

        pending.Read(Task2)!.Findings[0].Title.Should().Contain("[redacted]");
        pending.Resolved().Resolved.SelectMany(r => r.Open.Select(f => f.Title)).Should().OnlyContain(title => !title.Contains(KeyWorld.Sentinel));
    }

    [Fact]
    public void D4_AFileThatDoesNotParse_IsListedAsNotReadableWithItsName_AndIsNeverDropped()
    {
        var pending = Pending();
        pending.Write(Round(Task1)).Should().BeEmpty();
        var broken = pending.PendingFile(Task2);
        File.WriteAllText(broken, "{ this is not json");
        File.WriteAllText(Path.Combine(PendingDir, "notes.txt"), "a stray file");
        File.WriteAllText(Path.Combine(PendingDir, "not a task.json"), "{}");
        File.WriteAllText(pending.PendingFile("epoch-3/e5-work-scheduler/s4-gate-and-resolver/t3-resolver-contract"), JsonSerializer.Serialize(Round(Task1)) + "x");

        var list = pending.List();

        list.Pending.Select(p => p.Task).Should().Equal(Task1);
        list.NotReadable.Should().BeEquivalentTo(
            [Path.GetFileName(broken), "not a task.json", Path.GetFileName(pending.PendingFile("epoch-3/e5-work-scheduler/s4-gate-and-resolver/t3-resolver-contract"))]);
        File.Exists(broken).Should().BeTrue("a file that does not parse is never dropped");
        pending.Close(Task2, ResolvedBy.Main, [], []).Should().BeOfType<CloseResult.NotReadable>().Which.Name.Should().Be(Path.GetFileName(broken));
        File.ReadAllText(broken).Should().Be("{ this is not json");
        Directory.Exists(ResolvedDir).Should().BeFalse("nothing is recorded for a round nobody could read");
    }

    // ---------- d5: P8 ----------

    [Fact]
    public void P8_AProcessThatEndsAfterTheRecordAndBeforeTheRemoval_LeavesBoth_AndTheRestartResolvesTheRoundOnce()
    {
        Pending().Write(Round()).Should().BeEmpty();
        var ending = Pending(step =>
        {
            if (step == "record-written")
            {
                throw new ProcessEnded("between the record and the removal");
            }
        });

        var ended = () => ending.Close(Task1, ResolvedBy.GoodEnough, [], Findings());
        ended.Should().Throw<ProcessEnded>();

        var restarted = Pending();
        File.Exists(restarted.PendingFile(Task1)).Should().BeTrue("both files are left");
        File.Exists(restarted.ResolvedFile(Task1, 1)).Should().BeTrue();

        var list = restarted.List();

        list.Pending.Should().BeEmpty("the round is not pending: its record is there");
        File.Exists(restarted.PendingFile(Task1)).Should().BeFalse("the pending file is removed by the next reader");
        var resolved = restarted.Resolved().Resolved.Should().ContainSingle().Subject;
        resolved.By.Should().Be("good_enough");
        resolved.Open.Select(f => f.Id).Should().Equal(["f1", "f2"], "a good_enough record still names its open findings");

        // not resolved, and not counted, a second time
        restarted.Close(Task1, ResolvedBy.Resolver, Decisions(), []).Should().BeOfType<CloseResult.NothingPending>("the pending file is gone and the record is the first one");
        restarted.Write(Round()).Should().NotBeEmpty("the round has its record: it is not made pending again");
        restarted.Resolved().Resolved.Should().ContainSingle().Which.By.Should().Be("good_enough");
        restarted.List().Pending.Should().BeEmpty();
    }
}
