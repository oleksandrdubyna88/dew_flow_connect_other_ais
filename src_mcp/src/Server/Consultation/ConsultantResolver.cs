using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// What a stored consultant entry MEANS: the vendor a consultation runs on, or the sentence it is
/// refused with — decided before anything is built or launched.
/// </summary>
/// <remarks>
/// A closed union rather than a nullable row beside a string, by the family's doctrine: a refusal here
/// is an expected answer with several causes, and each cause is a different sentence a person acts on.
/// </remarks>
public abstract record ResolvedConsultant
{
    /// <summary>A consultant this build can describe in full — every field the launch reads, in one row.</summary>
    public sealed record Definition(ProviderSettings Vendor) : ResolvedConsultant;

    /// <summary>An entry this build cannot place, and the sentence saying what to do about it.</summary>
    public sealed record Unavailable(string Why) : ResolvedConsultant;

    private ResolvedConsultant() { }
}

/// <summary>
/// The one resolution rule, server half — the C# twin of <c>resolveConsultant</c> in
/// <c>src_vs_code/src/consultSettings.ts</c>, which states the same rule for the panel.
/// </summary>
/// <remarks>
/// <para>A stored entry is a DEFINITION (<see cref="ConsultantChoice.Runtime"/> present) or a LEGACY
/// reference (absent — everything written before 2026-09-15, and the shipped pairs). A definition is
/// itself: a <see cref="ProviderSettings"/> built from the entry alone, with <c>settings.Providers</c>
/// never read. That is what makes a consultant's URL, model and CLI path independent of the reviewers
/// — the operator's ruling behind <c>PLAN_the_consultant_has_its_own_vendors</c>, and the move the chat
/// had already made for the same reason. A legacy reference resolves, identically on both halves, in
/// this order:</para>
/// <list type="number">
/// <item><b>(a)</b> a reviewer row with that id, matched case-insensitively — the way this server has
/// always looked the row up — <b>enabled OR disabled</b>: its runtime, its model unless the entry
/// names one, its endpoint, its CLI path. That is the meaning the entry always had, materialised.
/// Disabled counts, and that is the fix for the plan's opening symptom: a reviewer switched off is a
/// fact about REVIEWS, and it was taking the consultant down with it.</item>
/// <item><b>(b)</b> else an id that is itself a consulting runtime
/// (<see cref="ConsultantResolution.Consulting"/>): that runtime under its own name, the entry's model
/// or empty, no endpoint, no CLI path. The rule <see cref="RuntimeResolution.NameOf"/> already applies
/// to a row, applied to the entry — and what makes the shipped <c>codex → claude</c> reach a Claude
/// CLI on a machine with no <c>claude</c> reviewer row, with no write.</item>
/// <item><b>(c)</b> else UNAVAILABLE, refused BY NAME with the allowlist and the section that fixes it
/// — never substituted, because the person chose this one and a call billed to an account nobody
/// picked is the failure <see cref="ConsultantRouting"/>'s own doctrine forbids.</item>
/// </list>
/// <para><b>Materialising is not permitting.</b> Rule (a) hands back whatever runtime the row is on,
/// <c>remote</c> included; whether that runtime may hold a consultation is asked where one is run —
/// <see cref="ConsultantResolution.For"/>, whose refusal <see cref="ConsultantResolution.CannotConsult"/>
/// names it. A DEFINITION is different, and the difference is the security half of story B3: the
/// panel's picker excludes Team servers, but that excludes nothing from the WIRE — a hand-edited or
/// stale settings file can name <c>remote</c> outright, and a working tree must never be routed at a
/// Team server by a consultation. So a definition's runtime is checked against the allowlist HERE,
/// before any <see cref="ProviderSettings"/> exists for it, and the refusal names the caller kind, the
/// vendor, the runtime and the list — the adapter factory's sentence knows no caller. The match is
/// exact: <c>Codex</c> is not a runtime this build has, and on the wire the fail-closed reading of a
/// spelling nobody can launch is a refusal that names it, not a re-classification as legacy.</para>
/// <para><b>The id is kept in (a) and canonicalised in (b), and the asymmetry is the point</b> — the
/// TypeScript's own words. In (a) the id names a ROW a person created; it keys their vault entry and
/// the usage ledger, and a resolution that rewrote it would move a credential. In (b) the id names a
/// RUNTIME, and <c>Claude</c> and <c>claude</c> are the same one; the matched runtime's own name is the
/// id, so it keys the same vault entry and ledger line as every <c>claude</c> the rest of the panel
/// can produce.</para>
/// <para>Pure and static, so every arm is a unit test rather than a live consultation.</para>
/// </remarks>
public static class ConsultantResolver
{
    private const string Section = "ConnectOtherAIs > Cons (COAI_CONSULTANTS)";

