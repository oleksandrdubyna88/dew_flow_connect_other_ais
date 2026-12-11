using System.Reflection;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The shape of the parsed consultant setting (the code gate of 2026-12-10 on E1.S1 to E1.S6 of <c>todo/PLAN_cons_asks_several_consultants.md</c>): a caller's
/// consultants are a LIST in the map, so a reader of the map cannot take a caller's head for all of it, and no business method takes a null where an empty
/// key is meant. The wire (<c>ConsultantDto</c>, the JSON of <c>COAI_CONSULTANTS</c>) is not in question here: it did not change.
/// </summary>
public sealed class TheConsultantSettingsModelTests
{
    [Fact]
    public void AConsultantChoiceIsOneConsultant_ItCarriesNoListOfItsOwn()
    {
        typeof(ConsultantChoice).GetProperty("Also").Should().BeNull("the head-plus-tail overload is gone: a list belongs to the caller, not to one consultant");
    }

    [Fact]
    public void TheMapOfConsultants_HoldsAListPerCaller_InTheSettingsAndInTheParsedSetting()
    {
        var expected = typeof(IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>>);

        typeof(PanelSettings).GetProperty(nameof(PanelSettings.Consultants))!.PropertyType.Should().Be(expected);
        typeof(ConsultantsSetting).GetProperty(nameof(ConsultantsSetting.Consultants))!.PropertyType.Should().Be(expected);
        ConsultantRouting.Shipped.Should().ContainKeys(CallerIdentity.Claude, CallerIdentity.Codex, CallerIdentity.Gemini, CallerIdentity.Other)
            .And.OnlyContain(one => one.Value.Count == 1, "the shipped consultant of each caller is a list of one");
    }

    [Fact]
    public void ACallerWithAnEmptyListOrAListWhoseFirstNamesNoVendor_GetsTheShippedConsultant()
    {
        var map = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [],
            [CallerIdentity.Codex] = [new ConsultantChoice(string.Empty), new ConsultantChoice("second")],
            [CallerIdentity.Gemini] = [new ConsultantChoice("mine"), new ConsultantChoice("yours")],
        };

        ConsultantRouting.AllFor(map, CallerIdentity.Claude).Should().Equal(ConsultantRouting.Shipped[CallerIdentity.Claude]);
        ConsultantRouting.AllFor(map, CallerIdentity.Codex).Should().Equal(ConsultantRouting.Shipped[CallerIdentity.Codex]);
        ConsultantRouting.AllFor(map, CallerIdentity.Gemini).Select(one => one.Vendor).Should().Equal("mine", "yours");
    }

    [Theory]
    [InlineData(nameof(ConsultHealthStore.Answered))]
    [InlineData(nameof(ConsultHealthStore.Failed))]
    public void TheHealthWritesTakeANonNullKey_AnEmptyOneMeaningTheCallerKind(string method)
    {
        var key = typeof(ConsultHealthStore).GetMethod(method)!.GetParameters().Single(parameter => parameter.Name == "key");

        new NullabilityInfoContext().Create(key).ReadState.Should().Be(NullabilityState.NotNull, "no null in business logic: the empty key says 'the caller kind'");
        key.DefaultValue.Should().Be(string.Empty);
    }
}
