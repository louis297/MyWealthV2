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
    public void AtScaleOne_TheNineStatesAndThenTheIdentityChecksAsFarAsTheCustomersGo_AreEachOnADifferentCustomer()
    {
        var people = RichSeedPeople.Plan(Full);
        var custodial = RichSeedDueDiligence.CustodialCustomers(Full, people);

        var states = RichSeedDueDiligence.OtherStates(Full, people);

        // Due-diligence-identity-checks §9.1: the identity checks come after the nine states before them, as far as the
        // scale has such Customers.
        states.Count.ShouldBeGreaterThanOrEqualTo(9);
        states.Select(state => state.State).ShouldBe(RichSeedDueDiligence.OtherStateOrder.Take(states.Count));
        states.Select(state => state.Customer.Email).Distinct().Count().ShouldBe(states.Count);
        states.ShouldAllBe(state => !state.Customer.Disabled && !custodial.Contains(state.Customer));
    }

    [Test]
    public void TheLastStates_AreARecordAtTheEnhancedLevel_ThatIsNotReady_ThenTheHitsOfTheScreening_ThenTheIdentityChecks()
    {
        // Due-diligence-enhanced §9.1, due-diligence-screening §9.1, due-diligence-identity-checks §9.1: what only a
        // large scale reaches comes last, the identity checks after the nine states before them.
        RichSeedDueDiligence.OtherStateOrder.Count.ShouldBe(12);
        RichSeedDueDiligence.OtherStateOrder.TakeLast(7).ShouldBe([
            "EnhancedNotReady", "HitOpen", "HitProposed", "HitNotAMatch", "CheckAnswered", "CheckNotMatched", "CheckBiometric"
        ]);
    }

    [Test]
    public void TheCustomerOfAnOpenLinkByFirstPayment_HasACustodialAccount_AndNoChangeThatWaits()
    {
        foreach (var settings in new[] { Full, new RichSeedSettings(RichSeedSettings.DefaultSeed, 0.125m) })
        {
            var people = RichSeedPeople.Plan(settings);

            var customer = RichSeedDueDiligence.FirstPaymentCustomer(settings, people);

            // Its record takes a verification on a top-up run, so it is no change that waits for a decision.
            RichSeedDueDiligence.CustodialCustomers(settings, people).ShouldContain(customer);
            RichSeedDueDiligence.ChangeCustomers(settings, people).Submitted.ShouldNotBe(customer);
            RichSeedDueDiligence.ReviewCustomers(settings, people).Where(entry => entry.State == "Answered")
                .ShouldAllBe(entry => entry.Customer != customer);
        }
    }

    [Test]
    public void TheDatesOfBirth_OfTheCustomersTheSimulatorSeedHolds_AreTheOnesTheSimulatorSeedNames()
    {
        // Due-diligence-identity-checks §9.1: SimulatorRichSeed names these Customers with these dates of birth, at the
        // default seed; the second has another date of birth there.
        var people = RichSeedPeople.Plan(Full);
        string Born(int number) =>
            RichSeedDueDiligence.DateOfBirthOf(Full, people.Customers.Single(customer => customer.Email == $"rich-customer-{number:00}@localhost"))
                .ToString("yyyy-MM-dd");

        people.Customers.Take(5).Select(customer => customer.Name).ShouldContain("Tāne Ngāwhika");
        (Born(2), Born(3), Born(5)).ShouldBe(("1968-02-10", "1953-02-05", "1994-11-18"));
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

    [Test]
    public void TheReviewStates_AreOnApprovedCustomersWithACustodialAccount_EachADifferentOne_AndNoneOfTheOthers()
    {
        // Due-diligence-review §9.1: a reason by hand, a changed tax residency, a reason a waiting submission answers and
        // a no-update decision, each on its own Customer, apart from the changes, the restrictions and the match.
        var people = RichSeedPeople.Plan(Full);
        var custodial = RichSeedDueDiligence.CustodialCustomers(Full, people);
        var (inPreparation, submitted) = RichSeedDueDiligence.ChangeCustomers(Full, people);
        var (restricted, lifted) = RichSeedDueDiligence.RestrictedCustomers(Full, people);
        var exposed = RichSeedDueDiligence.PoliticallyExposedCustomer(Full, people);

        var states = RichSeedDueDiligence.ReviewCustomers(Full, people);

        states.Select(state => state.State).ShouldBe(["ByHand", "TaxResidency", "Answered", "NoUpdate"]);
        states.Select(state => state.Customer.Email).Distinct().Count().ShouldBe(4);
        states.ShouldAllBe(state => custodial.Contains(state.Customer));
        states.Select(state => state.Customer).ShouldNotContain(customer =>
            customer == inPreparation || customer == submitted || customer == restricted || customer == lifted || customer == exposed);
        states.Single(state => state.State == "TaxResidency").Customer.TaxProfile?.Residency
            .ShouldNotBe(Domain.Enums.TaxResidency.Overseas);
    }

    [Test]
    public void AtASmallScale_TheReviewStates_AreAsFarAsTheScaleHasCustomers()
    {
        var small = new RichSeedSettings(RichSeedSettings.DefaultSeed, 0.125m);
        var people = RichSeedPeople.Plan(small);

        var states = RichSeedDueDiligence.ReviewCustomers(small, people);

        states.Select(state => state.State).ShouldBe(RichSeedDueDiligence.ReviewStateOrder.Take(states.Count));
        states.Select(state => state.Customer.Email).Distinct().Count().ShouldBe(states.Count);
    }

    [Test]
    public void TheAlertsByHand_AreOnApprovedCustomersOfTheirOwn_NotTheRestrictedOneAndNotOneTheReviewMakesDue()
    {
        // Account-monitoring §9.1: an alert left open, one closed as explained and one closed as not explained, each on
        // its own Custodial Customer, those with no other part of the seed first.
        foreach (var settings in new[] { Full, new RichSeedSettings(RichSeedSettings.DefaultSeed, 0.125m) })
        {
            var people = RichSeedPeople.Plan(settings);
            var custodial = RichSeedDueDiligence.CustodialCustomers(settings, people);
            var (restricted, _) = RichSeedDueDiligence.RestrictedCustomers(settings, people);
            var review = RichSeedDueDiligence.ReviewCustomers(settings, people).Select(entry => entry.Customer).ToList();

            var states = RichSeedDueDiligence.MonitoringCustomers(settings, people);

            states.Select(state => state.State).ShouldBe(["Unexplained", "Open", "Explained"]);
            states.Select(state => state.Customer.Email).Distinct().Count().ShouldBe(3);
            states.ShouldAllBe(state => custodial.Contains(state.Customer));
            states.Select(state => state.Customer).ShouldNotContain(customer => customer == restricted || review.Contains(customer));
        }
    }
}
