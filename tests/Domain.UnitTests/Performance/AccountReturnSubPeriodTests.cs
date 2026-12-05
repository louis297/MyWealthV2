using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Performance.PerformanceExample;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Account-performance R13–R16: the factor of a sub-period, money in from the start of its day and money out
/// from the end, a sub-period with no capital, and the index rounded at each step.</summary>
public class AccountReturnSubPeriodTests
{
    private static DateOnly D(int day) => new(2026, 7, day);

    private static ReturnFlow In(int day, decimal amount) => Leg(D(day), 10, LegEffect.Flow, amount, T1, TransactionType.TransferIn);

    private static ReturnFlow Out(int day, decimal amount) => Leg(D(day), 11, LegEffect.Flow, -amount, T2, TransactionType.TransferOut);

    private static IReadOnlyList<ReturnDay> Totals(params decimal[] totals) =>
        totals.Select((total, i) => new ReturnDay(D(i + 1), total, true)).ToList();

    [Test]
    public void ADayWithMoneyInAndMoneyOut_TakesTheInAtTheStartAndTheOutAtTheEnd()
    {
        // (1,310.00 + 200.00) / (1,000.00 + 500.00)
        var result = AccountReturn.Compute(1_000.00m, true, Totals(1_310.00m), [In(1, 500.00m), Out(1, 200.00m)]);

        var day = result.Days.Single();
        (day.Status, day.Factor, day.Index, day.MoneyIn, day.MoneyOut).ShouldBe(
            (ReturnDayStatus.Daily, 1.0066666667m, 1.0066666667m, 500.00m, 200.00m));
        result.TimeWeighted.Net.ReturnPercent.ShouldBe(0.6667m);
    }

    [Test]
    public void TheFirstFundedDay_HasAReturn()
    {
        var result = AccountReturn.Compute(0m, true, Totals(1_010.00m), [In(1, 1_000.00m)]);

        result.Days.Single().Factor.ShouldBe(1.0100000000m);
        result.TimeWeighted.Net.ReturnPercent.ShouldBe(1.0000m);
    }

    [Test]
    public void AnAccountEmptiedOnItsLastDay_HasAReturnOnThatDay()
    {
        var result = AccountReturn.Compute(1_000.00m, true, Totals(0.00m), [Out(1, 1_005.00m)]);

        result.Days.Single().Factor.ShouldBe(1.0050000000m);
        result.TimeWeighted.Net.ReturnPercent.ShouldBe(0.5000m);
    }

    [Test]
    public void ASubPeriodWithNoCapital_HasNoFactor_ItsGainIsUnlinked_AndTheIndexStays()
    {
        // Income of 10.00 paid into an account that holds nothing, then a deposit.
        var result = AccountReturn.Compute(0m, true, Totals(10.00m, 1_020.00m), [In(2, 1_000.00m)]);

        var (first, second) = (result.Days[0], result.Days[1]);
        (first.Status, first.Factor, first.Index).ShouldBe((ReturnDayStatus.NoCapital, null, 1.0000000000m));
        (second.Status, second.Factor, second.Index).ShouldBe((ReturnDayStatus.Daily, 1.0099009901m, 1.0099009901m));
        (result.TimeWeighted.Status, result.TimeWeighted.NoCapitalDays, result.TimeWeighted.UnlinkedGain)
            .ShouldBe((ReturnStatus.Ok, 1, 10.00m));
    }

    [Test]
    public void AnAccountEmptiedAndFundedAgain_HasNoCapitalDaysBetween()
    {
        var result = AccountReturn.Compute(1_000.00m, true, Totals(1_000.00m, 0.00m, 0.00m, 505.00m), [Out(2, 1_000.00m), In(4, 500.00m)]);

        result.Days.Select(day => day.Status).ShouldBe(
            [ReturnDayStatus.Daily, ReturnDayStatus.Daily, ReturnDayStatus.NoCapital, ReturnDayStatus.Daily]);
        result.Days.Select(day => day.Factor).ShouldBe([1.0000000000m, 1.0000000000m, null, 1.0100000000m]);
        (result.TimeWeighted.NoCapitalDays, result.TimeWeighted.UnlinkedGain, result.TimeWeighted.Net.ReturnPercent)
            .ShouldBe((1, 0.00m, 1.0000m));
    }

    [Test]
    public void APeriodWithNothingInIt_IsNoCapital()
    {
        var result = AccountReturn.Compute(0m, true, Totals(0.00m, 0.00m), []);

        (result.TimeWeighted.Status, result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Gross.ReturnPercent)
            .ShouldBe((ReturnStatus.NoCapital, null, null));
    }

    [Test]
    public void TheIndex_IsRoundedTo10Decimals_AtEachStep()
    {
        // 1 / 3 rounded, then multiplied by 3 and rounded again: 0.9999999999, not 1.
        var result = AccountReturn.Compute(3.00m, true, Totals(1.00m, 3.00m), []);

        result.Days.Select(day => day.Factor).ShouldBe([0.3333333333m, 3.0000000000m]);
        result.Days.Select(day => day.Index).ShouldBe([0.3333333333m, 0.9999999999m]);
        result.TimeWeighted.Net.ReturnPercent.ShouldBe(0.0000m);
    }
}
