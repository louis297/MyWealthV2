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
}
