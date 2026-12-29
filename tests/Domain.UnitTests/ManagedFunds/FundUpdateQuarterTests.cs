using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R3, R16 (docs/features/fund-update.md): the quarter ends of a fund, and what one waits for.</summary>
public class FundUpdateQuarterTests
{
    private static readonly DateOnly EndOfMarch = new(2028, 3, 31);

    [TestCase("2028-03-31", true)]
    [TestCase("2028-06-30", true)]
    [TestCase("2028-09-30", true)]
    [TestCase("2028-12-31", true)]
    [TestCase("2028-03-30", false)]
    [TestCase("2028-04-30", false)]
    [TestCase("2028-01-31", false)]
    public void AQuarterEnd_IsOneOfFourDays(string day, bool expected) => FundUpdateQuarter.IsQuarterEnd(DateOnly.Parse(day)).ShouldBe(expected);

    [Test]
    public void TheQuarterEnds_AreFromTheFirstDayToToday_TheLatestFirst()
    {
        FundUpdateQuarter.QuarterEndsOf(new DateOnly(2027, 2, 1), new DateOnly(2028, 4, 3)).ShouldBe(
            [EndOfMarch, new(2027, 12, 31), new(2027, 9, 30), new(2027, 6, 30), new(2027, 3, 31)]);
        FundUpdateQuarter.QuarterEndsOf(new DateOnly(2027, 2, 1), EndOfMarch)[0].ShouldBe(EndOfMarch);
        FundUpdateQuarter.QuarterEndsOf(EndOfMarch, EndOfMarch).ShouldBe([EndOfMarch]);
        FundUpdateQuarter.QuarterEndsOf(EndOfMarch.AddDays(1), new DateOnly(2028, 6, 29)).ShouldBeEmpty();
    }

    /// <summary>R16: the first reason that holds, in the order of the rule.</summary>
    [TestCase(null, null, null, null, FundUpdateNotReady.NoPrice)]
    [TestCase("2027-02-01", null, null, null, FundUpdateNotReady.NotDealt)]
    [TestCase("2027-02-01", "2028-03-30", "2027-12-29", "2028-03-30", FundUpdateNotReady.NotDealt)]
    [TestCase("2027-02-01", "2028-03-31", "2027-12-29", "2028-03-30", FundUpdateNotReady.NotAttributed)]
    [TestCase("2027-02-01", "2028-03-31", "2028-03-31", null, FundUpdateNotReady.NotAttributed)]
    [TestCase("2027-02-01", "2028-03-31", "2027-12-29", "2028-03-31", null)]
    [TestCase("2027-02-01", "2028-03-31", "2028-04-01", null, null, Description = "A PIE only from the next day")]
    [TestCase("2027-02-01", "2028-04-03", null, null, null, Description = "No tax settings")]
    public void AQuarterEnd_WaitsForTheFirstThatIsMissing(
        string? firstPriceDay, string? dealtThrough, string? pieFrom, string? attributedThrough, FundUpdateNotReady? expected)
    {
        static DateOnly? Day(string? text) => text is null ? null : DateOnly.Parse(text);

        FundUpdateQuarter.Readiness(Day(firstPriceDay), Day(dealtThrough), Day(pieFrom), Day(attributedThrough), EndOfMarch).ShouldBe(expected);
    }

    /// <summary>Fund-limits R25: the attribution is waited for only through the earlier of the quarter end and the last PIE day.</summary>
    [TestCase("2028-02-10", "2028-02-10", null)]
    [TestCase("2028-02-10", "2028-02-09", FundUpdateNotReady.NotAttributed)]
    [TestCase("2028-04-05", "2028-03-31", null)]
    [TestCase("2028-04-05", "2028-03-30", FundUpdateNotReady.NotAttributed)]
    public void AQuarterEnd_WaitsForNoIncomeAfterTheLastPieDay(string pieTo, string attributedThrough, FundUpdateNotReady? expected) =>
        FundUpdateQuarter.Readiness(
                new DateOnly(2027, 2, 1), EndOfMarch, new DateOnly(2027, 12, 29), DateOnly.Parse(attributedThrough), EndOfMarch, DateOnly.Parse(pieTo))
            .ShouldBe(expected);
}
