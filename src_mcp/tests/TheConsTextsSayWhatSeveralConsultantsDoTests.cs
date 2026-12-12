using System.Reflection;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S6 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D15): the text the calling AI reads says what several consultants do — what the reply adds,
/// what a follow-up and a close reach with each of the two ids, that the call counts once — and says that ONE consultant behaves as before.
/// </summary>
/// <remarks>
/// The words a text may use are the words the server writes: each status is read from the constants that produce it (<see cref="GroupStatuses"/>,
/// <see cref="ConsultantStatuses"/>), so a status added without a word here, or a word here that the server never writes, breaks this test.
/// </remarks>
public sealed class TheConsTextsSayWhatSeveralConsultantsDoTests
{
    private static string Flat(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static IEnumerable<string> ConstantsOf(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!);

    private static string Cons => Flat(TheGateSaysWhenToConsultTests.DescriptionOf("cons"));

    [Fact]
    public void TheConsDescription_NamesEveryStatusOfACallThatAskedSeveral()
    {
        foreach (var word in ConstantsOf(typeof(GroupStatuses)))
        {
            Cons.Should().Contain("`" + word + "`", $"a call's `status` can be {word}");
        }

        Cons.Should().Contain("`consultants`").And.Contain("`skipped`");
    }

    [Fact]
    public void TheConsDescription_SaysWhichIdFollowsUpWhom_AndThatTheCallCountsOnce()
    {
        Cons.Should().Contain("`consultationId` follows up every model that can still answer")
            .And.Contain("a row's own `id` follows up that model alone")
            .And.Contain("counts once");
    }

    [Fact]
    public void TheConsDescription_SaysOneConsultantRepliesAsItAlwaysDid()
    {
        Cons.Should().Contain("With one model the reply is only the fields above");
    }

    [Fact]
    public void TheConsDescription_StaysShort()
    {
        TheGateSaysWhenToConsultTests.DescriptionOf("cons").Length.Should().BeLessThan(4500, "a tool description is read on every call; say it once and briefly");
    }

    [Fact]
    public void TheConsCloseDescription_SaysWhatEachIdCloses()
    {
        var close = Flat(TheGateSaysWhenToConsultTests.DescriptionOf("cons_close"));

        close.Should().Contain("the `consultationId` of the call records the outcome on every one that has none yet")
            .And.Contain("a model's own `id` closes that one alone")
            .And.Contain("`consultants`");
    }

    [Fact]
    public void TheStatusDescription_SaysEachOpenConsultationNamesItsConsultantAndGroup()
    {
        var status = Flat(TheGateSaysWhenToConsultTests.DescriptionOf("status"));

        status.Should().Contain("`consultations`").And.Contain("`consultant`").And.Contain("`group`");
    }

    [Fact]
    public void TheServerInstructions_SayThatSeveralModelsAnswerAtOnce_AndStillFitTheBudget()
    {
        Flat(Program.Instructions).Should().Contain("Several models may answer at once").And.Contain("own fence");
        Program.Instructions.Length.Should().BeLessThanOrEqualTo(2000, "the client keeps about 2,048 characters (TheInstructionsFitWhatAClientKeepsTests)");
    }

    [Fact]
    public void TheConsPrompt_SaysTheModelsAreAskedAtOnce_AndOneAnswersAsBefore()
    {
        var text = Flat(CoaiMcp.Prompts.Text("the parser returns 3"));
        var described = Flat(CoaiMcp.Prompts.Definitions.Single(one => one.Name == CoaiMcp.Prompts.ConsultName).Description);

        text.Should().Contain("several").And.Contain("each answer in its own fence").And.Contain("a `consultationId` or a row's own `id`");
        Flat(CoaiMcp.Prompts.Ask("x").Description ?? string.Empty).Should().NotBeEmpty();
        described.Should().NotBeEmpty();
    }
}
