using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Performance-report R1–R3 and the invariants of §5: the months of the days of a result.</summary>
public class ReturnMonthsTests
{
    private static DateOnly Jun(int day) => CustomerExample.Jun(day);

    private static DateOnly Jul(int day) => CustomerExample.Jul(day);

    private static DateOnly Apr(int day) => PerformanceExample.Apr(day);

    private static DateOnly May(int day) => PerformanceExample.May(day);

    private static (string, DateOnly, DateOnly, int, DateOnly?, decimal?, decimal?, decimal?, decimal?, bool) Head(ReturnMonth month) =>
        (month.Month, month.From, month.To, month.DayCount, month.Through, month.EndValue, month.MoneyIn, month.MoneyOut,
            month.AdvisoryFees, month.Approximate);

    private static (decimal?, decimal?, decimal?, decimal?) Figures(ReturnMonth month) =>
        (month.Net.ReturnPercent, month.Net.ToDatePercent, month.Gross.ReturnPercent, month.Gross.ToDatePercent);

    [Test]
    public void TheCustomerExample_HasTheTwoMonthsOfTheSpec()
    {
        var months = CustomerExample.Compute(Jun(15), Jul(5)).Months;

        months.Select(Head).ShouldBe(
        [
            ("2026-06", Jun(15), Jun(30), 16, Jun(28), null, 63_460.00m, 5_000.00m, 0.00m, true),
            ("2026-07", Jul(1), Jul(5), 5, Jul(5), 59_961.58m, 0.00m, 0.00m, 25.11m, true)
        ]);
        months.Select(Figures).ShouldBe(
        [
            (1.0493m, 1.0493m, 1.0493m, 1.0493m),
            (1.4063m, 2.4703m, 1.4491m, 2.5136m)
        ]);
    }

    [Test]
    public void TheAccountExample_HasTheTwoMonthsOfAccountPerformance()
    {
        var months = PerformanceExample.Compute(Apr(3), May(5)).Months;

        months.Select(Head).ShouldBe(
        [
            ("2026-04", Apr(3), Apr(30), 28, Apr(30), 119_560.00m, 130_500.00m, 15_132.00m, 0.00m, true),
            ("2026-05", May(1), May(5), 5, May(5), 120_369.80m, 0.00m, 0.00m, 66.20m, false)
        ]);
        months.Select(Figures).ShouldBe(
        [
            (3.6922m, 3.6922m, 3.6922m, 3.6922m),
            (0.6773m, 4.3945m, 0.7329m, 4.4521m)
        ]);
    }

    [Test]
    public void APeriodInsideOneMonth_HasOneMonth_WithTheReturnOfThePeriod()
    {
        var result = CustomerExample.Compute(Jul(2), Jul(5));

        var month = result.Months.ShouldHaveSingleItem();
        Head(month).ShouldBe(("2026-07", Jul(2), Jul(5), 4, Jul(5), 59_961.58m, 0.00m, 0.00m, 25.11m, false));
        Figures(month).ShouldBe((0.2300m, 0.2300m, 0.2723m, 0.2723m));
        (month.Net.ReturnPercent, month.Gross.ReturnPercent).ShouldBe(
            (result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Gross.ReturnPercent));
    }

    [Test]
    public void AMonthWhoseLastDaysHaveNoIndex_StopsAtItsLastIndex_AndTheNextMonthTakesTheRest()
    {
        var months = CustomerExample.Compute(Jun(15), Jul(5)).Months;

        months.Count.ShouldBe(2);
        months[0].Through.ShouldBe(Jun(28));
        months[0].To.ShouldBe(Jun(30));
        // 1.0247031241 / 1.0104925541 − 1: July holds the bridged sub-period from 28 June to 1 July.
        months[1].Net.ReturnPercent.ShouldBe(decimal.Round((1.0247031241m / 1.0104925541m - 1m) * 100m, 4, MidpointRounding.AwayFromZero));
        months.ShouldAllBe(month => month.Approximate);
    }

    [Test]
    public void AMonthWithNoIndexAtAll_BetweenTwoThatHaveOne_HasNoFigure_AndTheNextMonthTakesItsDays()
    {
        var days = new List<ReturnDayResult> { Day(new DateOnly(2026, 1, 31), ReturnDayStatus.Daily, 1.0100000000m, 1.0200000000m) };
        for (var day = new DateOnly(2026, 2, 1); day.Month == 2; day = day.AddDays(1))
        {
            days.Add(Day(day, ReturnDayStatus.Incomplete, null, null, complete: false));
        }

        days.Add(Day(new DateOnly(2026, 3, 1), ReturnDayStatus.Bridged, 1.0302000000m, 1.0404000000m));

        var months = ReturnMonths.Of(days);

        months.Select(month => (month.Month, month.Through, month.Approximate, month.EndValue)).ShouldBe(
        [
            ("2026-01", new DateOnly(2026, 1, 31), false, 100.00m),
            ("2026-02", null, true, null),
            ("2026-03", new DateOnly(2026, 3, 1), true, 100.00m)
        ]);
        Figures(months[1]).ShouldBe((null, null, null, null));
        // 1.0302 / 1.01 − 1 = 2 % and 1.0404 / 1.02 − 1 = 2 %.
        Figures(months[2]).ShouldBe((2.0000m, 3.0200m, 2.0000m, 4.0400m));
        months.Select(month => month.DayCount).ShouldBe([1, 28, 1]);
    }

