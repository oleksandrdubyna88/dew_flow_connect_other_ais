using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The server's half of the ONE list of words that mean a string is carrying a credential.
/// </summary>
/// <remarks>
/// <para><b>Why the server has a copy at all.</b> <c>server-notices.jsonl</c> is written by this
/// binary and read by the extension, and both halves redact before anything reaches disk. The words
/// they redact ON must be the same words: two redactors disagreeing about whether <c>sig</c> names a
/// credential is not a test failure anywhere — it is a secret in a file on one path and not the
/// other.</para>
/// <para><b>Why it is EMBEDDED and not read from <c>shared/</c>.</b> Two reviewers found this
/// independently on the plan round: a published Native-AOT binary runs where no <c>shared/</c>
/// directory exists, the read throws, and because every notice write is best-effort and swallows
/// its exceptions the redaction would then run with an EMPTY LIST and put raw credentials into the
/// file. So the JSON is embedded at build time, exactly as <c>shared/builtin-roles.json</c> already
/// is, and the loader FAILS CLOSED.</para>
/// </remarks>
public sealed class CredentialWordsTests
{
    /// <summary>
    /// The file both halves are generated from — through <see cref="SharedFixtures"/>, which every
    /// suite that reads <c>shared/</c> now uses instead of its own copy of the same directory walk.
    /// </summary>
    /// <remarks>
    /// Read from the REPOSITORY rather than from the embedded copy on purpose: comparing the
    /// embedded resource against itself would pass whatever it contained.
    /// </remarks>
    private static string SharedJson() => SharedFixtures.Text("credential-words.json");

    /// <summary>Every row of the corpus, as values — read once and shared by the two tests below.</summary>
    private static IReadOnlyList<(string Name, bool Credential)> CorpusRows()
    {
        using var parsed = JsonDocument.Parse(SharedJson());

        return [.. parsed.RootElement.GetProperty("cases").EnumerateArray()
            .Select(one => (one.GetProperty("name").GetString()!, one.GetProperty("credential").GetBoolean()))];
    }

    public static TheoryData<string, bool> TheSharedCorpus()
    {
        var data = new TheoryData<string, bool>();
        foreach (var (name, credential) in CorpusRows())
        {
            data.Add(name, credential);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(TheSharedCorpus))]
    public void TheSharedCorpus_IsAnsweredTheSameWayHereAsInTheExtension(string name, bool credential)
    {
        // THE FINDING OF THIS STORY'S PLAN ROUND, and the one that mattered most. Until this, each
        // half was checked against its OWN hand-written table — so a C# splitter that disagreed
        // with the TypeScript one about `requestSig`, `auth-key` or `token2` would leave both
        // suites green while the extension and the server redacted different notices. That is a
        // secret on disk on one path and not the other, and no test anywhere would have said so.
        //
        // `shared/credential-words.json` carries the corpus and `credentialWords.test.ts` asserts
        // the same rows. Neither side owns it, and a case added to it has to be answered twice.
        CredentialWords.NamesACredential(name).Should().Be(credential,
            $"shared/credential-words.json says \"{name}\" is {(credential ? "" : "not ")}a credential, "
            + "and the extension is held to the same row");
    }

    [Theory]
    [InlineData(null, "it is not embedded in this build")]
    [InlineData("", "it parsed to nothing")]
    [InlineData("{ this is not json", "it parsed to nothing")]
    [InlineData("""{"anywhere":[],"wholePart":["key"]}""", "carries no words")]
    [InlineData("""{"anywhere":["token"],"wholePart":[]}""", "carries no words")]
    public void AListThatIsAbsentOrEmpty_FailsCLOSED(string? json, string saying)
    {
        // THE FINDING OF THE PLAN ROUND, as a test. The tempting shape is a loader that returns an
        // empty list when the resource is missing, so that "nothing breaks" — and what that produces
        // is a redactor that redacts NOTHING, on the published binary, silently, for ever. A
        // security measure that degrades to nothing on the one machine that matters is worse than
        // not having it, so this throws where the role catalog throws: a broken BUILD.
        var reading = () => CredentialWords.From(json is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(json)));

        reading.Should().Throw<InvalidOperationException>().WithMessage($"*{saying}*");
    }
}
