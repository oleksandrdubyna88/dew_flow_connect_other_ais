using System.Text.RegularExpressions;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S1 of <c>todo/PLAN_cons_asks_several_consultants.md</c>: a caller's entry in <c>COAI_CONSULTANTS</c> is the FIRST
/// consultant exactly as before and may carry <c>also</c> — further entries of the same shape — and the reader returns
/// the validated list, with one sentence per thing it set aside.
/// </summary>
/// <remarks>
/// The old single-object file is read unchanged (D1); an <c>also</c> that is not a list of objects does not parse, so
/// <c>cons</c> is refused as it is for any unreadable setting (D2); a name that resolves to nothing is NOT a parse fault
/// (the resolver refuses it by name when it is asked). Two readers older than this one skip the unknown member, which
/// <c>research/module_server.md</c> records as measured.
/// </remarks>
public sealed class AConsultantEntryCanNameMoreConsultantsTests
{
    private static IReadOnlyList<string> Names(ConsultantsSetting parsed, string kind = CallerIdentity.Claude) =>
        [.. ConsultantRouting.AllFor(parsed.Map, kind).Select(ConsultantRouting.NameOf)];

    [Fact]
    public void AnOldSingleObjectIsOneConsultant_AndNothingIsSaidAboutIt()
    {
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":"my-gpt","model":"gpt-5.6"}}""");

