using System.Text.RegularExpressions;

namespace CoaiMcp.Core.Notices;

/// <summary>
/// One string, made fit to be written down — the server's half of <c>safeText</c>.
/// </summary>
/// <remarks>
/// <para><b>The contract is <c>src_vs_code/src/notifications.ts</c>, byte for byte.</b> Both halves
/// of the product write a notices file the extension reads, and a redactor that disagrees with the
/// other one is a secret on disk on one path and not the other. So this file is a PORT, not a
/// re-design: the same patterns with the same bounds, applied in the same order, cut at the same
/// limits with the same suffix. Where .NET and JavaScript genuinely differ the difference is named
/// at the pattern that carries it, with what was measured and what was done about it.</para>
/// <para><b>Five things were measured, not assumed</b> (2026-09-21, node 24 against .NET 10):
/// <list type="number">
/// <item><c>\b</c> is Unicode-aware here and ASCII in JavaScript without the <c>u</c> flag, so
/// <c>парольsk-…</c>, <c>Tokenßsk-…</c> and a key glued to a combining mark, an ordinal indicator,
/// an Arabic digit or a full-width letter are redacted by the extension and were NOT redacted by a
/// <c>\b</c> port — the dangerous direction. The ASCII boundary the extension applies is spelled
/// as a lookbehind, which is what forces the three patterns that carry it off
/// <c>NonBacktracking</c>.</item>
/// <item><c>\s</c> here contains U+0085 and not U+FEFF; JavaScript's is the reverse. A password
/// carrying a NEL survived a <c>\s</c> port. It is spelled out.</item>
/// <item><c>RegexOptions.IgnoreCase</c> under the invariant culture pairs <c>k</c> with U+212A
/// KELVIN SIGN; JavaScript's <c>i</c> without <c>u</c> pairs only ASCII. The case pairs are spelled
/// out and no pattern uses <c>IgnoreCase</c>.</item>
/// <item><c>NonBacktracking</c> refuses the bearer pattern outright: its three-word alternation
/// times <c>{8,4096}</c> is unrolled into an automaton it sizes at 20 570 nodes against a ceiling of
/// 10 000. The two patterns with a <c>{1,4096}</c> value and no boundary build in under 30 ms, run
/// <c>NonBacktracking</c>, and were measured to produce the same output as the backtracking engine
/// on every one of 395 cases.</item>
/// <item>The remaining differences are in the LINE, not the text — see
/// <see cref="ServerNoticeLine"/>.</item>
/// </list></para>
/// </remarks>
public static partial class Redaction
{
    /// <summary>What a title may be before it is cut. 1000, the extension's deliberate deviation from 200.</summary>
    public const int TitleLimit = 1000;

    /// <summary>What a detail may be before it is cut — exception text, an HTTP body, a stack.</summary>
    public const int DetailLimit = 4096;

    /// <summary>What replaces a secret. Visible, so a reader knows something was taken out rather than missing.</summary>
    public const string Redacted = "[redacted]";

    /// <summary>
    /// Said when a value was cut, AFTER the cut — so a truncated value is longer than its limit.
    /// </summary>
    /// <remarks>
    /// The first character is U+2026 HORIZONTAL ELLIPSIS, one character, not three full stops:
    /// the extension's suffix is <c>'…(truncated)'</c> and a reader that splits the two would be
    /// reading two ledgers. A test pins the code point.
    /// </remarks>
    public const string Truncated = "…(truncated)";

    /// <summary>
    /// JavaScript's <c>\s</c> without the <c>u</c> flag, spelled for .NET.
    /// </summary>
    /// <remarks>
    /// <para>WhiteSpace ∪ LineTerminator: TAB, LF, VT, FF, CR, every <c>Zs</c>, U+2028, U+2029 and
    /// U+FEFF. Measured: .NET's own <c>\s</c> admits U+0085 (NEL) and refuses U+FEFF (ZWNBSP), and
    /// JavaScript does the opposite — so an authority credential whose password ends at a NEL was
    /// redacted by the extension and not by a port that wrote <c>\s</c>. The one code point no
    /// category isolates is written as a regex escape in a REGULAR string — a <c>\u</c> escape in this repository has twice reached
    /// disk as the raw character, and a raw U+FEFF inside a pattern is invisible to every reader.</para>
    /// </remarks>
    private const string JsSpace = @"\t\n\v\f\r\p{Zs}\p{Zl}\p{Zp}" + "\\uFEFF";

