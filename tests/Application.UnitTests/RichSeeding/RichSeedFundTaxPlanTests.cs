using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-seed-fund-tax R4 to R12: what the seed plans about the tax and the limits of the seeded fund.
public class RichSeedFundTaxPlanTests
{
    private static readonly RichSeedSettings Full = new(RichSeedSettings.DefaultSeed, 1m);
    private static readonly RichSeedSettings Small = new(RichSeedSettings.DefaultSeed, 0.125m);

    // R12: a run through each quarter end from the start day and before the last final day, then one through that day. One case for
    // each row of §1.2, in its order.
    [TestCase("2026-08-20", "2026-06-30", "2026-08-18")]
    [TestCase("2026-10-15", "2026-06-30", "2026-09-30", "2026-10-13")]
    [TestCase("2026-12-29", "2026-09-30", "2026-12-27")]
    [TestCase("2027-01-15", "2026-09-30", "2026-12-31", "2027-01-13")]
    [TestCase("2027-02-16", "2026-12-31", "2027-02-14")]
    [TestCase("2027-04-15", "2026-12-31", "2027-03-31", "2027-04-13")]
    [TestCase("2027-05-20", "2027-03-31", "2027-05-18")]
    [TestCase("2027-07-15", "2027-03-31", "2027-06-30", "2027-07-13")]
    // The start day is a quarter end: the first quarter has one day.
    [TestCase("2026-10-28", "2026-06-30", "2026-09-30", "2026-10-26")]
    // The last final day is a quarter end: one run goes through it, not two.
    [TestCase("2027-01-02", "2026-09-30", "2026-12-31")]
    // 120 days before is Saturday 2028-09-30, and the fund starts on the Monday after it.
    [TestCase("2029-01-28", "2028-12-31", "2029-01-26")]
    public void RunsThrough_EachQuarterEndOfThePast_ThenTheLastFinalDay(string runDay, params string[] expected) =>
        RichSeedFundTaxPlan.RunsThrough(DateOnly.Parse(runDay)).ShouldBe(expected.Select(DateOnly.Parse));

    // R4: the same twenty at every scale, and nobody of R11.
    [Test]
    public void Investors_AreTwentyCustomersOfTheFirstRichAdviser_WithNamesOfTheirOwn()
    {
        var customers = RichSeedFundTaxPlan.Investors.Select(row => row.Customer).ToList();

        customers.Select(row => row.Email).ShouldBe(Enumerable.Range(1, 20).Select(number => $"rich-investor-{number:00}@localhost"));
        customers.ShouldAllBe(row => row.AdviserEmail == RichSeed.MarkerEmail && !row.Disabled);
        customers.Select(row => row.Name).ShouldBeUnique();
        customers.Select(row => row.Name).Intersect(RichSeedPeople.Plan(Full).Customers.Select(row => row.Name)).ShouldBeEmpty();
    }

    // R9: the table of the tax details.
    [Test]
    public void Investors_HaveTheTaxDetailsOfTheTable()
    {
        static IEnumerable<(TaxResidency, bool, bool, decimal?)> Rows(int count, TaxResidency residency, bool held, bool stored, decimal? rate) =>
            Enumerable.Repeat((residency, held, stored, rate), count);

        RichSeedFundTaxPlan.Investors
            .Select(row => (row.Customer.TaxProfile!.Residency, row.Customer.TaxProfile.IrdNumberHeld, row.IrdNumber is not null, row.RatePercent))
            .ShouldBe(
            [
                .. Rows(4, TaxResidency.NewZealand, true, true, 10.5m),
                .. Rows(4, TaxResidency.NewZealand, true, true, 17.5m),
                .. Rows(4, TaxResidency.NewZealand, true, true, 28m),
                .. Rows(3, TaxResidency.NewZealand, true, true, null),
                .. Rows(2, TaxResidency.NewZealand, true, false, 17.5m),
                .. Rows(2, TaxResidency.NewZealand, false, false, null),
                .. Rows(1, TaxResidency.Overseas, false, false, null)
            ]);
        RichSeedFundTaxPlan.Investors.ShouldAllBe(row => row.Customer.TaxProfile!.RwtRatePercent == null);
    }

    // R8, R9: Inland Revenue's published example numbers, and no other.
    [Test]
    public void IrdNumbers_AreTheFourPublishedExamples_TakenInTurn()
    {
        RichSeedFundTaxPlan.FundIrdNumber.ShouldBe("136410132");
        RichSeedFundTaxPlan.CustomerIrdNumbers.ShouldBe(["49091850", "35901981", "49098576"]);
        RichSeedFundTaxPlan.CustomerIrdNumbers.Append(RichSeedFundTaxPlan.FundIrdNumber).ShouldAllBe(number => IrdNumber.IsValid(number));

        var stored = RichSeedFundTaxPlan.Investors.Select(row => row.IrdNumber).OfType<string>().ToList();
        stored.ShouldBe(Enumerable.Range(0, 15).Select(index => RichSeedFundTaxPlan.CustomerIrdNumbers[index % 3]));
    }

