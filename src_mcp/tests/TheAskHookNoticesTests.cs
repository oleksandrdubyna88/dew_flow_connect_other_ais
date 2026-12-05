using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;
using CoaiMcp.Hooks;
using CoaiMcp.Server;
using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The notices of the hook (epoch 4 E1 s3 t4): one <c>ask-hook-answered</c> line for an answered call (class outcome), <c>ask-hook-not-settled</c> for a call with no
/// majority, and <c>ask-hook-failed</c> (class failure) at most once a day for each reason. The server writes the notice file and no other place: no toast.
/// </summary>
public sealed class TheAskHookNoticesTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("coai-askhook-notices-");
    private readonly AskHookClock _clock = new(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));
    private readonly List<ServerNotice> _written = [];

    public void Dispose() => _root.Dispose();

    private AskHookNotices Notices() => new(notice => { _written.Add(notice); return true; }, new QuestionWindowStore(_root.Path, _clock), _clock);

    private static AskHookChoice Choice(string question, string label, params string[] rows) => new(question, [label], rows, "a stand-in reason");

    [Fact]
    public void AnAnsweredCall_WritesOneOutcomeNotice_NamingEachQuestionTheLabelsAndTheModels()
    {
        Notices().Answered(AskHookFixtures.SessionId,
            [Choice(AskHookFixtures.ColorQuestion, "Blue", "a", "b"), Choice(AskHookFixtures.AnimalQuestion, "Cat", "a")],
            new Dictionary<string, string> { ["a"] = "model-a", ["b"] = "model-b" });

        var notice = _written.Should().ContainSingle().Subject;
        notice.Class.Should().Be("outcome");
        notice.Code.Should().Be(ServerNoticeCodes.AskHookAnswered).And.Be("ask-hook-answered");
        notice.Detail.Should().Contain(AskHookFixtures.ColorQuestion).And.Contain("Blue").And.Contain("a (model-a), b (model-b)").And.Contain("Cat");
        notice.Subject.Should().NotContain(AskHookFixtures.SessionId, "only a short hash of the session is named");
        notice.Subject.Should().MatchRegex("^[0-9a-f]{12}/\\d{8}T\\d{6}Z$");
    }

    [Fact]
    public void ACallWithNoMajority_WritesNotSettled_NeverAFailure()
    {
        Notices().NotSettled(AskHookFixtures.SessionId, 2, 3, 1);

        var notice = _written.Should().ContainSingle().Subject;
        notice.Code.Should().Be(ServerNoticeCodes.AskHookNotSettled);
        notice.Class.Should().Be("outcome", "a call with no majority is not a failure");
        notice.Detail.Should().Contain("Question 2").And.Contain("3 launched").And.Contain("1 row(s) gave a valid answer");
    }

    [Fact]
    public void ACallWhereNoRowCouldAnswer_SaysSo_AndIsNotCalledADisagreement()
    {
        Notices().NotSettled(AskHookFixtures.SessionId, 1, 1, 0);

        var notice = _written.Should().ContainSingle().Subject;
        notice.Code.Should().Be(ServerNoticeCodes.AskHookNotSettled, "the code is the same: the person was asked");
        notice.Class.Should().Be("outcome");
        notice.Title.Should().Contain("No consultant could answer").And.NotContain("did not agree");
        notice.Detail.Should().Contain("None of the 1 launched").And.Contain("question 1").And.NotContain("more than half");
    }

    [Fact]
    public void AFailure_IsWrittenOnceADay_ForEachReason()
    {
        var notices = Notices();

        notices.Failed(AskHookFailures.Deadline, "first").Should().BeTrue();
        notices.Failed(AskHookFailures.Deadline, "second").Should().BeFalse("the same reason, the same day");
        notices.Failed(AskHookFailures.ConsaskUnavailable, "other reason").Should().BeTrue("another reason has its own day");
        _clock.Advance(TimeSpan.FromHours(11));
        notices.Failed(AskHookFailures.Deadline, "third").Should().BeFalse("still the same UTC day");
        _clock.Advance(TimeSpan.FromHours(2));
        notices.Failed(AskHookFailures.Deadline, "fourth").Should().BeTrue("the next UTC day");

        _written.Select(n => n.Detail).Should().Equal("first", "other reason", "fourth");
        _written.Should().OnlyContain(n => n.Class == "failure" && n.Code == ServerNoticeCodes.AskHookFailed);
        _written.Select(n => n.Subject).Should().Equal(AskHookFailures.Deadline, AskHookFailures.ConsaskUnavailable, AskHookFailures.Deadline);
    }

    [Fact]
    public void AFailureWithAReasonOutsideTheClosedList_IsNeverWritten_AndMakesNoFile()
    {
        var store = new QuestionWindowStore(_root.Path, _clock);

        Notices().Failed("../../escape", "x").Should().BeFalse();

        _written.Should().BeEmpty();
        Directory.Exists(store.Folder).Should().BeFalse();
    }

    [Fact]
    public void TheOncePerDayMark_IsOneFileOfTheHooksFolder_ReadUnderTheLockOfTheStore()
    {
        var store = new QuestionWindowStore(_root.Path, _clock);
        Notices().Failed(AskHookFailures.OutputNotWritten, "x");

        File.ReadAllText(Path.Combine(store.Folder, "failed-output-not-written.day")).Trim().Should().Be("2026-12-02");
    }

    [Fact]
    public async Task TwoCallsOfOneSecond_WriteOneFailureNotice()
    {
        var gate = new Barrier(2);
        var tasks = Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
        {
            gate.SignalAndWait();

            return Notices().Failed(AskHookFailures.Deadline, "x");
        })).ToArray();

        var offered = await Task.WhenAll(tasks);

        offered.Count(o => o).Should().Be(1);
    }

    [Fact]
    public void ALongQuestionInTheNotice_IsCutByTheSharedHelper_AndASecretInTheReasonIsRedacted()
    {
        var choice = new AskHookChoice(new string('q', 5000), ["Blue"], ["a"], "I used sk-ant-api03-CCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCC");
        using var data = TempDir.For("coai-askhook-notices-file-");

        new AskHookNotices(notice => ServerNotices.Append(ResolvedDataDir.For(data.Path), notice), new QuestionWindowStore(data.Path, _clock), _clock)
            .Answered(AskHookFixtures.SessionId, [choice], new Dictionary<string, string>());

        var text = File.ReadAllText(Path.Combine(data.Path, ServerNotices.Name));
        text.Should().NotContain("CCCCCCCCCC", "the shared redaction runs where the line is written");
        text.Length.Should().BeLessThan(8000);
    }

    [Fact]
    public void TheNoticeIsWrittenToTheNoticeFileAndToNoOtherPlace_NoToastHere()
    {
        using var data = TempDir.For("coai-askhook-notices-only-");
        var notices = new AskHookNotices(notice => ServerNotices.Append(ResolvedDataDir.For(data.Path), notice), new QuestionWindowStore(data.Path, _clock), _clock);

        notices.Answered(AskHookFixtures.SessionId, [Choice(AskHookFixtures.ColorQuestion, "Blue", "a")], new Dictionary<string, string>());

        Directory.GetFiles(data.Path, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Should().Equal(ServerNotices.Name);
        var line = JsonNode.Parse(File.ReadAllLines(Path.Combine(data.Path, ServerNotices.Name)).Single())!;
        line["class"]!.GetValue<string>().Should().Be("outcome");
        line["code"]!.GetValue<string>().Should().Be("ask-hook-answered");
    }
}
