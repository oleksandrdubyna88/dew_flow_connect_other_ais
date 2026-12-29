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
    public void E4S9_APasswordFlagThatTheCutWouldRemoveWhileItsValueStays_IsStillSeen()
    {
        // 154 characters before the mark: the cut starts right after "-p", so the kept text holds hunter2 and not the flag.
        var line = "x -p hunter2 " + string.Concat(Enumerable.Repeat("ab ", 44)) + "password=" + Password;

        var finding = RealFirst(line);

        finding.Context.Should().BeEmpty();
        finding.Note.Should().Be(NoticeFinding.Withheld);
        ServerNoticeLine.Of(NoticeWith(finding)).Should().NotContain("hunter2");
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
}
