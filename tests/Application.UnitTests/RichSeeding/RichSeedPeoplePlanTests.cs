using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Interest;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-demo-seed R9–R13: who the rich seed creates.
public class RichSeedPeoplePlanTests
{
    private static readonly RichSeedSettings Full = new(RichSeedSettings.DefaultSeed, 1m);

    [Test]
    public void Advisers_AreTheThreeRichAdvisers_AndTheThirdIsDisabled()
    {
        var plan = RichSeedPeople.Plan(Full);

        plan.Advisers.Select(adviser => adviser.Email)
            .ShouldBe(["rich-adviser-1@localhost", "rich-adviser-2@localhost", "rich-adviser-3@localhost"]);
        plan.Advisers.Select(adviser => adviser.Disabled).ShouldBe([false, false, true]);
        plan.Advisers[0].Email.ShouldBe(RichSeed.MarkerEmail);
    }

    [Test]
    public void AtScaleOne_TwentyFourCustomersWithNumberedEmails()
    {
        var plan = RichSeedPeople.Plan(Full);

        plan.Customers.Count.ShouldBe(24);
        plan.Customers.Select(customer => customer.Email)
            .ShouldBe(Enumerable.Range(1, 24).Select(number => $"rich-customer-{number:00}@localhost"));
        plan.Customers.Select(customer => customer.Name).ShouldBeUnique();
    }

    [Test]
    public void AtScaleOne_TheDemoAdviserEndsWithMoreThanTwentyCustomers_AndTheSecondHasNone()
    {
        var plan = RichSeedPeople.Plan(Full);

        // With the seeded Demo Customer, the Demo Adviser has 21 and its list pages.
        plan.Customers.Count(customer => customer.AdviserEmail == DevelopmentIdentitySeeder.AdviserEmail).ShouldBe(20);
        plan.Customers.Count(customer => customer.AdviserEmail == "rich-adviser-1@localhost").ShouldBe(2);
        plan.Customers.Count(customer => customer.AdviserEmail == "rich-adviser-2@localhost").ShouldBe(0);
        plan.Customers.Count(customer => customer.AdviserEmail == "rich-adviser-3@localhost").ShouldBe(2);
    }

    // DisableAdviser refuses an Adviser with a Customer who is not disabled.
    [TestCase(1)]
    [TestCase(0.125)]
    public void TheDisabledCustomers_AreTheTwoOfTheDisabledAdviser(decimal scale)
    {
        var plan = RichSeedPeople.Plan(new RichSeedSettings(RichSeedSettings.DefaultSeed, scale));

        plan.Customers.Where(customer => customer.Disabled).Select(customer => customer.AdviserEmail)
            .ShouldBe(["rich-adviser-3@localhost", "rich-adviser-3@localhost"]);
        plan.Customers.Where(customer => customer.AdviserEmail == "rich-adviser-3@localhost")
            .ShouldAllBe(customer => customer.Disabled);
    }

    [TestCase(1)]
    [TestCase(0.125)]
    public void Names_IncludeTheLongDiacriticCjkAndHyphenatedOnes(decimal scale)
    {
        var names = RichSeedPeople.Plan(new RichSeedSettings(RichSeedSettings.DefaultSeed, scale))
            .Customers.Select(customer => customer.Name).ToList();

        names.ShouldContain(name => name.Length > 60);
        names.ShouldContain(name => name.Contains('ā'));
        names.ShouldContain(name => name.Contains('\''));
        names.ShouldContain(name => name.Any(character => character >= '一' && character <= '鿿'));
        names.ShouldContain(name => name.Contains('-'));
        names.ShouldAllBe(name => name.Length <= 200);
    }

    [Test]
    public void TwoThirdsHaveATaxProfile_CoveringEveryWithholdingKind()
    {
        var profiles = RichSeedPeople.Plan(Full).Customers
            .Select(customer => customer.TaxProfile)
            .ToList();

        profiles.Count(profile => profile is not null).ShouldBe(16);
        var given = profiles.OfType<PlannedTaxProfile>().ToList();
        foreach (var rate in WithholdingRates.Elective)
        {
            given.ShouldContain(profile => profile.Residency == TaxResidency.NewZealand
                && profile.IrdNumberHeld && profile.RwtRatePercent == rate);
        }

        given.ShouldContain(profile => profile.Residency == TaxResidency.NewZealand && profile.IrdNumberHeld && profile.RwtRatePercent == null);
        given.ShouldContain(profile => profile.Residency == TaxResidency.NewZealand && !profile.IrdNumberHeld);
        given.ShouldContain(profile => profile.Residency == TaxResidency.Overseas);
    }

    [Test]
    public void SameSettings_GiveTheSamePlan_AndAnotherSeedShufflesTheNames()
    {
        var first = RichSeedPeople.Plan(Full);

        RichSeedPeople.Plan(Full).Customers.ShouldBe(first.Customers);
        RichSeedPeople.Plan(new RichSeedSettings(7, 1m)).Customers.Select(customer => customer.Name)
            .ShouldNotBe(first.Customers.Select(customer => customer.Name));
    }
}
