using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t2, DoD d4 (<c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t2-run-store-and-request/task.yaml</c>): the run's own files — <c>work/run.json</c> and one file for each task in the run's job folder — with the id of each child job written before that job is started; each write is
/// a temporary file and a rename and goes through the fence; a new process reads the same state (line 6 of "clean").
/// </summary>
public sealed class AWorkRunStoreTests
{
    private const string Head = "1111111111111111111111111111111111111111";

    private static readonly string Node1 = WorkRunPlan.Node("t1-a");

    private static readonly string Node2 = WorkRunPlan.Node("t2-b");

    private static WorkRunRecord Run(string head = Head, string end = "") =>
        new("r20261201100000-0a0b0c0d", "/repo", "0123456789abcdef", "plan", "plan/epoch-1/e1-core/epic.yaml", "epoch-1/e1-core", "refs/heads/work/demo/epoch-1", Head, 2, 480, "/data", "2026-12-01T10:00:00.0000000+00:00", head, end, string.Empty, []);

    private static WorkTaskRecord Rec(string node, string state = S.Waiting, string child = "") => new(node, state, string.Empty, child, string.Empty, 0, string.Empty, string.Empty, string.Empty, []);

    private sealed class World : IDisposable
    {
        private readonly RoleJobWorld _jobs = new();

        public World()
        {
            Job = _jobs.NewJob(role: "work");
            Lease = _jobs.Store.TryTake(Job.JobId)!;
            Fence = WorkFence.For(Lease);
            Folder = TempDir.For("coai-runstore-");
            Store = new WorkRunStore(Folder.Path);
        }

        public RoleJobRecord Job { get; }

        public RoleLease Lease { get; }

        public WorkFence Fence { get; }

        public TempDir Folder { get; }

        public WorkRunStore Store { get; }

        public RoleJobStore Jobs => _jobs.Store;

        public void Dispose()
        {
            Lease.Dispose();
            Folder.Dispose();
            _jobs.Dispose();
        }
    }

    [Fact]
    public void D4_TheStartWritesRunJsonAndOneFileForEachTask_AndANewStoreReadsTheSameState()
    {
        using var world = new World();
        world.Store.WriteStart(Run(), [Rec(Node1), Rec(Node2)]);

        var read = new WorkRunStore(world.Folder.Path).Read();

        var found = read.Should().BeOfType<WorkRunRead.Found>().Subject;
        found.Run.Should().BeEquivalentTo(Run());
        found.Tasks.Select(task => task.Node).Should().Equal(Node1, Node2);
        File.Exists(Path.Combine(world.Folder.Path, "work", "run.json")).Should().BeTrue();
        Directory.GetFiles(Path.Combine(world.Folder.Path, "work", "tasks")).Should().HaveCount(2);
    }

    [Fact]
    public void D4_AFolderWithNoRunJson_IsAbsent_NotAFault()
    {
        using var world = new World();

        world.Store.Read().Should().BeOfType<WorkRunRead.Absent>();
    }

    [Fact]
    public void D4_TheIdOfAChildJob_IsInTheTasksFile_BeforeThatJobIsStarted()
    {
        using var world = new World();
        world.Store.WriteStart(Run(), [Rec(Node1)]);
        var child = "r20261201100001-aabbccdd";

        // the loop's order: the file first, the start after it
        world.Store.SaveTask(world.Fence, Rec(Node1, S.Running, child)).Should().BeEmpty();
        var startedAfter = new WorkRunStore(world.Folder.Path).Read().Should().BeOfType<WorkRunRead.Found>().Subject.Tasks.Single();

        startedAfter.ChildJobId.Should().Be(child, "a process that dies after the start leaves the child's id in the file");
        startedAfter.State.Should().Be(S.Running);
    }

