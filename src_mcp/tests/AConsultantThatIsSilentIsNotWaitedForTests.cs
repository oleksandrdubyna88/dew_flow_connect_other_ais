using System.Diagnostics;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Who answers now is known before a question is sent: a hello in the background, remembered, read in an instant (issue #1266).</summary>
[Collection("fakecli-env")]
public sealed class AConsultantThatIsSilentIsNotWaitedForTests : MandatoryConsScenarioBase
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(5);

    private static HelloState State(bool answers, string reason, DateTime at, DateTime? reset = null) => new()
    {
        Answers = answers,
        Reason = reason,
        StartedUtc = ConsultationStore.Stamp(at),
        CheckedUtc = ConsultationStore.Stamp(at),
        SinceUtc = ConsultationStore.Stamp(at),
        ResetUtc = reset is { } end ? ConsultationStore.Stamp(end) : string.Empty,
    };

    [Theory]
    [InlineData(true, "", 9, "Answers")]
    [InlineData(true, "", 11, "Unknown")]
    [InlineData(false, ConsultReasons.Quota, 9, "Refuses")]
    [InlineData(false, ConsultReasons.Quota, 11, "Unknown")]
    public void A_result_is_believed_for_two_intervals(bool answers, string reason, int minutesAgo, string worth)
    {
        var now = new DateTime(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);

        HelloPace.Worth(State(answers, reason, now.AddMinutes(-minutesAgo)), Every, now).ToString().Should().Be(worth);
    }

    /// <summary>A hello is paid for, and only a person or a date changes these two answers.</summary>
    [Theory]
    [InlineData(ConsultReasons.Quota, 29, false)]
    [InlineData(ConsultReasons.Quota, 30, true)]
    [InlineData(ConsultReasons.SignIn, 29, false)]
    [InlineData(ConsultReasons.SignIn, 30, true)]
    [InlineData(ConsultReasons.TimeLimit, 5, true)]
    public void A_spent_quota_and_a_missing_sign_in_are_asked_about_every_half_hour(string reason, int minutesAgo, bool due)
    {
        var now = new DateTime(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);

        HelloPace.Due(State(false, reason, now.AddMinutes(-minutesAgo)), Every, now).Should().Be(due);
    }

    [Fact]
    public void A_quota_with_a_named_end_is_believed_until_then_and_not_after()
    {
        var now = new DateTime(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);
        var spent = State(false, ConsultReasons.Quota, now.AddMinutes(-20), reset: now.AddMinutes(5));

        HelloPace.Worth(spent, Every, now).Should().Be(HelloWorth.Refuses);
        HelloPace.Due(spent, Every, now).Should().BeFalse("asking every five minutes would only be paid for");
        HelloPace.Worth(spent, Every, now.AddMinutes(6)).Should().Be(HelloWorth.Unknown);
        HelloPace.Due(spent, Every, now.AddMinutes(6)).Should().BeTrue();
    }

    [Fact]
    public async Task A_silent_one_is_asked_once_by_a_hello_and_then_not_called_at_all()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("Advice of a."), ["b"] = new(string.Empty) { Exit = 3 } });
        Given();
        var gates = new Gates(this);
        var service = Owing(Consultants("a", "b"), gates.Launcher, hello: Every);

        var first = await Step(service, ConsultSteps.BeforePlan);
        Row(first, "a").GetProperty("status").GetString().Should().Be("answered");
        Row(first, "b").GetProperty("reason").GetString().Should().Contain("not called");
        gates.Launches.Should().HaveCount(3, "a hello to each, and one question to the one that answered");

        await Consult(service, "Another problem: the second test is red as well and the count is the same.");
        gates.Launches.Should().HaveCount(4, "both are known now");

        var stats = Stats();
        stats.Calls.SelectMany(call => call.Consultants).Where(one => one.Consultant == "b").Should().HaveCount(2)
            .And.OnlyContain(one => one.Outcome == CallOutcomes.NotCalled && one.SinceUtc.Length > 0);
        stats.Consultants.Single(one => one.Consultant == "b").Should().Match<ConsultantCount>(b => b.Refused == 2 && b.Failed == 0 && b.Checks == 1 && b.ChecksFailed == 1);
        Session.Duties!.Single().State.Should().Be(ConsultDutyStates.Partly);
    }

    [Fact]
    public async Task When_everybody_is_known_to_be_silent_the_call_ends_at_once_although_the_programs_would_hang()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("late") { SleepMs = 60_000 }, ["b"] = new("late") { SleepMs = 60_000 } });
        Given();
        var gates = new Gates(this);
        var service = Owing(Consultants("a", "b"), gates.Launcher, hello: Every);
        foreach (var seat in service.ConsultationsService.HelloSeats())
        {
            service.ConsultationsService.Hello.Store.Keep(seat, State(false, ConsultReasons.Quota, DateTime.UtcNow));
        }

        var clock = Stopwatch.StartNew();
        var reply = await Step(service, ConsultSteps.BeforePlan);

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30), "the programs need sixty; a busy machine needed more than five without them");
        gates.Launches.Should().BeEmpty("nobody who is known to be silent is started");
        ErrorOf(reply).Should().Contain("quota");
        Settled(reply).Should().BeTrue();
    }

    [Fact]
    public async Task A_program_that_hangs_is_no_answer_after_the_limit_and_keeps_the_time_it_began()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("late") { SleepMs = 60_000 } });
        var service = Owing(Consultants("a"), hello: Every, silence: TimeSpan.FromSeconds(1));
        var desk = service.ConsultationsService.Hello;
        var seat = service.ConsultationsService.HelloSeats().Single();

        var first = await desk.AskAsync(seat, TestContext.Current.CancellationToken);
        var second = await desk.AskAsync(seat, TestContext.Current.CancellationToken);

        first.Should().Match<HelloState>(state => !state.Answers && state.Reason == ConsultReasons.NoAnswer);
        second.SinceUtc.Should().Be(first.SinceUtc, "it is silent since then, however often it was asked");
        second.CheckedUtc.Should().NotBe(first.CheckedUtc);
    }

    [Fact]
    public void A_slow_hello_does_not_replace_a_later_one()
    {
        var store = new HelloStore(_data, _ => { });
        var seat = new HelloSeat("a", new("codex") { ExecutablePath = FakeCliExe });
        var now = DateTime.UtcNow;
        store.Keep(seat, State(true, string.Empty, now));

        store.Keep(seat, State(false, ConsultReasons.NoAnswer, now.AddMinutes(-1))).Answers.Should().BeTrue();
        store.Read(seat)!.Answers.Should().BeTrue();
    }

    [Fact]
    public async Task One_server_of_a_side_says_the_hellos_while_there_is_work_and_rests_without_it()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("Hello.") });
        var service = Owing(Consultants("a"), hello: Every);
        using var one = Loop(service);
        using var other = Loop(service);
        var ct = TestContext.Current.CancellationToken;

        (await one.LookAsync(ct)).Should().Be(0, "nobody has worked with coai yet");
        service.ConsultationsService.Hello.Store.Touch();
        using (((Hold.Taken)service.ConsultationsService.Hello.Store.Alone(service.ConsultationsService.HelloSeats().Single())).Stream)
        {
            (await one.LookAsync(ct)).Should().Be(0, "the server of another kind of caller is asking the same program, account and model");
        }

        (await one.LookAsync(ct)).Should().Be(1);
        (await one.LookAsync(ct)).Should().Be(0, "the result is fresh");

        (await other.LookAsync(ct)).Should().Be(0, "the first one holds the lock");
        one.Dispose();

        (await LookLater(TimeSpan.FromHours(1))).Should().Be(0, "a hello is due, but nobody has worked for half an hour");
        (await LookLater(TimeSpan.FromMinutes(20))).Should().Be(1, "a hello is due and there was work");

        async Task<int> LookLater(TimeSpan by)
        {
            var clock = new Later(by);
            using var loop = Loop(Owing(Consultants("a"), hello: Every, clock: clock), clock);

            return await loop.LookAsync(ct);
        }
    }

    [Fact]
    public async Task A_server_with_zero_minutes_never_takes_the_lock()
    {
        var service = Owing(Consultants("a"), hello: TimeSpan.Zero);
        using var loop = Loop(service);
        service.ConsultationsService.Hello.Store.Touch();

        (await loop.LookAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        Directory.GetFiles(service.ConsultationsService.Hello.Store.Folder, "*.lock").Should().BeEmpty();
    }

    [Theory]
    [InlineData("You've hit your usage limit. Try again later.", ConsultReasons.Quota)]
    [InlineData("This service is disabled for this account because of a violation of the terms. Please sign in with another.", ConsultReasons.Disabled)]
    [InlineData("Not logged in. Please run /login", ConsultReasons.SignIn)]
    [InlineData("codex: command not found", ConsultReasons.MissingProgram)]
    [InlineData("segmentation fault", ConsultReasons.Error)]
    public void A_sentence_gets_its_word(string said, string word) => ConsultReasons.OfWords(said).Should().Be(word);

    private static HelloLoop Loop(PanelService service, TimeProvider? clock = null) => new(_ => ValueTask.FromResult(service), Serilog.Core.Logger.None, clock ?? TimeProvider.System);

    private sealed class Later(TimeSpan by) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + by;
    }
}
