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
        finding.Context.Should().Be("remote: ghp_[vendor-key]", "the words before the value stay, the value is its class in brackets, and NOTHING follows the mark");

        // The bytes the ledger writer puts on disk: the line, appended to a file of this test's own.
        using var folder = TempDir.For("coai-secret-finding-");
        var file = folder.At("server-notices.jsonl");
        JsonlLedger.AppendLine(file, ServerNoticeLine.Of(notice)).Should().BeTrue("the line was written");
        var bytes = File.ReadAllText(file);
        bytes.Should().Contain("remote: ghp_[vendor-key]\"").And.NotContain(Token).And.NotContain(TokenBody, "no part of the value is in the notice file");
        var row = JsonDocument.Parse(bytes.TrimEnd('\n')).RootElement;
        var written = row.GetProperty("findings").EnumerateArray().Should().ContainSingle().Subject;
        (written.GetProperty("class").GetString(), written.GetProperty("line").GetInt32(), written.GetProperty("context").GetString())
            .Should().Be((finding.Class, 2, finding.Context));
        row.GetProperty("title").GetString().Should().Contain("printed text the redactor flags (1 finding)", "the fields that exist today keep their text");
        row.GetProperty("detail").GetString().Should().Contain($"{finding.Class} at line 2");
    }

    // ---------- d2: the passes, the window ----------

    [Theory]
    [InlineData("login failed password=" + Password + " for user bob", "labelled", "login failed password=[labelled]")]
    [InlineData("clone https://bob:" + Password + "@example.com/r.git ok", "url-authority", "clone https://[url-authority]")]
    [InlineData("remote: " + Token + " was printed", "vendor-key", "remote: ghp_[vendor-key]")]
    public void EachKindOfSpanIsReplacedByItsClass_AndOnlyTheWordsBeforeItStay(string line, string kind, string expected)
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
    public void ALongLineIsCutFromTheLeftTo160Characters_WithAnEllipsisAtTheStartAndTheMarkLast()
    {
        var line = string.Concat(Enumerable.Repeat("word ", 40)) + "remote: " + Token + " " + new string('z', 300);

        var finding = NoticeFinding.Of("vendor-key", 7, line);

        finding.Context.Length.Should().BeLessThanOrEqualTo(NoticeFinding.ContextLimit);
        finding.Context.Should().StartWith("…").And.EndWith("[vendor-key]");
        finding.Context.Should().NotContain(TokenBody);
        finding.Note.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ACutNeverSplitsASurrogatePair_AndNeverThrows_WhereTheCutFallsOnEitherHalf(string pad)
    {
        // The cut is from the left; the padding moves it from a high to a low surrogate. The mark is at the END of the line's kept part.
        var line = string.Concat(Enumerable.Repeat("😀", 100)) + pad + "remote: " + Token + " " + string.Concat(Enumerable.Repeat("😀", 100));

        var finding = NoticeFinding.Of("vendor-key", 1, line);

        finding.Context.Should().EndWith("[vendor-key]").And.StartWith("…");
        finding.Context.Length.Should().BeLessThanOrEqualTo(NoticeFinding.ContextLimit);
        finding.Context.Where(char.IsHighSurrogate).Should().HaveCount(finding.Context.Count(char.IsLowSurrogate), "every high surrogate has its low one");
        JsonDocument.Parse(ServerNoticeLine.Of(NoticeWith(finding))).RootElement.GetProperty("findings")[0].GetProperty("context").GetString().Should().Be(finding.Context);
    }

    [Fact]
    public void AMarkAtTheVeryEndOfALongLineOfSurrogates_DoesNotThrow()
    {
        // The case that threw: a low surrogate where the cut begins, near the end of a long line.
        var line = string.Concat(Enumerable.Repeat("😀", 100)) + " x remote: " + Token;

        var act = () => NoticeFinding.Of("vendor-key", 1, line);

        act.Should().NotThrow();
        act().Context.Should().EndWith("[vendor-key]");
    }

    // ---------- d3: fail closed ----------

    [Fact]
    public void WhenTheSecondPassStillFindsSomething_TheFindingHasNoContextAndSaysSo()
    {
        var finding = NoticeFinding.Of("vendor-key", 2, "remote: " + Token + " was printed", (_, _) => string.Empty);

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

    // ---------- the security verify of s4 t1: E4S-1 to E4S-6 ----------

    private static NoticeFinding Real(string line) => NoticeFinding.Of(Redaction.FirstSecretClass(line), 1, line);

    [Theory]
    [InlineData("token=abc user\t" + Token, TokenBody)]
    [InlineData("password=abc sent Bearer\t" + Password, Password)]
    [InlineData("progress\rremote: " + Token, TokenBody)]
    [InlineData("token=abc user\r\n" + Token, TokenBody)]
    public void E4S1_TheMarkerReadsTheCharactersTheDetectorReads_ATabOrACrInFrontOfAValueIsNotAWayAround(string line, string value)
    {
        Redaction.FirstSecretClass(line).Should().NotBeEmpty("the detector flags the line, tab and CR kept");

        Redaction.TryMarked(line, out var marked).Should().BeTrue();
        marked.Should().NotContain(value, "the marker flags the same span: no value is left in the marked line");
        marked.Should().NotContainAny("\t", "\r", "\n");

        var finding = Real(line);
        (finding.Context + ServerNoticeLine.Of(NoticeWith(finding))).Should().NotContain(value);
    }

    [Theory]
    [InlineData("DB_PASSWORD=Xk9;mQ2)vL7pW", "DB_PASSWORD=[labelled]", "mQ2")]
    [InlineData("password: \"correct horse battery\"", "password: \"[labelled]", "horse")]
    [InlineData("mysql://root:p@ssw0rd@db.local/app", "mysql://[url-authority]", "ssw0rd")]
    public void E4S2_NothingFollowsTheMark_SoTheRestOfAValueIsNeverWritten(string line, string expected, string rest)
    {
        var finding = Real(line);

        finding.Context.Should().Be(expected);
        finding.Context.Should().NotContain(rest);
        ServerNoticeLine.Of(NoticeWith(finding)).Should().NotContain(rest);
    }

    [Fact]
    public void E4S2_AValueLongerThanTheRedactorsBound_LeavesNoTailInTheContext()
    {
        var line = "client-key-data: " + new string('A', 4200) + "ENDOFTHEKEYTAIL";

        var finding = Real(line);

        finding.Context.Should().Be("client-key-data: [labelled]");
        ServerNoticeLine.Of(NoticeWith(finding)).Should().NotContain("ENDOFTHEKEYTAIL").And.NotContain("AAAAAAAAAAAAAAAAAAAA");
    }

    [Theory]
    [InlineData("cfg Zm9vYmFyYmF6cXV4MTIzNDU2Nzg5 password=" + Password, "a run of 20 or more token characters before the mark")]
    [InlineData("mysql -u root -p hunter2 password=" + Password, "the password flag -p")]
    [InlineData("tool --password hunter2 password=" + Password, "the password flag --password")]
    [InlineData("login user:abc@host password=" + Password, "a user:secret@ form")]
    public void E4S4_ASecondSecretOfAnUnknownShapeBeforeTheMark_WithholdsTheWholeContext(string line, string because)
    {
        var finding = Real(line);

        finding.Context.Should().BeEmpty(because);
        finding.Note.Should().Be(NoticeFinding.Withheld);
    }

    [Fact]
    public void E4S4_AContextWhoseFirstMarkIsNotTheMarkOfTheFindingsClass_IsWithheld()
    {
        var line = "login password=" + Password + " then " + Token;

        NoticeFinding.Of("vendor-key", 1, line).Note.Should().Be(NoticeFinding.Withheld, "the first mark is [labelled], and the class of the finding is vendor-key");
        NoticeFinding.Of("labelled", 1, line).Context.Should().Be("login password=[labelled]");
    }

    [Fact]
    public void TheShippedCheckIsWhatWithholds_AHandBuiltContextThatBreaksARuleIsRefusedAtTheWriterToo()
    {
        foreach (var (context, kind) in new[]
        {
            ("password=[labelled] and the rest of the value", "labelled"),
            ("ghp_[vendor-key]", "labelled"),
            ("-p hunter2 password=[labelled]", "labelled"),
            ("Zm9vYmFyYmF6cXV4MTIzNDU2Nzg5 password=[labelled]", "labelled"),
        })
        {
            NoticeFinding.Writable(context, kind).Should().BeEmpty($"'{context}' breaks a rule of the shape");
            var written = JsonDocument.Parse(ServerNoticeLine.Of(NoticeWith(new NoticeFinding { Class = kind, Line = 1, Context = context }))).RootElement.GetProperty("findings")[0];
            written.TryGetProperty("context", out _).Should().BeFalse();
        }

        NoticeFinding.Writable("login password=[labelled]", "labelled").Should().Be("login password=[labelled]");
    }

    [Fact]
    public void WhenTheMarkingTimesOut_NoTextComesBack_NotTheRawLine()
    {
        var ok = Redaction.TryMarked("password=" + Password, _ => throw new System.Text.RegularExpressions.RegexMatchTimeoutException("x", "y", TimeSpan.FromSeconds(2)), out var marked);

        ok.Should().BeFalse();
        marked.Should().BeEmpty("a search that could not finish does not hand back the line it was given");
    }

    [Fact]
    public void AQuoteABackslashAndAControlCharacterBeforeTheMark_LeaveOneValidJsonLineWithTheSameText()
    {
        var line = "say \"hi\\\" and \u0001 bell then password=" + Password;

        var finding = Real(line);

        finding.Context.Should().Be("say \"hi\\\" and  bell then password=[labelled]");
        var written = ServerNoticeLine.Of(NoticeWith(finding));
        written.TrimEnd('\n').Should().NotContain("\n", "one line");
        JsonDocument.Parse(written).RootElement.GetProperty("findings")[0].GetProperty("context").GetString().Should().Be(finding.Context);
    }

    [Fact]
    public void TheClassOfAFindingBuiltByHandIsCleanedLikeEveryOtherString()
    {
        var built = new NoticeFinding { Class = "password=" + Password, Line = 1, Context = "x password=[labelled]" };

        var line = ServerNoticeLine.Of(NoticeWith(built));

        line.Should().NotContain(Password);
        JsonDocument.Parse(line).RootElement.GetProperty("findings")[0].GetProperty("class").GetString().Should().Be("password=[redacted]");
    }

    [Fact]
    public async Task AMultiLinePrivateKeyInTheRealFlow_GivesNoContextAndNeverAWordOfTheBody()
    {
        // The header and the footer are built by the shell from two pieces: argv of a toolchain step may not hold the whole shape.
        const string Script = "printf '%s\\n' 'first line'; printf '%s%s\\n' '-----BEGIN PRIV' 'ATE KEY-----'; printf '%s\\n' 'MIIEstandInBodyLineOne' 'standInBodyLineTwo'; printf '%s%s\\n' '-----END PRIV' 'ATE KEY-----'; printf '%s\\n' 'last'";
        await using var rig = await CoderRig.CreateAsync(toolchain: CoderRig.DefaultToolchain() + InstructionsBlock(Script));
        rig.Says("sonnet", Green());

        var (_, ended) = await rig.RunAsync(rig.NewJob());

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var notice = rig.Rig.NoticesOf(ServerNoticeCodes.InstructionsSecret).Should().ContainSingle().Subject;
        notice.Findings.Should().NotBeNullOrEmpty().And.OnlyContain(finding => finding.Context.Length == 0 && finding.Note == NoticeFinding.Withheld, "a key block has no line that may be shown");
        var line = ServerNoticeLine.Of(notice);
        line.Should().NotContain("MIIEstandInBodyLineOne").And.NotContain("standInBodyLineTwo");
    }

    // ---------- the re-verify of s4 t1: E4S-9, E4S-4 (the rest), E4S-11 ----------

    /// <summary>The finding for the class of the FIRST mark of the line, so a withheld context is withheld by a guard and not by a class that does not match.</summary>
    private static NoticeFinding RealFirst(string line)
    {
        Redaction.TryMarked(line, out var marked).Should().BeTrue();
        var at = Redaction.FirstMarkAt(marked);
        at.Should().BeGreaterThanOrEqualTo(0, "the fixture holds a span the redactor marks");

        return NoticeFinding.Of(Redaction.MarkClassAt(marked, at), 1, line);
    }

    [Fact]
    public void E4S9_ALongTokenFarBeforeTheMark_IsNotHiddenByTheCut()
    {
        var line = "Zm9vYmFyYmF6cXV4MTIzNDU2Nzg5MDEyMzQ1Njc4 " + string.Concat(Enumerable.Repeat("ab ", 40)) + "password=" + Password;

        var finding = RealFirst(line);

        finding.Context.Should().BeEmpty("the prefix holds a run of 20 or more token characters, wherever the cut falls");
        finding.Note.Should().Be(NoticeFinding.Withheld);
    }

    [Fact]
    public void E4S9_APasswordFlagThatTheCutWouldRemoveWhileItsValueStays_IsStillSeen()
    {
        // 154 characters before the mark: the cut starts right after "-p", so the kept text holds hunter2 and not the flag.
        var line = "x -p hunter2 " + string.Concat(Enumerable.Repeat("ab ", 44)) + "password=" + Password;

        var finding = RealFirst(line);

        finding.Context.Should().BeEmpty();
        finding.Note.Should().Be(NoticeFinding.Withheld);
        ServerNoticeLine.Of(NoticeWith(finding)).Should().NotContain("hunter2");
    }

    [Fact]
    public void E4S9_TheCutStartsAtAWord_NeverInsideAToken()
    {
        var line = string.Concat(Enumerable.Range(10, 60).Select(n => $"w{n} ")) + "xx password=" + Password;

        var finding = RealFirst(line);

        finding.Context.Length.Should().BeLessThanOrEqualTo(NoticeFinding.ContextLimit);
        finding.Context.Should().MatchRegex(@"^…(w\d\d )+xx password=\[labelled\]$", "the first kept word is a whole word");
    }

    [Theory]
    [InlineData("curl -u admin:hunter2 https://x?token=")]
    [InlineData("Server=x;Pwd=hunter2;Token=")]
    [InlineData("passphrase: hunter2 token=")]
    [InlineData("pwd=hunter2 token=")]
    [InlineData("password      = hunter2 token=")]
    [InlineData("https://bob:pa/ss@host x token=")]
    [InlineData("tool --user admin:hunter2 token=")]
    public void E4S4_ASecretOfAnUnknownShapeBeforeTheFlaggedSpan_WithholdsTheContext(string before)
    {
        var finding = RealFirst(before + Password);

        finding.Context.Should().BeEmpty();
        finding.Note.Should().Be(NoticeFinding.Withheld);
        ServerNoticeLine.Of(NoticeWith(finding)).Should().NotContain("hunter2");
    }

    [Theory]
    [InlineData("DB_PASSWORD=" + Password, "DB_PASSWORD=[labelled]")]
    [InlineData("password: \"" + Password + "\"", "password: \"[labelled]")]
    [InlineData("client-key-data: " + Password, "client-key-data: [labelled]")]
    public void E4S4_TheUsualContext_ACredentialNameAtTheEndOfThePrefix_IsNotWithheld(string line, string expected) =>
        RealFirst(line).Context.Should().Be(expected);

    [Fact]
    public void TheRedactorRuleOfTheCheck_RefusesAHandBuiltContextWithAFlaggedSpanBeforeTheMark()
    {
        NoticeFinding.Writable("Bearer abcdefghi password=[labelled]", "labelled").Should().BeEmpty();
        NoticeFinding.Writable("login password=[labelled]", "labelled").Should().NotBeEmpty();
    }

    [Fact]
    public void E4S11_AGuardThatTimesOut_WithholdsTheContext_AndNothingThrows()
    {
        var act = () => NoticeFinding.Writable("login password=[labelled]", "labelled", _ => throw new System.Text.RegularExpressions.RegexMatchTimeoutException("x", "y", TimeSpan.FromSeconds(1)));

        act.Should().NotThrow();
        act().Should().BeEmpty();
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
