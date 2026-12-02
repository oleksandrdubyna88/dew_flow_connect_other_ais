using System.Text.Json;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s3 t2, DoD d2, d3 and d5 (<c>v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t2-green-trees/task.yaml</c>): the green record is one small file <c>work/trees/&lt;repository id&gt;/&lt;check id&gt;.json</c> in the data folder, written with a temporary file and a rename after
/// the two ids are proved to have their strict shapes; only a file that parses, that gives its own name again from its inputs and that is of this repository is a record; the sweep keeps 30 days and the newest 500 of a repository and removes only files of the strict name.
/// </summary>
/// <remarks>A temp folder is the data folder: nothing here touches the real data folder or the real home.</remarks>
public sealed class AGreenTreeRecordTests : IDisposable
{
    private const string Repo = "0123456789abcdef";

    private const string OtherRepo = "fedcba9876543210";

    private static readonly string TreeA = new('a', 40);

    private static readonly string TreeB = new('b', 40);

    private static readonly string Commit = new('c', 40);

    private readonly TempDir _data = TempDir.For("green-");

    private readonly Clock _clock = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

    private GreenTrees Trees => new(_data.Path, _clock);

    public void Dispose() => _data.Dispose();

    private static CheckIdInputs Inputs(string letter = "d", string tree = "") =>
        new(tree.Length > 0 ? tree : TreeA, TreeB, new string(letter[0], 64), CheckId.FormatVersion);

    private string FolderOf(string repo) => Path.Combine(_data.Path, "work", "trees", repo);

    private static string NameOf(CheckIdInputs inputs) => CheckId.Hash(inputs) + ".json";

    private GreenRecord Written(CheckIdInputs inputs, string source = GreenTrees.SourceCandidate, string repo = Repo) =>
        Trees.Record(repo, inputs, Commit, source).Should().BeOfType<GreenWrite.Written>().Subject.Record;

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    // ---------- d2: the file ----------

