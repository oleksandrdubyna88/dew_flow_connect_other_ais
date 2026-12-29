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
}
