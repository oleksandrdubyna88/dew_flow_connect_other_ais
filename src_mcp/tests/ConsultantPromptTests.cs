using CoaiMcp.Core.Consultation;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the consultant actually reads: the order is a rule, not a habit — the long untrusted thing
/// early and fenced, the caller's problem last.
/// </summary>
public sealed class ConsultantPromptTests
{
    private const string Instruction = "You are a CONSULTANT to another AI that is stuck.";

    private static ConsultantPromptInput Turn(
        int spent = 0,
        string tree = "diff --git a/A.cs b/A.cs\n+broken",
        bool unchanged = false,
        string carried = "",
        bool lost = false,
        IReadOnlyList<string>? files = null) =>
        new(Instruction, new TurnBudget(5, spent), "ab12cd34", "the parser returns 3 where 4 is expected", files ?? [],
            "feat/x", "0123abc", tree, unchanged, carried, lost);

    [Fact]
    public void TheCheckout_IsNamedByItsPath_NotByTheWorkingDirectory()
    {
        // An antigravity consultant runs from coai's read-only folder, not from the checkout
        // (research/PLAN_agy_cannot_write_its_roots.md): "in your working directory" would send it to the wrong place.
        var prompt = ConsultantPrompt.Compose(Turn() with { Checkout = "/home/x/repo" });

        prompt.Should().Contain("A READ-ONLY checkout at /home/x/repo").And.NotContain("in your working directory");
    }
}

/// <summary>Which consultant a caller gets, and what a broken setting does.</summary>
public sealed class ConsultantRoutingTests
{

    /// <summary>
    /// A malformed setting is never HALF a map — and it is not a licence to choose a vendor either.
    /// </summary>
    /// <remarks>
    /// The map stays whole so nothing downstream meets a missing kind. What changed is
    /// <c>Unreadable</c>: the shipped map used to be left silently in force, so a person who
    /// configured a consultant and mistyped the JSON had their working tree sent to a vendor they had
    /// not chosen, warned only by a line in a panel list they were not looking at. That is the exact
    /// failure `ConsultantRouting`'s own remark says it exists to avoid. (CodeRabbit, on the pull
    /// request.)
    /// </remarks>
    [Fact]
    public void AMalformedSetting_IsTheShippedMapPlusASentence_NeverHalfAMap()
    {
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":"my-gpt",}}""");

        parsed.Consultants.Should().BeEquivalentTo(ConsultantRouting.Shipped);
        parsed.Complaints.Should().ContainSingle().Which.Should().Contain("COAI_CONSULTANTS");
        parsed.Unreadable.Should().BeTrue("consulting refuses until somebody fixes it");
    }

    /// <summary>A definition arrives whole, every field trimmed — what the panel writes since story A2.</summary>
    [Fact]
    public void ADefinitionParses_TrimmedAndWhole()
    {
        var parsed = ConsultantRouting.Parse(
            """{"claude":{"vendor":" my-gpt ","runtime":" codex ","model":" gpt-5.6 ","baseUrl":" https://api.example.test/v1 ","executablePath":" C:/tools/codex.cmd "}}""");

        ConsultantRouting.AllFor(parsed.Consultants, CallerIdentity.Claude)[0]
            .Should().Be(new ConsultantChoice("my-gpt", "gpt-5.6", "codex", "https://api.example.test/v1", "C:/tools/codex.cmd"));
        ConsultantRouting.AllFor(parsed.Consultants, CallerIdentity.Claude)[0].IsDefinition.Should().BeTrue();
    }
}

/// <summary>
/// The one resolution rule, server half — every arm as a value, with no CLI launched. The panel's
/// <c>consultant.test.ts</c> states the same arms for <c>resolveConsultant</c>.
/// </summary>
public sealed class ConsultantResolverTests
{
    private static readonly IReadOnlyList<ProviderSettings> NoRows = [];

    /// <summary>
    /// The allowlist as the refusals print it, DERIVED rather than retyped — a list a test repeats
    /// stops noticing the fifth entry, and this one is printed to a person as the cure.
    /// (codex and gemini, independently, on B3's code round.)
    /// </summary>
    private static string Allowlist => string.Join(", ", ConsultantResolution.Consulting);

    private static ProviderSettings Row(ResolvedConsultant resolved) =>
        resolved.Should().BeOfType<ResolvedConsultant.Definition>().Subject.Vendor;

    private static string Why(ResolvedConsultant resolved) =>
        resolved.Should().BeOfType<ResolvedConsultant.Unavailable>().Subject.Why;

