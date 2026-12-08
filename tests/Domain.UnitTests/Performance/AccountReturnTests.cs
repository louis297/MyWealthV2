using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Performance.PerformanceExample;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Account-performance §1.1 and roadmap §5.1: the factors, the indexes and the returns of the worked examples.</summary>
public class AccountReturnTests
{
    [TestCase(3, "1.0000000000", "1.0000000000")]
    [TestCase(4, "1.0000000000", "1.0000000000")]
    [TestCase(5, "1.0000000000", "1.0000000000")]
    [TestCase(6, "1.0025000000", "1.0025000000")]
    [TestCase(7, "1.0059850374", "1.0085000000")]
    [TestCase(8, "0.9962210675", "1.0046889466")]
    [TestCase(9, "1.0056899004", "1.0104055266")]
    [TestCase(10, "1.0000000000", "1.0104055266")]
    [TestCase(11, "1.0000000000", "1.0104055266")]
    [TestCase(12, "1.0000000000", "1.0104055266")]
    [TestCase(13, "1.0058474911", "1.0163138639")]
    [TestCase(14, "0.9996229083", "1.0159306204")]
    [TestCase(15, "1.0031436161", "1.0191243163")]
    [TestCase(16, "1.0015668824", "1.0207211643")]
    [TestCase(17, "1.0015644311", "1.0223180122")]
    public void WorkedExample_EachDayOfApril3To17_HasTheFactorAndIndexOfTheTable(int day, string factor, string index)
    {
        var result = Compute(Apr(3), Apr(17));

        var row = result.Days.Single(item => item.Date == Apr(day));
        (row.Status, row.Factor, row.Index, row.GrossFactor, row.GrossIndex).ShouldBe(
            (ReturnDayStatus.Daily, decimal.Parse(factor), decimal.Parse(index), decimal.Parse(factor), decimal.Parse(index)));
    }

    [Test]
    public void WorkedExample_April3To17_LinksTheDays()
    {
        var result = Compute(Apr(3), Apr(17));

        (result.TimeWeighted.Status, result.TimeWeighted.Approximate, result.TimeWeighted.Net.ReturnPercent,
            result.TimeWeighted.Gross.ReturnPercent).ShouldBe((ReturnStatus.Ok, false, 2.2318m, 2.2318m));
    }

    [Test]
    public void WorkedExample_May1To5_TheFeeIsTheDifferenceBetweenNetAndGross()
    {
        var result = Compute(May(1), May(5));

        var second = result.Days.Single(item => item.Date == May(2));
        (second.Factor, second.GrossFactor, second.AdvisoryFee, second.MoneyOut).ShouldBe(
            (0.9994480251m, 1.0000000000m, 66.20m, 0.00m));
        (result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Gross.ReturnPercent).ShouldBe((0.6773m, 0.7329m));
        (result.TimeWeighted.Net.AnnualisedPercent, result.TimeWeighted.Gross.AnnualisedPercent).ShouldBe((null, null));
    }

    [Test]
    public void RoadmapExample_TheNetAndGrossReturns_Are2Point93And3Point01()
    {
        DateOnly D(int day) => new(2026, 6, day);
        var days = new List<ReturnDay>
        {
            new(D(1), 101_000.00m, true),
            new(D(2), 152_510.00m, true),
            new(D(3), 150_864.90m, true),
            new(D(4), 133_882.20m, true)
        };
        IReadOnlyList<ReturnFlow> flows =
        [
            Leg(D(2), 10, LegEffect.Flow, 50_000.00m, T1, TransactionType.TransferIn),
            Leg(D(3), 10, LegEffect.AdvisoryFee, -120.00m, T2, TransactionType.Fee),
            Leg(D(4), 10, LegEffect.Flow, -20_000.00m, T3, TransactionType.TransferOut)
        ];

        var result = AccountReturn.Compute(100_000.00m, true, days, flows);

        result.Days.Select(day => day.Factor).ShouldBe([1.0100000000m, 1.0100000000m, 0.9892131663m, 1.0200000133m]);
        result.Days.Select(day => day.GrossFactor).ShouldBe([1.0100000000m, 1.0100000000m, 0.9900000000m, 1.0200000133m]);
        decimal.Round(result.TimeWeighted.Net.ReturnPercent!.Value, 2).ShouldBe(2.93m);
        decimal.Round(result.TimeWeighted.Gross.ReturnPercent!.Value, 2).ShouldBe(3.01m);
    }

