using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

/// <summary>Due-diligence-decision §9.1, due-diligence-enhanced §9.1: which Customers of the rich seed get which state of a
/// due diligence record.</summary>
public class RichSeedDueDiligencePlanTests
{
    private static readonly RichSeedSettings Full = new(RichSeedSettings.DefaultSeed, 1m);

    [Test]
    public void AtScaleOne_EveryStateOfACustomerWithoutACustodialAccount_IsOnADifferentCustomer()
    {
        var people = RichSeedPeople.Plan(Full);
        var custodial = RichSeedDueDiligence.CustodialCustomers(Full, people);

        var states = RichSeedDueDiligence.OtherStates(Full, people);

        states.Select(state => state.State).ShouldBe(RichSeedDueDiligence.OtherStateOrder);
        states.Select(state => state.Customer.Email).Distinct().Count().ShouldBe(states.Count);
        states.ShouldAllBe(state => !state.Customer.Disabled && !custodial.Contains(state.Customer));
    }

    [Test]
    public void TheLastState_IsARecordAtTheEnhancedLevel_ThatIsNotReady()
    {
        RichSeedDueDiligence.OtherStateOrder[^1].ShouldBe("EnhancedNotReady");
    }

    [Test]
    public void TheChanges_AndTheRestrictions_AreOnApprovedCustomersWithACustodialAccount_EachADifferentOne()
    {
        foreach (var settings in new[] { Full, new RichSeedSettings(RichSeedSettings.DefaultSeed, 0.125m) })
        {
            var people = RichSeedPeople.Plan(settings);
            var custodial = RichSeedDueDiligence.CustodialCustomers(settings, people);

            var (inPreparation, submitted) = RichSeedDueDiligence.ChangeCustomers(settings, people);
            var (restricted, lifted) = RichSeedDueDiligence.RestrictedCustomers(settings, people);

            custodial.ShouldContain(inPreparation);
            custodial.ShouldContain(submitted);
            custodial.ShouldContain(restricted);
            custodial.ShouldContain(lifted);
            inPreparation.ShouldNotBe(submitted);
            restricted.ShouldNotBe(lifted);
        }
    }
}