    /// <summary>
    /// A definition on a runtime outside the allowlist is refused naming the caller kind, the vendor,
    /// the runtime and the list.
    /// </summary>
    [Theory]
    [InlineData("remote")]
    [InlineData("gemini")]
    [InlineData("nothing-of-the-sort")]
    public void ADefinitionOnARuntimeOutsideTheAllowlist_IsRefusedNamingEverything(string runtime)
    {
        var why = Why(ConsultantResolver.Resolve(
            new ConsultantChoice("team-codex", Runtime: runtime, BaseUrl: "https://coai.example.test"), CallerIdentity.Gemini, NoRows));

        why.Should().Contain("'gemini' caller").And.Contain("'team-codex'").And.Contain($"'{runtime}'")
            .And.Contain(Allowlist).And.Contain("ConnectOtherAIs > Cons");
    }

    /// <summary>
    /// A record frozen on a runtime no consultant may run on is refused, whatever today's settings say.
    /// </summary>
    /// <remarks>
    /// The invariant is that a working tree is never routed at a Team server by a consultation — and
    /// every other guard in this file asks what the settings say NOW. A record is not settings: it
    /// carries the runtime written when it was opened, so a build that has stopped consulting on that
    /// runtime, or a record that arrived any other way, must not reach a launch merely because today's
    /// description agrees with it. Watched failing with the allowlist check removed from
    /// <c>Resumed</c>: the resume was ALLOWED, because the frozen runtime matched the definition's.
    /// (gemini, B3's code round.)
    /// </remarks>
    [Fact]
    public void ARecordFrozenOnARuntimeNoConsultantMayRunOn_IsRefusedHoweverTodayIsConfigured()
    {
        var consultants = new Dictionary<string, IReadOnlyList<ConsultantChoice>>(StringComparer.Ordinal)
        {
            [CallerIdentity.Claude] = [new("team-codex", Runtime: "remote", BaseUrl: "https://coai.example.test")],
        };

        var why = Why(ConsultantResolver.Resumed(
            Opened("team-codex", model: "", runtime: "remote"), consultants, NoRows));

        why.Should().Contain("'remote'").And.Contain(Allowlist).And.Contain("cannot be resumed");
    }

    /// <summary>
    /// Rule (a) is asked BEFORE rule (b), and an id that is both a row and a runtime name proves it.
    /// </summary>
    /// <remarks>
    /// <para><c>codex</c> is the case where the two rules collide: it names a reviewer row a person
    /// made AND a runtime this build ships. The row wins, because a legacy entry has always meant
    /// "whatever that row is set to" — including its endpoint and its CLI path, which the bare runtime
    /// has none of.</para>
    /// <para>Worth knowing what this pins and what it does not: delete that row and the same entry
    /// resolves by rule (b) to the plain runtime, so the consultant quietly loses the endpoint it was
    /// borrowing. That is the whole defect this plan is about, and the cure is not here — it is that
    /// the first edit in the Consultant section stores a definition and stops borrowing. (gemini, on
    /// B3's plan round, which asked for the precedence to be stated rather than inferred.)</para>
    /// </remarks>
    [Fact]
    public void ARowIsPreferredToARuntimeOfTheSameName_EvenWhenItIsSwitchedOff()
    {
        var rows = new ProviderSettings[]
        {
            new("codex") { Runtime = "codex", Model = "gpt-5.6-luna", BaseUrl = "https://a-custom-endpoint", Enabled = false },
        };

        var borrowed = Row(ConsultantResolver.Resolve(new ConsultantChoice("codex"), CallerIdentity.Claude, rows));
        var bare = Row(ConsultantResolver.Resolve(new ConsultantChoice("codex"), CallerIdentity.Claude, NoRows));

        borrowed.BaseUrl.Should().Be("https://a-custom-endpoint", "the row is asked first, switched off or not");
        borrowed.Model.Should().Be("gpt-5.6-luna");
        bare.BaseUrl.Should().BeEmpty("with no row, rule (b) gives the runtime the id names and nothing else");
        bare.Model.Should().BeEmpty();
    }

    // ---------- resumed ----------

    private static ConsultationRecord Opened(string vendor, string model, string runtime) => new(
        "0198aaaa-bbbb", "caller", CallerIdentity.Claude, "no-session", "D:/repo", "main", "abc",
        vendor, model, runtime, ConsultationMemories.VendorRemembers, 5, "2026-09-15T00:00:00Z");
}