    /// <summary>What <paramref name="choice"/> means for a NEW consultation by a <paramref name="callerKind"/> caller.</summary>
    public static ResolvedConsultant Resolve(ConsultantChoice choice, string callerKind, IReadOnlyList<ProviderSettings> rows) =>
        choice.IsDefinition ? Defined(choice, callerKind) : Legacy(choice, callerKind, rows);

    /// <summary>
    /// The vendor a RESUMED consultation runs on: the record's vendor, model and runtime, frozen; the
    /// endpoint and CLI path from whatever describes that vendor id today.
    /// </summary>
    /// <remarks>
    /// <para>The record freezes three things and not five, and the plan puts widening it out of scope:
    /// a base URL and a CLI path are facts about THIS machine's configuration rather than about the
    /// conversation, and a consultation opened before a CLI moved should follow it. So they come from a
    /// current DEFINITION with that vendor id under any caller kind — one id is one vault entry and one
    /// vendor, whichever caller it is configured for — else from the legacy path through the reviewer
    /// rows, else the resumed refusal: a consultation stays on the vendor it started with, so the cure
    /// is a new one.</para>
    /// <para><b>Borrowed only when today's description still runs the RECORD's runtime.</b> A CLI path
    /// belongs to a CLI: had the id <c>codex</c> been redefined onto <c>claude</c> since the
    /// consultation opened, borrowing its path would hand the codex adapter a Claude binary — the
    /// vendor-routing rule's exact failure, invisible in the output. That case is refused naming both
    /// runtimes rather than launched.</para>
    /// </remarks>
    public static ResolvedConsultant Resumed(
        ConsultationRecord record,
        IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants,
        IReadOnlyList<ProviderSettings> rows) =>
        Consulting(record.Runtime) is null
            ? new ResolvedConsultant.Unavailable(FrozenOnAForeignRuntime(record))
            : OnTodaysDescription(record, consultants, rows);

    private static ResolvedConsultant OnTodaysDescription(
        ConsultationRecord record,
        IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants,
        IReadOnlyList<ProviderSettings> rows) =>
        Today(record, consultants, rows) switch
        {
            ResolvedConsultant.Definition today when SameId(RuntimeResolution.NameOf(today.Vendor.Identity()), record.Runtime) =>
                new ResolvedConsultant.Definition(Frozen(record, today.Vendor)),
            ResolvedConsultant.Definition today => new ResolvedConsultant.Unavailable(MovedRuntime(record, today.Vendor)),
            _ => new ResolvedConsultant.Unavailable(NoLongerConfigured(record)),
        };

    /// <summary>
    /// What the record's consultant means TODAY. A record that names its consultant (a member of a call that asked several) resumes only on the consultant of that
    /// NAME and that vendor (<see cref="NamedToday"/>); one that names none — asked alone, or from an older build — on what its vendor id means (<see cref="VendorToday"/>).
    /// </summary>
    private static ResolvedConsultant Today(
        ConsultationRecord record,
        IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants,
        IReadOnlyList<ProviderSettings> rows) =>
        record.Consultant.Length > 0 ? NamedToday(record, consultants, rows) : VendorToday(record, consultants, rows);

    /// <summary>
    /// A named member's conversation goes on only where it started: the entry of ITS OWN caller's list — never another caller's, whose endpoint or executable nobody
    /// chose for this conversation — whose NAME and vendor id are the record's, a definition or a legacy reference. Two rows can share one vendor id, so a vendor id alone is not who was asked: when the entry the
    /// conversation began on is gone, no other row of the same vendor takes its place — that would send the conversation and its continuation handle to
    /// an endpoint nobody chose for it — and the follow-up is refused, naming the consultant.
    /// </summary>
    private static ResolvedConsultant NamedToday(
        ConsultationRecord record,
        IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants,
        IReadOnlyList<ProviderSettings> rows)
    {
        var own = consultants.TryGetValue(record.CallerKind, out var mine) ? mine : [];
        var asked = (ConsultantChoice choice) => SameId(choice.Vendor, record.Vendor) && SameId(ConsultantRouting.NameOf(choice), record.Consultant);

        return own.FirstOrDefault(asked) switch
        {
            null => new ResolvedConsultant.Unavailable(NoLongerConfigured(record)),
            { IsDefinition: true } defined => new ResolvedConsultant.Definition(AsProvider(Canonical(defined))),
            _ => Legacy(new ConsultantChoice(record.Vendor, record.Model), record.CallerKind, rows),
        };
    }

