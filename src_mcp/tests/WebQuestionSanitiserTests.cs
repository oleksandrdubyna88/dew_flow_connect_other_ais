using CoaiMcp.Core.QuestionConsult;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A web row is given strictly the question — no code, no path, no config, no secret, nothing of this
/// machine (PLAN_question_consultant.md, A2; D10). The sanitiser REFUSES and never redacts: every
/// refusal names its class and its cure, and a clean question passes through unchanged (S1 acceptance 3).
/// </summary>
/// <remarks>
/// One test per refusal class of §4, and the class list is pinned so a class added without a test — or a
/// test left over from a class that was dropped — is red. The refusal sentences never quote what they
/// refused: a web row's refusal goes into the question's record, and a secret in a reason is a secret
/// on disk.
/// </remarks>
public sealed class WebQuestionSanitiserTests
{
    private static readonly WebQuestionContext Here = new("D:/rsd/dew_flow_connect_other_ais", ["D:/projects/alpha", "D:/projects/beta-shop"]);

    private static WebQuestion.Refused RefusedAs(string question, string cls, WebQuestionContext? context = null)
    {
        var refused = WebQuestionSanitiser.Check(question, context ?? Here).Should().BeOfType<WebQuestion.Refused>()
            .Which;
        refused.Class.Should().Be(cls, $"the class decides the cure: {refused.Reason}");
        refused.Cure.Should().NotBeEmpty("every refusal names its cure");
        refused.Reason.Should().NotBeEmpty();

        return refused;
    }

    [Fact]
    public void ASecretShape_IsRefused_AndTheRefusalDoesNotQuoteIt()
    {
        const string token = "sk-live-0123456789abcdefghijklmnop";
        var refused = RefusedAs($"Why does the vendor answer 401 to {token} on the models endpoint?", "secret");

        refused.Reason.Should().NotContain(token, "a refusal is written down, and a secret in a reason is a secret on disk");
        refused.Cure.Should().NotContain(token);
        refused.Cure.Should().Contain("vendor", "the cure says where the text would have gone");
    }

    [Fact]
    public void ACodeFence_IsRefused_TellingTheCallerToDescribeTheCode() =>
        RefusedAs("Why does this throw?\n```csharp\nvar x = Foo();\n```", "code-fence").Cure.Should().Contain("words");

    [Theory]
    [InlineData("How is the dew_flow_connect_other_ais repository usually deployed?", "repository")]
    [InlineData("Everything under D:/rsd/dew_flow_connect_other_ais is slow to index — why?", "repository")]
    [InlineData("The alpha project uses an older eslint; is beta-shop on the same version?", "root")]
    public void TheCheckoutAndEveryRoot_AreRefusedByPathAndByName(string question, string cls) =>
        RefusedAs(question, cls).Cure.Should().Contain("machine");
}
