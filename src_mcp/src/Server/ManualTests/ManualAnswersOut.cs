using System.Text.Json.Serialization;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Server.Gates;

namespace CoaiMcp.Server.ManualTests;

/// <summary>What <c>show_manual_tests</c> answers.</summary>
public sealed record ShowManualTestsAnswer(string FileId, string Record, int Round, string When, string State, string Instruction);

/// <summary>One check as <c>manual_test_result</c> tells it: whole, so that an agent that did not do the work can go on.</summary>
public sealed record ManualTestState(PersonCheck Check, string Answer, string? Words = null, string? FileId = null, IReadOnlyList<GateImagePath>? Images = null);

/// <summary>What <c>manual_test_result</c> answers — a pure read.</summary>
public sealed record ManualTestResultAnswer(
    string Record, string Branch, string? Title, string? Issue, string Before, string After, IReadOnlyList<ManualTestState> Tests, IReadOnlyList<PendingSkip> PendingSkips, string Instruction);

/// <summary>What <c>record_manual_skip</c> and <c>close_manual_tests</c> answer.</summary>
public sealed record ManualNoted(string Record, string Said, string Before, string After);

/// <summary>The checks for a person as <c>open</c>, <c>status</c> and <c>resolve</c> say them: how many are due, and what to do.</summary>
public sealed record ManualStatus(string Record, string Before, int DueBefore, string After, int DueAfter, string Instruction)
{
    /// <summary>Whose branch it is, for the record of other work in this repository.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Branch { get; init; }
}
