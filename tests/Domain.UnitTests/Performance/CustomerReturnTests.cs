using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Customer-performance R14, R15, R17 and §1.1: the calculation of an account on the folded days and the
/// folded flows of a Customer.</summary>
public class CustomerReturnTests
{
    private static readonly (DateOnly Day, decimal? Net, decimal? NetIndex, decimal? Gross, decimal? GrossIndex)[] Factors =
    [
        (Jun(15), 1.0000000000m, 1.0000000000m, 1.0000000000m, 1.0000000000m),
        (Jun(16), 0.9995000000m, 0.9995000000m, 0.9995000000m, 0.9995000000m),
        (Jun(17), 1.0033350008m, 1.0028333333m, 1.0033350008m, 1.0028333333m),
        (Jun(18), 0.9976599634m, 1.0004866666m, 0.9976599634m, 1.0004866666m),
        (Jun(19), 1.0038656187m, 1.0043541666m, 1.0038656187m, 1.0043541666m),
        (Jun(20), 1.0000000000m, 1.0043541666m, 1.0000000000m, 1.0043541666m),
        (Jun(21), 1.0000000000m, 1.0043541666m, 1.0000000000m, 1.0043541666m),
        (Jun(22), 1.0036997077m, 1.0080699834m, 1.0036997077m, 1.0080699834m),
        (Jun(23), 0.9944744125m, 1.0024998045m, 0.9944744125m, 1.0024998045m),
        (Jun(24), 1.0088642781m, 1.0113862416m, 1.0088642781m, 1.0113862416m),
        (Jun(25), 1.0029080187m, 1.0143273717m, 1.0029080187m, 1.0143273717m),
        (Jun(26), 0.9962193492m, 1.0104925541m, 0.9962193492m, 1.0104925541m),
        (Jun(27), 1.0000000000m, 1.0104925541m, 1.0000000000m, 1.0104925541m),
        (Jun(28), 1.0000000000m, 1.0104925541m, 1.0000000000m, 1.0104925541m),
        (Jun(29), null, null, null, null),
        (Jun(30), null, null, null, null),
        (Jul(1), 1.0117362768m, 1.0223519744m, 1.0117362768m, 1.0223519744m),
        (Jul(2), 0.9937757422m, 1.0159885921m, 0.9941954734m, 1.0164177052m),
        (Jul(3), 1.0085773916m, 1.0247031241m, 1.0085773916m, 1.0251359179m),
        (Jul(4), 1.0000000000m, 1.0247031241m, 1.0000000000m, 1.0251359179m),
        (Jul(5), 1.0000000000m, 1.0247031241m, 1.0000000000m, 1.0251359179m)
    ];

    [Test]
    public void EveryDay_HasTheFactorAndTheIndexOfTheTable_NetAndGross()
    {
        var result = Compute(Jun(15), Jul(5));

        result.Days.Select(day => (day.Date, day.Factor, day.Index, day.GrossFactor, day.GrossIndex)).ShouldBe(Factors);
        result.Days.Select(day => day.Status).Count(status => status == ReturnDayStatus.Incomplete).ShouldBe(2);
        result.Days.Single(day => day.Date == Jul(1)).Status.ShouldBe(ReturnDayStatus.Bridged);
    }

    [Test]
    public void TheBridge_RunsFrom28JuneTo1July_WithTheWithdrawalGoneForTwoDaysOfThree()
    {
        // gain = 59,824.00 − 64,110.70 + 5,000.00 = 713.30; capital = 64,110.70 − 5,000.00 × 2/3 = 60,777.3667.
        var result = Compute(Jun(15), Jul(5));

        result.Days.Single(day => day.Date == Jul(1)).Factor.ShouldBe(decimal.Round(1m + 713.30m / (64_110.70m - 5_000.00m * 2m / 3m), 10));
        (result.TimeWeighted.Approximate, result.TimeWeighted.BridgedDays).ShouldBe((true, 2));
        result.Days.Single(day => day.Date == Jun(29)).MoneyOut.ShouldBe(5_000.00m);
    }

    [TestCase(15, 6, 5, 7, "Ok", 2.4703, 2.5136, "Ok", 2.4664, "Ok", 2.5078)]
    [TestCase(15, 6, 28, 6, "Ok", 1.0493, 1.0493, "Ok", 1.0542, "Ok", 1.0542)]
    [TestCase(2, 7, 5, 7, "Ok", 0.2300, 0.2723, "Ok", 0.2300, "Ok", 0.2720)]
    [TestCase(15, 6, 29, 6, "ClosingIncomplete", null, null, "ClosingIncomplete", null, "ClosingIncomplete", null)]
    [TestCase(1, 7, 5, 7, "OpeningIncomplete", null, null, "OpeningIncomplete", null, "OpeningIncomplete", null)]
    public void EachPeriod_HasTheFiguresOfTheSpec(
        int fromDay, int fromMonth, int toDay, int toMonth, string status, double? net, double? gross, string mwNetStatus, double? mwNet,
        string mwGrossStatus, double? mwGross)
    {
        var result = Compute(new DateOnly(2026, fromMonth, fromDay), new DateOnly(2026, toMonth, toDay));

        (result.TimeWeighted.Status.ToString(), result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Gross.ReturnPercent,
                result.MoneyWeightedNet.Status.ToString(), result.MoneyWeightedNet.ReturnPercent,
                result.MoneyWeightedGross.Status.ToString(), result.MoneyWeightedGross.ReturnPercent)
            .ShouldBe((status, (decimal?)net, (decimal?)gross, mwNetStatus, (decimal?)mwNet, mwGrossStatus, (decimal?)mwGross));
        result.TimeWeighted.Net.AnnualisedPercent.ShouldBeNull();
        result.MoneyWeightedNet.AnnualisedPercent.ShouldBeNull();
    }

