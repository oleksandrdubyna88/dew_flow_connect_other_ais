using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// S3 of <c>research/PLAN_a_reviewer_is_not_sent_more_than_it_can_read.md</c> (D8, D9): a plan reviewer that answered only
/// <c>PLAN_INCOMPLETE &lt;id&gt;</c> is ONE failed outcome everywhere — the spending ledger, the live view, the audit, the
/// local stand-down and the round's own results — never <c>ok</c> in four places and a failure in the fifth.
/// </summary>
/// <remarks>
/// <para><b>The defect.</b> The fold ran on <c>results</c> AFTER the fan-out, while the progress callback had already shown
/// the reviewer as finished, written its ledger line (<c>outcome: ok</c>), logged it as answered and — for the local
/// reviewer's stand-down (issue #485) — counted its token finding as one quiet remark. The spending record said a
/// reviewer answered that never saw the plan, and a cloud reviewer that answered ONLY the token could make the cloud look
/// quiet, so the one reviewer able to read the plan was never started.</para>
/// <para><b>What must be true.</b> The fold is applied once, at the scheduler's terminal point, so every reader sees the
/// settled outcome; the tokens it spent stay on the line (D9).</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class APlanReviewerThatDidNotGetThePlanIsOneFailedOutcomeTests : FakeCliRoundTests
{
    private const string Plan = "# PLAN — a thing\n\n## Build order\n\n1. one\n2. two\n\nthe very last line of the plan";

    private const string Spent = """{"input_tokens": 61900, "output_tokens": 71}""";

    private static readonly string Id = DocumentRules.ArtifactIdOf(Plan);

    private JsonElement[] Ledger() =>
        [.. File.ReadAllLines(Path.Combine(_data, "usage.jsonl")).Select(line => JsonDocument.Parse(line).RootElement)];
}
