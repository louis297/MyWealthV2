using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R21 (docs/features/fund-update.md): the fund charges of a year, as a percentage of the average net asset
/// value.</summary>
public class FundChargesOfYearTests
{
    private static readonly DateOnly Started = new(2027, 2, 1);
    private static readonly DateOnly First = new(2027, 4, 1);
    private static readonly DateOnly EndOfMarch = new(2028, 3, 31);

    private static IEnumerable<FundValueOfDay> Values(DateOnly from, DateOnly to, decimal value) =>
        Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(day => new FundValueOfDay(from.AddDays(day), value, true));

    private static FundChargeOfDay Fee(DateOnly day, decimal amount, bool complete = true) => new(day, FundChargeKind.ManagementFee, amount, complete);

    private static FundChargeOfDay Expense(DateOnly day, decimal amount) => new(day, FundChargeKind.Expense, amount, true);

    /// <summary>§1.1: 366 days whose values add up to 358,680,000.00. What is outside the year is not read.</summary>
    [Test]
    public void TheYearOfTheExample()
    {
        List<FundValueOfDay> values =
        [
            new(First.AddDays(-1), 5m, false), new(First, 1_121_312.96m, true), .. Values(First.AddDays(1), EndOfMarch.AddDays(-1), 980_000m),
            new(EndOfMarch, 838_687.04m, true), new(EndOfMarch.AddDays(1), 5m, false)
        ];
        FundChargeOfDay[] accruals =
        [
            Fee(First.AddDays(-1), 100m, false), Fee(First, 9_800m), Fee(EndOfMarch, 42.17260274m), Expense(First, 6_700m), Expense(EndOfMarch, 651m),
            Expense(EndOfMarch.AddDays(1), 100m)
        ];

        FundChargesOfYear.Of(Started, EndOfMarch, values, accruals, 2).ShouldBe(new FundChargesOfYear(
            First, EndOfMarch, 366, false, true, 980_000m, 9_842.17260274m, 7_351m, 1.75m, 1.75m, 1.00m, 0.75m, 0m));
    }

    /// <summary>R21: the latest 31 March on or before the quarter end, for each quarter of the year.</summary>
    [TestCase("2027-04-01", "2028-03-31", "2027-04-01", "2028-03-31", false, Description = "Started on the first day")]
    [TestCase("2027-04-02", "2028-03-31", "2027-04-02", "2028-03-31", true)]
    [TestCase("2027-02-01", "2028-12-31", "2027-04-01", "2028-03-31", false)]
    [TestCase("2027-02-01", "2027-12-31", "2027-02-01", "2027-12-31", true)]
    [TestCase("2027-02-01", "2027-03-31", "2027-02-01", "2027-03-31", true)]
    public void ThePeriod_IsTheYear_OrTheDaysSinceTheFundStarted(string started, string quarterEnd, string from, string to, bool estimate) =>
        FundChargesOfYear.PeriodOf(DateOnly.Parse(started), DateOnly.Parse(quarterEnd))
            .ShouldBe((DateOnly.Parse(from), DateOnly.Parse(to), estimate));

    /// <summary>R21: 73 days of charges are a fifth of a year of 365.</summary>
    [Test]
    public void AYoungFund_HasAnEstimate_AsARateForAYear()
    {
        var started = new DateOnly(2028, 1, 19);

        var charges = FundChargesOfYear.Of(started, EndOfMarch, Values(started, EndOfMarch, 100_000m), [Fee(EndOfMarch, 200m), Expense(started, 50m)], 2);

        (charges.From, charges.To, charges.Days, charges.Estimate).ShouldBe((started, EndOfMarch, 73, true));
        (charges.ManagementFee, charges.Expenses).ShouldBe((200m, 50m));
        (charges.ManagersBasicFeePercent, charges.OtherManagementAndAdministrationPercent, charges.TotalPercent).ShouldBe((1.00m, 0.25m, 1.25m));
    }

    /// <summary>R21: 1.004 and 0.754 are 1.758.</summary>
    [Test]
    public void ThePartsAndTheTotal_AreRoundedByThemselves()
    {
        var charges = FundChargesOfYear.Of(Started, EndOfMarch, Values(First, EndOfMarch, 100_000m), [Fee(First, 1_004m), Expense(First, 754m)], 2);

        (charges.ManagersBasicFeePercent, charges.OtherManagementAndAdministrationPercent, charges.ManagementAndAdministrationPercent, charges.TotalPercent)
            .ShouldBe((1.00m, 0.75m, 1.76m, 1.76m));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void AnAverageOf0OrBelow_HasNoPercentage(int value)
    {
        var charges = FundChargesOfYear.Of(Started, EndOfMarch, Values(First, EndOfMarch, value), [Fee(First, 10m)], 2);

        (charges.AverageNetAssetValue, charges.ManagementFee).ShouldBe((value, 10m));
        new[]
        {
            charges.TotalPercent, charges.ManagementAndAdministrationPercent, charges.ManagersBasicFeePercent,
            charges.OtherManagementAndAdministrationPercent, charges.PerformanceBasedFeesPercent
        }.ShouldAllBe(percent => percent == null);
    }

    [Test]
    public void ADayThatLeftSomethingOut_MakesTheYearIncomplete()
    {
        var values = Values(First, EndOfMarch, 100m).ToList();

        FundChargesOfYear.Of(Started, EndOfMarch, values, [Fee(First, 1m)], 2).Complete.ShouldBeTrue();
        FundChargesOfYear.Of(Started, EndOfMarch, values, [Fee(First, 1m, complete: false)], 2).Complete.ShouldBeFalse();
        FundChargesOfYear.Of(Started, EndOfMarch, [.. values[..^1], new(EndOfMarch, 100m, false)], [Fee(First, 1m)], 2).Complete.ShouldBeFalse();
    }
}
