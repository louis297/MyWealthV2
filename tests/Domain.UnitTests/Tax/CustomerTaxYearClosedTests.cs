using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Tax.TaxWorkedExample;

namespace MyWealthV2.Domain.UnitTests.Tax;

/// <summary>Closed-tax-year R2, R4: the tax year carries the close date it was read with, and no figure reads it.</summary>
public class CustomerTaxYearClosedTests
{
    [TestCase(null, false)]
    [TestCase("2026-02-28", false)]
    [TestCase("2026-03-30", false)]
    [TestCase("2026-03-31", true)]
    [TestCase("2026-12-31", true)]
    public void Compute_CarriesTheCloseDate_AndClosedFollowsIt(string? closedThrough, bool closed)
    {
        var date = closedThrough is null ? (DateOnly?)null : DateOnly.Parse(closedThrough);

        var year = Compute(2026, date);

        (year.ClosedThrough, year.Closed).ShouldBe((date, closed));
    }

    [Test]
    public void Compute_ACloseDate_ChangesNoFigure()
    {
        var open = Compute(2026, null);
        var closed = Compute(2026, new DateOnly(2026, 3, 31));

        closed.Closed.ShouldBeTrue();
        (closed with { ClosedThrough = null }).ShouldBeEquivalentTo(open);
    }

    [Test]
    public void Closed_IsOfTheTaxYearOfTheResult()
    {
        var closedThrough = new DateOnly(2025, 3, 31);

        (Compute(2025, closedThrough).Closed, Compute(2026, closedThrough).Closed).ShouldBe((true, false));
    }

    private static CustomerTaxYear Compute(int taxYear, DateOnly? closedThrough)
    {
        var events = TaxLedger.Build(Facts);
        return CustomerTaxYear.Compute(
            taxYear, events, Treatments, RatesFor(events, UsdRates), ValuesOf(taxYear, events), 2, closedThrough: closedThrough);
    }
}
