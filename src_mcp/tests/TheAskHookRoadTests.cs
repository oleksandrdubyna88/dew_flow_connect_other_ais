using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;
using CoaiMcp.Hooks;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The answer road (epoch 4 E1 s3 t2-t4) over a stand-in for the consultants: what each reason of "no answer" writes, that a notice and the mark on the record come only
/// AFTER the output was printed, and that the reservation is never given back.
/// </summary>
public sealed class TheAskHookRoadTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("coai-askhook-road-");
    private readonly AskHookClock _clock = new(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));
    private readonly List<ServerNotice> _notices = [];
    private readonly List<string> _ended = [];
    private readonly List<string> _order = [];
    private readonly List<string> _notes = [];

    public void Dispose() => _root.Dispose();

    private sealed class Standin(Func<AskHookConsulted> answer, TheAskHookRoadTests owner) : IAskHookConsultants
    {
        public Task<AskHookConsulted> AskAsync(string repoPath, string question, string context, string sessionId, TimeSpan remaining, CancellationToken ct) => Task.FromResult(answer());

        public void Ended(AskHookConsulted consulted, string outcome)
        {
            owner._order.Add("ended");

            owner._ended.Add(outcome);
        }
    }

    private AskHookRoad Road(Func<AskHookConsulted> answer)
    {
        var notices = new AskHookNotices(notice => { _order.Add("notice"); _notices.Add(notice); return true; }, new QuestionWindowStore(_root.Path, _clock), _clock);

        return new AskHookRoad(new RolePrompts(_root.Path), new ClaudeHome(_root.At("projects"), _root.At("sessions")), new Standin(answer, this), notices, _root.Path, _notes.Add);
    }

    private static AskHookConsulted Rows(params string[] texts) =>
        new(string.Empty, null, [.. texts.Select((text, n) => new AskHookRowAnswer($"r{n}", $"model-{n}", text))]);

    private static string Answer(string label) => AskHookProcess.AnswerFor(label);

    private static async Task<AskHookAnswer?> RunAsync(AskHookRoad road, AskHookCall call, CancellationToken ct = default) =>
        await road.AnswerAsync(call, (AskHookAsk.Question)road.Ask(call), TimeSpan.FromSeconds(100), ct);

    private static readonly AskHookCall One = AskHookFixtures.Accepted(AskHookFixtures.OneQuestionCall());

    [Fact]
    public async Task AMajority_GivesTheOutput_AndTheNoticeAndTheMarkComeOnlyAfterDelivery()
    {
        var answer = await RunAsync(Road(() => Rows(Answer("Red"), Answer("Red"), Answer("Blue"))), One);

        answer.Should().NotBeNull();
        JsonNode.Parse(answer!.Json)!["hookSpecificOutput"]!["updatedInput"]!["answers"]![AskHookFixtures.ColorQuestion]!.GetValue<string>().Should().Be("Red");
        _notices.Should().BeEmpty("nothing is written before the output left the process");
        _ended.Should().BeEmpty();

        answer.Delivered();

        _notices.Should().ContainSingle().Which.Code.Should().Be(ServerNoticeCodes.AskHookAnswered);
        _ended.Should().Equal(QuestionOutcomes.AnsweredByHook);
    }
}
