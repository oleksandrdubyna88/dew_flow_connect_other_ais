using System.Text;

namespace CoaiMcp.Server;

/// <summary>
/// The sizes the two page readers (<c>--prompts-json</c> and <c>--commands-json</c>) put on a text: its bytes, a token ESTIMATE, and the mark <c>long</c> — one definition, so a prompt and a command are measured the same way.
/// </summary>
internal static class TextSizes
{
    /// <summary>The bytes above which a text is marked <c>long</c>: about 750 tokens, what a person reads in a few minutes.</summary>
    internal const int LongBytes = 3000;

    /// <summary>How many bytes make one estimated token. A rule of thumb for English text, never a count: no tokenizer of any vendor is asked.</summary>
    internal const int BytesPerToken = 4;

    /// <summary>The sentence the reader's object carries for the estimate, so no page shows it as a count.</summary>
    internal const string EstimateNote = "tokensEstimate is an estimate: the bytes of the text divided by 4, rounded up. No tokenizer was asked.";

    internal static int Bytes(string text) => Encoding.UTF8.GetByteCount(text);

    /// <summary>The estimate for a text of <paramref name="bytes"/> bytes: whole tokens, rounded up, so a text with any byte is at least one.</summary>
    internal static int TokensEstimate(int bytes) => (bytes + BytesPerToken - 1) / BytesPerToken;

    internal static bool IsLong(int bytes) => bytes > LongBytes;
}
