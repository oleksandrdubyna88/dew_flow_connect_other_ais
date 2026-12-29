using System.Text;
using CoaiMcp.Core.Roles;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s1 t1 — the evidence check of the scout and the judge (spec A, scenarios S5 and S12). An item <c>{file, line, text}</c> is verified when the file is in the tree the job read and the line holds the text once white space
/// is collapsed (d1); a blank text is an error of the answer, decided BEFORE any line is read, in every setting (d2); a path that is absolute, has a drive or <c>..</c>, runs through a link or is named like a credential file is an error
/// and the file is never opened (d3); the pure part has no IO (d4). The pure check runs over a table of files; the real source runs over a temp repository, with links.
/// </summary>
public sealed class ARoleEvidenceIsCheckedTests
{
    /// <summary>A table of files that records every question it is asked — so "never opened" is a count, not a hope.</summary>
    private sealed class Table(Dictionary<string, EvidenceFileRead> files) : IEvidenceSource
    {
        public List<string> Asked { get; } = [];

        public EvidenceFileState Probe(string path)
        {
            Asked.Add(path);

            return files.TryGetValue(path, out var read) ? read.State : EvidenceFileState.Missing;
        }

        public EvidenceFileRead Read(string path)
        {
            Asked.Add(path);

            return files.TryGetValue(path, out var read) ? read : EvidenceFileRead.Without(EvidenceFileState.Missing);
        }
    }

    private static EvidenceFileRead Lines(params string[] lines) => new(EvidenceFileState.Ok, lines);

    private static Table Source() => new(new()
    {
        ["src/a.cs"] = Lines("class A", "    int  x =\t1;", "", "   ", "}"),
        ["big.txt"] = EvidenceFileRead.Without(EvidenceFileState.TooLarge),
        ["bin.dat"] = EvidenceFileRead.Without(EvidenceFileState.NotUtf8),
        ["link"] = EvidenceFileRead.Without(EvidenceFileState.ThroughLink),
        ["folder"] = EvidenceFileRead.Without(EvidenceFileState.NotAFile),
    });

    private static EvidenceVerdict Check(Table source, string file, int line, string text) => RoleEvidence.Check(new EvidenceItem(file, line, text), source);

    [Theory]
    [InlineData("src/a.cs", 0, "class A", "line 0")]
    [InlineData("src/a.cs", 6, "class A", "line 6 is not in the file")]
    [InlineData("src/a.cs", 1, "class B", "does not hold the text")]
    [InlineData("src/a.cs", 1, "class A extra", "does not hold the text")]
    [InlineData("src/none.cs", 1, "class A", "not in the tree the job read")]
    [InlineData("big.txt", 1, "x", "over 2097152 bytes")]
    [InlineData("bin.dat", 1, "x", "not UTF-8")]
    [InlineData("folder", 1, "x", "not a file")]
    public void D1_AnItemThatIsNotTrue_IsNotVerified_WithAReason(string file, int line, string text, string reason)
    {
        var verdict = Check(Source(), file, line, text).Should().BeOfType<EvidenceVerdict.Checked>().Subject;

        verdict.Verified.Should().BeFalse();
        verdict.Why.Should().Contain(reason);
    }

    // ---------- d2 / S12: a blank text is an error, before any line is read ----------

    public static TheoryData<string> BlankTexts =>
    [
        string.Empty, " ", "   ", "\t", "\n", "\r\n", " \t \n ", "\u00A0", "\u2003", "\u3000", "\u200B", "\uFEFF", "\u2800", "\u00A0\u200B \t",
    ];

    [Theory]
    [MemberData(nameof(BlankTexts))]
    public void D2_ABlankText_IsAnErrorOfTheAnswer_ForABlankLine_ALineOfSpaces_ALineOutOfRange_AndAFileThatIsNotThere(string blank)
    {
        foreach (var (file, line) in new[] { ("src/a.cs", 3), ("src/a.cs", 4), ("src/a.cs", 99), ("src/a.cs", 0), ("src/missing.cs", 1), ("big.txt", 1), ("bin.dat", 1) })
        {
            var source = Source();

            var verdict = Check(source, file, line, blank);

            verdict.Should().BeOfType<EvidenceVerdict.Error>($"{file}:{line} with text '{blank.Length} chars'").Which.Sentence.Should().Contain("evidence.text").And.Contain("never empty or only white space");
            source.Asked.Should().BeEmpty("the text was judged before any line was read, and before the file was asked about");
        }
    }

