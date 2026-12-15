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

    // ---------- d1: the file ----------

    [Fact]
    public void D1_APendingResolution_IsTheFileWorkPendingTask_InTheRunsJobFolder_WithEveryField()
    {
        var pending = Pending();

        pending.Write(Round()).Should().BeEmpty();

        var file = pending.PendingFile(Task1);
        file.Should().StartWith(PendingDir + Path.DirectorySeparatorChar).And.EndWith(".json");
        File.Exists(file).Should().BeTrue();
        using var json = JsonDocument.Parse(File.ReadAllText(file));
        var root = json.RootElement;
        root.GetProperty("task").GetString().Should().Be(Task1);
        root.GetProperty("branch").GetString().Should().Be("coder/r20261201080000-0a1b2c3d");
        root.GetProperty("commit").GetString().Should().Be(Sha);
        root.GetProperty("session").GetString().Should().Be("s-1234");
        root.GetProperty("round").GetInt32().Should().Be(1);
        root.GetProperty("verdict").GetString().Should().Be("revise");
        root.GetProperty("at").GetString().Should().Be(Start.ToString("O"));
        root.GetProperty("findings").EnumerateArray().Select(f => (f.GetProperty("id").GetString(), f.GetProperty("severity").GetString(), f.GetProperty("title").GetString()))
            .Should().Equal(("f1", "major", "The null case is not handled"), ("f2", "minor", "A name is unclear"));
        root.GetProperty("resolver").GetProperty("attempts").GetArrayLength().Should().Be(0);
        root.GetProperty("resolver").GetProperty("lastAnswer").GetString().Should().BeEmpty();

        var read = pending.Read(Task1)!;
        read.Should().BeEquivalentTo(Round());
    }

    [Fact]
    public void D1_TheResolversState_IsKept_TheAttemptsAndTheLastAnswer()
    {
        var pending = Pending();
        pending.Write(Round()).Should().BeEmpty();

        pending.Update(Task1, current => current with
        {
            Resolver = new ResolverState([new ResolverAttempt("r20261201080100-aabbccdd", Start.ToString("O"), string.Empty, string.Empty)], "output-invalid: id-twice", Start.ToString("O")),
        }).Should().BeTrue();

        var read = pending.Read(Task1)!;
        read.Resolver.Attempts.Should().ContainSingle().Which.JobId.Should().Be("r20261201080100-aabbccdd");
        read.Resolver.LastAnswer.Should().Be("output-invalid: id-twice");
        read.Resolver.FirstAskedAt.Should().Be(Start.ToString("O"));
        Pending().Update(Task2, current => current).Should().BeFalse("a task with no pending file has nothing to update");
    }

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

    [Fact]
    public void D1_ATaskNameOver200Characters_IsRefused()
    {
        var long8 = "epoch-3/e5-" + new string('a', 150) + "/s4-gate/t1-" + new string('b', 60);

        PendingResolutions.IsTask(long8).Should().BeFalse();
        PendingResolutions.IsTask(Task1).Should().BeTrue();
    }

    [Fact]
    public void D1_AWrite_IsATemporaryFileAndARename_AReaderSeesTheWholeOfAVersionOrNone_AndNoTemporaryFileStays()
    {
        // The reader runs on a thread of its own, not the thread pool: on a loaded Windows runner the pool can hold the queued reader back until the writer is
        // finished, and a reader that never began proved nothing ("reads 0"). The writer starts only when the reader has made a read, and goes on until
        // it has made MinReadsAmongWrites more among the writes, so the test says what it proves: reads that overlapped the renames.
        const int MinReadsAmongWrites = 20;
        var pending = Pending();
        pending.Write(Round()).Should().BeEmpty();
        var torn = 0;
        var reads = 0;
        var stop = 0;
        using var began = new ManualResetEventSlim();
        var reader = new Thread(() =>
        {
            var other = Pending();
            while (Volatile.Read(ref stop) == 0)
            {
                if (other.Read(Task1) is null)
                {
                    Interlocked.Increment(ref torn);
                }

                Interlocked.Increment(ref reads);
                began.Set();
            }
        })
        { IsBackground = true, Name = "pending-reader" };
        reader.Start();
        began.Wait(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken).Should().BeTrue("the reader began");

        var readsBeforeWrites = Volatile.Read(ref reads);
        var deadline = System.Diagnostics.Stopwatch.StartNew();
        for (var round = 1; round <= 150 || (Volatile.Read(ref reads) - readsBeforeWrites < MinReadsAmongWrites && deadline.Elapsed < TimeSpan.FromSeconds(60)); round++)
        {
            pending.Write(Round(round: round, findings: [.. Enumerable.Range(1, 40).Select(i => new PendingFinding($"f{i}", "minor", new string('t', 200)))])).Should().BeEmpty();
        }

        Volatile.Write(ref stop, 1);
        reader.Join(TimeSpan.FromSeconds(60)).Should().BeTrue("the reader ended");

        (reads - readsBeforeWrites).Should().BeGreaterThanOrEqualTo(MinReadsAmongWrites, "the reader read while the renames went on");
        torn.Should().Be(0, "a rename shows a reader the whole of a version or none of it");
        Directory.EnumerateFiles(PendingDir).Should().ContainSingle().Which.Should().EndWith(".json");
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

    [Fact]
    public async Task P3_AWriteThatIsRefused_NeverStartsTheWait()
    {
        var waited = false;

        var refused = async () => await Pending().WaitingAsync<int>(Round("not a task"), () =>
        {
            waited = true;

            return System.Threading.Tasks.Task.FromResult(0);
        });

        await refused.Should().ThrowAsync<ArgumentException>();
        waited.Should().BeFalse();
    }

    [Fact]
    public void D2_List_ReadsEveryPendingFileOfTheRun_InTheOrderOfTheirNames()
    {
        var pending = Pending();
        pending.Write(Round(Task2)).Should().BeEmpty();
        pending.Write(Round(Task1)).Should().BeEmpty();

        var list = pending.List();

        list.Pending.Select(p => p.Task).Should().Equal(Task1, Task2);
        list.NotReadable.Should().BeEmpty();
    }

    [Theory]
    [InlineData(RoleJobStates.Succeeded)]
    [InlineData(RoleJobStates.Lost)]
    [InlineData(RoleJobStates.Cancelled)]
    public void D2_ARunThatIsOverOrLost_IsListedAllTheSame(string state)
    {
        using var world = new RoleJobWorld();
        var job = world.NewJob();
        var pending = new PendingResolutions(world.Store.FolderOf(job.JobId)!.Location, _clock);
        pending.Write(Round()).Should().BeEmpty();
        pending.Close(Task2, ResolvedBy.Main, [], []).Should().BeOfType<CloseResult.NothingPending>();
        pending.Write(Round(Task2, 3)).Should().BeEmpty();
        pending.Close(Task2, ResolvedBy.Main, [], []).Should().BeOfType<CloseResult.Closed>();
        world.Store.Change(job.JobId, current => current with { State = state }).Should().BeOfType<RoleJobWrite.Written>();
        world.Store.Read(job.JobId)!.State.Should().Be(state);

        var again = new PendingResolutions(world.Store.FolderOf(job.JobId)!.Location, _clock);

        again.List().Pending.Select(p => p.Task).Should().Equal(Task1);
        again.Resolved().Resolved.Select(r => (r.Task, r.Round)).Should().Equal((Task2, 3));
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

    // ---------- d4: the resolution record, then the removal ----------

    [Fact]
    public void D4_Close_WritesTheRecordFirst_AsATemporaryFileAndARename_ThenRemovesThePendingFile()
    {
        var pending = Pending();
        pending.Write(Round(round: 2)).Should().BeEmpty();
        var order = new List<string>();
        var closing = Pending(step =>
        {
            order.Add(step);
            if (step == "record-written")
            {
                File.Exists(pending.ResolvedFile(Task1, 2)).Should().BeTrue("the record is on the disk");
                File.Exists(pending.PendingFile(Task1)).Should().BeTrue("and the pending file is still there");
                Directory.EnumerateFiles(ResolvedDir, "*.tmp").Should().BeEmpty("the record was moved into place, not written in place");
            }
        });

        var closed = closing.Close(Task1, ResolvedBy.Main, Decisions(), []).Should().BeOfType<CloseResult.Closed>().Subject;

        order.Should().Equal("before-record", "record-written", "pending-removed");
        File.Exists(pending.PendingFile(Task1)).Should().BeFalse();
        closed.Record.Should().BeEquivalentTo(new ResolutionRecord(Task1, 2, "main", Start.ToString("O"), "coder/r20261201080000-0a1b2c3d", Sha, "s-1234", Decisions(), []));
        Path.GetFileName(pending.ResolvedFile(Task1, 2)).Should().EndWith("t1-task-gate-2.json");
        using var json = JsonDocument.Parse(File.ReadAllText(pending.ResolvedFile(Task1, 2)));
        json.RootElement.GetProperty("by").GetString().Should().Be("main");
        json.RootElement.GetProperty("decisions").GetArrayLength().Should().Be(2);
        json.RootElement.GetProperty("open").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public void D4_ForGoodEnough_TheRecordNamesEachFindingThatIsOpen_AndNoDecisionRejectsIt()
    {
        var pending = Pending();
        pending.Write(Round()).Should().BeEmpty();

        var closed = pending.Close(Task1, ResolvedBy.GoodEnough, [], Findings()).Should().BeOfType<CloseResult.Closed>().Subject;

        closed.Record.By.Should().Be("good_enough");
        closed.Record.Open.Select(f => f.Id).Should().Equal("f1", "f2");
        closed.Record.Decisions.Should().BeEmpty("an open finding is never recorded as rejected");
        pending.Resolved().Resolved.Single().Open.Select(f => f.Title).Should().Equal("The null case is not handled", "A name is unclear");
    }

    [Fact]
    public void D4_AGoodEnoughThatNamesNoOpenFinding_OrAFindingThatIsNotInTheRound_IsRefused_AndNothingChanges()
    {
        var pending = Pending();
        pending.Write(Round()).Should().BeEmpty();

        pending.Close(Task1, ResolvedBy.GoodEnough, [], []).Should().BeOfType<CloseResult.Refused>();
        pending.Close(Task1, ResolvedBy.GoodEnough, [], [new("f9", "major", "x")]).Should().BeOfType<CloseResult.Refused>();
        pending.Close(Task1, ResolvedBy.Main, [new("f9", "accept", "x")], []).Should().BeOfType<CloseResult.Refused>();
        pending.Close(Task1, "someone", [], []).Should().BeOfType<CloseResult.Refused>();

        File.Exists(pending.PendingFile(Task1)).Should().BeTrue();
        Directory.Exists(ResolvedDir).Should().BeFalse();
    }

    [Fact]
    public void D4_ACloseOfAFileThatIsGone_IsNotAnError()
    {
        var pending = Pending();

        pending.Close(Task1, ResolvedBy.Main, [], []).Should().BeOfType<CloseResult.NothingPending>();
        pending.Write(Round()).Should().BeEmpty();
        pending.Close(Task1, ResolvedBy.Main, Decisions(), []).Should().BeOfType<CloseResult.Closed>();
        pending.Close(Task1, ResolvedBy.Resolver, Decisions(), []).Should().BeOfType<CloseResult.NothingPending>("the pending file is gone: a second close finds nothing and writes nothing");
        pending.Resolved().Resolved.Should().ContainSingle().Which.By.Should().Be("main", "the first record stands");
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

    [Fact]
    public void D4_AFileWhoseContentNamesAnotherTaskThanItsName_IsNotReadable()
    {
        var pending = Pending();
        Directory.CreateDirectory(PendingDir);
        File.WriteAllText(pending.PendingFile(Task1), JsonSerializer.Serialize(Round(Task2), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

        pending.List().NotReadable.Should().ContainSingle();
        pending.Read(Task1).Should().BeNull();
    }

    [Fact]
    public void D4_AFileOverTheSizeLimit_IsNotReadable_AndALinkIsNeverFollowed()
    {
        var pending = Pending();
        Directory.CreateDirectory(PendingDir);
        File.WriteAllText(pending.PendingFile(Task1), new string(' ', PendingResolutions.MaxFileBytes + 1));
        var outside = Path.Combine(_run.Path, "outside.json");
        File.WriteAllText(outside, JsonSerializer.Serialize(Round(Task2), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        File.CreateSymbolicLink(pending.PendingFile(Task2), outside);

        var list = pending.List();

        list.Pending.Should().BeEmpty();
        list.NotReadable.Should().HaveCount(2);
        File.Exists(outside).Should().BeTrue("a link is not followed and its target is not touched");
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

    [Fact]
    public void P8_TheSecondCloseOfTheSameRound_BeforeAnyReaderRemovedTheFile_IsAlreadyResolved_AndTheRecordIsTheFirstOne()
    {
        Pending().Write(Round()).Should().BeEmpty();
        var ending = Pending(step =>
        {
            if (step == "record-written")
            {
                throw new ProcessEnded("between the record and the removal");
            }
        });
        ((Action)(() => ending.Close(Task1, ResolvedBy.GoodEnough, [], Findings()))).Should().Throw<ProcessEnded>();

        var second = Pending().Close(Task1, ResolvedBy.Main, Decisions(), []);

        second.Should().BeOfType<CloseResult.AlreadyResolved>().Which.Record.By.Should().Be("good_enough");
        Pending().Resolved().Resolved.Should().ContainSingle();
        File.Exists(Pending().PendingFile(Task1)).Should().BeFalse();
    }

    [Fact]
    public void P8_AProcessThatEndsBeforeTheRecordIsWritten_LeavesTheRoundPending()
    {
        Pending().Write(Round()).Should().BeEmpty();
        var ending = Pending(step =>
        {
            if (step == "before-record")
            {
                throw new ProcessEnded("before the record");
            }
        });
        ((Action)(() => ending.Close(Task1, ResolvedBy.Main, Decisions(), []))).Should().Throw<ProcessEnded>();

        var restarted = Pending();

        restarted.List().Pending.Should().ContainSingle().Which.Task.Should().Be(Task1);
        restarted.Resolved().Resolved.Should().BeEmpty();
        Directory.Exists(ResolvedDir).Should().BeFalse("not even the folder: nothing of the record was made");
        restarted.Close(Task1, ResolvedBy.Main, Decisions(), []).Should().BeOfType<CloseResult.Closed>("the restart can resolve it");
        restarted.List().Pending.Should().BeEmpty();
    }

    [Fact]
    public void P8_ARecordThatDoesNotParse_IsNotTakenForTheRoundBeingResolved()
    {
        var pending = Pending();
        pending.Write(Round()).Should().BeEmpty();
        Directory.CreateDirectory(ResolvedDir);
        File.WriteAllText(pending.ResolvedFile(Task1, 1), "{ half a record");

        pending.List().Pending.Should().ContainSingle("a record that cannot be read does not resolve the round");
        File.Exists(pending.PendingFile(Task1)).Should().BeTrue();
        pending.Resolved().NotReadable.Should().ContainSingle().Which.Should().Be(Path.GetFileName(pending.ResolvedFile(Task1, 1)));
        pending.Close(Task1, ResolvedBy.Main, Decisions(), []).Should().BeOfType<CloseResult.NotReadable>();
    }

    [Fact]
    public void D5_Resolved_ListsTheRecordsOfTheRun_InTheOrderOfTheirNames_AndNamesTheOnesItCannotRead()
    {
        var pending = Pending();
        pending.Write(Round(Task2)).Should().BeEmpty();
        pending.Close(Task2, ResolvedBy.Main, [], []).Should().BeOfType<CloseResult.Closed>();
        pending.Write(Round(Task1, 2)).Should().BeEmpty();
        pending.Close(Task1, ResolvedBy.Resolver, Decisions(), []).Should().BeOfType<CloseResult.Closed>();
        File.WriteAllText(Path.Combine(ResolvedDir, "stray.txt"), "x");
        File.WriteAllText(Path.Combine(ResolvedDir, "nonsense.json"), "{}");

        var resolved = pending.Resolved();

        resolved.Resolved.Select(r => (r.Task, r.Round, r.By)).Should().Equal((Task1, 2, "resolver"), (Task2, 1, "main"));
        resolved.NotReadable.Should().Equal("nonsense.json");
    }
}
