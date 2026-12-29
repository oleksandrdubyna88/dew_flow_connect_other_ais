using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Context;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What story 1's code round found. Each of these is a defect that shipped in the first commit and
/// was named by a reviewer; the test is what stops it coming back.
/// </summary>
public sealed class ConsultGateFixesTests
{
    private const string Answers = "D:/data/consultations/answers";

    private static CodexConsultant Consultant() => new(new CodexRuntime());

    private static ConsultantLaunch Launch(string repo = "D:/rsd/checkout", string prompt = "help", string handle = "", string model = "") =>
        new(repo, prompt, handle, Answers, new ReviewerSettings("codex") { Model = model });

    [Fact]
    public void NoArgumentValueMayCarryALineBreak_NotOnlyThePrompt()
    {
        // The rule was asserted for the PROMPT and nowhere else; a repository path, an output path or
        // a configured model name is somebody else's string too, and cmd.exe truncates any of them.
        foreach (var launch in (ConsultantLaunch[])
                 [
                     Launch(repo: "D:/rsd/check\nout"),
                     Launch(model: "gpt-5.6\n--dangerously-bypass-approvals-and-sandbox"),
                 ])
        {
            var build = () => Consultant().Build(launch);

            build.Should().Throw<ArgumentException>().WithMessage("*line break*");
        }
    }

    [Fact]
    public void TheResumedSandboxOverrideCarriesNoEmbeddedQuotes()
    {
        // Measured 2026-09-12: `-c sandbox_mode=read-only` resumes a thread and returns the number
        // planted in turn 1, so the quoted form buys nothing — and an embedded double quote inside an
        // argument that reaches cmd.exe through an npm shim is a re-tokenisation waiting to happen.
        var args = Consultant().Build(Launch(handle: "0198f2c1-aaaa")).Request.Arguments;

        args.Should().ContainInOrder(["-c", "sandbox_mode=read-only"]);
        args.Should().OnlyContain(a => !a.Contains('"'));
    }
}

/// <summary>Splitting one `git diff` back into the per-file pieces the shaper elides whole.</summary>
public sealed class DiffSplitterTests
{

    /// <summary>
    /// A path git had to QUOTE is still found, and under the name the numstat row carries.
    /// </summary>
    /// <remarks>
    /// Git prints a path it cannot render plainly inside double quotes with C escapes: non-ASCII as
    /// octal BYTES of UTF-8, and a tab, a quote or a backslash escaped. The numstat side is read with
    /// <c>-z</c>, which never quotes, so the two spellings never met — the file was listed and its
    /// diff was EMPTY, silently, in any repository holding such a name. (CodeRabbit, on the pull
    /// request.)
    /// </remarks>
    [Theory]
    [InlineData("\\303\\274ber.cs", "über.cs")]
    [InlineData("tab\\there.cs", "tab\there.cs")]
    [InlineData("quote\\\"here.cs", "quote\"here.cs")]
    [InlineData("slash\\\\here.cs", "slash\\here.cs")]
    public void AQuotedPathIsDecodedToTheNameNumstatUses(string quoted, string expected)
    {
        var diff = $"diff --git \"a/{quoted}\" \"b/{quoted}\"\n"
            + $"--- \"a/{quoted}\"\n+++ \"b/{quoted}\"\n@@ -1 +1 @@\n+x\n";

        var pieces = DiffSplitter.ByFile(diff);

        pieces.Should().ContainKey(expected);
        pieces[expected].Should().Contain("+x");
    }
}
