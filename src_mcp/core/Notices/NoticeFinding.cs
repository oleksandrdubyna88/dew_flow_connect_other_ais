namespace CoaiMcp.Core.Notices;

/// <summary>
/// One finding of a secret search, as a notice carries it: the class of the secret, the line it was on, and a CONTEXT line — the words around it with the secret replaced by its class in brackets.
/// </summary>
/// <remarks>
/// <para><b>The contract of the optional notice field <c>findings</c></b> (epoch 4 E4 s4 t1): a list of <c>{"class","line","context"}</c> — or <c>{"class","line","note"}</c> when no context may be written. <c>line</c> is the 1-based line
/// of the output, or 0 when the output as a whole matched and no single line did. <c>context</c> is made HERE, by the server, at the notice boundary: <see cref="Of"/> takes the line, lets
/// <see cref="Redaction.TryMarked"/> replace every span the redactor flags with <c>[&lt;class&gt;]</c>, cuts the result to <see cref="ContextLimit"/> characters around the first mark, and keeps it only when a SECOND pass finds nothing more in it.
/// <b>A reader never makes or changes <c>context</c></b>: it shows the text it was given, as text.</para>
/// <para><b>Fails closed.</b> A line the passes could not finish, a second pass that still finds something, and a finding in the output as a whole all have NO context and the note <see cref="Withheld"/>. The line
/// writer (<see cref="ServerNoticeLine"/>) asks the same question again over every context it is handed (<see cref="Writable"/>), so a finding built by hand cannot put a value on disk either.</para>
/// <para><b>An older server writes no <c>findings</c> field at all, and a reader takes that as <see cref="NoContextSentence"/></b>: the notice still has its title, its detail and the job, and nothing here is guessed
/// from them. Absent is not empty: an empty list is never written.</para>
/// </remarks>
public sealed record NoticeFinding
{
    /// <summary>The most characters of a context line.</summary>
    public const int ContextLimit = 160;

    /// <summary>The most findings one notice carries (the producer's own cap is the same number).</summary>
    public const int MostPerNotice = 20;

    /// <summary>The reason a finding has no context.</summary>
    public const string Withheld = "context withheld";

    /// <summary>What a reader says of a notice that has no <c>findings</c> field: it comes from a server that gave no line context.</summary>
    public const string NoContextSentence = "no line context";

    private const string Ellipsis = "…";

    /// <summary>The class of the secret (<see cref="Redaction.FirstSecretClass"/>), never a part of it.</summary>
    public required string Class { get; init; }

    /// <summary>The 1-based line of the output; 0 for the output as a whole.</summary>
    public required int Line { get; init; }

    /// <summary>The words around the secret, with each flagged span replaced by <c>[class]</c>. Empty when there is none (see <see cref="Note"/>).</summary>
    public string Context { get; init; } = string.Empty;

    /// <summary>Why there is no context — <see cref="Withheld"/> — or empty when there is one.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>
    /// The finding for <paramref name="kind"/> found on line <paramref name="line"/> (0: the output as a whole) whose text is <paramref name="lineText"/>.
    /// </summary>
    public static NoticeFinding Of(string kind, int line, string lineText) => Of(kind, line, lineText, Writable);

    /// <summary>The same, with the second pass named by the caller — a seam so a test can reach the branch that withholds; the shipped pass is <see cref="Writable"/>.</summary>
    internal static NoticeFinding Of(string kind, int line, string lineText, Func<string, string> secondPass)
    {
        if (line <= 0 || !Redaction.TryMarked(lineText, out var marked) || Redaction.FirstMarkAt(marked) < 0)
        {
            return Without(kind, line);
        }

        var context = secondPass(Window(marked));

        return context.Length == 0 ? Without(kind, line) : new NoticeFinding { Class = kind, Line = line, Context = context };
    }

    private static NoticeFinding Without(string kind, int line) => new() { Class = kind, Line = line, Note = Withheld };

    /// <summary>
    /// The context itself when it may be written — at most <see cref="ContextLimit"/> characters, and a second pass of the redactor over it changes nothing — else empty. The ONE check, asked where the context is made
    /// and again where the line is written.
    /// </summary>
    public static string Writable(string context) =>
        context.Length is > 0 and <= ContextLimit && Redaction.TryMarked(context, out var again) && again == context ? context : string.Empty;

    /// <summary>
    /// The marked line, cut to <see cref="ContextLimit"/> characters with its first mark inside, and an ellipsis at each end that was cut. A cut never splits a surrogate pair, and never leaves the half of a mark at the end (a half mark
    /// after a credential's name would read as a value to the second pass).
    /// </summary>
    private static string Window(string marked)
    {
        if (marked.Length <= ContextLimit)
        {
            return marked;
        }

        var room = ContextLimit - (2 * Ellipsis.Length);
        var start = Math.Clamp(Redaction.FirstMarkAt(marked) - (room / 3), 0, marked.Length - room);
        start = start > 0 && char.IsLowSurrogate(marked[start]) ? start + 1 : start;
        var end = start + room;
        var cutEnd = end < marked.Length;
        end = cutEnd && char.IsHighSurrogate(marked[end - 1]) ? end - 1 : end;
        var body = marked[start..end];
        if (cutEnd)
        {
            body = WithoutPartialToken(body, atStart: false);
        }

        if (start > 0)
        {
            body = WithoutPartialToken(body, atStart: true);
        }

        return (start > 0 ? Ellipsis : string.Empty) + body + (cutEnd ? Ellipsis : string.Empty);
    }

    /// <summary>
    /// The body without the token the cut went through — back to the last space at the end, on to the first space at the start — when a space is near enough to cost little. The half of a mark, or a credential's name whose value was
    /// cut away, would read to the second pass as a secret (or as a value) and withhold a context that is fine.
    /// </summary>
    private static string WithoutPartialToken(string body, bool atStart)
    {
        const int Near = 40;
        if (atStart)
        {
            var first = body.IndexOf(' ');

            return first is >= 0 and < Near ? body[(first + 1)..] : body;
        }

        var last = body.LastIndexOf(' ');

        return last >= body.Length - Near && last > 0 ? body[..last] : body;
    }
}
