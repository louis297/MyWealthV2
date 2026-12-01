using MyWealthV2.Domain.AdvisoryFees;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdvisoryFees;

/// <summary>Advisory-fee-collection R2, R3, R30: the billing date is the last day of the latest calendar month that
/// ended on or before a day.</summary>
public class BillingPeriodTests
{
    [TestCase("2027-04-30", "2027-04-30")]
    [TestCase("2027-05-01", "2027-04-30")]
    [TestCase("2027-05-30", "2027-04-30")]
    [TestCase("2027-05-31", "2027-05-31")]
    [TestCase("2027-06-07", "2027-05-31")]
    [TestCase("2027-01-15", "2026-12-31")]
    [TestCase("2028-02-28", "2028-01-31")]
    [TestCase("2028-02-29", "2028-02-29")]
    [TestCase("2027-02-28", "2027-02-28")]
    public void LastEndOnOrBefore_IsTheLastDayOfTheLatestEndedMonth(string day, string expected)
    {
        BillingPeriod.LastEndOnOrBefore(DateOnly.Parse(day)).ShouldBe(DateOnly.Parse(expected));
    }
}
