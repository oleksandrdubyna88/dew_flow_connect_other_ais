using System.Text;
using System.Text.Json;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The names grammar of the person's Vibe sign-in file (DL2 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>; A1 spec §1; S-V13): which
/// variable names python-dotenv — the reader Vibe uses — would bind, judged without reading a value.
/// </summary>
/// <remarks>
/// <para>The oracle is <c>shared/dotenv-name-vectors.json</c>: per vector, the bytes, the names python-dotenv 1.2.2 (the one Vibe 2.26.1
/// bundles) bound from them, and the verdict DL2's grammar gives. The Theory asserts the IMPLICATION the soundness argument rests on —
/// <i>coai admits the file ⇒ every name python-dotenv binds is MISTRAL_API_KEY</i> — over every vector, and the verdict itself.</para>
/// <para>Read from the checked-in file, from the test binary up to the repository root (as <see cref="CapabilityMatrixTests"/> does). A
/// missing file fails every case loudly; this suite never skips for it.</para>
/// </remarks>
public sealed class DotenvNamesTests
{
    public static TheoryData<string> Ids() => [.. DotenvVectors.All.Select(v => v.Id)];

    private static DotenvVector Named(string id) => DotenvVectors.All.Single(v => v.Id == id);

    private static DotenvVerdict Judge(string text) => DotenvNames.Judge(Encoding.UTF8.GetBytes(text));

    [Theory]
    [MemberData(nameof(Ids))]
    public void EveryVector_IsJudgedAsPythonDotenvBinds(string id)
    {
        var vector = Named(id);

        var verdict = DotenvNames.Judge(vector.Bytes);

        if (vector.Verdict == "admitted")
        {
            verdict.Should().Be(DotenvVerdict.Admitted.Instance, $"vector '{id}': coai refused a file python-dotenv reads as nothing but {string.Join(", ", vector.Binds)}");
            vector.Binds.Concat(vector.NoValue).Should().BeSubsetOf([DotenvNames.Admitted],
                $"vector '{id}': coai admits the file ⇒ every name python-dotenv binds from it is {DotenvNames.Admitted}");
        }
        else
        {
            verdict.Should().Be(new DotenvVerdict.Refused(vector.Line, Enum.Parse<DotenvRefusal>(vector.Kind)),
                $"vector '{id}': the FIRST refused line, by DL2's four kinds");
        }
    }

    /// <summary>I4: a refusal is a function of the path, the line and the kind — never of a byte of the file.</summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public void NoSentence_HoldsAByteOfTheValue_OrOfAnyLineItNames(string id)
    {
        var vector = Named(id);
        if (DotenvNames.Judge(vector.Bytes) is not DotenvVerdict.Refused(var line, var kind))
        {
            return;
        }

        var sentence = VibeSignInSentences.Name("/home/p/.vibe/.env", line, kind);

        var echoed = vector.MustNotEcho.Where(word => word.Length > 0 && !Template.Contains(word, StringComparison.Ordinal) && sentence.Contains(word, StringComparison.Ordinal));
        echoed.Should().BeEmpty($"the refusal echoed text from the .env (vector '{id}'): a found name may be the continuation of a quoted value");
        sentence.Should().NotContain("sk-test-", "the refusal must not contain the value").And.NotContain("VIBE_X").And.NotContain("LEAK_CANARY", "the refusal named LEAK_CANARY, which is value text");
    }

    /// <summary>
    /// What the four sentences say of THEMSELVES: a word of the file that is also a word of the sentence's own wording (<c>the</c>,
    /// <c>MISTRAL_API_KEY</c>) is not an echo. Everything else in <c>mustNotEcho</c> is.
    /// </summary>
    private static readonly string Template = string.Join(' ', Enum.GetValues<DotenvRefusal>().Select(kind => VibeSignInSentences.Name("/p/.env", 7, kind)));
}
