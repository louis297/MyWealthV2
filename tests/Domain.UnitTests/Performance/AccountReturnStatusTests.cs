using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Performance.PerformanceExample;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Account-performance R17, R18: an incomplete day, the bridge, and the status of the time-weighted return
/// in its order.</summary>
public class AccountReturnStatusTests
{
    private static DateOnly D(int day) => new(2026, 8, day);

    private static ReturnFlow In(int day, decimal amount) => Leg(D(day), 10, LegEffect.Flow, amount, T1, TransactionType.TransferIn);

    private static ReturnFlow Out(int day, decimal amount) => Leg(D(day), 11, LegEffect.Flow, -amount, T2, TransactionType.TransferOut);

    private static ReturnFlow Unvalued(int day) =>
        Leg(D(day), 12, LegEffect.Flow, null, T3, TransactionType.StockIn) with { InstrumentId = Bbb, Quantity = 10m };

    private static ReturnDay Day(int day, decimal total, bool complete = true) => new(D(day), total, complete);

    [Test]
    public void ABridge_WeighsMoneyInOnItsFirstDayWhole_AndMoneyOutOnItsLastDayNot()
    {
        // gain = 1,250 − 1,000 − 500 + 300 = 50; capital = 1,000 + 500 × 3/3 − 300 × 0/3 = 1,500.
        var result = AccountReturn.Compute(
            1_000.00m, true, [Day(1, 1_490.00m, false), Day(2, 1_495.00m, false), Day(3, 1_250.00m)], [In(1, 500.00m), Out(3, 300.00m)]);

        result.Days.Select(day => day.Status).ShouldBe([ReturnDayStatus.Incomplete, ReturnDayStatus.Incomplete, ReturnDayStatus.Bridged]);
        result.Days[2].Factor.ShouldBe(1.0333333333m);
        (result.TimeWeighted.Approximate, result.TimeWeighted.BridgedDays).ShouldBe((true, 2));
    }

    [Test]
    public void TwoBridges_InOnePeriod()
    {
        var result = AccountReturn.Compute(
            1_000.00m, true,
            [Day(1, 1_010.00m), Day(2, 5.00m, false), Day(3, 1_020.00m), Day(4, 5.00m, false), Day(5, 1_030.00m)], []);

        result.Days.Select(day => day.Status).ShouldBe(
        [
            ReturnDayStatus.Daily, ReturnDayStatus.Incomplete, ReturnDayStatus.Bridged, ReturnDayStatus.Incomplete,
            ReturnDayStatus.Bridged
        ]);
        result.Days.Select(day => day.Factor).ShouldBe([1.0100000000m, null, 1.0099009901m, null, 1.0098039216m]);
        (result.TimeWeighted.Approximate, result.TimeWeighted.BridgedDays, result.TimeWeighted.Net.ReturnPercent)
            .ShouldBe((true, 2, 3.0000m));
    }