    [Fact]
    public void D2_ARecord_IsOneFile_AtWorkTreesRepositoryCheckId_WithTheInputsTheCommitTheTimeAndTheSource()
    {
        var inputs = Inputs();

        var outcome = Trees.Record(Repo, inputs, Commit, GreenTrees.SourceJob);

        var written = outcome.Should().BeOfType<GreenWrite.Written>(outcome.ToString()).Subject;
        var path = Path.Combine(_data.Path, "work", "trees", Repo, CheckId.Hash(inputs) + ".json");
        written.Path.Should().Be(path);
        File.Exists(path).Should().BeTrue();
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var root = json.RootElement;
        root.GetProperty("checkId").GetString().Should().Be(CheckId.Hash(inputs));
        root.GetProperty("repositoryId").GetString().Should().Be(Repo);
        root.GetProperty("commitTree").GetString().Should().Be(TreeA);
        root.GetProperty("baseTree").GetString().Should().Be(TreeB);
        root.GetProperty("planDigest").GetString().Should().Be(inputs.PlanDigest);
        root.GetProperty("formatVersion").GetInt32().Should().Be(CheckId.FormatVersion);
        root.GetProperty("commit").GetString().Should().Be(Commit);
        root.GetProperty("source").GetString().Should().Be("job");
        DateTimeOffset.Parse(root.GetProperty("time").GetString()!, System.Globalization.CultureInfo.InvariantCulture).Should().Be(_clock.Now);
        new FileInfo(path).Length.Should().BeLessThan(4096, "one small record");
        Directory.GetFiles(FolderOf(Repo)).Should().ContainSingle();
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0123456789ABCDEF")]
    [InlineData("0123456789abcde")]
    [InlineData("0123456789abcdef0")]
    [InlineData("../0123456789abcd")]
    [InlineData("0123456789abcd/e")]
    [InlineData("0123456789abcd\\e")]
    [InlineData("0123456789abcde\n")]
    [InlineData("..")]
    public void D2_ARepositoryIdOfAnotherShape_IsRefused_BeforeAnyPathIsMade(string repo)
    {
        var outcome = Trees.Record(repo, Inputs(), Commit, GreenTrees.SourceCandidate);

        outcome.Should().BeOfType<GreenWrite.Refused>();
        Directory.Exists(Path.Combine(_data.Path, "work")).Should().BeFalse("no folder was made for a refused id");
        GreenTrees.IsRepositoryId(repo).Should().BeFalse();
    }

    [Fact]
    public void D2_ACheckIdOrACommitOrASourceOfAnotherShape_IsRefused_AndNothingIsWritten()
    {
        var bad = new[]
        {
            Trees.Record(Repo, new CheckIdInputs("short", TreeB, new string('d', 64), 1), Commit, "job"),
            Trees.Record(Repo, new CheckIdInputs(TreeA, "../" + new string('b', 37), new string('d', 64), 1), Commit, "job"),
            Trees.Record(Repo, new CheckIdInputs(TreeA, TreeB, "../../" + new string('d', 58), 1), Commit, "job"),
            Trees.Record(Repo, Inputs(), "main", "job"),
            Trees.Record(Repo, Inputs(), Commit, "somebody"),
            Trees.Record(Repo, Inputs(), Commit, string.Empty),
        };

        bad.Should().AllBeOfType<GreenWrite.Refused>();
        Directory.Exists(Path.Combine(_data.Path, "work")).Should().BeFalse();
        GreenTrees.IsRepositoryId(Repo).Should().BeTrue();
        GreenTrees.RepositoryIdOf("/some/repo/.git").Should().MatchRegex("^[0-9a-f]{16}$").And.Be(GreenTrees.RepositoryIdOf("/some/repo/.git"));
        GreenTrees.RepositoryIdOf("/some/repo/.git").Should().NotBe(GreenTrees.RepositoryIdOf("/other/repo/.git"));
    }

    [Fact]
    public async Task D2_AWrite_IsATemporaryFileAndARename_NoHalfFileIsSeen_AndNoTemporaryIsLeft()
    {
        var inputs = Inputs();
        Written(inputs);
        var path = Path.Combine(FolderOf(Repo), NameOf(inputs));
        var stop = new CancellationTokenSource();
        var torn = 0;
        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                if (Trees.Find(Repo, CheckId.Hash(inputs)) is null)
                {
                    Interlocked.Increment(ref torn);
                }
            }
        });

        await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Task.Run(() => Written(inputs))));
        await stop.CancelAsync();
        await reader;

        if (!OperatingSystem.IsWindows())
        {
            // Windows replaces the file by a rename while a reader may hold it open, and the reader then sees NO record for an instant (a sharing violation answers none, which is safe: the checks run). Never a half record on any host; the instant of none is Windows' own.
            torn.Should().Be(0, "a reader sees the old record or the new one and never a half");
        }

        Directory.GetFiles(FolderOf(Repo)).Should().Equal([path], "no temporary file is left beside the record");
    }

    // ---------- d3: what is a record ----------

    [Fact]
    public void D3_Find_AnswersTheRecordOrNone()
    {
        var inputs = Inputs();
        var made = Written(inputs, GreenTrees.SourceBase);

        var found = Trees.Find(Repo, CheckId.Hash(inputs));

        found.Should().Be(made);
        Trees.Find(Repo, CheckId.Hash(Inputs("e"))).Should().BeNull("no file");
        Trees.Find(OtherRepo, CheckId.Hash(inputs)).Should().BeNull("another repository has no record of this id");
        Trees.Find("../x", CheckId.Hash(inputs)).Should().BeNull();
        Trees.Find(Repo, "../" + new string('a', 61)).Should().BeNull();
        Trees.Find(Repo, string.Empty).Should().BeNull();
    }

    [Fact]
    public void D3_AFileThatDoesNotParse_IsNoRecord()
    {
        var inputs = Inputs();
        var folder = Directory.CreateDirectory(FolderOf(Repo)).FullName;
        foreach (var text in new[] { "{", string.Empty, "null", "[]", "{\"checkId\": 5}", "﻿{", new string('x', 70 * 1024) })
        {
            File.WriteAllText(Path.Combine(folder, NameOf(inputs)), text);

            Trees.Find(Repo, CheckId.Hash(inputs)).Should().BeNull($"not a record: {text[..Math.Min(12, text.Length)]}");
        }
    }

    [Fact]
    public void D3_ARecordWhoseInputsDoNotGiveItsFileNameAgain_IsNoRecord()
    {
        var one = Inputs("d");
        var two = Inputs("e");
        var made = Written(two);
        var wrongName = Path.Combine(FolderOf(Repo), NameOf(one));
        File.Copy(Path.Combine(FolderOf(Repo), NameOf(two)), wrongName);

        Trees.Find(Repo, CheckId.Hash(one)).Should().BeNull("the file named for one id holds the inputs of another");
        Trees.Find(Repo, CheckId.Hash(two)).Should().Be(made);

        // The id inside the file says one thing and the inputs another.
        var tampered = JsonSerializer.Serialize(made with { CheckId = CheckId.Hash(one) }, IntegrationJsonContext.Default.GreenRecord);
        File.WriteAllText(wrongName, tampered);
        Trees.Find(Repo, CheckId.Hash(one)).Should().BeNull("the inputs do not give the id the record claims");

        // A changed input with the id left as it was.
        File.WriteAllText(Path.Combine(FolderOf(Repo), NameOf(two)), JsonSerializer.Serialize(made with { CommitTree = new string('9', 40) }, IntegrationJsonContext.Default.GreenRecord));
        Trees.Find(Repo, CheckId.Hash(two)).Should().BeNull();

        // Another format version: the hash of the inputs is another one.
        File.WriteAllText(Path.Combine(FolderOf(Repo), NameOf(two)), JsonSerializer.Serialize(made with { FormatVersion = 99 }, IntegrationJsonContext.Default.GreenRecord));
        Trees.Find(Repo, CheckId.Hash(two)).Should().BeNull();
    }

    [Fact]
    public void D3_ARecordOfAnotherRepositoryId_IsNoRecord_EvenWhenItsFileIsInThisFolder()
    {
        var inputs = Inputs();
        Written(inputs, repo: OtherRepo);
        Directory.CreateDirectory(FolderOf(Repo));
        File.Copy(Path.Combine(FolderOf(OtherRepo), NameOf(inputs)), Path.Combine(FolderOf(Repo), NameOf(inputs)));

        Trees.Find(Repo, CheckId.Hash(inputs)).Should().BeNull("the record says it is of another repository");
        Trees.Find(OtherRepo, CheckId.Hash(inputs)).Should().NotBeNull();
    }

    [Fact]
    public void D3_ARecordWithASourceOrATimeThatIsNotAFact_IsNoRecord()
    {
        var inputs = Inputs();
        var made = Written(inputs);
        var path = Path.Combine(FolderOf(Repo), NameOf(inputs));

        File.WriteAllText(path, JsonSerializer.Serialize(made with { Source = "somebody" }, IntegrationJsonContext.Default.GreenRecord));
        Trees.Find(Repo, CheckId.Hash(inputs)).Should().BeNull("only job, candidate and base are sources");

        File.WriteAllText(path, JsonSerializer.Serialize(made with { Commit = "main" }, IntegrationJsonContext.Default.GreenRecord));
        Trees.Find(Repo, CheckId.Hash(inputs)).Should().BeNull("a commit is a full id");

        File.WriteAllText(path, JsonSerializer.Serialize(made with { Time = "yesterday" }, IntegrationJsonContext.Default.GreenRecord));
        Trees.Find(Repo, CheckId.Hash(inputs)).Should().BeNull("the time is a time");
    }

    [Fact]
    public void D3_ALinkOrAFolderAtTheName_IsNoRecord_AndNothingIsFollowed()
    {
        var inputs = Inputs();
        var made = Written(inputs);
        var outside = _data.At("outside.json");
        var path = Path.Combine(FolderOf(Repo), NameOf(inputs));
        File.Move(path, outside);
        File.CreateSymbolicLink(path, outside);

        Trees.Find(Repo, CheckId.Hash(inputs)).Should().BeNull("a link is not followed");
        File.Delete(path);
        Directory.CreateDirectory(path);
        Trees.Find(Repo, CheckId.Hash(inputs)).Should().BeNull("a folder is no file");
        Directory.Delete(path);
        File.Move(outside, path);
        Trees.Find(Repo, CheckId.Hash(inputs)).Should().Be(made, "and the real file is a record");
    }

    // ---------- d5: the sweep ----------

    [Fact]
    public void D5_TheSweep_KeepsTheNewest500_OfSixHundredRecords()
    {
        var names = new List<string>();
        for (var n = 0; n < 600; n++)
        {
            var inputs = new CheckIdInputs(TreeA, TreeB, n.ToString("x64", System.Globalization.CultureInfo.InvariantCulture), CheckId.FormatVersion);
            Written(inputs);
            var path = Path.Combine(FolderOf(Repo), NameOf(inputs));
            File.SetLastWriteTimeUtc(path, _clock.Now.UtcDateTime.AddDays(-20).AddMinutes(n));
            names.Add(NameOf(inputs));
        }

        var removed = Trees.Sweep(Repo);

        removed.Should().Be(100);
        Directory.GetFiles(FolderOf(Repo)).Select(Path.GetFileName).Should().BeEquivalentTo(names.Skip(100), "the newest 500 stay, the oldest 100 go");
    }

    [Fact]
    public void D5_TheSweep_RemovesWhatIsOlderThan30Days_AndKeepsWhatIsYounger()
    {
        var old = Enumerable.Range(0, 5).Select(n => Inputs(n.ToString("x"))).ToList();
        var young = Enumerable.Range(5, 5).Select(n => Inputs(n.ToString("x"))).ToList();
        foreach (var inputs in old)
        {
            Written(inputs);
            File.SetLastWriteTimeUtc(Path.Combine(FolderOf(Repo), NameOf(inputs)), _clock.Now.UtcDateTime.AddDays(-31));
        }

        foreach (var inputs in young)
        {
            Written(inputs);
            File.SetLastWriteTimeUtc(Path.Combine(FolderOf(Repo), NameOf(inputs)), _clock.Now.UtcDateTime.AddDays(-29));
        }

        Trees.Sweep(Repo).Should().Be(5);

        Directory.GetFiles(FolderOf(Repo)).Select(Path.GetFileName).Should().BeEquivalentTo(young.Select(NameOf));
    }

    [Fact]
    public void D5_TheSweep_RemovesOnlyFilesOfTheStrictName_AndFollowsNoLink()
    {
        var folder = Directory.CreateDirectory(FolderOf(Repo)).FullName;
        var real = Inputs("a");
        Written(real);
        var longAgo = _clock.Now.UtcDateTime.AddDays(-90);
        File.SetLastWriteTimeUtc(Path.Combine(folder, NameOf(real)), longAgo);

        var outside = _data.At("a-file-of-somebody-else.json");
        File.WriteAllText(outside, "precious\n");
        File.SetLastWriteTimeUtc(outside, longAgo);
        var linkName = CheckId.Hash(Inputs("b")) + ".json";
        File.CreateSymbolicLink(Path.Combine(folder, linkName), outside);
        var folderName = CheckId.Hash(Inputs("c")) + ".json";
        Directory.CreateDirectory(Path.Combine(folder, folderName));
        File.WriteAllText(Path.Combine(folder, folderName, "inner.txt"), "inner\n");
        var others = new[] { "notes.txt", "UPPER-" + CheckId.Hash(Inputs("d")) + ".json", CheckId.Hash(Inputs("e")) + ".json.tmp", new string('A', 64) + ".json", new string('f', 63) + ".json" };
        foreach (var other in others)
        {
            File.WriteAllText(Path.Combine(folder, other), "not ours\n");
            File.SetLastWriteTimeUtc(Path.Combine(folder, other), longAgo);
        }

        var removed = Trees.Sweep(Repo);

        removed.Should().Be(1, "only the one old file of the strict name");
        File.Exists(Path.Combine(folder, NameOf(real))).Should().BeFalse();
        File.ReadAllText(outside).Should().Be("precious\n", "the target of a link is never touched");
        new FileInfo(Path.Combine(folder, linkName)).LinkTarget.Should().Be(outside, "the link itself is left");
        File.Exists(Path.Combine(folder, folderName, "inner.txt")).Should().BeTrue();
        others.Should().OnlyContain(other => File.Exists(Path.Combine(folder, other)));
    }

    [Fact]
    public void D5_AFolderOfAnotherRepository_AMissingFolder_AndABadId_AreNotTouched()
    {
        var inputs = Inputs();
        Written(inputs, repo: OtherRepo);
        File.SetLastWriteTimeUtc(Path.Combine(FolderOf(OtherRepo), NameOf(inputs)), _clock.Now.UtcDateTime.AddDays(-90));

        Trees.Sweep(Repo).Should().Be(0, "no folder of this repository");
        Trees.Sweep("../" + OtherRepo).Should().Be(0);
        Trees.Sweep(OtherRepo).Should().Be(1, "the sweep of a repository is the sweep of its folder");
    }

    [Fact]
    public void D5_AWriteAloneDoesNotSweep_TheSweepRunsWhenItIsAsked()
    {
        var old = Inputs("a");
        Written(old);
        File.SetLastWriteTimeUtc(Path.Combine(FolderOf(Repo), NameOf(old)), _clock.Now.UtcDateTime.AddDays(-90));

        Written(Inputs("b"));

        File.Exists(Path.Combine(FolderOf(Repo), NameOf(old))).Should().BeTrue("a record() does not sweep: a run asks for it at its start");
        Trees.Sweep(Repo).Should().Be(1);
    }
}
