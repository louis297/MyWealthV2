using MyWealthV2.Domain.Valuations;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Valuations;

/// <summary>Customer-performance R12, R13: the value of a leg in the reporting currency, at the rate of the fold line
/// of its day.</summary>
public class FxFoldValueOfTests
{
    private static readonly DateOnly June22 = new(2026, 6, 22);
    private static readonly StoredRate Row = new(1.7300m, June22, "Frankfurter");

    private static FoldLine Line(string currency, decimal total, IReadOnlyDictionary<string, StoredRate> rates, DateOnly day) =>
        FxFold.Compute(new Dictionary<string, decimal> { [currency] = total }, "NZD", 2, rates, day).Lines.Single();

    [Test]
    public void TheReportingCurrency_IsTheAmount()
    {
        var line = Line("NZD", 43_370.00m, new Dictionary<string, StoredRate>(), June22);

        FxFold.ValueOf(-5_000.00m, line, 2).ShouldBe(-5_000.00m);
        FxFold.ValueOf(60_000.00m, line, 2).ShouldBe(60_000.00m);
    }

    [Test]
    public void AnotherCurrency_IsTheAmountAtTheRowOfTheLine_Rounded()
    {
        var line = Line("USD", 11_900.00m, new Dictionary<string, StoredRate> { ["USD"] = Row }, June22);

        FxFold.ValueOf(2_000.00m, line, 2).ShouldBe(3_460.00m);
        FxFold.ValueOf(9_860.00m, line with { Fx = new StoredRate(1.7200m, June22, "Frankfurter") }, 2).ShouldBe(16_959.20m);
        FxFold.ValueOf(0.005m, line with { Fx = new StoredRate(1m, June22, "Frankfurter") }, 2).ShouldBe(0.01m);
    }

    [Test]
    public void ANegativeAmount_IsRoundedAwayFromZero()
    {
        var line = Line("USD", 12_045.76m, new Dictionary<string, StoredRate> { ["USD"] = new(1.7350m, June22, "Frankfurter") }, June22);

        FxFold.ValueOf(-4.24m, line, 2).ShouldBe(-7.36m);
        FxFold.ValueOf(-0.005m, line with { Fx = new StoredRate(1m, June22, "Frankfurter") }, 2).ShouldBe(-0.01m);
    }

    [Test]
    public void ALineWithNoRate_GivesNone()
    {
        var line = Line("USD", 12_050.00m, new Dictionary<string, StoredRate>(), June22);

        line.Status.ShouldBe(FoldLineStatus.NoRate);
        FxFold.ValueOf(2_000.00m, line, 2).ShouldBeNull();
    }

    [Test]
    public void ALineWithAStaleRate_GivesNone_NotTheOlderRow()
    {
        var day = new DateOnly(2026, 6, 29);
        var line = Line("USD", 12_050.00m, new Dictionary<string, StoredRate> { ["USD"] = new(1.7320m, new DateOnly(2026, 6, 24), "Frankfurter") }, day);

        line.Status.ShouldBe(FoldLineStatus.StaleRate);
        FxFold.ValueOf(-5_000.00m, line, 2).ShouldBeNull();
    }

    [Test]
    public void NoAmount_GivesNone()
    {
        var line = Line("NZD", 1m, new Dictionary<string, StoredRate>(), June22);

        FxFold.ValueOf(null, line, 2).ShouldBeNull();
    }
}
