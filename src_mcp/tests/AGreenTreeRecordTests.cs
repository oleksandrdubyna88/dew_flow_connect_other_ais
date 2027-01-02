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

        /// <summary>What happens when the clock is asked: the sweep asks it between the listing and the deletions.</summary>
        public Action Asked { get; set; } = () => { };

        public override DateTimeOffset GetUtcNow()
        {
            Asked();

            return Now;
        }
    }

    [Fact]
    public void TheSweepKeepsTheNewest500OfARepository_AndARecordWrittenAgainMeanwhile_AndACancelledOneRemovesNothing()
    {
        var paths = Enumerable.Range(0, GreenTrees.KeepNewest + 2).Select(minutes =>
        {
            var inputs = Inputs(tree: minutes.ToString("x40"));
            Written(inputs);
            var path = Path.Combine(FolderOf(Repo), NameOf(inputs));
            File.SetLastWriteTimeUtc(path, _clock.Now.UtcDateTime.AddMinutes(-minutes));

            return path;
        }).ToList();

        using var run = new CancellationTokenSource();
        _clock.Asked = run.Cancel;
        Trees.Sweep(Repo, run.Token).Should().Be(0, "the run was cancelled after the listing");

        _clock.Asked = () => File.SetLastWriteTimeUtc(paths[^1], _clock.Now.UtcDateTime);
        Trees.Sweep(Repo, TestContext.Current.CancellationToken).Should().Be(1, "two are beyond the newest 500, and one of them was written again after the listing");

        File.Exists(paths[^2]).Should().BeFalse();
        paths.Where(path => path != paths[^2]).Should().OnlyContain(path => File.Exists(path));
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
}