    [TestCase(18, null, null)]
    [TestCase(19, null, null)]
    [TestCase(20, null, null)]
    [TestCase(21, "0.9955074796", "1.0177252277")]
    [TestCase(22, "1.0031665503", "1.0209479058")]
    [TestCase(23, "1.0014594824", "1.0224379613")]
    [TestCase(24, "1.0044448214", "1.0269825154")]
    [TestCase(25, "1.0000000000", "1.0269825154")]
    [TestCase(26, "1.0000000000", "1.0269825154")]
    [TestCase(27, "1.0048389549", "1.0319520375")]
    [TestCase(28, "0.9983191441", "1.0302174748")]
    [TestCase(29, "1.0048237602", "1.0351869969")]
    [TestCase(30, "1.0016756032", "1.0369215595")]
    [TestCase(31, "1.0031197725", "1.0401565189")]
    [TestCase(32, "0.9994480251", "1.0395823786")]
    [TestCase(33, "1.0000000000", "1.0395823786")]
    [TestCase(34, "1.0044132320", "1.0441702968")]
    [TestCase(35, "0.9997840456", "1.0439448036")]
    public void WorkedExample_EachDayFrom18April_HasTheFactorAndIndexOfTheTable(int day, string? factor, string? index)
    {
        var result = Compute(Apr(3), May(5));

        var row = result.Days.Single(item => item.Date == Apr(1).AddDays(day - 1));
        (row.Factor, row.Index).ShouldBe((factor is null ? null : decimal.Parse(factor), index is null ? null : decimal.Parse(index)));
    }

    [Test]
    public void WorkedExample_TheIncompleteDays_AreBridged()
    {
        var result = Compute(Apr(3), May(5));

        result.Days.Where(day => day.Date >= Apr(17) && day.Date <= Apr(22)).Select(day => day.Status).ShouldBe(
        [
            ReturnDayStatus.Daily, ReturnDayStatus.Incomplete, ReturnDayStatus.Incomplete, ReturnDayStatus.Incomplete,
            ReturnDayStatus.Bridged, ReturnDayStatus.Daily
        ]);
        var twentieth = result.Days.Single(day => day.Date == Apr(20));
        (twentieth.Value, twentieth.Complete, twentieth.MoneyOut, twentieth.GrossFactor, twentieth.GrossIndex)
            .ShouldBe((92_250.00m, false, 10_000.00m, null, null));
    }

    [Test]
    public void WorkedExample_TheWholePeriod_IsApproximate_With3DaysBridged()
    {
        var result = Compute(Apr(3), May(5));

        var timeWeighted = result.TimeWeighted;
        (timeWeighted.Status, timeWeighted.Approximate, timeWeighted.BridgedDays, timeWeighted.NoCapitalDays, timeWeighted.UnlinkedGain)
            .ShouldBe((ReturnStatus.Ok, true, 3, 0, 0.00m));
        (timeWeighted.Net.ReturnPercent, timeWeighted.Gross.ReturnPercent).ShouldBe((4.3945m, 4.4521m));
        result.Days[^1].GrossIndex.ShouldBe(1.0445213532m);
    }

    [Test]
    public void WorkedExample_April6To30_IsApproximate()
    {
        var result = Compute(Apr(6), Apr(30));

        (result.DayCount, result.TimeWeighted.Status, result.TimeWeighted.Approximate, result.TimeWeighted.BridgedDays)
            .ShouldBe((25, ReturnStatus.Ok, true, 3));
        (result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Gross.ReturnPercent).ShouldBe((3.6922m, 3.6922m));
    }