    [Test]
    public void ANoCapitalDay_KeepsTheIndexStanding()
    {
        // Income of 10.00 paid on 30 June into an account that holds nothing, then a deposit on 1 July.
        var result = AccountReturn.Compute(
            0m,
            true,
            [new ReturnDay(Jun(30), 10.00m, true), new ReturnDay(Jul(1), 1_020.00m, true)],
            [PerformanceExample.Leg(Jul(1), 10, LegEffect.Flow, 1_000.00m, PerformanceExample.T1, TransactionType.TransferIn)]);

        result.Days[0].Status.ShouldBe(ReturnDayStatus.NoCapital);
        result.Months.Select(month => (month.Month, month.Through)).ShouldBe([("2026-06", Jun(30)), ("2026-07", Jul(1))]);
        result.Months.Select(Figures).ShouldBe(
        [
            (0.0000m, 0.0000m, 0.0000m, 0.0000m),
            (0.9901m, 0.9901m, 0.9901m, 0.9901m)
        ]);
    }

    [Test]
    public void AReturnWithNoFigure_GivesMonthsWithNoFigure_AndTheirAmounts()
    {
        var result = CustomerExample.Compute(Jun(15), Jun(29));

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.ClosingIncomplete);
        var month = result.Months.ShouldHaveSingleItem();
        Head(month).ShouldBe(("2026-06", Jun(15), Jun(29), 15, null, null, 63_460.00m, 5_000.00m, 0.00m, true));
        Figures(month).ShouldBe((null, null, null, null));
    }

    [Test]
    public void AReturnWithNothingInvested_GivesMonthsWithNoFigure()
    {
        var result = AccountReturn.Compute(
            0m, true, [new ReturnDay(Jun(30), 0.00m, true), new ReturnDay(Jul(1), 0.00m, true)], []);

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.NoCapital);
        result.Months.Select(month => (month.Through, Figures(month))).ShouldBe(
        [
            (null, (null, null, null, null)),
            (null, (null, null, null, null))
        ]);
    }

    [Test]
    public void ADayWithNoMoney_MakesTheSumsOfItsMonthNone()
    {
        var flows = CustomerExample.Flows
            .Select(flow => flow.TransactionId == CustomerExample.T5 ? flow with { Amount = null } : flow)
            .ToList();

        var months = CustomerExample.Compute(Jun(15), Jul(5), flows).Months;

        months.Count.ShouldBe(2);
        (months[0].MoneyIn, months[0].MoneyOut, months[0].AdvisoryFees).ShouldBe((null, null, 0.00m));
        (months[1].MoneyIn, months[1].MoneyOut, months[1].AdvisoryFees).ShouldBe((0.00m, 0.00m, 25.11m));
    }

    [TestCase("customer")]
    [TestCase("account")]
    public void TheInvariantsOfSection5_Hold(string example)
    {
        var result = example == "customer" ? CustomerExample.Compute(Jun(15), Jul(5)) : PerformanceExample.Compute(Apr(3), May(5));
        var months = result.Months;
        months.Count.ShouldBe(2);

        // The months, linked, give the return of the period; the last return to date is the return of the period.
        (months[^1].Net.ToDatePercent, months[^1].Gross.ToDatePercent).ShouldBe(
            (result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Gross.ReturnPercent));
        var linked = months.Aggregate(1m, (index, month) => index * (1m + month.Net.ReturnPercent!.Value / 100m));
        ((linked - 1m) * 100m).ShouldBe(result.TimeWeighted.Net.ReturnPercent!.Value, 0.0002m);

        // Every day is in exactly one month.
        months.Sum(month => month.DayCount).ShouldBe(result.DayCount);
        months[0].From.ShouldBe(result.From);
        months[^1].To.ShouldBe(result.To);
        months.Zip(months.Skip(1), (a, b) => b.From.DayNumber - a.To.DayNumber).ShouldAllBe(gap => gap == 1);

        // The money of the months adds up to the amounts.
        months.Sum(month => month.MoneyIn).ShouldBe(result.Amounts.MoneyIn);
        months.Sum(month => month.MoneyOut).ShouldBe(result.Amounts.MoneyOut);
        months.Sum(month => month.AdvisoryFees).ShouldBe(result.Amounts.AdvisoryFees);
    }

    private static ReturnDayResult Day(DateOnly date, ReturnDayStatus status, decimal? index, decimal? grossIndex, bool complete = true) =>
        new(date, 100.00m, complete, 0.00m, 0.00m, 0.00m, 0.00m, status, null, null, index, grossIndex);
}
