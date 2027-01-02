using CoaiMcp.Core.ManualTests;
using CoaiMcp.Server.Gates;
using CoaiMcp.Server.ManualTests;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The manual tests of one piece of work (issue #1264), against real git and real files. What goes wrong without it: a person is asked about a build that nobody reviewed, a failed check
/// disappears from the list, a half filled round is lost, or an answer is written twice.
/// </summary>
public sealed class TheManualTestsGoRoundByRoundTests
{
    private static ManualAskTest Ask(string id, string? changed = null, string? again = null) => new(id, changed, again);

    private static ManualSentAnswer Said(string id, string answer, string words = "") => new(id, answer, words);

    [Fact]
    public async Task A_failed_check_comes_back_after_a_fix_with_the_earlier_words_and_a_passed_one_does_not()
    {
        using var work = new ManualWork();
        work.Reviewed(ManualWork.Check("total"), ManualWork.Check("colour"));
        (await work.Show(Ask("total"))).Refusal.Should().Contain("no more and no fewer", "the person sees every check at once");
        var first = (await work.Show(Ask("total"), Ask("colour"))).Answer!;
        (await work.Result()).Before.Should().Be(ManualStates.Waiting);

        work.Send(first.FileId, Said("total", ManualAnswers.Failed, "пусто"), Said("colour", ManualAnswers.Passed)).Outcome.Should().Be(ChoiceOutcome.Recorded);

        var failed = await work.Result();
        failed.Before.Should().Be(ManualStates.Failed);
        failed.Tests.Single(one => one.Check.Id == "total").Words.Should().Be("пусто");
        (await work.Show(Ask("total", "a fix"))).Refusal.Should().Contain("failed on the commit", "nothing was fixed yet");

        work.Commit("two");
        (await work.Show(Ask("total", "a fix"))).Refusal.Should().Contain("review_code", "the new commit was not reviewed");
        ManualFiles.Read(work.Data, first.Record)!.RefusalOf(new PersonChecks([ManualWork.Check("colour")], [], string.Empty)).Should().Contain("total", "a failed check cannot be left out");
        ManualFiles.Read(work.Data, first.Record)!.RefusalOf(new PersonChecks([ManualWork.Check("total", PersonCheck.After), ManualWork.Check("colour")], [], string.Empty))
            .Should().Contain("cannot become a check after", "that would be a way around the rule");
        work.Reviewed(ManualWork.Check("total"), ManualWork.Check("colour"));
        (await work.Show(Ask("total"))).Refusal.Should().Contain("`changed`");

        var second = (await work.Show(Ask("total", "Сумма считается заново"))).Answer!;
        var shown = ManualFiles.Read(work.Data, second.Record)!.Rounds[^1].File;
        shown.Tests.Should().ContainSingle().Which.Earlier!.Words.Should().Be("пусто");
        shown.Done.Should().ContainSingle().Which.Id.Should().Be("colour");
        work.Send(second.FileId, Said("total", ManualAnswers.Passed)).Outcome.Should().Be(ChoiceOutcome.Recorded);
        (await work.Result()).Before.Should().Be(ManualStates.Passed);
        (await work.Show(Ask("colour", null, "once more"))).Refusal.Should().Contain("passed on this very commit");

        work.Commit("three");
        (await work.Result()).Before.Should().Be(ManualSentences.Moved, "what passed is not what would be released");
        work.Gate.Find(new ManualPlace(work.Data, string.Empty, first.Record)).Refusal.Should().Contain("another repository");

        work.Reviewed(ManualWork.Check("total"), ManualWork.Check("colour", title: "Look at every colour"));
        var third = (await work.Show(Ask("colour"))).Answer!;
        work.Send(third.FileId, Said("colour", ManualAnswers.Failed, "красный"));
        work.Reviewed(ManualWork.Check("total"), ManualWork.Check("colour"));
        work.Gate.Find(work.Place, make: false).Refusal.Should().Contain("call status", "a read does not write the record, and the old one is not the answer");
        (await work.Gate.StatusAsync(work.Store.Load(work.Repo, "feature")!))!.Before.Should().Be(ManualStates.NotShown, "the old words do not bring back a pass that is older than the failure");

        File.WriteAllText(Path.Combine(ManualFiles.FolderOf(work.Data, first.Record, 2), "result.json"), "{ half");
        var read = async () => await work.Result();
        await read.Should().ThrowAsync<IOException>("without the last round an older answer would be the last word");
    }

    [Fact]
    public async Task The_checks_after_a_release_wait_for_it_hold_nothing_back_and_outlive_the_branch()
    {
        using var work = new ManualWork();
        work.Reviewed(ManualWork.Check("total"), ManualWork.Check("store", PersonCheck.After), ManualWork.Check("mail", PersonCheck.After));
        var release = new ManualRelease("extension", "2.4.0");
        (await work.Show(release, string.Empty, string.Empty, Ask("store"))).Refusal.Should().Contain("before the release", "what comes first is not answered yet");
        var before = (await work.Show(Ask("total"))).Answer!;
        work.Send(before.FileId, Said("total", ManualAnswers.Skipped)).Outcome.Should().Be(ChoiceOutcome.BadRequest, "a skip says why");
        work.Send(before.FileId, Said("total", ManualAnswers.Skipped, "нет времени"));

        var owed = await work.Result();
        owed.Before.Should().Be(ManualStates.SkipsToRecord);
        owed.PendingSkips.Should().ContainSingle().Which.Issue.Should().Be(ManualWork.Issue);
        (await work.Gate.SkipAsync(before.Record, new SkipComment(before.FileId, "total", "https://example.org/made/up/issues/8#issuecomment-1"))).Refusal.Should().Contain("is not the address");
        (await work.Gate.SkipAsync(before.Record, new SkipComment(before.FileId, "total", ManualWork.Issue + "#issuecomment-1"))).Noted!.Before.Should().Be(ManualStates.Passed);

        // The branch is merged and gone; another checkout goes on with the record's id.
        work.Git("checkout", "-q", "-b", "main");
        work.Git("branch", "-q", "-D", "feature");
        var later = (await work.Result()).Should().BeOfType<ManualTestResultAnswer>().Subject;
        later.After.Should().Be(ManualStates.WaitingForRelease);
        later.Instruction.Should().Contain(before.Record).And.Contain("holds nothing back");
        var after = (await work.Show(release, string.Empty, string.Empty, Ask("store"), Ask("mail"))).Answer!;
        work.Send(after.FileId, Said("store", ManualAnswers.Failed, "нет в списке"), Said("mail", ManualAnswers.CannotRun, "не открылось"));
        (await work.Result()).After.Should().Be(ManualStates.Failed);
        (await work.Show(release, string.Empty, "once more", Ask("store", "a fix"), Ask("mail"))).Refusal.Should().Contain("next release", "one failed, so the release itself is wrong");
        (await work.Show(release with { Version = "2.4.1" }, string.Empty, string.Empty, Ask("store", "a fix"), Ask("mail"))).Answer!.Round.Should().Be(3);
    }

    [Fact]
    public async Task A_check_after_the_release_that_goes_back_to_the_agent_ends_there_and_the_open_one_is_asked_on_the_same_version()
    {
        using var work = new ManualWork();
        work.Reviewed(ManualWork.Check("store", PersonCheck.After), ManualWork.Check("mail", PersonCheck.After));
        var release = new ManualRelease("extension", "2.4.0");
        var first = (await work.Show(release, string.Empty, string.Empty, Ask("store"), Ask("mail"))).Answer!;
        var second = (await work.Show(release, "a wrong window was named", string.Empty, Ask("store"), Ask("mail"))).Answer!;
        second.Round.Should().Be(2, "a reason replaces the round also for the same release");
        (await work.Show(release, "a wrong window was named", string.Empty, Ask("store"), Ask("mail"))).Answer.Should().Be(second, "the same call again is the same round");
        work.Send(second.FileId, Said("store", ManualAnswers.Automate, "проверь сам"));
        var open = await work.Result();
        open.After.Should().Be(ManualStates.Failed, "the release is out, so the open test does not wait for one");
        open.Instruction.Should().Contain("the same release and `again`");

        (await work.Show(release, string.Empty, string.Empty, Ask("mail"))).Refusal.Should().Contain("`again`");
        var third = (await work.Show(release, string.Empty, "the other one was left open", Ask("mail"))).Answer!;
        work.Send(third.FileId, Said("mail", ManualAnswers.Passed));

        var end = await work.Result();
        (end.Before, end.After).Should().Be((ManualStates.NotNeeded, ManualStates.HandedBack), "it did not pass, and nobody is asked again");
        end.Instruction.Should().Contain("check this yourself");
        (await work.Show(release with { Version = "2.4.1" }, string.Empty, string.Empty, Ask("store", null, "please"))).Refusal.Should().Contain("do not ask them again");

        work.Reviewed();
        (await work.Gate.StatusAsync(work.Store.Load(work.Repo, "feature")!)).Should().BeNull("later work that needs no person does not inherit the last release");
    }

    [Fact]
    public async Task A_waiting_round_is_replaced_only_with_a_reason_and_an_answer_is_taken_once()
    {
        using var work = new ManualWork();
        work.Reviewed(ManualWork.Check("total"), ManualWork.Check("colour"));
        File.WriteAllText(Path.Combine(work.Repo, "app.txt"), "not committed");
        (await work.Show(Ask("total"), Ask("colour"))).Refusal.Should().Contain("uncommitted", "the build would not be the commit that was reviewed");
        work.Git("checkout", "-q", "--", "app.txt");
        var first = (await work.Show(Ask("total"), Ask("colour"))).Answer!;

        (await work.Show(Ask("total"), Ask("colour"))).Answer.Should().Be(first, "the same call again is the same round");
        (await work.Show(Ask("total", "new words"), Ask("colour"))).Refusal.Should().Contain("replaceReason");
        var second = (await work.Show(null, "a wrong step", string.Empty, Ask("total", "new words"), Ask("colour"))).Answer!;

        work.Send(first.FileId, Said("total", ManualAnswers.Passed), Said("colour", ManualAnswers.Passed)).Outcome.Should().Be(ChoiceOutcome.Stale);
        work.Send(second.FileId, Said("total", ManualAnswers.Passed)).Outcome.Should().Be(ChoiceOutcome.BadRequest, "a check is open and nothing failed");
        ManualSentAnswer[] answers = [Said("total", ManualAnswers.CannotRun, "не открылось")];
        work.Send(second.FileId, answers).Outcome.Should().Be(ChoiceOutcome.Recorded, "one that could not be run ends the round");
        work.Send(second.FileId, answers).Outcome.Should().Be(ChoiceOutcome.Recorded, "the answer got lost and the same was sent again");
        work.Send(second.FileId, Said("total", ManualAnswers.Passed), Said("colour", ManualAnswers.Passed)).Outcome.Should().Be(ChoiceOutcome.Stale);
        (await work.Result()).Tests.Single(one => one.Check.Id == "total").Answer.Should().Be(ManualAnswers.CannotRun);

        var third = (await work.Show(Ask("total", "new words"), Ask("colour"))).Answer!;
        work.Send(third.FileId, Said("total", ManualAnswers.Automate, "проверь сам"));
        (await work.Show(Ask("total"), Ask("colour"))).Refusal.Should().Contain("you can check \"total\" yourself");
        work.Reviewed(ManualWork.Check("colour"));
        var fourth = (await work.Show(Ask("colour"))).Answer!;
        fourth.Round.Should().Be(4, "the check that was given back changed no code, and the open one still needs the person");

        (await work.Gate.CloseAsync(fourth.Record, "another way was taken")).Refusal.Should().BeEmpty();
        work.Send(fourth.FileId, Said("colour", ManualAnswers.Passed)).Outcome.Should().Be(ChoiceOutcome.Stale, "the work was given up");
        (await work.Show(Ask("colour"))).Refusal.Should().Contain("another way was taken");
        (await work.Result()).Before.Should().Be(ManualStates.NotShown, "closed is never passed");
    }
}