    // R9: ten days before the start day; the ninth tells the firm another rate five days before the run day.
    [Test]
    public void Notices_AreTenDaysBeforeTheStartDay_AndTheNinthHasASecondOne()
    {
        var (start, runDay) = (new DateOnly(2026, 8, 31), new DateOnly(2026, 12, 29));

        var notices = RichSeedFundTaxPlan.Investors.Select(row => RichSeedFundTaxPlan.NoticesOf(row, start, runDay)).ToList();

        notices.Select(rows => rows.Count).ShouldBe([1, 1, 1, 1, 1, 1, 1, 1, 2, 1, 1, 1, 0, 0, 0, 1, 1, 0, 0, 0]);
        foreach (var (investor, rows) in RichSeedFundTaxPlan.Investors.Zip(notices).Where(row => row.Second.Count > 0))
        {
            rows[0].ShouldBe(new PlannedRateNotice(investor.RatePercent!.Value, new DateOnly(2026, 8, 21)), investor.Customer.Email);
        }

        notices[8][1].ShouldBe(new PlannedRateNotice(17.5m, new DateOnly(2026, 12, 24)));
    }

    // R11, in the shape of fund-limits R5.
    [Test]
    public void TargetMix_HasThreeRanges_AndAddsUpToOneHundred()
    {
        RichSeedFundTaxPlan.TargetMix.ShouldBe(
        [
            new TargetMixRowInput(AssetCategory.AustralasianEquities, 50m, 30m, 70m),
            new TargetMixRowInput(AssetCategory.InternationalEquities, 40m, 20m, 60m),
            new TargetMixRowInput(AssetCategory.CashAndCashEquivalents, 10m, 0m, 25m)
        ]);
        FundTargetInvestmentMix.Refusal(RichSeedFundTaxPlan.TargetMix).ShouldBeNull();
    }

    // R7: the settings a command would have stored on the set-up day, and no command of the run day would.
    [Test]
    public void Settings_AreStatedOnTheSetUpDay_FromTheStartDay()
    {
        var start = new DateOnly(2026, 8, 31);
        var fund = ManagedFund.Open(
            1, RichSeedManagedFund.Name, Currency.Create("NZD", "New Zealand Dollar", 2), start, null, null, start.AddDays(-7));

        var settings = RichSeedFundTaxPlan.SettingsOf(fund, 7).ShouldNotBeNull();

        (settings.MultiRatePieFrom, settings.MultiRatePieTo, settings.StatedByUserId).ShouldBe((start, null, 7));
        DateOnly.FromDateTime(settings.StatedAt.UtcDateTime).ShouldBe(new DateOnly(2026, 8, 24));
        Should.Throw<DomainException>(() => FundTaxSettings.State(fund, start, 7, start.AddDays(120), DateTimeOffset.UtcNow))
            .Message.ShouldBe(FundTaxSettings.AfterTodayMessage);
    }

    // R5: the six of R43 first, in their order, the last of them with money and no unit; then the twenty.
    [TestCase(1)]
    [TestCase(0.125)]
    public void Accounts_AreTheSixOfTheFund_ThenOneOfEachInvestor(decimal scale)
    {
        var settings = Full with { Scale = scale };
        var people = RichSeedPeople.Plan(settings);

        var accounts = RichSeedManagedFund.PlanAccounts(settings, people);

        accounts.Count.ShouldBe(26);
        accounts.Take(6).ShouldAllBe(row => people.Customers.Contains(row.Customer));
        accounts[0].Customer.Email.ShouldBe("rich-customer-02@localhost");
        accounts.Skip(6).Select(row => row.Customer).ShouldBe(RichSeedFundTaxPlan.Investors.Select(row => row.Customer));
        accounts.Skip(6).ShouldAllBe(row => row.Name == "Fund savings account");
        accounts.Select((row, index) => (row.Application is null, index)).Where(row => row.Item1).Select(row => row.index).ShouldBe([5]);
        accounts.ShouldAllBe(row => row.Deposit >= 80_000m && row.Deposit <= 110_000m && row.DaysBeforeStart >= 3);
        accounts.Where(row => row.Application is not null)
            .ShouldAllBe(row => row.Application >= row.Deposit * 0.3m - 100m && row.Application <= row.Deposit * 0.4m);
    }

    // R6: an investor is a Customer, over every account. The launch price is 1, so the amounts are the units.
    [TestCase(1, 25)]
    [TestCase(0.125, 23)]
    public void Accounts_GiveTheFundTwentyInvestorsOrMore_AndNoneAboveTwentyPercent(decimal scale, int investors)
    {
        var settings = Full with { Scale = scale };

        var held = RichSeedManagedFund.PlanAccounts(settings, RichSeedPeople.Plan(settings))
            .Where(row => row.Application is not null)
            .GroupBy(row => row.Customer.Email, row => row.Application!.Value)
            .Select(amounts => amounts.Sum())
            .ToList();

        held.Count.ShouldBe(investors);
        held.Max().ShouldBeLessThan(held.Sum() * 0.20m);
    }

    // §1.2, R27: the accounts of a scale do not follow the day, so two plans of one seed number are the same.
    [Test]
    public void Accounts_AreTheSameForTheSameSeedNumber()
    {
        var people = RichSeedPeople.Plan(Small);

        var first = RichSeedManagedFund.PlanAccounts(Small, people);

        first.ShouldNotBeEmpty();
        RichSeedManagedFund.PlanAccounts(Small, people).ShouldBe(first);
        RichSeedManagedFund.PlanAccounts(Small with { Seed = 7 }, people).ShouldNotBe(first);
    }
}
