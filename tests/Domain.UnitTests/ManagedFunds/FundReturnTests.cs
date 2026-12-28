using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundUpdateFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R9 to R11: the period of a fund return, and the return before tax.</summary>
public class FundReturnTests
{
    private static FundReturn Of(DateOnly? from, DateOnly to, FundPriceSeries? prices = null) =>
        FundReturn.Of(new FundReturnInputs(prices ?? Prices()), from, to);

    /// <summary>§1.1: 1.0485 ÷ 1.0150, over 366 days, is not annualised.</summary>
    [Test]
    public void ThePastYearOfTheExample()
    {
        var result = Of(new DateOnly(2027, 4, 1), QuarterEnd);

        (result.From, result.To, result.DayCount).ShouldBe((new DateOnly(2027, 4, 1), QuarterEnd, 366));
        (result.Opening, result.Closing).ShouldBe((new FundPriceOfDay(OpeningDay, 1.0150m), new FundPriceOfDay(QuarterEnd, 1.0485m)));
        result.BeforeTax.ShouldBe(new FundReturnFigure(1.0330049261m, 3.3005m, null));
    }

    /// <summary>§1.1: 4.85% over 424 days, 4.16% a year.</summary>
    [Test]
    public void SinceTheFundOfTheExampleStarted()
    {
        var result = Of(null, QuarterEnd);

        (result.From, result.DayCount, result.Opening.Date).ShouldBe((FirstPriceDay.AddDays(1), 424, FirstPriceDay));
        result.BeforeTax.ShouldBe(new FundReturnFigure(1.0485m, 4.8500m, 4.1613m));
    }

    /// <summary>R9: nobody held a unit before the first price day.</summary>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(-30)]
    public void AFromOnOrBeforeTheFirstPriceDay_IsTheDayAfterIt(int day)
    {
        var result = Of(FirstPriceDay.AddDays(day), QuarterEnd);

        (result.From, result.DayCount).ShouldBe((FirstPriceDay.AddDays(1), 424));
    }

    /// <summary>R9: from the end of Sunday 2 April to the end of Sunday 2 July 2028.</summary>
    [Test]
    public void APeriodThatOpensAndClosesOnAWeekend_ReadsTheFridays()
    {
        var prices = Series((new DateOnly(2028, 3, 31), 1.0485m), (new DateOnly(2028, 6, 30), 1.0600m), (new DateOnly(2028, 7, 3), 1.0700m));

        var result = Of(new DateOnly(2028, 4, 3), new DateOnly(2028, 7, 2), prices);

        result.DayCount.ShouldBe(91);
        (result.Opening.Date, result.Closing.Date).ShouldBe((new DateOnly(2028, 3, 31), new DateOnly(2028, 6, 30)));
        result.BeforeTax.ShouldBe(new FundReturnFigure(1.0109680496m, 1.0968m, null));
    }

    [Test]
    public void AFallOfThePrice_IsBelowZero() =>
        Of(null, QuarterEnd, Series((FirstPriceDay, 1.0000m), (QuarterEnd, 0.9m))).BeforeTax.ShouldBe(new FundReturnFigure(0.9m, -10m, -8.6708m));

    /// <summary>R20: a quarter end can be the first price day itself.</summary>
    [Test]
    public void AnEmptyPeriod_HasNoReturn()
    {
        var result = Of(null, FirstPriceDay);

        (result.DayCount, result.BeforeTax).ShouldBe((0, new FundReturnFigure(1m, 0m, null)));
    }

    [Test]
    public void AFundWithNoPriceInThePeriod_HasNoReturn()
    {
        Should.Throw<DomainException>(() => Of(null, FirstPriceDay.AddDays(-1)));
        Should.Throw<DomainException>(() => Of(null, QuarterEnd, Series()));
    }

    /// <summary>R14: an error of a day whose price was read is listed, and changes no figure: the opening day, the closing day and the day
    /// quarter 3 was applied on. Quarter 4 is applied after the period, and nothing read the price of February.</summary>
    [Test]
    public void ThePricingErrorsOfThePricesThatWereRead_AreListed()
    {
        DecidedPricingError Error(DateOnly day, PricingErrorStatus status) => new(day, 1.0200m, 1.0100m, 0.9901m, status);
        var errors = new[]
        {
            Error(QuarterFour.AppliedDay, PricingErrorStatus.Applied), Error(QuarterEnd, PricingErrorStatus.NotMaterial),
            Error(AppliedDay, PricingErrorStatus.Applied), Error(new DateOnly(2028, 2, 1), PricingErrorStatus.Applied),
            Error(OpeningDay, PricingErrorStatus.Approved)
        };
        var inputs = new FundReturnInputs(Prices(), TaxHistory(), errors);

        var result = FundReturn.Of(inputs, OpeningDay.AddDays(1), QuarterEnd);

        result.PricingErrors.Select(error => (error.Date, error.Status)).ShouldBe(
        [
            (OpeningDay, PricingErrorStatus.Approved), (AppliedDay, PricingErrorStatus.Applied), (QuarterEnd, PricingErrorStatus.NotMaterial)
        ]);
        (result.BeforeTax.ReturnPercent, result.AfterTax.Figure!.ReturnPercent).ShouldBe((3.3005m, 3.1790m));
        FundReturn.Of(inputs with { Tax = null }, OpeningDay.AddDays(1), QuarterEnd).PricingErrors.Select(error => error.Date).ShouldBe([OpeningDay, QuarterEnd]);
    }

    [Test]
    public void ADraftAndAProposedError_AreNotDecided() =>
        DecidedPricingError.Decided.ShouldBe([PricingErrorStatus.Approved, PricingErrorStatus.Applied, PricingErrorStatus.NotMaterial]);
}
