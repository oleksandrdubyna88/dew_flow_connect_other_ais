using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The whole `consult` flow over the fake CLI standing in for codex: a conversation opened, resumed
/// by the vendor's own id, capped, counted and recorded — with nothing in the repository touched.
/// </summary>
/// <remarks>
/// This is the scenario <c>ScenarioCoverageTests</c> demands for the ninth tool. Nothing here
/// reaches a real model or the network.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ConsultScenarioTests : ConsultScenarioBase
{
    [Fact]
    public async Task AFirstTurn_AnswersFenced_AndOpensAConversation()
    {
        var reply = await Consult(Service(), "The parser returns 3 where 4 is expected, after two fix attempts.");

        reply.TryGetProperty("error", out _).Should().BeFalse(reply.ToString());
        reply.GetProperty("turnIndex").GetInt32().Should().Be(1);
        reply.GetProperty("maxTurns").GetInt32().Should().Be(5);
        reply.GetProperty("consultationId").GetString().Should().NotBeNullOrEmpty();

        var advice = Advise(reply);
        advice.Should().Contain("status=\"advisory_only\"");
        advice.Should().Contain(Advice);
        advice.Should().Contain("unverified external suggestion");
    }

    /// <summary>
    /// A REFUSED call spends nothing: the cap counts consultations, not attempts.
    /// </summary>
    /// <remarks>
    /// The count used to be taken at the top, before the lock and before every check below it — so an
    /// id belonging to another checkout, a vendor row somebody switched off, a missing runtime or a
    /// lock held by another consultation each cost the caller one of their calls while no consultant
    /// ran. `ConsultCallCounter` has no refund, so a caller could burn the whole cap on refusals and
    /// then be told they had used it up. (CodeRabbit, on the pull request.)
    /// </remarks>
    [Fact]
    public async Task ACallTheServerRefused_DoesNotComeOutOfTheCap()
    {
        var service = Service(callsPerSession: 2, settingsSource: new SettingsFileFacts("/data/side/settings.json", SettingsFileFacts.Read, "2.3.0", "2026-12-11T09:29:00Z"));

        // Two refusals, neither of which reaches a consultant: an id this server never wrote.
        Refusal(await Consult(service, "still stuck", id: new string('b', 32)))
            .Should().Contain("no consultation");
        Refusal(await Consult(service, "still stuck", id: new string('c', 32)))
            .Should().Contain("no consultation");

        // The budget is untouched, so both real consultations still run.
        var first = await Consult(service, "the parser returns 3 where 4 is expected");
        first.TryGetProperty("error", out _).Should().BeFalse(first.ToString());

        Answer("0198-second", Advice);
        var second = await Consult(service, "and the lock is taken after the read");
        second.TryGetProperty("error", out _).Should().BeFalse(second.ToString());

        // And the cap itself still holds on the third.
        Answer("0198-third", Advice);
        Refusal(await Consult(service, "a third thing entirely"))
            .Should().Contain("cons calls, the cap")
            .And.Contain("settings file /data/side/settings.json, written by extension 2.3.0 at 2026-12-11T09:29:00Z", "the refusal says which settings file the cap was read beside (issue #1153)");
    }

    [Fact]
    public async Task TheConsultantIsHandedTheWorkingTreeTheSERVERCollected()
    {
        var recorded = TempDir.For("coai-consult-argv-").Path;
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", recorded);
        try
        {
            await Consult(Service(), "why is the count wrong");

            var prompt = Directory.EnumerateFiles(recorded, "*.argv")
                .Select(LaunchRecords.Read)
                .Select(fields => fields.Split('\0')[^1])
                .Single();

            prompt.Should().Contain("// was 4", "the modified tracked file");
            prompt.Should().Contain("a file nobody committed", "the untracked file");
            prompt.Should().Contain("READ-ONLY checkout");
            prompt.Should().Contain("this is turn 1, 4 remain");
            prompt.TrimEnd().Should().EndWith("why is the count wrong", "the problem is last");
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(recorded, recursive: true);
        }
    }

    [Fact]
    public async Task ASecondTurn_ResumesTheSameVendorConversation()
    {
        var service = Service();
        var first = await Consult(service, "the count is 3 and should be 4");
        var id = first.GetProperty("consultationId").GetString()!;

        var recorded = TempDir.For("coai-consult-resume-").Path;
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", recorded);
        try
        {
            var second = await Consult(service, "I ran your check: with two fields it prints 3, at Parser.cs:1", id);

            second.TryGetProperty("error", out _).Should().BeFalse(second.ToString());
            second.GetProperty("turnIndex").GetInt32().Should().Be(2);
            second.GetProperty("consultationId").GetString().Should().Be(id);

            var argv = LaunchRecords.Read(Directory.EnumerateFiles(recorded, "*.argv").Single()).Split('\0');
            argv.Should().ContainInOrder("exec", "resume", "0198f2c1-first");
            argv[^1].Should().NotContain("diff --git", "a remembering vendor is not re-sent the tree");
            argv[^1].Should().Contain("has not moved");
            argv[^1].Should().Contain("What the caller verified since your last advice");
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
            Directory.Delete(recorded, recursive: true);
        }
    }

    [Fact]
    public async Task TheCapClosesTheConsultation_AndSaysSo()
    {
        var service = Service(turns: 2);
        var id = (await Consult(service, "turn one")).GetProperty("consultationId").GetString()!;
        (await Consult(service, "turn two", id)).GetProperty("turnIndex").GetInt32().Should().Be(2);

        var refused = await Consult(service, "turn three", id);

        Refusal(refused).Should().Contain("all 2 of its turns are used").And.Contain("COAI_CONS_TURNS");
    }

    // ---------- how it ended (issue #309) ----------

    /// <summary>
    /// The tenth tool, over a real consultation: opened, answered, then ENDED with a verdict.
    /// </summary>
    /// <remarks>
    /// The flow the surface had no verb for. Before it a consultation sat at <c>open</c> until a
    /// sweep took it, and the log could say what it cost but never whether it helped.
    /// </remarks>
    [Fact]
    public async Task AConsultationIsClosedWithAVerdict_AndTheRecordKeepsIt()
    {
        var service = Service();
        var id = (await Consult(service, "the parser returns 3 where 4 is expected")).GetProperty("consultationId").GetString()!;

        var closed = await Close(service, id, "solved", "the loop stopped one short; fixed and the test is green");

        closed.TryGetProperty("error", out _).Should().BeFalse(closed.ToString());
        closed.GetProperty("outcome").GetString().Should().Be("solved");
        closed.GetProperty("recorded").GetBoolean().Should().BeTrue();

        // On the RECORD, which is what the log projects and what survives a restart.
        var record = new ConsultationStore(_data).Read(id)!;
        record.Outcome.Should().Be("solved");
        // WHO said it, as a field. The note is a person's or an AI's own words and may contain
        // anything at all, so the one thing an export must never do is read English to decide
        // whether a verdict came from the caller, from a person, or from the clock.
        record.OutcomeBy.Should().Be("caller", "the tool is the caller's own door, not the panel's");
        record.Status.Should().Be(ConsultationStatuses.Closed);
        record.EndedUtc.Should().NotBeEmpty();
        record.Reason.Should().Contain("the loop stopped one short");
    }

    [Fact]
    public async Task AnInterruptedTurn_IsResumableAndIsNotCountedAgainstTheCap()
    {
        // The vendor accepted the turn — its thread id is on the stream — and the answer never
        // arrived. Paying for it twice is what the interrupted state exists to prevent. A TRANSIENT
        // failure (a throttle here): since epic 2's review only those are resumed — a CLI that exited on
        // an error of its own ends the consultation instead.
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", "{\"type\":\"thread.started\",\"thread_id\":\"0198-kept\"}\n");
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", "codex: rate limit reached, try again in 2s");
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "1");
        var service = Service();

        var interrupted = await Consult(service, "the count is wrong");

        Refusal(interrupted).Should().Contain("was NOT counted").And.Contain("consultationId");
        var record = new ConsultationStore(_data).All().Single();
        record.Status.Should().Be(ConsultationStatuses.Interrupted);
        record.Handle.Should().Be("0198-kept");
        record.Turns.Should().BeEmpty("an interrupted turn is not a turn");
    }

    /// <summary>
    /// Story 3.3 of the "every round is counted" plan: a failed turn's ledger row keeps the vendor's reason whole, and
    /// redacted. It was the summary's 160-character cut of the CLI's stderr, unredacted.
    /// </summary>
    [Fact]
    public async Task AFailedTurnsLedgerRow_KeepsTheReasonWhole_AndRedacted()
    {
        const string bearer = "abcdefghijklmnopqrstuvwxyz0123456789";
        const string tail = "and the gateway explained at length, past any summary's width, why it would not take the call";
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", $"error: Authorization: Bearer {bearer} was refused, {tail}");
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "1");

        await Consult(Service(), "the count is wrong");

        var row = (await File.ReadAllLinesAsync(Path.Combine(_data, "usage.jsonl"), TestContext.Current.CancellationToken))
            .Should().ContainSingle().Subject;
        row.Should().NotContain(bearer, "a vendor's stderr is written down whole only after it is redacted");
        JsonDocument.Parse(row).RootElement.GetProperty("outcome").GetString().Should()
            .Contain(tail, "the ledger's outcome is the vendor's whole reason, not the summary's cut");
    }

    [Fact]
    public async Task AConsultantThatWritesInTheTree_HasItsAdviceWithheld_AndTheFileIsLeftAlone()
    {
        // The whole reason the invariant exists: read-only is the VENDOR's promise, not ours. The
        // stand-in breaks it, answers perfectly well, and the answer is still withheld.
        var written = Path.Combine(_repo, "the-consultant-wrote-this.txt");
        Environment.SetEnvironmentVariable("FAKECLI_SIDE_EFFECT", written);
        try
        {
            var refused = await Consult(Service(), "why is the count wrong");

            var sentence = Refusal(refused);
            sentence.Should().Contain("the working tree changed").And.Contain("the-consultant-wrote-this.txt");
            sentence.Should().Contain("cannot say who wrote", "two snapshots cannot name a writer, and the person's own editor is in the same window");
            sentence.Should().Contain("nothing was touched");
            sentence.Should().NotContain(Advice, "advice from a run that broke the invariant is not handed over");
            File.Exists(written).Should().BeTrue("nothing is deleted — that file may be the person's");

            var record = new ConsultationStore(_data).All().Single();
            record.Status.Should().Be(ConsultationStatuses.Failed);
            record.Alert.Should().Contain("the-consultant-wrote-this.txt");
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_SIDE_EFFECT", null);
        }
    }

    /// <summary>
    /// Switched off is a SENTENCE, and it is the first thing the tool says.
    /// </summary>
    /// <remarks>
    /// The tool stays in the list when the feature is off — a caller that cannot see the tool cannot
    /// be told why it is not there — so the refusal has to name the setting and the panel section
    /// that writes it. Asserted with an empty problem statement as well, because the guard's PLACE is
    /// half of it: an off feature that first complains about an argument reads like a broken tool
    /// rather than a closed one.
    /// </remarks>
    [Fact]
    public async Task SwitchedOff_RefusesByNameAndLaunchesNothing()
    {
        var before = await Status();

        var refusal = Refusal(await Consult(Service(enabled: false), "The parser returns 3 where 4 is expected."));

        refusal.Should().Contain("switched off").And.Contain("COAI_CONS_ENABLED").And.Contain("ConnectOtherAIs > Cons");
        Refusal(await Consult(Service(enabled: false), "   ")).Should().Contain("switched off",
            "an off feature answers for being off, not for the shape of a call nobody is going to make");
        // The tree is DIRTY here on purpose — the uncommitted change is what a consultation sends —
        // so the guarantee is that a refusal left it exactly as it was, not that it is clean.
        (await Status()).Should().Be(before, "a refusal touches nothing in the checkout");
    }

    /// <summary>
    /// A definition on a runtime the consultant may not run on is refused by name — caller kind,
    /// vendor, runtime and the allowlist — and nothing is built or launched for it.
    /// </summary>
    /// <remarks>
    /// The security half of the story. Excluding Team servers from the panel's picker does not
    /// exclude <c>remote</c> from the WIRE: a hand-edited or stale settings file can name it, and a
    /// working tree must never be routed at a Team server by a consultation. The refusal has to come
    /// from the guard on the definition — which knows the caller — and not from the adapter factory
    /// after a provider row was already built for it, whose sentence knows no caller.
    /// </remarks>
    [Fact]
    public async Task ADefinitionOnTheRemoteRuntime_IsRefusedByName_BeforeAnyProviderIsBuilt()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var before = await Status();
        var service = Service(
            providers: [],
            consultants: new Dictionary<string, IReadOnlyList<ConsultantChoice>>
            {
                [CallerIdentity.Claude] = [new("remsoftdev-codex", Runtime: "remote", BaseUrl: "https://coai.example.test")],
            });

        var refusal = Refusal(await Consult(service, "The parser returns 3 where 4 is expected."));

        refusal.Should().Contain("'claude' caller", "the guard knows who is calling; the adapter factory's refusal does not")
            .And.Contain("remsoftdev-codex")
            .And.Contain("'remote'")
            .And.Contain(string.Join(", ", ConsultantResolution.Consulting), "the allowlist is named so the cure is on screen")
            .And.Contain("ConnectOtherAIs > Cons");
        new ConsultationStore(_data).All().Should().BeEmpty("nothing was built, so nothing was recorded");
        (await Status()).Should().Be(before, "a refusal touches nothing in the checkout");
    }

    /// <summary>
    /// A legacy reference — no runtime — still resolves through the reviewer rows, and takes the
    /// row's model where the entry names none.
    /// </summary>
    /// <remarks>
    /// The dual read the plan round required: a settings file written before definitions existed
    /// carries a bare reference and must not need a rewrite. This is rule (a) on an enabled row —
    /// the semantics the entry always had, materialised — and it is the guard that the change did
    /// not break what already worked.
    /// </remarks>
    [Fact]
    public async Task ALegacyReferenceWithNoRuntime_StillResolvesThroughTheReviewerRows()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var service = Service(providers: [new("codex") { ExecutablePath = FakeCliExe, Model = "gpt-5.6-luna" }]);

        var reply = await Consult(service, "The parser returns 3 where 4 is expected, after two fix attempts.");

        reply.TryGetProperty("error", out _).Should().BeFalse(reply.ToString());
        var record = new ConsultationStore(_data).All().Single();
        record.Vendor.Should().Be("codex");
        record.Model.Should().Be("gpt-5.6-luna", "rule (a) materialises the row's model where the entry names none");
        record.Runtime.Should().Be("codex");
    }

    private async Task<string> Status()
    {
        var result = await _launcher.RunAsync(
            new ProcessRequest("git", ["status", "--porcelain=v1", "--untracked-files=all"], _repo), TestContext.Current.CancellationToken);

        return result.StdOut;
    }
}
