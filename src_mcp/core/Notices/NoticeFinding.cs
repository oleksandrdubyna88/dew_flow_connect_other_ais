using System.Text.RegularExpressions;

namespace CoaiMcp.Core.Notices;

/// <summary>
/// One finding of a secret search, as a notice carries it: the class of the secret, the line it was on, and a CONTEXT line — the words around it with the secret replaced by its class in brackets.
/// </summary>
/// <remarks>
/// <para><b>The contract of the optional notice field <c>findings</c></b> (epoch 4 E4 s4 t1): a list of <c>{"class","line","context"}</c> — or <c>{"class","line","note"}</c> when no context may be written. <c>line</c> is the 1-based line
/// of the output, or 0 when the output as a whole matched and no single line did. <c>context</c> is made HERE, by the server, at the notice boundary: <see cref="Of"/> takes the line, lets
/// <see cref="Redaction.TryMarked"/> replace every span the redactor flags with <c>[&lt;class&gt;]</c>, and keeps ONLY the text before the first mark (cut from the left to <see cref="ContextLimit"/> characters) and that mark — NOTHING after it, because what follows a flagged span can be the rest of the value (<see cref="Writable"/> says what else withholds it).
/// <b>A reader never makes or changes <c>context</c></b>: it shows the text it was given, as text.</para>
/// <para><b>Fails closed.</b> A line the passes could not finish, a second pass that still finds something, and a finding in the output as a whole all have NO context and the note <see cref="Withheld"/>. The line
/// writer (<see cref="ServerNoticeLine"/>) asks the same question again over every context it is handed (<see cref="Writable"/>), so a finding built by hand cannot put a value on disk either.</para>
/// <para><b>An older server writes no <c>findings</c> field at all, and a reader takes that as <see cref="NoContextSentence"/></b>: the notice still has its title, its detail and the job, and nothing here is guessed
/// from them. Absent is not empty: an empty list is never written.</para>
/// </remarks>
public sealed partial record NoticeFinding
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

    /// <summary>The same, with the check named by the caller — a seam so a test can reach the branch that withholds; the shipped check is <see cref="Writable"/>.</summary>
    internal static NoticeFinding Of(string kind, int line, string lineText, Func<string, string, string> check)
    {
        if (line <= 0 || !Redaction.TryMarked(lineText, out var marked))
        {
            return Without(kind, line);
        }

        var at = Redaction.FirstMarkAt(marked);
        if (at < 0)
        {
            return Without(kind, line);
        }

        // The two guards read the FULL prefix: a cut that goes through a long token or a password flag would hide it from a check that reads only the cut text.
        var prefix = marked[..at];
        if (Risky(prefix, Guards))
        {
            return Without(kind, line);
        }

        var context = check(Cut(prefix, Redaction.MarkClassAt(marked, at)), kind);

        return context.Length == 0 ? Without(kind, line) : new NoticeFinding { Class = kind, Line = line, Context = context };
    }

    private static NoticeFinding Without(string kind, int line) => new() { Class = kind, Line = line, Note = Withheld };

    /// <summary>The text before the first mark, cut from the LEFT to fit with the mark in <see cref="ContextLimit"/> characters, then the mark. Nothing after the mark. A cut never splits a surrogate pair.</summary>
    private static string Cut(string prefix, string markClass)
    {
        var mark = Redaction.MarkOf(markClass);
        var room = ContextLimit - mark.Length - Ellipsis.Length;
        if (prefix.Length + mark.Length <= ContextLimit)
        {
            return prefix + mark;
        }

        var start = prefix.Length - room;
        start = char.IsLowSurrogate(prefix[start]) ? start + 1 : start;
        if (prefix[start - 1] != ' ' && prefix.IndexOf(' ', start) is var space and >= 0 && space + 1 < prefix.Length)
        {
            start = space + 1; // the kept text starts at a word, never inside a token
        }

        return Ellipsis + prefix[start..] + mark;
    }

    /// <summary>
    /// The context itself when it may be written — else empty. The ONE check, asked where the context is made and again where the line is written. It holds when ALL of these hold: it is at most <see cref="ContextLimit"/>
    /// characters; it ends with the FIRST mark in it, and that mark is the mark of <paramref name="kind"/> (nothing after a mark: what follows a flagged span can be the rest of the value); the text before the mark holds no run
    /// of <see cref="LongRun"/> or more characters of a token alphabet and no password flag (<c>-p</c>, <c>--pass…</c>, <c>:secret@</c> in a URL) — a second secret of a shape the redactor does not know, on a line that also
    /// has one it does (a short secret with no name and no flag is no shape, and passes); the redactor flags nothing in that text; and a second pass of the marking over the whole context changes nothing.
    /// </summary>
    public static string Writable(string context, string kind) => Writable(context, kind, Guards);

    /// <summary>The same, with the guards over the text before the mark named by the caller — a seam so a test can make them time out; the shipped guards are the three patterns of this type.</summary>
    internal static string Writable(string context, string kind, Func<string, bool> guards)
    {
        var at = Redaction.FirstMarkAt(context);
        if (context.Length is 0 or > ContextLimit || at < 0)
        {
            return string.Empty;
        }

        var markClass = Redaction.MarkClassAt(context, at);
        var mark = Redaction.MarkOf(markClass);
        var before = context[..at];
        var holds = markClass == kind
            && at + mark.Length == context.Length
            && !Risky(before, guards)
            && Redaction.FirstSecretClass(before).Length == 0
            && Redaction.TryMarked(context, out var again)
            && again == context;

        return holds ? context : string.Empty;
    }

    /// <summary>True when the text before a mark may hold a second secret of a shape the redactor does not know. A guard that times out answers true: the context is withheld, and nothing throws.</summary>
    private static bool Risky(string before, Func<string, bool> guards)
    {
        try
        {
            return guards(before);
        }
        catch (RegexMatchTimeoutException)
        {
            return true;
        }
    }

    private static bool Guards(string before) => LongTokenRun().IsMatch(before) || PasswordFlag().IsMatch(before) || CredentialNamed().IsMatch(before);

    /// <summary>The length of a run of token characters that no context may hold before its mark.</summary>
    public const int LongRun = 20;

    [GeneratedRegex("[A-Za-z0-9+/=_-]{20,}", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex LongTokenRun();

    /// <summary>A password flag (<c>-p</c>, <c>--pass…</c>), a user flag (<c>-u</c>, <c>--user</c>, which takes <c>user:secret</c>), <c>:secret@</c>, or a URL with an at-sign after its scheme.</summary>
    [GeneratedRegex(@"(^|\s)(-p|-u|--user)|--pass|:[^\s:/@]+@|://\S*@", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex PasswordFlag();

    /// <summary>A credential word, then <c>=</c> or <c>:</c>, then a value (the name at the very end, with its value in the mark, is the usual context and is not matched; an opening quote is not a value).</summary>
    [GeneratedRegex(@"(pass|pwd|secret|token|key|auth|cred)\w*\s*[:=]\s*[""']?[^\s""']", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, 1000)]
    private static partial Regex CredentialNamed();
}