        ConsultantRouting.AllFor(parsed.Map, CallerIdentity.Claude).Should().Equal(new ConsultantChoice("my-gpt", "gpt-5.6"));
        parsed.Complaints.Should().BeEmpty();
        parsed.Unreadable.Should().BeFalse();
    }

    [Fact]
    public void AnEntryWithAlso_IsTheFirstConsultantThenTheAlsoEntriesInTheirOrder()
    {
        var parsed = ConsultantRouting.Parse(
            """{"claude":{"vendor":"codex-2","runtime":"codex","also":[{"vendor":"antigravity-2","runtime":"antigravity","model":"gemini"},{"vendor":"vibe-1"}]}}""");

        var asked = ConsultantRouting.AllFor(parsed.Map, CallerIdentity.Claude);

        asked.Select(one => one.Vendor).Should().Equal("codex-2", "antigravity-2", "vibe-1");
        asked[1].Should().Be(new ConsultantChoice("antigravity-2", "gemini", "antigravity"));
        asked.Should().OnlyContain(one => one.Also.Count == 0, "the list is flat: no entry of it carries the list again");
        parsed.Complaints.Should().BeEmpty();
        parsed.Unreadable.Should().BeFalse();
    }

    [Fact]
    public void AnAlsoMemberIsNotAMemberOfTheOtherCallersEntries()
    {
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":"codex-2","also":[{"vendor":"antigravity-2"}]}}""");

        Names(parsed, CallerIdentity.Codex).Should().Equal(new[] { "claude" }, "another caller's entry is its shipped one");
        Names(parsed, CallerIdentity.Claude).Should().Equal("codex-2", "antigravity-2");
    }

    [Fact]
    public void ANameListedTwiceIsAskedOnce_WithoutCase_AndSaidSo()
    {
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":"codex-2","also":[{"vendor":"Codex-2"},{"vendor":"antigravity-2"},{"vendor":"ANTIGRAVITY-2"}]}}""");

        Names(parsed).Should().Equal("codex-2", "antigravity-2");
        parsed.Complaints.Should().HaveCount(2).And.OnlyContain(sentence => sentence.Contains("COAI_CONSULTANTS") && sentence.Contains("claude"));
        parsed.Complaints.Should().Contain(sentence => sentence.Contains("Codex-2") && sentence.Contains("more than once"));
        parsed.Unreadable.Should().BeFalse("a duplicate is set aside, never a reason to refuse cons");
    }

    [Fact]
    public void TwoRowsOnOneVendorIdAreTwoConsultants_BecauseTheNameIsTheRowsId()
    {
        // Two catalog rows can share a vendor id (one vault key); the row's id is what tells them apart (D1).
        var parsed = ConsultantRouting.Parse(
            """{"claude":{"vendor":"codex","row":{"id":"codex-2"},"also":[{"vendor":"codex","row":{"id":"codex-3"}},{"vendor":"codex","row":{"id":"CODEX-2"}}]}}""");

        Names(parsed).Should().Equal("codex-2", "codex-3");
        parsed.Complaints.Should().ContainSingle().Which.Should().Contain("CODEX-2");
    }

    [Fact]
    public void MoreThanTheMaximumIsNotAsked_AndTheLimitIsOneConstant()
    {
        ConsultantRouting.MaxConsultants.Should().Be(3, "the owner's answer to question 1 of the plan");

        var parsed = ConsultantRouting.Parse(
            """{"claude":{"vendor":"a","also":[{"vendor":"b"},{"vendor":"c"},{"vendor":"d"},{"vendor":"e"}]}}""");

        Names(parsed).Should().Equal("a", "b", "c");
        parsed.Complaints.Should().ContainSingle().Which.Should().Contain("3").And.Contain("claude");
        parsed.Unreadable.Should().BeFalse();
    }

    [Fact]
    public void AnAlsoInsideAnAlsoEntryIsIgnored_AndSaidSo()
    {
        var parsed = ConsultantRouting.Parse(
            """{"claude":{"vendor":"a","also":[{"vendor":"b","also":[{"vendor":"c"}]}]}}""");

        Names(parsed).Should().Equal("a", "b");
        parsed.Complaints.Should().ContainSingle().Which.Should().Contain("'b'").And.Contain("also");
        parsed.Unreadable.Should().BeFalse();
    }

    [Theory]
    [InlineData("""{"claude":{"vendor":"a","also":3}}""", "a number")]
    [InlineData("""{"claude":{"vendor":"a","also":"b"}}""", "a string")]
    [InlineData("""{"claude":{"vendor":"a","also":{"vendor":"b"}}}""", "an object instead of a list")]
    [InlineData("""{"claude":{"vendor":"a","also":[3]}}""", "a list of numbers")]
    [InlineData("""{"claude":{"vendor":"a","also":["b"]}}""", "a list of strings")]
    [InlineData("""{"claude":{"vendor":"a","also":[null]}}""", "a null entry")]
    [InlineData("""{"claude":{"vendor":"a","also":[[{"vendor":"b"}]]}}""", "a nested list")]
    public void AnAlsoThatIsNotAListOfObjects_DoesNotParse_SoConsIsRefused(string json, string what)
    {
        var parsed = ConsultantRouting.Parse(json);

        parsed.Unreadable.Should().BeTrue(what);
        parsed.Complaints.Should().ContainSingle().Which.Should().Contain("COAI_CONSULTANTS");
        parsed.Map.Should().BeEquivalentTo(ConsultantRouting.Shipped, "an unreadable setting is the shipped map and a refusal, never half a map");
    }

    [Fact]
    public void AnAlsoEntryWithNoVendor_IsSetAside_AndSaidSo()
    {
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":"a","also":[{"vendor":"  "},{"model":"x"},{"vendor":"b"}]}}""");

        Names(parsed).Should().Equal("a", "b");
        parsed.Complaints.Should().HaveCount(2).And.OnlyContain(sentence => sentence.Contains("no vendor"));
        parsed.Unreadable.Should().BeFalse();
    }

    [Fact]
    public void AnEmptyAlsoIsTheFileOfToday()
    {
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":"a","also":[]}}""");

        ConsultantRouting.AllFor(parsed.Map, CallerIdentity.Claude).Should().Equal(new ConsultantChoice("a"));
        parsed.Complaints.Should().BeEmpty();
    }

    [Fact]
    public void AnAlsoWithNoFirstConsultant_IsNotReadAsOne()
    {
        // The first consultant is the entry itself; with none, the shipped one stays and the list has no head to hang on.
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":" ","also":[{"vendor":"b"}]}}""");

        Names(parsed).Should().Equal("codex");
        parsed.Complaints.Should().ContainSingle().Which.Should().Contain("no first consultant");
    }

    [Fact]
    public void ACallerKindWithNoEntry_HasItsShippedConsultant_AndAnUnknownKindOthers()
    {
        var parsed = ConsultantRouting.Parse("""{"claude":{"vendor":"a","also":[{"vendor":"b"}]}}""");

        Names(parsed, CallerIdentity.Gemini).Should().Equal("codex");
        Names(parsed, "a-kind-nobody-knows").Should().Equal(new[] { "codex" }, "an unknown kind gets the shipped `other`");
        ConsultantRouting.AllFor(ConsultantRouting.Shipped, CallerIdentity.Codex).Should().Equal(new ConsultantChoice("claude"));
    }

    [Fact]
    public void TheDeclaredListIsOneConsultant_SoOneConsultantIsAlwaysAsked()
    {
        foreach (var kind in new[] { CallerIdentity.Claude, CallerIdentity.Codex, CallerIdentity.Gemini, CallerIdentity.Other })
        {
            ConsultantRouting.AllFor(ConsultantRouting.Shipped, kind).Should().HaveCount(1);
        }
    }

    [Fact]
    public void TheBinaryListsConsultantsMany()
    {
        FeaturesMode.Listed.Should().Contain("consultantsMany", "the extension writes `also` only to a binary that lists it");
        FeaturesMode.Answer().Should().Contain("consultantsMany");
    }

    // ---------- one road in: `For` is gone, and a call to it coming back fails naming file and line ----------

    /// <summary>A call to the single-consultant lookup that this plan removed, spelled however the code wraps it.</summary>
    private static readonly Regex ACallToTheRemovedFor = new(@"\bConsultantRouting\s*\.\s*For\s*\(", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    [Fact]
    public void NoProductionCodeCallsTheRemovedSingleConsultantLookup()
    {
        var calls = CallsOf(ACallToTheRemovedFor);

        calls.Should().BeEmpty("`ConsultantRouting.For` gave ONE consultant and was replaced by `AllFor` at each call site — a call back is a site that asks the first and forgets the rest; found: {0}", string.Join(", ", calls));
    }

    [Fact]
    public void TheScanForTheRemovedLookupFindsAKnownCall_SoAnEmptyResultCannotPass()
    {
        var sanctioned = CallsOf(new Regex(@"\bConsultantRouting\s*\.\s*AllFor\s*\(", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)));

        sanctioned.Should().HaveCountGreaterThanOrEqualTo(4, "the four sites the plan names ask AllFor now");
        ACallToTheRemovedFor.IsMatch(ProductionSources.Joined("var one = ConsultantRouting\n    .For(map, kind);")).Should().BeTrue("the pattern matches a call wrapped over two lines");
    }

    /// <summary>Each production place (file:line) whose code holds the pattern — comments and string contents are not code.</summary>
    private static List<string> CallsOf(Regex pattern)
    {
        var found = new List<string>();
        foreach (var file in ProductionSources.Files().Where(file => pattern.IsMatch(ProductionSources.CodeOf(file))))
        {
            var lines = File.ReadAllLines(Path.Combine(ProductionSources.RepositoryRoot(), file));
            var here = Enumerable.Range(0, lines.Length)
                .Where(number => lines[number].Contains("ConsultantRouting", StringComparison.Ordinal)
                    && pattern.IsMatch(ProductionSources.Joined(lines[number] + " " + (number + 1 < lines.Length ? lines[number + 1] : string.Empty))))
                .Select(number => $"{file}:{number + 1}")
                .ToList();

            // A call wrapped over more lines than the window still names its FILE: an empty answer here would pass.
            found.AddRange(here.Count > 0 ? here : [$"{file}:?"]);
        }

        return found;
    }
}
