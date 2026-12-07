using System.Globalization;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The phrases of <c>coai-mcp --band-json</c> (v2 epoch 4, E3 s2 t1): the extension writes <c>&lt;data dir&gt;/phrases.json</c> from the
/// VS Code setting <c>coai.phrases</c>, and the mode reads it into <c>phrases</c> — at most 30 phrases, each text at most 2000 characters.
/// </summary>
/// <remarks>
/// <para><b>One contract, two implementations.</b> The shape, the limits and the file name are written down in the extension
/// (<c>phrasesFile.ts</c>) and here (<c>BandJsonMode.cs</c>), so BOTH read <c>shared/band-phrases-vectors.json</c>: the extension turns each
/// case's <c>setting</c> into exactly <c>file</c>, and this class turns <c>file</c> into exactly <c>band</c>. The limits are read from the
/// vectors, never typed again.</para>
/// <para><b>A reader.</b> A missing, empty, oversized or broken file is an empty list and exit 0; the mode never makes the data directory
/// (the missing-root classification is <c>AReaderModeNeverMakesTheDataDirectoryTests</c>, which runs it against a missing named root).</para>
/// </remarks>
public sealed class BandJsonModePhrasesTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly string _data = TempDir.For("coai-band-phrases-").Path;

    public void Dispose() => Directory.Delete(_data, recursive: true);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static JsonElement Vectors()
    {
        using var file = File.OpenRead(Path.Combine(ProductionSources.RepositoryRoot(), "shared", "band-phrases-vectors.json"));

        return JsonDocument.Parse(file).RootElement.Clone();
    }

    private void WriteFile(string text) => File.WriteAllText(Path.Combine(_data, "phrases.json"), text, new UTF8Encoding(false));

    private List<(string Id, string Text)> Phrases()
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = BandJsonMode.Run(["--band-json"], name => name == "COAI_DATA_DIR" ? _data : null, output, errors.Add, new FixedClock(Now));
        code.Should().Be(0, string.Join('\n', errors));

        return [.. JsonDocument.Parse(output.ToString()).RootElement.GetProperty("phrases").EnumerateArray()
            .Select(one => (one.GetProperty("id").GetString()!, one.GetProperty("text").GetString()!))];
    }

    private static string FileOf(IEnumerable<(string Id, string Text)> phrases) =>
        JsonSerializer.Serialize(new { phrases = phrases.Select(one => new { id = one.Id, text = one.Text }) });

    [Fact]
    public void TheLimitsAndTheFileNameAreTheOnesTheExtensionWrites_FromTheSharedVectors()
    {
        var vectors = Vectors();

        BandJsonMode.MostPhrases.Should().Be(vectors.GetProperty("maxPhrases").GetInt32());
        BandJsonMode.LongestPhraseCharacters.Should().Be(vectors.GetProperty("maxPhraseCharacters").GetInt32());
        BandJsonMode.PhrasesFileName.Should().Be(vectors.GetProperty("fileName").GetString());
    }

    [Fact]
    public void EveryVectorCase_TheFileTheExtensionWrites_BecomesTheBandPhrasesExactly()
    {
        var cases = Vectors().GetProperty("cases").EnumerateArray().ToList();
        cases.Should().HaveCountGreaterThan(1, "a loop over no cases proves nothing");

        foreach (var one in cases)
        {
            WriteFile(one.GetProperty("file").GetRawText());

            Phrases().Should().Equal(
                [.. one.GetProperty("band").EnumerateArray().Select(row => (row.GetProperty("id").GetString()!, row.GetProperty("text").GetString()!))],
                one.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void APhraseWithQuotesANewLineATabAndNonLatinLetters_ReadsBackEqualToTheSettingsText()
    {
        const string text = "Say \"hi\"\n\tпривіт, 你好, 🙂 and a back\\slash\n";
        WriteFile(FileOf([("phrase-1", text)]));

        Phrases().Should().Equal([("phrase-1", text)]);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("")]
    [InlineData("   \n")]
    [InlineData("{not json")]
    [InlineData("{\"phrases\":[{\"id\":\"a\",\"text\":\"cut")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("{\"phrases\":\"text\"}")]
    [InlineData("{\"other\":1}")]
    public void AMissingEmptyOrBrokenFile_IsAnEmptyList_AndExit0(string content)
    {
        if (content != "missing")
        {
            WriteFile(content);
        }

        Phrases().Should().BeEmpty();
    }

    [Fact]
    public void AFileWithInvalidUtf8_IsAnEmptyList()
    {
        File.WriteAllBytes(Path.Combine(_data, "phrases.json"), [0x7B, 0x22, 0x70, 0xFF, 0xFE, 0x22]);

        Phrases().Should().BeEmpty();
    }

    [Fact]
    public void AFileOverTheSizeCap_IsAnEmptyList_ThoughItIsValidJson()
    {
        var one = new string('a', BandJsonMode.LongestPhraseCharacters);
        var text = FileOf(Enumerable.Range(1, 600).Select(n => ($"phrase-{n}", one)));
        ((long)text.Length).Should().BeGreaterThan(BandJsonMode.PhrasesFileBytes, "the fixture must be over the cap to prove the cap");
        WriteFile(text);

        Phrases().Should().BeEmpty();
    }

    [Fact]
    public void OnlyTheFirstThirtyPhrasesAreRead_InOrder()
    {
        WriteFile(FileOf(Enumerable.Range(1, BandJsonMode.MostPhrases + 5).Select(n => ($"phrase-{n}", $"text {n}"))));

        var read = Phrases();

        read.Should().HaveCount(BandJsonMode.MostPhrases);
        read[0].Should().Be(("phrase-1", "text 1"));
        read[^1].Should().Be(($"phrase-{BandJsonMode.MostPhrases}", $"text {BandJsonMode.MostPhrases}"));
    }

    [Fact]
    public void AnOverlongPhraseIsLeftOut_NotCut_AndTheOthersStay()
    {
        var longest = new string('a', BandJsonMode.LongestPhraseCharacters);
        WriteFile(FileOf([("phrase-1", longest), ("phrase-2", longest + "a"), ("phrase-3", "short")]));

        Phrases().Should().Equal([("phrase-1", longest), ("phrase-3", "short")]);
    }

    [Fact]
    public void TheLimitCountsCharactersNotUtf16Units()
    {
        var emoji = string.Concat(Enumerable.Repeat("🙂", BandJsonMode.LongestPhraseCharacters));
        emoji.Length.Should().NotBe(new StringInfo(emoji).LengthInTextElements, "the fixture must tell the two counts apart");
        WriteFile(FileOf([("phrase-1", emoji), ("phrase-2", emoji + "🙂")]));

        Phrases().Should().Equal([("phrase-1", emoji)]);
    }

    [Fact]
    public void ARowThatIsNotAPhrase_IsSkipped_AndTheRestAreRead()
    {
        WriteFile("""{"phrases":["a string",null,42,{"id":"x"},{"id":"y","text":5},{"id":"z","text":"   "},{"id":"ok","text":"kept"},{"text":"no id"}]}""");

        Phrases().Should().Equal([("ok", "kept"), ("phrase-8", "no id")], "a row with no id gets phrase-<its place in the file>");
    }

    [Fact]
    public void ALoneSurrogateInAText_LeavesThatPhraseOut_AndNeverBreaksTheMode()
    {
        WriteFile("""{"phrases":[{"id":"bad","text":"half \ud83d here"},{"id":"ok","text":"fine"}]}""");

        Phrases().Should().Equal([("ok", "fine")]);
    }

    [Theory]
    [InlineData("esc \\u001b[31m red")]
    [InlineData("osc \\u001b]0;title\\u0007 x")]
    [InlineData("nul \\u0000 x")]
    [InlineData("lone \\r carriage return")]
    [InlineData("del \\u007f x")]
    [InlineData("c1 \\u009b x")]
    [InlineData("rlo \\u202e evil")]
    [InlineData("isolate \\u2066 x \\u2069")]
    [InlineData("mark \\u200f x")]
    [InlineData("alm \\u061c x")]
    [InlineData("zero width space \\u200b x")]
    [InlineData("zero width joiner \\u200d x")]
    [InlineData("word joiner \\u2060 x")]
    [InlineData("invisible plus \\u2064 x")]
    [InlineData("byte order mark \\ufeff x")]
    [InlineData("tag letter \\udb40\\udc41 x")]
    [InlineData("tag cancel \\udb40\\udc7f x")]
    [InlineData("tag begin \\udb40\\udc00 x")]
    public void APhraseWithAControlOrABidiCharacter_IsLeftOut_AndTheOthersStay(string unsafeEscaped)
    {
        WriteFile($$"""{"phrases":[{"id":"bad","text":"{{unsafeEscaped}}"},{"id":"ok","text":"fine"}]}""");

        Phrases().Should().Equal([("ok", "fine")]);
    }

    [Fact]
    public void ATabALineFeedAndACrLfStayInAPhrase()
    {
        const string text = "one\ttwo\nthree\r\nfour";
        WriteFile(FileOf([("phrase-1", text)]));

        Phrases().Should().Equal([("phrase-1", text)]);
    }

    [Fact]
    public void ReadingThePhrases_NeverMakesTheDataDirectory()
    {
        var missing = Path.Combine(_data, "not-there");
        var output = new StringWriter();

        var code = BandJsonMode.Run(["--band-json"], name => name == "COAI_DATA_DIR" ? missing : null, output, _ => { }, new FixedClock(Now));

        code.Should().Be(0);
        Directory.Exists(missing).Should().BeFalse("a reader never makes the folder it reads");
        JsonDocument.Parse(output.ToString()).RootElement.GetProperty("phrases").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public void ARowWhoseIdOrTextIsAnEscapedLoneSurrogate_CostsOnlyThatField_NeverTheBand()
    {
        // Valid JSON, but not valid text: JsonElement.GetString throws on it. The id falls back to the place; a text that is not valid text is no phrase.
        WriteFile("""{"phrases":[{"id":"\ud800","text":"ok"},{"id":"b","text":"two"},{"id":"c","text":"bad \udc00 text"}]}""");

        Phrases().Should().Equal(("phrase-1", "ok"), ("b", "two"));
    }

    [Fact]
    public void APhraseWithAnyFormatCharacter_IsLeftOut_NotOnlyTheListedOnes()
    {
        // U+206A (inhibit symmetric swapping) and U+FFF9 (interlinear annotation anchor) are format characters (Cf) that no explicit list named.
        WriteFile("""{"phrases":[{"id":"a","text":"x\u206ay"},{"id":"b","text":"x\ufff9y"},{"id":"c","text":"ok"}]}""");

        Phrases().Should().Equal(("c", "ok"));
    }
}