    /// <summary>
    /// JavaScript's <c>\b</c> before a word character: the previous character is not
    /// <c>[A-Za-z0-9_]</c>, or there is none. Every pattern that starts on a letter uses it.
    /// </summary>
    private const string NotAsciiWordBefore = @"(?<![A-Za-z0-9_])";

    private const string UrlAuthorityPattern =
        NotAsciiWordBefore + @"([A-Za-z][A-Za-z0-9+.-]{0,15}://)[^" + JsSpace + @"/@:]{1,256}:[^" + JsSpace + @"/@]{1,256}@";

    private const string BearerPattern =
        NotAsciiWordBefore + @"([Bb][Ee][Aa][Rr][Ee][Rr]|[Bb][Aa][Ss][Ii][Cc]|[Tt][Oo][Kk][Ee][Nn])[ \t]+[A-Za-z0-9._~+/=-]{8,4096}";

    private const string VendorPattern =
        NotAsciiWordBefore + @"(sk-|ghp_|gho_|ghu_|ghs_|github_pat_|xox[baprs]-)[A-Za-z0-9._-]{8,512}";

    /// <summary>
    /// A Moonshot account id as Kimi writes one into its own errors: <c>org-…</c> or <c>ak-…</c>, a body of 8–4096 letters, digits, <c>_</c> and <c>-</c> with AT LEAST ONE digit within its first 128 characters — the WHOLE run of those is masked up to 4096, the bound every long body here carries (a 128 bound left a readable suffix), because the real shape is not measured and an id with an underscore or a hyphen in it must not slip past a rule written for plain alphanumerics.
    /// </summary>
    /// <remarks>
    /// Not part of <see cref="VendorPattern"/>: that list is "unmistakable on sight" and <c>org-</c> is not — a plain
    /// <c>org-[A-Za-z0-9._-]{8,}</c> would also take <c>org-settings-panel</c> out of a file served to a reviewer
    /// (<see cref="SafeSource"/>) and refuse a consultant question (<see cref="FirstSecretClass"/>). The digit is what an id has and a word
    /// does not. The look-ahead is bounded (<c>{0,127}</c>) like every other quantifier here. The real shape is not measured;
    /// story 3 of todo/PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md checks the first real line against this pattern.
    /// </remarks>
    private const string MoonshotIdPattern =
        NotAsciiWordBefore + @"(org-|ak-)(?=[A-Za-z0-9_-]{0,127}[0-9])[A-Za-z0-9_-]{8,4096}";

    private const string ParameterPattern =
        @"([?&#])([^" + JsSpace + @"=&#]{1,64})=([^" + JsSpace + @"&#]{1,4096})";

