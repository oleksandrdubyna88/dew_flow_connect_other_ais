using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What a round SPENT and what it can still show for a failure — the two things an independent
/// verification pass found wrong on 2026-09-01, both of which had a doc comment claiming otherwise.
/// </summary>
/// <remarks>
/// In the <c>fakecli-env</c> collection because it LAUNCHES the fake CLI, whose behaviour is
/// steered by process-wide environment variables that other classes set and clear. A verb this
/// class passes in argv is only read when <c>FAKECLI_MODE</c> is unset, so running beside a class
/// that sets it is a race with nothing holding it off.
/// </remarks>
[Collection("fakecli-env")]
public sealed class LedgerAndEvidenceTests : IDisposable
{
    private readonly string _dir = TempDir.For("coai-ledger-").Path;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static ReviewerInvocation Invocation(string provider = "antigravity") =>
        new(provider, RoleCatalog.ArchitectureRole, new ProcessRequest("x", [], "."));

    /// <summary>
    /// Reads the ledger the way anything else would have to while a server is writing it.
    /// </summary>
    /// <remarks>
    /// <c>File.ReadAllLines</c> asks for <c>FileShare.Read</c>, which refuses to open a file some
    /// other handle has open for WRITING — so the first version of this helper failed the very
    /// test that proves two servers can both append. The panel reads this file too; a reader that
    /// cannot tolerate a live writer is the same defect one level up.
    /// </remarks>
    private IReadOnlyList<string> Lines()
    {
        var path = System.IO.Path.Combine(_dir, "usage.jsonl");
        if (!File.Exists(path))
        {
            return [];
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    // ---------- a reviewer that found NOTHING ----------
    //
    // Measured 2026-09-08, 16:12 UTC: eight remote reviewers answered `{"findings": []}` on a diff
    // the local reviewer found eleven things in — codex in 4.5 to 24.8 seconds, for 44 to 94 output
    // tokens each. Across every code round since 2026-09-01 codex had done that ONCE in ~400 runs,
    // and four of those runs are in that one round.
    //
    // It could not be diagnosed, because an `ok` outcome with zero findings kept nothing: the raw
    // text was dropped, and only a PARSE failure reached `unparseable/`. So "did the model answer
    // emptily, or was it handed a prompt that deserved an empty answer" had no artefact behind it.

    private const string OneFinding = """
        {"findings": [
          {"severity": "major", "category": "security", "file": "app.cs", "line": 10,
           "title": "token compared with ==", "why": "timing side channel", "fix": "FixedTimeEquals"}
        ]}
        """;

    [Fact]
    public async Task KeepingEvidenceNeverFailsARound()
    {
        // A full disk, a permission change, a directory that is really a file: none of them may
        // turn a review the vendor answered perfectly well into a failed one. Already true of the
        // unparseable path; it has to stay true of this one.
        var blocked = System.IO.Path.Combine(_dir, "blocked");
        await File.WriteAllTextAsync(blocked, "not a directory", TestContext.Current.CancellationToken);
        var executor = new ReviewerExecutor(new ProcessLauncher(), keepEmptyIn: blocked);

        var outcome = await executor.RunAsync(
            FakeCliInvocations.Invoke("gemini", ["emit", FakeCliInvocations.CleanReview]),
            ct: TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.Ok>()
            .Which.Evidence.Should().BeEmpty("nothing was kept, and the round carried on regardless");
    }
}