    [Test]
    public void WorkedExample_April1To19_EndsOnAnIncompleteDay()
    {
        var result = Compute(Apr(1), Apr(19));

        (result.TimeWeighted.Status, result.TimeWeighted.Net.ReturnPercent, result.TimeWeighted.Gross.ReturnPercent)
            .ShouldBe((ReturnStatus.ClosingIncomplete, null, null));
    }

    [Test]
    public void WorkedExample_April21ToMay5_StartsAfterAnIncompleteDay()
    {
        var result = Compute(Apr(21), May(5));

        var timeWeighted = result.TimeWeighted;
        (timeWeighted.Status, timeWeighted.Approximate, timeWeighted.BridgedDays, timeWeighted.NoCapitalDays, timeWeighted.UnlinkedGain,
            timeWeighted.Net.ReturnPercent, timeWeighted.Gross.ReturnPercent)
            .ShouldBe((ReturnStatus.OpeningIncomplete, false, 0, 0, null, null, null));
    }

    [Test]
    public void WorkedExample_ThePeriodStartsOnTheFirstDayWithMoneyIn()
    {
        AccountReturn.PeriodStart(0m, Apr(1), May(5), Flows).ShouldBe(Apr(3));
        AccountReturn.PeriodStart(0m, Apr(3), May(5), Flows).ShouldBe(Apr(3));
        AccountReturn.PeriodStart(100_000.00m, Apr(6), May(5), Flows).ShouldBe(Apr(6));
    }

    [Test]
    public void APeriodWithNoMoneyIn_KeepsItsFrom() =>
        AccountReturn.PeriodStart(0m, Apr(1), Apr(2), Flows).ShouldBe(Apr(1));

    [Test]
    public void WorkedExample_TheAmountsOfTheWholePeriod()
    {
        var result = Compute(Apr(3), May(5));

        (result.From, result.To, result.DayCount, result.StartValue, result.EndValue)
            .ShouldBe((Apr(3), May(5), 33, 0.00m, 120_369.80m));
        result.Amounts.ShouldBe(new ReturnAmounts(
            130_500.00m, 15_132.00m, 132.00m, 66.20m, 150.00m, 400.00m, 0.00m, 5_001.80m, 5_068.00m, 216.20m));
    }

    [Test]
    public void WorkedExample_TheFlowsListed_AreTheFlowsAndTheFees_InTheOrderTheyWereBooked()
    {
        var result = Compute(Apr(3), May(5));

        result.Flows.Select(flow => (flow.TransactionId, flow.Effect, flow.Amount)).ShouldBe(
        [
            (T1, LegEffect.Flow, 100_000.00m), (T3, LegEffect.Flow, 5_000.00m), (T4, LegEffect.Flow, -5_000.00m),
            (T5, LegEffect.Flow, 25_500.00m), (T6, LegEffect.Flow, -10_000.00m), (T7, LegEffect.WithholdingTax, -132.00m),
            (T8, LegEffect.AdvisoryFee, -66.20m)
        ]);
    }

    [Test]
    public void WorkedExample_TheThreeDaysOfTheBody()
    {
        var result = Compute(Apr(3), May(5));

        result.Days.Single(day => day.Date == Apr(20)).ShouldBe(new ReturnDayResult(
            Apr(20), 92_250.00m, false, 0.00m, 10_000.00m, 0.00m, 115_500.00m, ReturnDayStatus.Incomplete, null, null, null, null));
        result.Days.Single(day => day.Date == Apr(21)).ShouldBe(new ReturnDayResult(
            Apr(21), 117_478.00m, true, 0.00m, 0.00m, 0.00m, 115_500.00m, ReturnDayStatus.Bridged, 0.9955074796m, 0.9955074796m, 1.0177252277m, 1.0177252277m));
        result.Days.Single(day => day.Date == May(2)).ShouldBe(new ReturnDayResult(
            May(2), 119_866.80m, true, 0.00m, 0.00m, 66.20m, 115_368.00m, ReturnDayStatus.Daily, 0.9994480251m, 1.0000000000m, 1.0395823786m, 1.0401565189m));
    }