    private const string LabelledPattern =
        @"([A-Za-z][A-Za-z0-9_.-]{0,63})(""?[ \t]{0,4}[:=][ \t]{0,4}""?)([^" + JsSpace + @"""',;)}]{1,4096})";

    /// <summary>Why the ASCII word boundary keeps three patterns off <c>NonBacktracking</c>.</summary>
    private const string BoundaryReason =
        "NOT NonBacktracking because: the ASCII word boundary JavaScript applies is a lookbehind, "
        + "which NonBacktracking does not support; .NET's \\b is Unicode-aware and was measured to miss "
        + "a key glued to Cyrillic, ß, a combining mark or a full-width letter. Bounded instead by every "
        + "quantifier carrying an explicit upper bound, no nesting and no backreference: a backtracking "
        + "search retries at most the bound per start position, measured at 130 ms or less over 200 KB "
        + "of adversarial input.";

    /// <summary>Why the bearer pattern would be off it even without the boundary.</summary>
    private const string AutomatonReason =
        "NOT NonBacktracking because: it unrolls this pattern's three-word alternation times {8,4096} "
        + "into an automaton it sizes at 20 570 nodes against its ceiling of 10 000 and refuses it at "
        + "construction (measured) — and the ASCII boundary is a lookbehind besides. Bounded instead by "
        + "every quantifier carrying an explicit upper bound, no nesting and no backreference, measured "
        + "at 130 ms or less over 200 KB of adversarial input.";

    /// <summary>The two patterns that need neither a boundary nor the refused loop carry no reason: they are <c>NonBacktracking</c>.</summary>
    private const string NoReason = "";

    /// <summary>
    /// How long a BACKTRACKING pattern may search one value before it is given up on.
    /// </summary>
    /// <remarks>
    /// <para>Three of the five patterns could not take <c>NonBacktracking</c> — two need an ASCII
    /// lookbehind and the third also exceeds the engine's node ceiling — so for those three the
    /// bound on the search is a bound somebody has to state. Every repetition in them is already
    /// bounded and nothing nests, and the backtracking cost was measured at 126 ms over fourteen
    /// adversarial 200 KB inputs; a measurement is evidence about the inputs that were tried, and
    /// this is a guarantee about the ones that were not. A reviewer asked for it and was right.</para>
    /// <para>Two seconds is far above anything measured and far below anything a person would call a
    /// hang. It bounds the WHOLE search for one value, not one step of it.</para>
    /// </remarks>
    private const int BacktrackingCeilingMs = 2_000;

    /// <summary>
    /// The ceiling on ONE call, which is what the docstring above used to claim and did not deliver.
    /// </summary>
    /// <remarks>
    /// <para>A reviewer counted what the code actually did: <c>BacktrackingCeilingMs</c> is carried
    /// by three separate patterns and <see cref="Passes"/> runs them one after another, so a value
    /// shaped to drive each of them near its own ceiling blocks for nearly SIX seconds, not two. The
    /// per-pattern ceiling is still there — it is what makes each <c>Replace</c> give up at all —
    /// and this is the bound on the whole call, including the two patterns that run on
    /// <c>NonBacktracking</c> and therefore carry no ceiling of their own.</para>
    /// <para>Checked BETWEEN passes rather than inside one: a pass already stops itself. What was
    /// missing was anything stopping the sequence.</para>
    /// <para><b>So the bound this delivers is this ceiling PLUS one pattern's, and calling it two
    /// seconds was wrong.</b> The check runs before a pass and never during one, so a pass that
    /// begins at 1 999 ms and then spends its own <c>BacktrackingCeilingMs</c> returns at about
    /// 3 999 ms — and only then is the deadline read. Tightening it needs a per-call timeout, which
    /// <c>[GeneratedRegex]</c> cannot express; what can be corrected is the promise, so the promise
    /// is the sum: about four seconds in the worst case, not two. (CodeRabbit, on the pull
    /// request.)</para>
    /// </remarks>
    private static readonly TimeSpan WholeCallCeiling = TimeSpan.FromMilliseconds(BacktrackingCeilingMs);

    // A URL carrying its own credentials — the `user:secret` pair before the at-sign in an
    // authority. Written in words rather than as an example URL: Sonar reads the example as a
    // hardcoded Basic Authentication password and raises a BLOCKER on the file whose job is to
    // remove exactly that.
    // NOT NonBacktracking because: `(?<![A-Za-z0-9_])` is a lookbehind. It is there because .NET's
    // `\b` is Unicode-aware — `парольsk-…` and `Tokenß…` were measured to slip past it — and JavaScript's
    // is ASCII. Every quantifier is bounded ({0,15}, {1,256}, {1,256}), nothing nests, nothing refers
    // back: a backtracking search retries at most the bound per start position.
    // The case pairs are spelled ([A-Za-z]) rather than IgnoreCase, which pairs k with U+212A here.
    [GeneratedRegex(UrlAuthorityPattern, RegexOptions.CultureInvariant, BacktrackingCeilingMs)]
    private static partial Regex UrlAuthority();

    // An Authorization header, or anything that spells one out.
    // NOT NonBacktracking because: the lookbehind above, AND `{8,4096}` — NonBacktracking sizes this
    // pattern's automaton at 20 570 nodes and refuses it at construction. The bound is the same one
    // the extension relies on: an explicit upper bound on every repetition, no nesting, no backreference.
    // `[Bb][Ee]…` spells the three words so that JavaScript's ASCII-only `i` is matched exactly;
    // measured, IgnoreCase here would also redact `to‹KELVIN SIGN›en abcdefgh`, which the extension keeps.
    [GeneratedRegex(BearerPattern, RegexOptions.CultureInvariant, BacktrackingCeilingMs)]
    private static partial Regex Bearer();

    // Vendor key shapes that are unmistakable on sight.
    // NOT NonBacktracking because: the lookbehind, for the reason given at UrlAuthority. `{8,512}`
    // alone would have built (measured), so the boundary is the whole reason here.
    [GeneratedRegex(VendorPattern, RegexOptions.CultureInvariant, BacktrackingCeilingMs)]
    private static partial Regex Vendor();

    // A Moonshot account id (org-… / ak-…), so a vendor's own sentence can be written down without the account.
    // NOT NonBacktracking because: the lookbehind, and the digit look-ahead besides — see BoundaryReason. Every quantifier is bounded.
    [GeneratedRegex(MoonshotIdPattern, RegexOptions.CultureInvariant, BacktrackingCeilingMs)]
    private static partial Regex MoonshotId();

    // A query or fragment parameter, so its NAME can be judged before its value is kept.
    // NonBacktracking: no boundary, and a `{1,4096}` value on its own builds in 28 ms (measured) —
    // it is the bearer pattern's alternation in front of its loop that breaks the ceiling, not the
    // loop. Measured to give the backtracking engine's exact output on every corpus case.
    [GeneratedRegex(ParameterPattern, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Parameter();

    // A credential NAMED and then given, anywhere in ordinary text. Applied LAST — see SafeText.
    // NonBacktracking, as at Parameter (builds in 1 ms). The optional quotes are matched without a
    // backreference on purpose, exactly as the extension does: `"?` on each side, so a JSON body
    // redacts as "password": "[redacted]" with the quotes kept — and a backreference is a construct
    // NonBacktracking would have refused, so the extension's own promise is what makes this engine
    // available here at all.
    [GeneratedRegex(LabelledPattern, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Labelled();

    /// <summary>One redaction pattern and its standing on <c>NonBacktracking</c>, for the test that audits the list.</summary>
    internal sealed record Pattern(string Name, Regex Regex, string WhyNotNonBacktracking);

    /// <summary>
    /// Every pattern that takes a secret out of a string, in the order it runs. A pattern is either
    /// <c>NonBacktracking</c> or carries a reason beginning <c>NOT NonBacktracking because:</c>.
    /// </summary>
    internal static IReadOnlyList<Pattern> Patterns =>
    [
        new("parameter", Parameter(), NoReason),
        new("url-authority", UrlAuthority(), BoundaryReason),
        new("bearer", Bearer(), AutomatonReason),
        new("vendor-key", Vendor(), BoundaryReason),
        new("moonshot-id", MoonshotId(), BoundaryReason),
        new("labelled", Labelled(), NoReason),
    ];

    /// <summary>The three shapes recognisable on sight, in the extension's array order, with their replacements.</summary>
    /// <remarks>
    /// <c>${1}</c> rather than <c>$1</c>: the extension writes <c>$1</c>, and .NET reads the same
    /// two characters the same way here — but .NET also reads <c>$1</c> followed by a digit as
    /// <c>$1x</c> and <c>$</c> before <c>&amp;</c>, <c>'</c>, <c>`</c>, <c>+</c> and <c>_</c> as
    /// something else, so the braces say exactly one thing. Each row also carries the NAME of its pass (the one <see cref="Patterns"/> and <see cref="FirstSecretClass"/> use) and a function from the mark to its
    /// replacement, so a caller that wants the class in the place of the span (<see cref="TryMarked"/>) gets it from the same list, never from a second one.
    /// </remarks>
    private static readonly IReadOnlyList<(Regex Pattern, string Name, Func<string, string> Replacement)> Secrets =
    [
        (UrlAuthority(), "url-authority", mark => "${1}" + mark + "@"),
        (Bearer(), "bearer", mark => "${1} " + mark),
        (Vendor(), "vendor-key", mark => "${1}" + mark),
        (MoonshotId(), "moonshot-id", mark => "${1}" + mark),
    ];

    /// <summary>The class of a parameter whose name reads as a credential.</summary>
    private const string ParameterClass = "parameter";

    /// <summary>The class of a credential named and given in ordinary text.</summary>
    private const string LabelledClass = "labelled";

    /// <summary>What every pass puts where it took a span out: the one word <see cref="Redacted"/>.</summary>
    private static readonly Func<string, string> Blank = _ => Redacted;

    /// <summary>What <see cref="TryMarked"/> puts where a pass took a span out: its class in brackets, so a reader sees WHAT was taken and the words around it stay.</summary>
    private static readonly Func<string, string> Named = kind => "[" + kind + "]";

    /// <summary>
    /// Whether a character may be written down at all: code point <c>&gt;= 32</c> and <c>!= 127</c>.
    /// </summary>
    /// <remarks>
    /// <para><b>Numbers, not a literal and not a character class.</b> The extension's own comment
    /// records why: spelling the class put a real NUL byte into a source file twice, and git stopped
    /// treating the file as text. <c>CredentialWords.cs</c> in this very folder carries a raw NUL in a
    /// character literal today, for the same reason. No escape, no class, no literal: the numbers.</para>
    /// <para>Decided per UTF-16 code unit where the extension decides per code point, and the answers
    /// are the same: every character outside the surrogate range is its own code point, and both
    /// halves of a surrogate pair are <c>&gt;= 0xD800</c>, so a pair is kept whole here exactly as the
    /// extension keeps its code point, and a lone surrogate is kept on both sides too.</para>
    /// </remarks>
    internal static bool IsPrintable(char unit) => unit >= 32 && unit != 127;

    /// <summary>Which limit a field gets. Everything that is not the long one is held to the short one.</summary>
    public static int LimitFor(string field) => field == "detail" ? DetailLimit : TitleLimit;

    /// <summary>
    /// One string, made fit to be written down. The ORDER is the contract.
    /// </summary>
    /// <remarks>
    /// <para>Control characters go first: they are not an attack anybody is expecting, they are how
    /// a corrupted value produces a line no parser can read back. Then a private-key block, whole
    /// (<see cref="PrivateKeyBlocks"/> — the one shape that is not one line); then a parameter whose
    /// NAME reads as a credential; then the three shapes recognisable on sight, in array order; then a
    /// credential named and given in ordinary text — LAST, so that an <c>Authorization: Bearer …</c> has
    /// already lost its value by the time this one sees the word. Then the cut, and the suffix after
    /// the cut.</para>
    /// <para>Applied to EVERY string field of a record — the line iterates the record's entries
    /// rather than a list of names, so a field added next year is redacted without anybody
    /// remembering to add it.</para>
    /// </remarks>
    public static string SafeText(string value, int limit) =>
        WhenRedactionTimesOut(() => Passes(value, limit));

    /// <summary>
    /// FAIL CLOSED: a value whose redaction could not finish is not a value this server may write.
    /// </summary>
    /// <remarks>
    /// <para>The three backtracking patterns carry a match ceiling, and the only way to reach it is
    /// a value shaped to make one of them search for two seconds. What must not happen then is the
    /// tempting thing — returning the value as it arrived, unredacted, because the redactor gave up
    /// on it. A redactor that could not finish does not know whether the text is clean, and text
    /// nobody can vouch for does not go on disk.</para>
    /// <para>It is a method taking a thunk rather than a <c>try</c> inside <see cref="SafeText"/> so
    /// that the branch can be REACHED by a test: a test that had to find an input which actually
    /// times out would be asserting a performance figure, and would stop asserting anything the day
    /// the engine got faster.</para>
    /// <para>The same doctrine the credential list follows: best-effort is right for WRITING a
    /// notice and wrong for deciding what a secret is.</para>
    /// </remarks>
    internal static string WhenRedactionTimesOut(Func<string> redact)
    {
        try
        {
            return redact();
        }
        catch (RegexMatchTimeoutException)
        {
            return Redacted;
        }
    }

    /// <summary>
    /// A FILE's text made fit to be served to a reviewer: the same passes as <see cref="SafeText"/>,
    /// the layout kept, nothing cut.
    /// </summary>
    /// <remarks>
    /// <para>The source resolver's one road for content (plan D15, narrowed by the operator on
    /// 2026-09-26): a file NAME is refused only for a fixed shape, so the credential words have to
    /// be applied where a credential actually is — inside the file. <see cref="SafeText"/> cannot
    /// serve that: it drops every character under 32, tab and newline included, because a NOTICE is
    /// one line. Here tab, LF and CR stay where they were, and the labelled pass therefore stops at
    /// each line's end exactly as it does in a notice. No cut, because what bounds a served file is
    /// the source budget rather than a field's limit — a cut here would hand the reviewer a file
    /// ending mid-declaration with a suffix it cannot ask past.</para>
    /// <para>Fails closed as <see cref="SafeText"/> does: a file whose redaction could not finish is
    /// served as <see cref="Redacted"/>, never as it arrived.</para>
    /// </remarks>
    public static string SafeSource(string text) =>
        WhenRedactionTimesOut(() => SecretsTaken(
            new string([.. text.Where(IsSourceCharacter)]), System.Diagnostics.Stopwatch.StartNew(), Blank));

    /// <summary>A character that may be served in source: printable, or the layout a file is made of — tab, LF, CR.</summary>
    internal static bool IsSourceCharacter(char unit) => IsPrintable(unit) || unit is '\t' or '\n' or '\r';

    /// <summary>The class answered when the search could not finish: a text nobody can vouch for (fail closed).</summary>
    public const string Unredactable = "unredactable";

    /// <summary>The class of a private-key block — the one shape that is not one line.</summary>
    public const string PrivateKeyClass = "private-key";

    /// <summary>
    /// The NAME of the first pass that would take a secret out of <paramref name="text"/> — in the
    /// order the passes run — or empty when none would.
    /// </summary>
    /// <remarks>
    /// <para>The question consultant's <c>SecretCheck</c> REFUSES a text carrying a secret rather than
    /// redacting it (PLAN_question_consultant.md, D10): the text goes to a hosted model and into the
    /// vendor's own store, and a shape a redactor missed would travel with the rest. Recognising the
    /// secret still has to be the SAME passes as the redaction — a second list of shapes is the defect
    /// <c>security.md</c> counts — so this classifies with the redaction's own patterns and callbacks
    /// (the parameter and labelled passes count only when <c>CredentialWords</c> names a credential)
    /// over the same characters <see cref="SafeSource"/> reads.</para>
    /// <para>Fails closed as the redaction does: a search the ceiling ended answers <see cref="Unredactable"/>.</para>
    /// </remarks>
    public static string FirstSecretClass(string text)
    {
        try
        {
            return ClassOf(new string([.. text.Where(IsSourceCharacter)]));
        }
        catch (RegexMatchTimeoutException)
        {
            return Unredactable;
        }
    }

    /// <summary>The passes in their order: the block, the parameter, the three shapes, the labelled credential.</summary>
    private static string ClassOf(string text)
    {
        if (PrivateKeyBlocks.Redact(text) != text)
        {
            return PrivateKeyClass;
        }

        if (Parameter().Replace(text, parameter => RedactParameter(parameter, Redacted)) != text)
        {
            return ParameterClass;
        }

        return Secrets.FirstOrDefault(shape => shape.Pattern.IsMatch(text)).Name
            ?? (Labelled().Replace(text, labelled => RedactLabelled(labelled, Redacted)) != text ? LabelledClass : string.Empty);
    }

    /// <summary>
    /// A text with every span the passes flag replaced by its CLASS in brackets (<c>[vendor-key]</c>, <c>[labelled]</c>), the words around it kept — and whether the search finished.
    /// </summary>
    /// <remarks>
    /// <para>The same passes in the same order as <see cref="SafeText"/>, over the same printable characters; only the replacement differs. It is for a text a PERSON reads to learn what kind of
    /// secret was where (the context line of a secret finding), where <c>[redacted]</c> would say that something was taken but not what.</para>
    /// <para><b>Idempotent on its own output</b>: a mark it wrote is replaced by the same mark, so a second call over the result changes nothing, and a result for which a second call changes something is a
    /// result nobody may write down (the fail-closed check of <see cref="NoticeFinding"/>). Fails closed as <see cref="SafeText"/> does: a search the ceiling ended answers false and no text.</para>
    /// </remarks>
    public static bool TryMarked(string text, out string marked) => TryMarked(text, Search, out marked);

    /// <summary>The search over the characters the detector reads (<see cref="IsSourceCharacter"/>: tab, LF and CR are kept while the passes match), then each of those three becomes a space so the line holds no layout.</summary>
    private static string Search(string text)
    {
        var taken = SecretsTaken(new string([.. text.Where(IsSourceCharacter)]), System.Diagnostics.Stopwatch.StartNew(), Named);

        return taken.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }

    /// <summary>The same, with the search named by the caller — a seam so a test can make it time out and see that no text comes back.</summary>
    internal static bool TryMarked(string text, Func<string, string> search, out string marked)
    {
        try
        {
            marked = search(text);

            return true;
        }
        catch (RegexMatchTimeoutException)
        {
            marked = string.Empty;

            return false;
        }
    }

    /// <summary>The mark the passes write for <paramref name="kind"/>.</summary>
    internal static string MarkOf(string kind) => Named(kind);

    /// <summary>The class of the mark that begins at <paramref name="at"/> in <paramref name="marked"/>, or empty.</summary>
    internal static string MarkClassAt(string marked, int at) =>
        at < 0 ? string.Empty : MarkClasses.FirstOrDefault(kind => string.CompareOrdinal(marked, at, Named(kind), 0, Named(kind).Length) == 0) ?? string.Empty;

    /// <summary>Where the first mark <see cref="TryMarked"/> wrote begins in <paramref name="marked"/>, or -1 when it holds none.</summary>
    internal static int FirstMarkAt(string marked) =>
        MarkClasses.Select(kind => marked.IndexOf(Named(kind), StringComparison.Ordinal)).Where(at => at >= 0).DefaultIfEmpty(-1).Min();

    /// <summary>Every class a mark can carry: the block, the parameter, the three shapes and the labelled credential.</summary>
    private static IEnumerable<string> MarkClasses => [PrivateKeyClass, ParameterClass, .. Secrets.Select(secret => secret.Name), LabelledClass];

    /// <summary>The four passes, in the order the contract fixes, under one deadline — then the cut.</summary>
    private static string Passes(string value, int limit)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var named = SecretsTaken(new string([.. value.Where(IsPrintable)]), clock, Blank);

        return named.Length <= limit ? named : named[..limit] + Truncated;
    }

    /// <summary>
    /// The redaction passes alone: a private-key block first, then a parameter, the three shapes, then a
    /// credential named and given.
    /// </summary>
    /// <remarks>
    /// The block goes FIRST, before any pattern reads a line of it: a key body is not one line, and the
    /// labelled pass that found <c>"private_key": "-----BEGIN</c> took out the header's first word and left
    /// the body (<see cref="PrivateKeyBlocks"/>). It is procedural rather than a sixth pattern, so it is not
    /// on <see cref="Patterns"/>; it is under the same deadline as the rest.
    /// </remarks>
    private static string SecretsTaken(string printable, System.Diagnostics.Stopwatch clock, Func<string, string> mark)
    {
        var withoutBlocks = PrivateKeyBlocks.Redact(printable, mark(PrivateKeyClass));
        StopIfOverdue(clock);
        var withoutParameters = Parameter().Replace(withoutBlocks, parameter => RedactParameter(parameter, mark(ParameterClass)));
        StopIfOverdue(clock);
        var redacted = Secrets.Aggregate(withoutParameters, (text, secret) =>
        {
            StopIfOverdue(clock);

            return secret.Pattern.Replace(text, secret.Replacement(mark(secret.Name)));
        });
        StopIfOverdue(clock);

        return Labelled().Replace(redacted, labelled => RedactLabelled(labelled, mark(LabelledClass)));
    }

    /// <summary>Gives up between passes when the whole call has run out of time.</summary>
    /// <remarks>
    /// It throws the same exception a pattern's own ceiling throws, so there is ONE way this
    /// function fails and one place that answers it — <see cref="WhenRedactionTimesOut"/>, which
    /// fails closed.
    /// </remarks>
    private static void StopIfOverdue(System.Diagnostics.Stopwatch clock)
    {
        if (clock.Elapsed > WholeCallCeiling)
        {
            throw new RegexMatchTimeoutException(
                "the whole redaction", "every pattern in order", WholeCallCeiling);
        }
    }

    private static string RedactParameter(Match parameter, string mark) =>
        CredentialWords.NamesACredential(parameter.Groups[2].Value)
            ? parameter.Groups[1].Value + parameter.Groups[2].Value + "=" + mark
            : parameter.Value;

    private static string RedactLabelled(Match labelled, string mark) =>
        CredentialWords.NamesACredential(labelled.Groups[1].Value)
            ? labelled.Groups[1].Value + labelled.Groups[2].Value + mark
            : labelled.Value;
}
