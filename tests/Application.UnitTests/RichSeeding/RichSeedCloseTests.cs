using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-demo-seed R26: the close is through the last 31 March that is at least two days before the run day.
public class RichSeedCloseTests
{
    [TestCase("2026-12-02", "2026-03-31")]
    [TestCase("2026-04-02", "2026-03-31")]
    [TestCase("2026-04-01", "2025-03-31")]
    [TestCase("2027-01-15", "2026-03-31")]
    public void CloseThrough_IsTheLast31MarchAtLeastTwoDaysBeforeTheRunDay(string runDay, string expected)
    {
        RichSeedClose.CloseThrough(DateOnly.Parse(runDay)).ShouldBe(DateOnly.Parse(expected));
    }
}