    [Fact]
    public void D4_TheStateIsRestoredFromTheFiles_ToTheSameTasksAndHead()
    {
        using var world = new World();
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3));
        var graph = plan.Graph(WorkRunPlan.Epoch);
        var state = WorkRunState.Start(graph, new HashSet<string>(), Head);
        state = ((WorkTransition.Moved)state.Apply(new WorkEvent.Started(Node1, "r20261201100001-aabbccdd"))).State;
        world.Store.WriteStart(Run(), state.Tasks.Select(WorkTaskRecord.Of));
        world.Store.SaveTask(world.Fence, WorkTaskRecord.Of(state.Task(Node1)!)).Should().BeEmpty();

        var found = (WorkRunRead.Found)world.Store.Read();
        var restored = WorkRunStore.Restore(graph, found.Run, found.Tasks);

        restored.Tasks.Should().Equal(state.Tasks);
        restored.Head.Should().Be(Head);
        restored.Outcome.Should().Be("running");
    }

    [Fact]
    public async Task D4_AWriteIsATemporaryFileAndARename_NoTempFileIsLeft_AndAReaderNeverSeesHalfAFile()
    {
        using var world = new World();
        world.Store.WriteStart(Run(), [Rec(Node1)]);
        var stop = false;
        var halves = 0;
        var reads = 0;
        var reader = Task.Run(() =>
        {
            while (!Volatile.Read(ref stop))
            {
                var read = world.Store.Read();
                reads++;
                if (read is WorkRunRead.Unreadable)
                {
                    halves++;
                }
            }
        }, TestContext.Current.CancellationToken);
        SpinWait.SpinUntil(() => Volatile.Read(ref reads) > 0, TimeSpan.FromSeconds(30)).Should().BeTrue("the reader is running before the first write, so a busy runner cannot finish the writes before it starts");

        for (var step = 0; step < 150; step++)
        {
            world.Store.Save(world.Fence, Run(head: new string((char)('a' + (step % 6)), 40))).Should().BeEmpty();
            world.Store.SaveTask(world.Fence, Rec(Node1, S.Running, "r20261201100001-aabbccdd") with { Reason = new string('x', 5000 + step) }).Should().BeEmpty();
        }

        Volatile.Write(ref stop, true);
        await reader;

        reads.Should().BeGreaterThan(0);
        halves.Should().Be(0, "a reader sees the old file or the new one, never half of one");
        Directory.GetFiles(world.Folder.Path, "*", SearchOption.AllDirectories).Should().OnlyContain(file => !file.EndsWith(".tmp", StringComparison.Ordinal) && !file.Contains(".tmp", StringComparison.Ordinal));
    }

    [Fact]
    public void D4_EveryWriteGoesThroughTheFence_ARunThatLostItsLeaseWritesNothing()
    {
        using var world = new World();
        world.Store.WriteStart(Run(), [Rec(Node1)]);
        var before = (File.ReadAllText(world.Store.RunFile), File.ReadAllText(world.Store.TaskFile(Node1)));
        world.Jobs.BumpGeneration(world.Job.JobId).Should().BeGreaterThan(0, "somebody took the job over");

        var run = world.Store.Save(world.Fence, Run(head: new string('f', 40)));
        var task = world.Store.SaveTask(world.Fence, Rec(Node1, S.Running, "r20261201100001-aabbccdd"));

        run.Should().Contain("run.json was not written").And.Contain("does not hold its job");
        task.Should().Contain("was not written").And.Contain("does not hold its job");
        (File.ReadAllText(world.Store.RunFile), File.ReadAllText(world.Store.TaskFile(Node1))).Should().Be(before, "no file changed");
        world.Fence.Lost.Should().BeTrue();
    }

    [Fact]
    public void D4_ATaskNameThatIsNotATaskNode_IsRefused_BeforeAnyFileIsMade()
    {
        using var world = new World();

        world.Store.SaveTask(world.Fence, Rec("../../etc/passwd")).Should().Contain("not a task node");
        Directory.Exists(Path.Combine(world.Folder.Path, "work")).Should().BeFalse();
        FluentActions.Invoking(() => world.Store.TaskFile("a/b")).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void D4_AFileThatIsNotStrict_IsNamedUnreadable_AndNothingIsGuessed()
    {
        using var world = new World();
        world.Store.WriteStart(Run(), [Rec(Node1)]);
        var good = File.ReadAllText(world.Store.RunFile);
        var cases = new Dictionary<string, string>
        {
            ["an unknown member"] = good.Replace("\"workId\"", "\"extra\": 1, \"workId\"", StringComparison.Ordinal),
            ["a member twice"] = good.Replace("\"workId\"", "\"workId\": \"x\", \"workId\"", StringComparison.Ordinal),
            ["a null member"] = good.Replace("\"head\": \"1111111111111111111111111111111111111111\"", "\"head\": null", StringComparison.Ordinal),
            ["not JSON"] = "{ not json",
            ["too big"] = new string(' ', WorkRunStore.MaxFileBytes + 10) + good,
        };

        foreach (var (name, text) in cases)
        {
            File.WriteAllText(world.Store.RunFile, text);

            var read = world.Store.Read();

            read.Should().BeOfType<WorkRunRead.Unreadable>($"a file with {name} is no run file").Which.Name.Should().Be("run.json");
        }
    }

    [Fact]
    public void D4_ATaskFileThatNamesAnotherTaskThanItsName_IsNamedUnreadable()
    {
        using var world = new World();
        world.Store.WriteStart(Run(), [Rec(Node1), Rec(Node2)]);
        File.Copy(world.Store.TaskFile(Node1), world.Store.TaskFile(Node2), overwrite: true);

        var read = world.Store.Read();

        read.Should().BeOfType<WorkRunRead.Unreadable>().Which.Name.Should().EndWith("t2-b.json");
    }

    [Fact]
    public void D4_ALinkInPlaceOfAFile_IsNotFollowed()
    {
        using var world = new World();
        world.Store.WriteStart(Run(), [Rec(Node1)]);
        var outside = Path.Combine(world.Folder.Path, "outside.json");
        File.Move(world.Store.RunFile, outside);
        File.CreateSymbolicLink(world.Store.RunFile, outside);

        world.Store.Read().Should().BeOfType<WorkRunRead.Unreadable>().Which.Name.Should().Be("run.json");
    }

    [Fact]
    public void D4_TheRecordsKeepTheirMembers_ByTheNamesOfTheirJson()
    {
        var json = JsonSerializer.Serialize(Run(), WorkJsonContext.Default.WorkRunRecord);

        json.Should().Contain("\"workId\"").And.Contain("\"startCommit\"").And.Contain("\"maxParallel\"").And.Contain("\"outsideMerged\"");
    }
}
