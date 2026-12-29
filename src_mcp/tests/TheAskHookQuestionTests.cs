using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Hooks;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The consask question and context made from the tool input (epoch 4 E1 s3 t1): each question with its number, its labels, its descriptions and its flag; the
/// context with the options again and the last assistant text; a transcript read only inside the Claude projects folder; nothing secret leaves.
/// </summary>
public sealed class TheAskHookQuestionTests : IDisposable
{
    private const string Instruction = "# Answer in the place of the person\nReply with ONE JSON object.";

    private readonly TempDir _root = TempDir.For("coai-askhook-question-");

    private ClaudeHome Home => new(_root.At("projects"), _root.At("sessions"));

    private static AskHookCall Two => AskHookFixtures.Accepted(AskHookFixtures.TwoQuestionCall());

    public void Dispose() => _root.Dispose();

    [Fact]
    public void AQuestionWithTheShapeOfASecret_IsRefused_NotRedacted()
    {
        var secret = AskHookFixtures.Accepted(AskHookFixtures.Call(AskHookFixtures.SessionId, string.Empty,
            AskHookFixtures.ColorQuestionNode("Should I use the key sk-ant-api03-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA for this?")));

        AskHookQuestion.Ask(secret, Instruction).Should().BeOfType<AskHookAsk.Refused>().Which.Why.Should().Be("secret-shape");
    }

    [Fact]
    public void TheContext_IsCutToTheToolsLimit_AndTheTextOfTheAssistantIsRedacted()
    {
        var long1 = string.Join("\n", Enumerable.Range(0, 2000).Select(n => $"line {n} of what was said"));
        var context = AskHookQuestion.Context(Two, long1 + "\nkey sk-ant-api03-BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB");

        Encoding.UTF8.GetByteCount(context).Should().BeLessThanOrEqualTo(QuestionConsultService.MaxContextBytes);
        context.Should().Contain("[…cut]");
        AskHookQuestion.Context(Two, "key sk-ant-api03-BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB").Should().NotContain("BBBBBBBBBB");
    }

    // ---------- the transcript ----------

    private string Transcript(string folder, string name, params string[] lines)
    {
        var path = _root.At(Path.Combine(folder, name));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, lines);

        return path;
    }
}