    /// <summary>What the record's vendor id means TODAY, for a record that names no consultant: a definition, its OWN caller kind asked first, then the legacy path.</summary>
    /// <remarks>
    /// <para>The record's caller kind is asked before the others, and that is not tidiness: two caller
    /// kinds may define the same vendor id differently — one id is one vault entry, but not one set of
    /// settings — and <c>Values.FirstOrDefault</c> alone would let dictionary order decide which, so a
    /// resume could be refused for a runtime mismatch against a definition belonging to somebody else's
    /// caller. Its own is authoritative; any other is a last resort, because one id is still one vendor.
    /// (gemini, B3's code round.)</para>
    /// <para>The definition is canonicalised on the way through: a stored <c>"Codex"</c> would otherwise
    /// reach the comparison below in the person's spelling while the record holds the allowlist's, and a
    /// resume would be refused as a moved runtime that never moved.</para>
    /// <para>The allowlist is not re-applied to the definition here, because what will RUN is the
    /// record's frozen runtime — which <see cref="Resumed"/> allowlists before anything reaches this
    /// method — and a definition whose runtime differs is refused by the comparison above, naming both.</para>
    /// </remarks>
    private static ResolvedConsultant VendorToday(
        ConsultationRecord record,
        IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants,
        IReadOnlyList<ProviderSettings> rows) =>
        DefinedFor(record, consultants) is { } defined
            ? new ResolvedConsultant.Definition(AsProvider(Canonical(defined)))
            : Legacy(new ConsultantChoice(record.Vendor, record.Model), record.CallerKind, rows);

    /// <summary>
    /// The current definition of the vendor a record that names no consultant was opened on: in the record's OWN caller's list — every consultant of it —
    /// by vendor id, then in any other caller's list, because one vendor id is one vault entry. A legacy record (asked alone, or by an older build) has no
    /// name to tell two rows of one vendor apart, so the vendor id is all it can be matched on; a record that names its consultant never comes here
    /// (<see cref="NamedToday"/>).
    /// </summary>
    private static ConsultantChoice? DefinedFor(ConsultationRecord record, IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> consultants)
    {
        var own = consultants.TryGetValue(record.CallerKind, out var mine) ? mine : [];
        var sameVendor = (ConsultantChoice choice) => choice.IsDefinition && SameId(choice.Vendor, record.Vendor);

        return own.FirstOrDefault(sameVendor) ?? consultants.Values.SelectMany(list => list).FirstOrDefault(sameVendor);
    }

    /// <summary>The allowlist's own spelling of a runtime, or null when a consultant may not run on it.</summary>
    private static string? Consulting(string runtime) =>
        ConsultantResolution.Consulting.FirstOrDefault(one => SameId(one, runtime));

    private static ConsultantChoice Canonical(ConsultantChoice choice) =>
        Consulting(choice.Runtime) is { } runtime ? choice with { Runtime = runtime } : choice;

    /// <summary>
    /// A definition is itself — once its runtime is one a consultant may run on. The check comes
    /// BEFORE any row exists.
    /// </summary>
    /// <remarks>
    /// <para>Matched WITHOUT case, and the allowlist's own spelling is what the row then carries.
    /// Both halves have to recognise a runtime the same way or they disagree about the same file: the
    /// panel reads a stored runtime through a list of lower-case names, so a capital in
    /// <c>"Codex"</c> made it resolve a consultant that this server then refused. Canonicalising here
    /// also hands <c>RuntimeResolution.NameOf</c> and every adapter one spelling, whatever a person
    /// typed. (gemini and the local reviewer, independently, on B3's plan round.)</para>
    /// <para>A runtime this build has never heard of is still refused, and that residual difference is
    /// deliberate: the panel reads an unknown NAME as an older entry and resolves it by id, which is
    /// how an extension meets a runtime a NEWER one wrote, while this half fails closed — it is the
    /// half that would launch it.</para>
    /// </remarks>
    private static ResolvedConsultant Defined(ConsultantChoice choice, string callerKind) =>
        Consulting(choice.Runtime) is not { } runtime ? new ResolvedConsultant.Unavailable(ForeignRuntime(choice, callerKind))
        : OptionsOf(choice) is not { } options ? new ResolvedConsultant.Unavailable(RowUnreadable(choice, callerKind))
        : new ResolvedConsultant.Definition(WithOptions(AsProvider(choice with { Runtime = runtime }), options));