    // ---------- d3 / S5: a path that may not be opened ----------

    [Theory]
    [InlineData("/etc/passwd", "inside the repository")]
    [InlineData("\\windows\\win.ini", "inside the repository")]
    [InlineData("C:/Users/x/a.txt", "inside the repository")]
    [InlineData("C:\\Users\\x\\a.txt", "inside the repository")]
    [InlineData("c:a.txt", "inside the repository")]
    [InlineData("../outside.txt", "leaves the repository")]
    [InlineData("src/../../outside.txt", "leaves the repository")]
    [InlineData("..", "leaves the repository")]
    [InlineData("src\\..\\..\\x", "leaves the repository")]
    [InlineData(".git/config", "leaves the repository")]
    [InlineData("a/.GIT/HEAD", "leaves the repository")]
    [InlineData(".env", "credential file")]
    [InlineData("config/.env.local", "credential file")]
    [InlineData("keys/server.pem", "credential file")]
    [InlineData("keys/SERVER.PEM", "credential file")]
    [InlineData("home/id_rsa", "credential file")]
    [InlineData("home/id_ed25519.pub", "credential file")]
    [InlineData("store/cert.pfx", "credential file")]
    [InlineData("", "not a path")]
    [InlineData("   ", "not a path")]
    [InlineData("a\0b", "not a path")]
    public void D3_APathThatMayNotBeOpened_IsAnError_AndTheSourceIsNeverAsked(string path, string word)
    {
        var source = Source();

        var verdict = RoleEvidence.Check(new EvidenceItem(path, 1, "text"), source);

        verdict.Should().BeOfType<EvidenceVerdict.Error>().Which.Sentence.Should().StartWith("evidence.file:").And.Contain(word);
        source.Asked.Should().BeEmpty("the file was never opened, nor asked about");
        RoleEvidence.CheckFile(path, source).Should().BeOfType<EvidenceVerdict.Error>();
        source.Asked.Should().BeEmpty();
    }

    [Fact]
    public void D3_TheRealSource_NeverOpensAFileThroughALink_ToTheOutside_ToTheInside_OrADanglingOne()
    {
        using var outside = TempDir.For("coai-evidence-outside-");
        File.WriteAllText(outside.At("secret.txt"), "TOP SECRET\n");
        using var repo = TempDir.For("coai-evidence-");
        File.WriteAllText(repo.At("real.txt"), "inside\n");
        Directory.CreateDirectory(repo.At("sub"));
        File.WriteAllText(repo.At("sub", "in.txt"), "deep\n");
        File.CreateSymbolicLink(repo.At("fileLink"), outside.At("secret.txt"));
        File.CreateSymbolicLink(repo.At("folderLink"), outside);
        File.CreateSymbolicLink(repo.At("insideLink"), repo.At("real.txt"));
        File.CreateSymbolicLink(repo.At("subLink"), repo.At("sub"));
        File.CreateSymbolicLink(repo.At("dangling"), repo.At("not-there.txt"));
        var source = new RoleEvidenceFiles(repo);

        foreach (var path in new[] { "fileLink", "folderLink/secret.txt", "insideLink", "subLink/in.txt", "dangling" })
        {
            source.Read(path).State.Should().Be(EvidenceFileState.ThroughLink, path);
            source.Probe(path).Should().Be(EvidenceFileState.ThroughLink, path);
            RoleEvidence.Check(new EvidenceItem(path, 1, "TOP SECRET"), source).Should().BeOfType<EvidenceVerdict.Error>(path).Which.Sentence.Should().Contain("runs through a link");
        }

        source.Read("real.txt").State.Should().Be(EvidenceFileState.Ok, "a plain file in the same tree still reads: the refusals are not blanket");
        source.Read("sub/in.txt").Lines.Should().Equal("deep");
    }
}