    [Test]
    public void AnIncompleteOpeningDay_ComesFirst()
    {
        var result = AccountReturn.Compute(1_000.00m, false, [Day(1, 1_000.00m), Day(2, 1_000.00m, false)], [Unvalued(1)]);

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.OpeningIncomplete);
    }

    [Test]
    public void AnIncompleteClosingDay_ComesBeforeAFlowWithNoValue()
    {
        var result = AccountReturn.Compute(1_000.00m, true, [Day(1, 1_000.00m), Day(2, 1_000.00m, false)], [Unvalued(1)]);

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.ClosingIncomplete);
    }

    [Test]
    public void AFlowWithNoValue_LeavesNoFigure_NetOrGross_AndNoFactor()
    {
        var result = AccountReturn.Compute(1_000.00m, true, [Day(1, 1_000.00m), Day(2, 1_010.00m)], [Unvalued(2)]);

        var timeWeighted = result.TimeWeighted;
        (timeWeighted.Status, timeWeighted.Net.ReturnPercent, timeWeighted.Gross.ReturnPercent, timeWeighted.UnlinkedGain)
            .ShouldBe((ReturnStatus.FlowNotValued, null, null, null));
        result.Days.Select(day => day.Factor).ShouldBe([null, null]);
        result.Days.Select(day => day.Index).ShouldBe([null, null]);
        (result.Days[1].Status, result.Days[1].MoneyIn, result.Days[1].MoneyOut).ShouldBe((ReturnDayStatus.Daily, null, null));
    }

    [Test]
    public void AFlowWithNoValue_ComesBeforeNoCapital()
    {
        var result = AccountReturn.Compute(0m, true, [Day(1, 0.00m), Day(2, 0.00m)], [Unvalued(2)]);

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.FlowNotValued);
    }

    [Test]
    public void AFlowWithNoValue_OutsideThePeriod_IsNotRead()
    {
        var result = AccountReturn.Compute(1_000.00m, true, [Day(2, 1_010.00m)], [Unvalued(1)]);

        (result.TimeWeighted.Status, result.TimeWeighted.Net.ReturnPercent).ShouldBe((ReturnStatus.Ok, 1.0000m));
    }

    [Test]
    public void TheMoneyWeightedReturn_HasTheStatusesOfTheEnds()
    {
        var opening = AccountReturn.Compute(1_000.00m, false, [Day(1, 1_000.00m)], []);
        var closing = AccountReturn.Compute(1_000.00m, true, [Day(1, 1_000.00m, false)], []);

        (opening.MoneyWeightedNet.Status, opening.MoneyWeightedGross.Status, opening.MoneyWeightedNet.ReturnPercent)
            .ShouldBe((ReturnStatus.OpeningIncomplete, ReturnStatus.OpeningIncomplete, null));
        (closing.MoneyWeightedNet.Status, closing.MoneyWeightedGross.Status).ShouldBe((ReturnStatus.ClosingIncomplete, ReturnStatus.ClosingIncomplete));
    }

    [Test]
    public void AFlowWithNoValue_LeavesNeitherReturn()
    {
        var result = AccountReturn.Compute(1_000.00m, true, [Day(1, 1_000.00m), Day(2, 1_010.00m)], [Unvalued(2)]);

        (result.MoneyWeightedNet.Status, result.MoneyWeightedGross.Status, result.MoneyWeightedNet.ReturnPercent)
            .ShouldBe((ReturnStatus.FlowNotValued, ReturnStatus.FlowNotValued, null));
    }

    [Test]
    public void APeriodWithNothingInIt_HasNoMoneyWeightedReturn()
    {
        var result = AccountReturn.Compute(0m, true, [Day(1, 0.00m), Day(2, 0.00m)], []);

        (result.MoneyWeightedNet.Status, result.MoneyWeightedGross.Status).ShouldBe((ReturnStatus.NoCapital, ReturnStatus.NoCapital));
    }

    [Test]
    public void ARateWithNoSolution_IsNoSolution()
    {
        // All of 1,000.00 lost: no rate between the bounds gives 0.
        var result = AccountReturn.Compute(1_000.00m, true, [Day(1, 0.00m)], []);

        (result.MoneyWeightedNet.Status, result.MoneyWeightedNet.ReturnPercent).ShouldBe((ReturnStatus.NoSolution, null));
    }

    [Test]
    public void AnIncompleteDayInsideThePeriod_LeavesTheMoneyWeightedReturnAsItIs()
    {
        var complete = AccountReturn.Compute(1_000.00m, true, [Day(1, 1_010.00m), Day(2, 1_020.00m), Day(3, 1_030.00m)], [In(2, 100.00m)]);
        var bridged = AccountReturn.Compute(1_000.00m, true, [Day(1, 1_010.00m), Day(2, 9.00m, false), Day(3, 1_030.00m)], [In(2, 100.00m)]);

        bridged.MoneyWeightedNet.ShouldBe(complete.MoneyWeightedNet);
        (bridged.MoneyWeightedNet.Status, bridged.TimeWeighted.Approximate).ShouldBe((ReturnStatus.Ok, true));
    }
}
