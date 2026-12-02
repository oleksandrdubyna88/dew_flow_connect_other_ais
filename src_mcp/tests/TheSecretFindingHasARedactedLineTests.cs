using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 4 E4 s4 t1 — the notice <c>instructions-secret</c> gets the optional field <c>findings</c>: for each finding its class, its line and a CONTEXT line in which the server replaced the secret by its class in brackets
/// (<see cref="NoticeFinding"/> says the contract). The value is never in the notice, and the notice file never holds it.
/// </summary>
/// <remarks>
/// <para>The stand-in values below are made-up text of the shapes the redactor knows; none is a credential. The first test runs the real flow (the instruction step of a coder job prints the line) and reads the line the ledger
/// writer writes; the others hold the pieces: the window, the classes, the fail-closed branch, the old notice, the writer's own check over a finding that was built by hand.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheSecretFindingHasARedactedLineTests
{
    private const string Token = "ghp_abcdefghijklmnopqrstuvwxyz0123456789";

    private const string TokenBody = "abcdefghijklmnopqrstuvwxyz0123456789";

    private const string Password = "StandInSecretValue99";

    private static string InstructionsBlock(string script) =>
        $"instructions:\n  argv:\n    - \"/bin/sh\"\n    - \"-c\"\n    - {ToolchainFixture.Quote(script)}\n";

    private static CoderRig.Launch Green() => new(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report());

    private static ServerNotice NoticeWith(params NoticeFinding[] findings) => new()
    {
        Utc = ServerNotice.Iso(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero)),
        Class = "failure",
        Source = "role-jobs",
        Code = ServerNoticeCodes.InstructionsSecret,
        Subject = "r1",
        Title = "a title",
        Findings = findings,
    };

    private static JsonElement Written(ServerNotice notice) => JsonDocument.Parse(ServerNoticeLine.Of(notice)).RootElement;

    // ---------- d1, d2, d4: the real flow ----------

    [Fact]
    public async Task AnOutputLineWithAStandInValue_GivesAContextWithTheWordsAroundItAndTheMark_AndTheNoticeFileNeverHoldsTheValue()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: CoderRig.DefaultToolchain() + InstructionsBlock("printf 'a plain first line\\nremote: ghp_%s%s was printed here\\nlast\\n' abcdefghijklmnopqrst uvwxyz0123456789"));
        rig.Says("sonnet", Green());
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var notice = rig.Rig.NoticesOf(ServerNoticeCodes.InstructionsSecret).Should().ContainSingle("one notice for the finding").Subject;
        var finding = notice.Findings.Should().ContainSingle("one line holds the stand-in value").Subject;
        finding.Line.Should().Be(2);
        finding.Class.Should().Be(Redaction.FirstSecretClass($"remote: {Token}"));
        finding.Note.Should().BeEmpty();
        finding.Context.Should().Be("remote: ghp_[vendor-key] was printed here", "the words around the value stay and the value is its class in brackets");

        // The bytes the ledger writer puts on disk: the line, appended to a file of this test's own.
        using var folder = TempDir.For("coai-secret-finding-");
        var file = folder.At("server-notices.jsonl");
        JsonlLedger.AppendLine(file, ServerNoticeLine.Of(notice)).Should().BeTrue("the line was written");
        var bytes = File.ReadAllText(file);
        bytes.Should().Contain("remote: ghp_[vendor-key] was printed here").And.NotContain(Token).And.NotContain(TokenBody, "no part of the value is in the notice file");
        var row = JsonDocument.Parse(bytes.TrimEnd('\n')).RootElement;
        var written = row.GetProperty("findings").EnumerateArray().Should().ContainSingle().Subject;
        (written.GetProperty("class").GetString(), written.GetProperty("line").GetInt32(), written.GetProperty("context").GetString())
            .Should().Be((finding.Class, 2, finding.Context));
        row.GetProperty("title").GetString().Should().Contain("printed text the redactor flags (1 finding)", "the fields that exist today keep their text");
        row.GetProperty("detail").GetString().Should().Contain($"{finding.Class} at line 2");
    }

    // ---------- d2: the passes, the window ----------

    [Theory]
    [InlineData("login failed password=" + Password + " for user bob", "labelled", "login failed password=[labelled] for user bob")]
    [InlineData("clone https://bob:" + Password + "@example.com/r.git ok", "url-authority", "clone https://[url-authority]@example.com/r.git ok")]
    [InlineData("remote: " + Token + " was printed", "vendor-key", "remote: ghp_[vendor-key] was printed")]
    public void EachKindOfSpanIsReplacedByItsClass_AndTheWordsAroundItStay(string line, string kind, string expected)
    {
        Redaction.FirstSecretClass(line).Should().Be(kind, "the fixture is a line the redactor really flags, for the class this row says");

        var finding = NoticeFinding.Of(kind, 4, line);

        finding.Context.Should().Be(expected);
        finding.Context.Should().NotContain(Password).And.NotContain(TokenBody);
        finding.Note.Should().BeEmpty();
    }

    [Fact]
    public void AMarkIsNotMarkedAgain_ASecondPassOverAContextChangesNothing()
    {
        string[] lines =
        [
            "login failed password=" + Password + " for user bob",
            "GET /x?token=" + Password + "&a=1 200",
            "Authorization: Bearer " + Password + " sent",
            "clone https://bob:" + Password + "@example.com/r.git ok",
            "remote: " + Token + " twice " + Token,
        ];

        foreach (var line in lines)
        {
            Redaction.TryMarked(line, out var once).Should().BeTrue();
            once.Should().NotBe(line, $"the fixture holds a secret: {line.Replace(Password, "…")}");
            Redaction.TryMarked(once, out var twice).Should().BeTrue();
            twice.Should().Be(once, "a mark is replaced by the same mark: the second pass is how a context is held to be safe");
        }
    }

    [Fact]
    public void ALongLineIsCutTo160Characters_WithTheFirstMarkInsideAndAnEllipsisAtEachCutEnd()
    {
        var line = new string('w', 150) + " remote: " + Token + " " + new string('z', 300);

        var finding = NoticeFinding.Of("vendor-key", 7, line);

        finding.Context.Length.Should().BeLessThanOrEqualTo(NoticeFinding.ContextLimit);
        finding.Context.Should().Contain("[vendor-key]").And.StartWith("…").And.EndWith("…");
        finding.Context.Should().NotContain(TokenBody);
        finding.Note.Should().BeEmpty();
    }

    [Fact]
    public void ACutNeverLeavesTheHalfOfALaterMarkAtTheEnd()
    {
        // The second mark sits where the window ends: a half mark after a credential's name would read as a value to the second pass and withhold a context that is fine.
        var line = "remote: " + Token + " " + new string('w', 121) + " password=" + Password + " more";

        var finding = NoticeFinding.Of("vendor-key", 3, line);

        finding.Note.Should().BeEmpty("the context is kept: the cut did not leave half of a mark");
        finding.Context.Length.Should().BeLessThanOrEqualTo(NoticeFinding.ContextLimit);
        finding.Context.Should().NotContain(Password).And.NotContain(TokenBody);
    }

    [Fact]
    public void ACutNeverSplitsASurrogatePair()
    {
        var line = string.Concat(Enumerable.Repeat("😀", 100)) + " remote: " + Token + " " + string.Concat(Enumerable.Repeat("😀", 100));

        var finding = NoticeFinding.Of("vendor-key", 1, line);

        finding.Context.Should().Contain("[vendor-key]");
        finding.Context.Where(char.IsSurrogate).Should().HaveCount(finding.Context.Count(char.IsHighSurrogate) * 2, "every high surrogate has its low one");
        JsonDocument.Parse(ServerNoticeLine.Of(NoticeWith(finding))).RootElement.GetProperty("findings")[0].GetProperty("context").GetString().Should().Be(finding.Context);
    }

    // ---------- d3: fail closed ----------

    [Fact]
    public void WhenTheSecondPassStillFindsSomething_TheFindingHasNoContextAndSaysSo()
    {
        var finding = NoticeFinding.Of("vendor-key", 2, "remote: " + Token + " was printed", _ => string.Empty);

        finding.Context.Should().BeEmpty();
        finding.Note.Should().Be("context withheld");
        (finding.Class, finding.Line).Should().Be(("vendor-key", 2), "the class and the line are still the finding");
    }

    [Fact]
    public void AFindingInTheOutputAsAWholeHasNoContext()
    {
        var finding = NoticeFinding.Of("bearer", 0, "Bearer " + Password + "\nmore");

        finding.Context.Should().BeEmpty();
        finding.Note.Should().Be("context withheld");
        finding.Line.Should().Be(0);
    }

    [Fact]
    public void ALineThatTheMarkingPassesFindNothingIn_IsWithheld_NotWrittenAsItIs()
    {
        // The class says something was flagged, the line says nothing is (a class from another reading of the text): no mark, so no context. Never the raw line.
        var finding = NoticeFinding.Of("vendor-key", 5, "an ordinary line with nothing in it");

        finding.Context.Should().BeEmpty();
        finding.Note.Should().Be(NoticeFinding.Withheld);
    }

    [Fact]
    public void AFindingBuiltByHandWithTheValueInItsContext_IsWrittenWithTheNoteAndNeverTheValue()
    {
        // The writer asks the same question again, so a finding that did not come through the factory cannot put the value on disk either.
        var built = new NoticeFinding { Class = "vendor-key", Line = 2, Context = $"remote: {Token} was printed" };

        var line = ServerNoticeLine.Of(NoticeWith(built));

        line.Should().NotContain(Token).And.NotContain(TokenBody);
        var written = JsonDocument.Parse(line).RootElement.GetProperty("findings")[0];
        written.TryGetProperty("context", out _).Should().BeFalse();
        written.GetProperty("note").GetString().Should().Be("context withheld");
    }

    [Fact]
    public void AContextOverTheLimit_IsWrittenWithTheNote()
    {
        var built = new NoticeFinding { Class = "vendor-key", Line = 2, Context = new string('a', NoticeFinding.ContextLimit + 1) };

        JsonDocument.Parse(ServerNoticeLine.Of(NoticeWith(built))).RootElement.GetProperty("findings")[0].GetProperty("note").GetString().Should().Be("context withheld");
    }

    // ---------- d5: the older server, the shape of the field ----------

    [Fact]
    public void ANoticeWithNoFindings_HasNoFindingsField_AndAnEmptyListIsTheSame()
    {
        var plain = NoticeWith();
        var older = new ServerNotice { Utc = plain.Utc, Class = "failure", Source = "role-jobs", Code = ServerNoticeCodes.InstructionsSecret, Subject = "r1", Title = "a title" };

        plain.Findings.Should().BeNull("an empty list is absent, never written as []");
        ServerNoticeLine.Of(plain).Should().Be(ServerNoticeLine.Of(older)).And.NotContain("\"findings\":");
        NoticeFinding.NoContextSentence.Should().Be("no line context", "what a reader says of a notice with no findings field: it comes from a server that gave no line context");
    }

    [Fact]
    public void TheFindingsFieldIsTheLastMemberOfTheLine_AndNotInTheParsersOrder()
    {
        var notice = new ServerNotice
        {
            Utc = "2026-12-02T12:00:00.000Z",
            Class = "failure",
            Source = "role-jobs",
            Code = ServerNoticeCodes.InstructionsSecret,
            Subject = "r1",
            Seq = 3,
            More = new Dictionary<string, object> { ["n"] = 1 },
            Findings = [new NoticeFinding { Class = "vendor-key", Line = 1, Note = NoticeFinding.Withheld }],
        };

        var names = Written(notice).EnumerateObject().Select(p => p.Name).ToList();

        names.Should().Equal("utc", "class", "source", "code", "subject", "seq", "n", "findings");
        ServerNoticeLine.Order.Should().NotContain("findings", "the order the extension parser fixes is unchanged");
        ServerNoticeLine.NamedFields.Should().Contain("findings", "a `more` key may not shadow it");
    }

    [Fact]
    public void ANoticeCarriesAtMostTwentyFindings()
    {
        var one = new NoticeFinding { Class = "vendor-key", Line = 1, Note = NoticeFinding.Withheld };

        var act = () => NoticeWith([.. Enumerable.Repeat(one, NoticeFinding.MostPerNotice + 1)]);

        act.Should().Throw<ArgumentException>().WithMessage("*at most 20*");
        NoticeWith([.. Enumerable.Repeat(one, NoticeFinding.MostPerNotice)]).Findings.Should().HaveCount(20);
    }

    [Fact]
    public void ANoticeFromTheBuilder_HasNoFindingsFieldWhenTheOutputHadNoFinding()
    {
        // The producer asks only when there is a finding; this holds the builder's own answer for a list that is empty.
        var notice = RoleJobNoticesFor([]);

        notice.Findings.Should().BeNull();
        ServerNoticeLine.Of(notice).Should().NotContain("\"findings\":");
    }

    private static ServerNotice RoleJobNoticesFor(IReadOnlyList<InstructionSecret> found) =>
        RoleJobNotices.InstructionsSecret(new RoleJobRecord { JobId = "r1", Role = "coder", Repo = "/repo" }, found, "an ordinary line\n", DateTime.UtcNow);
}
