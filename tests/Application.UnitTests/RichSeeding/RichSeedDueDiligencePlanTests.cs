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
    public void TheLastStates_AreARecordAtTheEnhancedLevel_ThatIsNotReady_ThenTheHitsOfTheScreening()
    {
        // Due-diligence-enhanced §9.1, due-diligence-screening §9.1: what only a large scale reaches comes last.
        RichSeedDueDiligence.OtherStateOrder.TakeLast(4).ShouldBe(["EnhancedNotReady", "HitOpen", "HitProposed", "HitNotAMatch"]);
    }

    [Test]
    public void TheCustomerOfAMatchAsAPoliticallyExposedPerson_HasACustodialAccount_AndIsNeitherAChangeNorTheRestriction()
    {
        // Due-diligence-screening §9.1: its own change and the match on a sanctions list are on other Customers at every
        // scale; at the full scale it is also not the Customer restricted and lifted, whom a small scale may share.
        foreach (var settings in new[] { Full, new RichSeedSettings(RichSeedSettings.DefaultSeed, 0.125m) })
        {
            var people = RichSeedPeople.Plan(settings);
            var exposed = RichSeedDueDiligence.PoliticallyExposedCustomer(settings, people);
            var (inPreparation, submitted) = RichSeedDueDiligence.ChangeCustomers(settings, people);
            var (restricted, lifted) = RichSeedDueDiligence.RestrictedCustomers(settings, people);

            RichSeedDueDiligence.CustodialCustomers(settings, people).ShouldContain(exposed);
            new[] { inPreparation, submitted, restricted }.ShouldNotContain(exposed);
            if (settings == Full)
            {
                lifted.ShouldNotBe(exposed);
            }
        }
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
