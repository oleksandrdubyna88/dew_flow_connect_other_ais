using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consultation sends the consultant its row's system prompt, and nothing the consultant says back carries that text
/// into a reply or a record (the cadence consultation for epics 1–3 of research/PLAN_one_model_catalog.md, finding C2, C2c).
/// </summary>
/// <remarks>
/// The shipped map borrows the codex reviewer row, so a system prompt set on that row is the consultant's too — the same
/// rule a definition's own row follows. A CLI echoes what it is given (<c>codex exec</c> prints its prompt on stderr), so
/// the text is redacted from the child's output as a reviewer's is.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AConsultationCarriesItsRowsInstructionTests : ConsultScenarioBase
{
    private const string Instruction = "Answer in plain English, in five lines.";
}