    [Test]
    public void TheWholePeriod_HasTheAmountsOfTheSpec()
    {
        var result = Compute(Jun(15), Jul(5));

        (result.StartValue, result.EndValue).ShouldBe((0.00m, 59_961.58m));
        result.Amounts.ShouldBe(new ReturnAmounts(63_460.00m, 5_000.00m, 0.00m, 25.11m, 47.25m, 0.00m, 0.00m, 1_501.58m, 1_526.69m, 72.36m));
        result.Days.Single(day => day.Date == Jul(2)).AdvisoryFee.ShouldBe(25.11m);
    }

    [Test]
    public void TheFlows_ListTheInternalLegs_InTheOrderTheyWereBooked()
    {
        var result = Compute(Jun(15), Jul(5));

        result.Flows.Select(flow => (flow.TransactionId, flow.AccountId, flow.Effect, flow.AccountAmount, flow.Amount)).ShouldBe(
        [
            (T1, (Guid?)N1, LegEffect.Flow, (decimal?)60_000.00m, (decimal?)60_000.00m),
            (T3, N1, LegEffect.Internal, -17_000.00m, -17_000.00m),
            (T3, U1, LegEffect.Internal, 9_860.00m, 16_959.20m),
            (T5, U1, LegEffect.Flow, 2_000.00m, 3_460.00m),
            (T6, N1, LegEffect.Flow, -5_000.00m, -5_000.00m),
            (T7, N1, LegEffect.AdvisoryFee, -17.75m, -17.75m),
            (T8, U1, LegEffect.AdvisoryFee, -4.24m, -7.36m)
        ]);
    }

    [Test]
    public void AnInternalLeg_ChangesNoFigure()
    {
        var with = Compute(Jun(15), Jul(5));
        var without = Compute(Jun(15), Jul(5), Flows.Where(flow => flow.Effect != LegEffect.Internal).ToList());

        with.TimeWeighted.ShouldBe(without.TimeWeighted);
        (with.MoneyWeightedNet, with.MoneyWeightedGross).ShouldBe((without.MoneyWeightedNet, without.MoneyWeightedGross));
        with.Amounts.ShouldBe(without.Amounts);
        with.Days.ShouldBe(without.Days);
    }

    [Test]
    public void AnInternalLegWithNoValue_ChangesNothing()
    {
        var flows = Flows.Select(flow => flow.Effect == LegEffect.Internal ? flow with { Amount = null } : flow).ToList();

        var result = Compute(Jun(15), Jul(5), flows);

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.Ok);
        result.TimeWeighted.Net.ReturnPercent.ShouldBe(2.4703m);
        result.Amounts.ShouldBe(Compute(Jun(15), Jul(5)).Amounts);
    }

    [Test]
    public void ACustomerWithOneAccountInTheReportingCurrency_HasTheFiguresOfThatAccount()
    {
        var account = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
        var flows = PerformanceExample.Flows
            .Select(flow => flow with { AccountId = account, Currency = "NZD", AccountAmount = flow.Amount, BasisType = flow.Type })
            .ToList();
        var (opening, complete) = PerformanceExample.Opening(PerformanceExample.Apr(3));

        var customer = AccountReturn.Compute(opening, complete, PerformanceExample.Days(PerformanceExample.Apr(3), PerformanceExample.May(5)), flows);
        var alone = PerformanceExample.Compute(PerformanceExample.Apr(3), PerformanceExample.May(5));

        customer.TimeWeighted.ShouldBe(alone.TimeWeighted);
        (customer.MoneyWeightedNet, customer.MoneyWeightedGross).ShouldBe((alone.MoneyWeightedNet, alone.MoneyWeightedGross));
        customer.Amounts.ShouldBe(alone.Amounts);
        customer.TimeWeighted.Net.ReturnPercent.ShouldBe(4.3945m);
    }

    [Test]
    public void APeriodWithNothingInvested_StartsAtItsFirstDayWithMoneyIn_AlsoWhenThatFlowHasNoValue()
    {
        var deposit = Leg(Jun(18), 10, U1, "USD", LegEffect.Flow, 2_000.00m, null, T5, TransactionType.TransferIn);

        AccountReturn.PeriodStart(0m, Jun(17), Jun(20), [deposit]).ShouldBe(Jun(18));
    }
}
