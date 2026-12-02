using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Security verify E5-S28 of epoch 3 E5 s4 (t2): a pending file and a resolution record are READ strictly. A file that parses and is not fit — a null member, an unknown member, a member written twice, a null inside a list — is listed as not readable, with its name, and stays where it is;
/// it never reaches the run as a value that makes the run throw. A job folder and its files only.
/// </summary>
public sealed class APendingResolutionIsReadStrictlyTests : IDisposable
{
    private const string Task1 = "epoch-3/e5-work-scheduler/s4-gate-and-resolver/t1-task-gate";
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    private static readonly DateTimeOffset Start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly TempDir _run = TempDir.For("coai-pending-strict-");
    private readonly ManualClock _clock = new(Start);

    public void Dispose() => _run.Dispose();

    private PendingResolutions Pending() => new(_run.Path, _clock);

    private static PendingResolution Round() =>
        new(Task1, "coder/r20261201080000-0a1b2c3d", Sha, "s-1234", 1, "revise", [new("f1", "major", "The null case is not handled"), new("f2", "minor", "A name is unclear")], Start.ToString("O"), ResolverState.None, "Scope: make the gate");

    /// <summary>The file as the store wrote it, changed by <paramref name="change"/>, and the store that reads it.</summary>
    private PendingResolutions WithFile(Func<string, string> change)
    {
        var pending = Pending();
        pending.Write(Round()).Should().BeEmpty();
        var file = pending.PendingFile(Task1);
        var original = File.ReadAllText(file);
        var changed = change(original);
        changed.Should().NotBe(original, "the change must find its text in the file the store wrote");
        File.WriteAllText(file, changed);

        return pending;
    }

    private static void ShouldBeNotReadable(PendingResolutions pending)
    {
        pending.Read(Task1).Should().BeNull();
        var list = pending.List();
        list.Pending.Should().BeEmpty();
        list.NotReadable.Should().ContainSingle().Which.Should().Be(Path.GetFileName(pending.PendingFile(Task1)));
        File.Exists(pending.PendingFile(Task1)).Should().BeTrue("a file that cannot be read stays where it is");
        pending.Close(Task1, ResolvedBy.Main, [], []).Should().BeOfType<CloseResult.NotReadable>();
    }

    [Fact]
    public void S28_AMemberThatIsNull_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"branch\": \"coder/r20261201080000-0a1b2c3d\"", "\"branch\": null")));
    }

    [Fact]
    public void S28_AMemberThatIsLeftOut_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("  \"branch\": \"coder/r20261201080000-0a1b2c3d\",\n", string.Empty).Replace("  \"branch\": \"coder/r20261201080000-0a1b2c3d\",\r\n", string.Empty)));
    }

    [Fact]
    public void S28_AnUnknownMember_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"round\": 1,", "\"round\": 1, \"extra\": 1,")));
    }

    [Fact]
    public void S28_AMemberWrittenTwice_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"round\": 1,", "\"round\": 1, \"round\": 1,")));
    }

    [Fact]
    public void S28_AMemberWrittenTwice_InsideAFinding_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"severity\": \"major\",", "\"severity\": \"major\", \"severity\": \"minor\",")));
    }

    [Fact]
    public void S28_ANullInTheFindings_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"findings\": [", "\"findings\": [null,")));
    }

    [Fact]
    public void S28_ANullInTheAttempts_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"attempts\": []", "\"attempts\": [null]")));
    }

    [Fact]
    public void S28_AFindingWhoseIdIsNotFN_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"id\": \"f1\"", "\"id\": \"x1\"")));
    }

    [Fact]
    public void S28_ATitleThatIsNull_MakesTheFileNotReadable()
    {
        ShouldBeNotReadable(WithFile(text => text.Replace("\"title\": \"The null case is not handled\"", "\"title\": null")));
    }

    // ---------- the records ----------

    private PendingResolutions WithRecord(Func<string, string> change)
    {
        var pending = Pending();
        pending.Write(Round()).Should().BeEmpty();
        pending.Close(Task1, ResolvedBy.Main, [new("f1", "accept", string.Empty), new("f2", "reject", "a style choice")], []).Should().BeOfType<CloseResult.Closed>();
        var file = pending.ResolvedFile(Task1, 1);
        var original = File.ReadAllText(file);
        var changed = change(original);
        changed.Should().NotBe(original, "the change must find its text in the file the store wrote");
        File.WriteAllText(file, changed);

        return pending;
    }

    [Theory]
    [InlineData("\"by\": \"main\"", "\"by\": null")]
    [InlineData("\"round\": 1,", "\"round\": 1, \"extra\": true,")]
    [InlineData("\"round\": 1,", "\"round\": 1, \"round\": 1,")]
    [InlineData("\"decisions\": [", "\"decisions\": [null,")]
    [InlineData("\"decision\": \"accept\"", "\"decision\": \"maybe\"")]
    [InlineData("\"by\": \"main\"", "\"by\": \"somebody\"")]
    public void S28_ARecordThatIsNotFit_IsListedAsNotReadable(string from, string to)
    {
        var pending = WithRecord(text => text.Replace(from, to));

        var list = pending.Resolved();

        list.Resolved.Should().BeEmpty();
        list.NotReadable.Should().ContainSingle().Which.Should().Be(Path.GetFileName(pending.ResolvedFile(Task1, 1)));
    }
}