    [Test]
    public void WorkedExample_April21ToMay5_HasNoStartValue_AndNoGain()
    {
        var result = Compute(Apr(21), May(5));

        (result.StartValue, result.EndValue, result.Amounts.Gain, result.Amounts.GainBeforeAdvisoryFees, result.Amounts.MoneyOut)
            .ShouldBe((null, 120_369.80m, null, null, 132.00m));
    }

    [Test]
    public void AReversedLeg_LowersTheSumItWasIn_ExceptAFlow()
    {
        DateOnly D(int day) => new(2026, 9, day);
        IReadOnlyList<ReturnFlow> flows =
        [
            Leg(D(1), 9, LegEffect.Income, 400.00m, T1, TransactionType.Dividend),
            Leg(D(1), 9, LegEffect.WithholdingTax, -132.00m, T1, TransactionType.Dividend),
            Leg(D(1), 9, LegEffect.ForeignTax, -60.00m, T1, TransactionType.Dividend),
            Leg(D(2), 9, LegEffect.Income, -400.00m, T2, TransactionType.Reversal),
            Leg(D(2), 9, LegEffect.WithholdingTax, 132.00m, T2, TransactionType.Reversal),
            Leg(D(2), 9, LegEffect.ForeignTax, 60.00m, T2, TransactionType.Reversal),
            Leg(D(2), 10, LegEffect.TradeFee, -15.00m, T3, TransactionType.Sell),
            Leg(D(2), 11, LegEffect.AdvisoryFee, -20.00m, T4, TransactionType.Fee)
        ];

        var result = AccountReturn.Compute(1_000.00m, true, [new ReturnDay(D(1), 1_208.00m, true), new ReturnDay(D(2), 1_000.00m, true)], flows);

        result.Amounts.ShouldBe(new ReturnAmounts(132.00m, 132.00m, 132.00m, 20.00m, 15.00m, 0.00m, 0.00m, 0.00m, 20.00m, 35.00m));
    }

    [Test]
    public void AReversedFee_LowersTheTotalOfTheFees()
    {
        // customer-statement R28: fees = advisoryFees + tradeFees, so the Reversal of a fee takes it out of the total.
        DateOnly D(int day) => new(2026, 9, day);
        IReadOnlyList<ReturnFlow> flows =
        [
            Leg(D(1), 10, LegEffect.TradeFee, -15.00m, T1, TransactionType.Buy),
            Leg(D(1), 11, LegEffect.AdvisoryFee, -20.00m, T2, TransactionType.Fee),
            Leg(D(2), 11, LegEffect.AdvisoryFee, 20.00m, T3, TransactionType.Reversal)
        ];

        var result = AccountReturn.Compute(1_000.00m, true, [new ReturnDay(D(1), 965.00m, true), new ReturnDay(D(2), 985.00m, true)], flows);

        (result.Amounts.AdvisoryFees, result.Amounts.TradeFees, result.Amounts.Fees).ShouldBe((0.00m, 15.00m, 15.00m));
    }

    [Test]
    public void AFlowWithNoValue_LeavesNoMoneyInOrOut_AndNoGain()
    {
        DateOnly D(int day) => new(2026, 9, day);
        IReadOnlyList<ReturnFlow> flows =
        [
            Leg(D(1), 9, LegEffect.Flow, null, T1, TransactionType.StockIn),
            Leg(D(1), 10, LegEffect.TradeFee, -15.00m, T2, TransactionType.Buy)
        ];

        var result = AccountReturn.Compute(1_000.00m, true, [new ReturnDay(D(1), 1_208.00m, true)], flows);

        (result.Amounts.MoneyIn, result.Amounts.MoneyOut, result.Amounts.Gain, result.Amounts.TradeFees, result.StartValue)
            .ShouldBe((null, null, null, 15.00m, 1_000.00m));
    }
}
