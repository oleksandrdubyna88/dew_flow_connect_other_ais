using CoaiMcp.Core.Normalising;
using CoaiMcp.Normalizer;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A method rewritten so that nothing of this project is left in it.
/// </summary>
/// <remarks>
/// <para>The corpus is keyed on the SHAPE of a defect, so the rewriting has one hard requirement and
/// one soft one. Hard: nothing we named may survive, because the entries leave this machine. Soft:
/// what carries the failure physics must survive, or the corpus is a set of identical skeletons that
/// match everything and mean nothing.</para>
/// <para>The two pull against each other, and every judgement in <see cref="RuntimeVocabulary"/> is
/// where the line was drawn.</para>
/// </remarks>
public sealed class SkeletonTests
{
    private readonly IAstNormalizer _normalizer = new TreeSitterNormalizer();

    private const string Racy = """
        public int GetOrAdd(string invoiceKey, int amountDue)
        {
            // The check and the add are not one operation.
            if (!_invoiceTotals.ContainsKey(invoiceKey))
            {
                _invoiceTotals.Add(invoiceKey, amountDue);
                _auditLog.Write("added invoice " + invoiceKey, 42);
            }

            return _invoiceTotals[invoiceKey];
        }
        """;

    [Fact]
    public void NothingWeNamedSurvives()
    {
        var skeleton = _normalizer.Normalise(SourceLanguage.CSharp, Racy);

        foreach (var ours in (string[])["GetOrAdd", "invoiceKey", "amountDue", "_invoiceTotals", "_auditLog", "Write"])
        {
            skeleton.Should().NotContain(ours, $"'{ours}' is a name we chose, and it leaves this machine");
        }
    }

    [Fact]
    public void LiteralsAndCommentsAreGone()
    {
        var skeleton = _normalizer.Normalise(SourceLanguage.CSharp, Racy);

        skeleton.Should().NotContain("added invoice", "a string literal is where a domain leaks in prose");
        skeleton.Should().NotContain("42", "and a constant is where one leaks as a number");
        skeleton.Should().NotContain("The check and the add", "comments say the most of all");
        skeleton.Should().NotContain("//");
    }

    [Fact]
    public void ATypeScriptMethodIsRewrittenToo()
    {
        const string source = """
            async function loadInvoices(customerId: string): Promise<Invoice[]> {
              const rows = await fetch("/api/invoices/" + customerId).then(r => r.json());
              return rows.filter(row => row.total > 100);
            }
            """;

        var skeleton = _normalizer.Normalise(SourceLanguage.TypeScript, source);

        skeleton.Should().NotContain("loadInvoices").And.NotContain("customerId").And.NotContain("Invoice");
        skeleton.Should().NotContain("/api/invoices/").And.NotContain("100");
        skeleton.Should().Contain("await").And.Contain("fetch").And.Contain("then").And.Contain("filter");
    }

    /// <summary>
    /// The whitelist check passes on a real skeleton, and names the leak when one is planted.
    /// </summary>
    /// <remarks>
    /// The second half is what makes the first worth anything: a checker that never fires is
    /// indistinguishable from a checker that cannot.
    /// </remarks>
    [Fact]
    public void TheAlphabetCheck_PassesACleanSkeleton_AndNamesAPlantedLeak()
    {
        var keywords = _normalizer.KeywordsOf(SourceLanguage.CSharp);
        var skeleton = _normalizer.Normalise(SourceLanguage.CSharp, Racy);

        Skeleton.Leaks(skeleton, SourceLanguage.CSharp, keywords)
            .Should().BeEmpty("every word is a placeholder, a keyword, or the runtime's own");

        Skeleton.Leaks(skeleton + " InvoiceService", SourceLanguage.CSharp, keywords)
            .Should().ContainSingle().Which.Should().Be("InvoiceService");
    }
}