    /// <summary>
    /// The entry's catalog row, read by the reviewer row's own parser (research/PLAN_one_model_catalog.md, C2): a row with no
    /// options when the entry carries none; null when it carries one that does not read — refused by name, never a quiet
    /// fall back to the five fields.
    /// </summary>
    internal static ProviderSettings? OptionsOf(ConsultantChoice choice)
    {
        if (choice.Row.Length == 0)
        {
            return new ProviderSettings(choice.Vendor);
        }

        try
        {
            return PanelSettings.ParseVendors($"[{choice.Row}]") is [var one] ? one : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The row's OPTIONS — key name, dialect, price, api settings, system prompt, timeout, CLI effort — over a launch whose
    /// identity is already decided: the row never changes who the consultant is, what runs it, or where.
    /// </summary>
    internal static ProviderSettings WithOptions(ProviderSettings who, ProviderSettings options) => who with
    {
        Dialect = options.Dialect,
        VaultKey = options.VaultKey,
        Price = options.Price,
        Api = options.Api,
        SystemPrompt = options.SystemPrompt,
        TimeoutMinutes = options.TimeoutMinutes,
        CliEffort = options.CliEffort,
        // The row's fast mode too (research/PLAN_fast_mode.md): a consultant runs on the tier its row says.
        Fast = options.Fast,
    };

    private static ResolvedConsultant Legacy(ConsultantChoice choice, string callerKind, IReadOnlyList<ProviderSettings> rows)
    {
        if (rows.FirstOrDefault(row => SameId(row.Provider, choice.Vendor)) is { } row)
        {
            return new ResolvedConsultant.Definition(FromRow(choice, row));
        }

        return ConsultantResolution.Consulting.FirstOrDefault(runtime => SameId(runtime, choice.Vendor)) is { } runtime
            ? new ResolvedConsultant.Definition(FromRuntime(choice, runtime))
            : new ResolvedConsultant.Unavailable(NothingNamed(choice, callerKind));
    }

    /// <summary>A definition as the row the launch reads — the entry's own fields and nothing borrowed.</summary>
    internal static ProviderSettings AsProvider(ConsultantChoice choice) => new(choice.Vendor)
    {
        Runtime = choice.Runtime,
        Model = choice.Model,
        BaseUrl = choice.BaseUrl,
        ExecutablePath = choice.ExecutablePath,
        Enabled = true,
    };

    /// <summary>Rule (a): the row's runtime, endpoint and CLI path — its model only where the entry names none — under the entry's own id, enabled or not.</summary>
    internal static ProviderSettings FromRow(ConsultantChoice choice, ProviderSettings row) => WithOptions(new(choice.Vendor)
    {
        Runtime = row.Runtime,
        Model = choice.Model.Length > 0 ? choice.Model : row.Model,
        BaseUrl = row.BaseUrl,
        ExecutablePath = row.ExecutablePath,
        Enabled = true,
    }, row);

    /// <summary>Rule (b): the runtime the id names, under that runtime's own name, borrowing nothing.</summary>
    internal static ProviderSettings FromRuntime(ConsultantChoice choice, string runtime) => new(runtime)
    {
        Runtime = runtime,
        Model = choice.Model,
        Enabled = true,
    };

    /// <summary>The record's three frozen facts over today's endpoint and CLI path.</summary>
    private static ProviderSettings Frozen(ConsultationRecord record, ProviderSettings today) => new(record.Vendor)
    {
        Runtime = record.Runtime,
        Model = record.Model,
        BaseUrl = today.BaseUrl,
        ExecutablePath = today.ExecutablePath,
        Enabled = true,
    };

    internal static bool SameId(string one, string other) =>
        string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static string Allowlist => string.Join(", ", ConsultantResolution.Consulting);

    // ---------- the sentences ----------

    /// <summary>An entry whose catalog row does not read: who, and what to do. Nothing was built for it.</summary>
    private static string RowUnreadable(ConsultantChoice choice, string callerKind) =>
        $"the cons for a '{callerKind}' caller is '{choice.Vendor}', whose model settings could not be read — "
        + $"nothing was built or launched; open its model on the Models tab and save it again, or choose another model for cons in {Section}";

    /// <summary>A definition on a runtime outside the allowlist: who, what, on which runtime, and what may run instead. Nothing was built for it.</summary>
    private static string ForeignRuntime(ConsultantChoice choice, string callerKind) =>
        $"the cons for a '{callerKind}' caller is the vendor '{choice.Vendor}' on the runtime '{choice.Runtime}', "
        + $"which cons may not run on — cons runs on: {Allowlist}. Nothing was built or launched; "
        + $"pick one of those for this caller in {Section}";

    /// <summary>Rule (c): what the entry is, why nothing can run it, and the two ways to fix that.</summary>
    private static string NothingNamed(ConsultantChoice choice, string callerKind) =>
        $"the cons for a '{callerKind}' caller is '{choice.Vendor}', which names no reviewer and is not a runtime "
        + $"this build can consult with ({Allowlist}) — choose another model for cons for this caller in {Section}, "
        + "or add a reviewer under that name";

    /// <summary>A resumed consultation whose vendor nothing describes any more. The cure is a new one.</summary>
    /// <remarks>
    /// Names the caller kind and the runtime as well as the vendor, because the person reading it is
    /// looking at a consultation from hours or days ago and the useful question is WHICH setting went:
    /// the row for that kind in the Consultant section, or the reviewer it used to borrow from.
    /// (gemini, B3's code round.)
    /// </remarks>
    private static string NoLongerConfigured(ConsultationRecord record) =>
        record.Consultant.Length > 0 ? NoLongerConfiguredConsultant(record) : NoLongerConfiguredVendor(record);

    /// <summary>A resumed member whose consultant — that name on that vendor — is no longer in its caller's list: named, and never replaced by another row.</summary>
    private static string NoLongerConfiguredConsultant(ConsultationRecord record) =>
        $"consultation {record.Id}, opened for a '{record.CallerKind}' caller, asked the consultant '{record.Consultant}' (vendor '{record.Vendor}', runtime '{record.Runtime}'), "
        + $"which is no longer configured for that caller — a consultation stays on the consultant it started with and is never moved to another row of the same vendor, "
        + $"so this one cannot go on. Restore '{record.Consultant}' in {Section} or start a new consultation";

    private static string NoLongerConfiguredVendor(ConsultationRecord record) =>
        $"consultation {record.Id}, opened for a '{record.CallerKind}' caller on the vendor '{record.Vendor}' "
        + $"running on '{record.Runtime}', names nothing this build can describe any more — check that caller's row "
        + $"in {Section}. A consultation stays on the vendor it started with, so this one cannot go on; start a new consultation";

    /// <summary>
    /// A resumed consultation whose own FROZEN runtime is one no consultant may run on.
    /// </summary>
    /// <remarks>
    /// The allowlist is asked of the record before anything today is read. Every other guard here is
    /// about what the settings say NOW, and a record is not settings: it carries a runtime written when
    /// it was opened, and a build that has since stopped consulting on that runtime — or a record that
    /// arrived any other way — must not reach a launch because today's description happens to agree with
    /// it. A working tree is never routed at a Team server by a consultation, resumed or new.
    /// (gemini, B3's code round.)
    /// </remarks>
    private static string FrozenOnAForeignRuntime(ConsultationRecord record) =>
        $"consultation {record.Id} was opened on the vendor '{record.Vendor}' running on '{record.Runtime}', "
        + $"which is not a runtime cons may run on ({Allowlist}) — it cannot be resumed; "
        + $"choose a model for cons for this caller in {Section} and start a new consultation";

    /// <summary>A resumed consultation whose vendor id now runs on another CLI — refused rather than launched on the wrong binary.</summary>
    private static string MovedRuntime(ConsultationRecord record, ProviderSettings today) =>
        $"consultation {record.Id} was opened on the vendor '{record.Vendor}' running on '{record.Runtime}', "
        + $"which is now configured to run on '{RuntimeResolution.NameOf(today.Identity())}' — a consultation stays on the "
        + "runtime it started with, so this one cannot go on; start a new consultation";
}
