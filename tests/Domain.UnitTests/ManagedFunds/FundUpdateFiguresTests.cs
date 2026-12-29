using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.ManagedFunds.FundUpdateNote;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundUpdateFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R17 to R22 and R27 to R29 (docs/features/fund-update.md): the figures of a quarter end.</summary>
public class FundUpdateFiguresTests
{
    /// <summary>The fund of §1.1, with the texts and the target mix it has.</summary>
    private static FundUpdateInputs Example() => FundUpdateFixtures.Example();

    /// <summary>A fund whose unit price grew by <paramref name="yearly"/> a year since <paramref name="firstPriceDay"/>, one price a month, and that
    /// states nothing.</summary>
    private static FundUpdateInputs Growing(DateOnly firstPriceDay, decimal yearly, DateOnly? quarterEnd = null)
    {
        var end = quarterEnd ?? QuarterEnd;
        var days = Enumerable.Range(0, 400).Select(month => LastOf(firstPriceDay.AddMonths(month))).Where(day => day <= end).Prepend(firstPriceDay).Distinct();
        var prices = FundPriceSeries.Of(days.Select(day => new FundPriceOfDay(
            day, decimal.Round((decimal)Math.Pow(1d + (double)yearly, (day.DayNumber - firstPriceDay.DayNumber) / 365.25d), 8))));
        return Example() with { QuarterEnd = end, StartDate = firstPriceDay, Returns = new FundReturnInputs(prices), TargetMix = null, Settings = null };

        static DateOnly LastOf(DateOnly day) => new DateOnly(day.Year, day.Month, 1).AddMonths(1).AddDays(-1);
    }

    [Test]
    public void TheFiguresOfTheExample()
    {
        var figures = FundUpdateFigures.Of(Example());

        (figures.QuarterEnd, figures.NetAssetValue, figures.TotalValue, figures.ValuationComplete, figures.StartDate, figures.FirstPriceDay)
            .ShouldBe((QuarterEnd, 838_687.04m, 838_687m, true, FirstPriceDay, FirstPriceDay));
        (figures.AfterTaxStatus, figures.TaxFrom, figures.MultiRatePieFrom).ShouldBe((FundReturnTaxStatus.Ok, MultiRatePieFrom, MultiRatePieFrom));
        figures.PastYear.ShouldBe(new FundPeriodReturn(OpeningDay.AddDays(1), QuarterEnd, 3.18m, 3.30m));
        figures.FiveYears.ShouldBeNull();
        figures.YearlyReturns.ShouldBe([new FundYearReturn(QuarterEnd, 3.18m, 3.30m)]);
        figures.SinceStart.ShouldBe(new FundReturnSinceStart(FirstPriceDay, 424, true, 4.06m, 4.16m));
        figures.LastTenYears.ShouldBeNull();
        figures.Example.ShouldBe(new FundReturnExample(10_000m, OpeningDay.AddDays(1), QuarterEnd, 330.05m, 3.30m, 0m, 317.90m));
        (figures.FundCharges.TotalPercent, figures.FundCharges.AverageNetAssetValue, figures.ActualMix.Total, figures.TopAssets.TotalPercent)
            .ShouldBe((1.75m, 980_000m, 840_102.36m, 100.01m));
        (figures.RiskIndicator.Category, figures.RiskIndicator.AnnualisedStandardDeviationPercent, figures.RiskIndicator.Weeks, figures.RiskIndicator.From,
            figures.RiskIndicator.Basis).ShouldBe((4, 6.84m, 60, new DateOnly(2027, 2, 5), RiskIndicatorBasis.FundReturnsShort));
        figures.TargetMix!.Rows.Select(row => row.Percent).ShouldBe([10, 5, 45, 30, 10]);
        (figures.StatedRisk, figures.IncompleteTaxDays).ShouldBe((null, 0));
        figures.PricingErrors.ShouldBeEmpty();
        figures.Notes.ShouldBe(
            [ReturnsFromUnitPrices, NoMarketIndex, TaxFrom, ChargesOfUnderlyingFunds, RiskShortHistory, MixUnknown, MixOther, Country]);
        figures.Missing.ShouldBeEmpty();
    }

    /// <summary>R19, R20: no past year and no bar, a plain return since the start, and the example is over that time.</summary>
    [Test]
    public void AFundYoungerThanAYear()
    {
        var inputs = Example() with
        {
            QuarterEnd = AppliedDay.AddDays(-3), Returns = new FundReturnInputs(Series((FirstPriceDay, 1m), (new DateOnly(2027, 12, 31), 0.95m)))
        };

        var figures = FundUpdateFigures.Of(inputs);

        (figures.PastYear, figures.FiveYears, figures.LastTenYears).ShouldBe((null, null, null));
        figures.YearlyReturns.ShouldBeEmpty();
        figures.SinceStart.ShouldBe(new FundReturnSinceStart(FirstPriceDay, 333, false, null, -5.00m));
        figures.Example.ShouldBe(new FundReturnExample(10_000m, FirstPriceDay.AddDays(1), inputs.QuarterEnd, -500m, -5.00m, 0m, null));
        figures.AfterTaxStatus.ShouldBe(FundReturnTaxStatus.NoTaxSettings);
        figures.FundCharges.Estimate.ShouldBeTrue();
        figures.RiskIndicator.Basis.ShouldBe(RiskIndicatorBasis.NotAvailable);
        figures.Notes.ShouldBe(
            [ReturnsFromUnitPrices, NoMarketIndex, NoTax, ChargesEstimated, ChargesOfUnderlyingFunds, RiskNotAvailable, MixUnknown, MixOther, Country]);
    }

    /// <summary>R20: the quarter end is the first price day itself.</summary>
    [Test]
    public void AFundPricedForTheFirstTimeOnTheQuarterEnd()
    {
        var figures = FundUpdateFigures.Of(Example() with { StartDate = QuarterEnd, Returns = new FundReturnInputs(Series((QuarterEnd, 1m))) });

        figures.SinceStart.ShouldBe(new FundReturnSinceStart(QuarterEnd, 0, false, null, 0m));
        (figures.Example.ReturnAfterCharges, figures.RiskIndicator.Weeks).ShouldBe((0m, 0));
    }

    /// <summary>R19: the opening day of the past year and of the five years can be the first price day.</summary>
    [Test]
    public void FiveYears_AreAnAverageAYear()
    {
        var figures = FundUpdateFigures.Of(Growing(new DateOnly(2023, 3, 31), 0.05m));

        figures.FiveYears.ShouldBe(new FundPeriodReturn(new DateOnly(2023, 4, 1), QuarterEnd, null, 5.00m));
        figures.YearlyReturns.Select(year => year.YearEnd.Year).ShouldBe([2024, 2025, 2026, 2027, 2028]);
        figures.SinceStart!.Annualised.ShouldBeTrue();
        FundUpdateFigures.Of(Growing(new DateOnly(2023, 4, 1), 0.05m)).FiveYears.ShouldBeNull();
    }

    /// <summary>R20: the years end on 31 March, also at the end of another quarter.</summary>
    [Test]
    public void TheYearsOfTheGraph_EndOn31March()
    {
        var figures = FundUpdateFigures.Of(Growing(new DateOnly(2026, 3, 31), 0.05m, new DateOnly(2028, 12, 31)));

        figures.YearlyReturns.Select(year => year.YearEnd).ShouldBe([new DateOnly(2027, 3, 31), QuarterEnd]);
        figures.PastYear!.From.ShouldBe(new DateOnly(2028, 1, 1));
    }

    /// <summary>R20: with ten whole years the last bar is of the ten years to the quarter end.</summary>
    [TestCase("2018-03-31", 10, true)]
    [TestCase("2018-04-01", 9, false)]
    [TestCase("2005-06-01", 10, true)]
    public void TenWholeYears_TakeThePlaceOfTheTimeSinceTheStart(string firstPriceDay, int years, bool ten)
    {
        var figures = FundUpdateFigures.Of(Growing(DateOnly.Parse(firstPriceDay), 0.05m));

        figures.YearlyReturns.Count.ShouldBe(years);
        figures.YearlyReturns[^1].YearEnd.ShouldBe(QuarterEnd);
        (figures.SinceStart is null, figures.LastTenYears is not null).ShouldBe((ten, ten));
        if (ten)
        {
            figures.LastTenYears.ShouldBe(new FundPeriodReturn(new DateOnly(2018, 4, 1), QuarterEnd, null, 5.00m));
        }
    }

    /// <summary>R13, R20: a year that ended before the fund was a PIE counts no tax, so its two returns are the same.</summary>
    [Test]
    public void AYearBeforeTheFirstDayAsAPie_CountsNoTax()
    {
        var growing = Growing(new DateOnly(2026, 3, 31), 0.05m);

        var figures = FundUpdateFigures.Of(growing with { Returns = growing.Returns with { Tax = TaxHistory() } });

        var (before, last) = (figures.YearlyReturns[0], figures.YearlyReturns[1]);
        (before.YearEnd.Year, before.AfterTaxPercent).ShouldBe((2027, before.BeforeTaxPercent));
        last.AfterTaxPercent!.Value.ShouldBeLessThan(last.BeforeTaxPercent);
        figures.Notes.ShouldContain(TaxFrom);
    }

    [Test]
    public void AFundThatWasAPieFromItsFirstDay_NeedsNoNote() =>
        FundUpdateFigures.Of(Example() with { Returns = new FundReturnInputs(Prices(), TaxHistory() with { MultiRatePieFrom = FirstPriceDay }) })
            .Notes.ShouldNotContain(TaxFrom);

    /// <summary>Fund-limits R25: a document of a quarter end after the last PIE day says so.</summary>
    [TestCase(-1, true)]
    [TestCase(0, false)]
    [TestCase(1, false)]
    public void AFundThatIsNoPieAtTheQuarterEnd_HasANote(int days, bool noted)
    {
        var last = QuarterEnd.AddDays(days);

        var figures = FundUpdateFigures.Of(Example() with { Returns = new FundReturnInputs(WeeklyPrices(), TaxHistory() with { MultiRatePieTo = last }) });

        (figures.MultiRatePieTo, figures.AfterTaxStatus).ShouldBe((last, FundReturnTaxStatus.Ok));
        figures.Notes.Contains(TaxTo).ShouldBe(noted);
        figures.Notes.Take(3).ShouldBe([ReturnsFromUnitPrices, NoMarketIndex, TaxFrom]);
        FundUpdateFigures.Of(Example()).MultiRatePieTo.ShouldBeNull();
    }

    /// <summary>R27: the firm's own category stands beside the one worked out, and its note takes the place of the others.</summary>
    [Test]
    public void AStatedCategory_HasItsOwnNote()
    {
        var settings = Settings(new FundUpdateTerms(StatedRiskCategory: new StatedRiskTerms(5, "An index fills the missing years.")));

        var figures = FundUpdateFigures.Of(Example() with { Settings = settings });

        (figures.StatedRisk, figures.RiskIndicator.Category).ShouldBe((new StatedRisk(5, "An index fills the missing years."), 4));
        figures.Notes.ShouldContain(RiskStated);
        figures.Notes.ShouldNotContain(RiskShortHistory);
    }

    /// <summary>R29: a day that two returns read is counted once.</summary>
    [Test]
    public void WhatIsIncomplete_IsNoted()
    {
        var example = Example();
        var days = Attributions.Select(day => day with { Complete = day.Date.Month == 3 }).ToList();
        var figures = FundUpdateFigures.Of(example with
        {
            Returns = example.Returns with { Tax = TaxHistory() with { Days = days } },
            ValuationComplete = false,
            Assets = example.Assets with { Complete = false },
            Valuations = [.. example.Valuations.Select(day => day with { Complete = false })]
        });

        figures.IncompleteTaxDays.ShouldBe(4);
        figures.Notes.ShouldBe(
        [
            ReturnsFromUnitPrices, NoMarketIndex, TaxFrom, TaxIncomplete, ValueIncomplete, ChargesIncomplete, ChargesOfUnderlyingFunds, RiskShortHistory,
            MixUnknown, MixOther, Country
        ]);
    }

    /// <summary>R29: an error of a price that a return or a weekly point read, once, in the order of the days.</summary>
    [Test]
    public void ThePricingErrors_AreThoseOfEveryPriceThatWasRead()
    {
        static DecidedPricingError Error(DateOnly day) => new(day, 1.02m, 1.01m, 0.99m, PricingErrorStatus.Applied);
        var example = Example();
        var weekly = new DateOnly(2027, 7, 2);

        var figures = FundUpdateFigures.Of(example with
        {
            Returns = example.Returns with { PricingErrors = [Error(QuarterEnd), Error(weekly.AddDays(1)), Error(weekly), Error(OpeningDay)] }
        });

        figures.PricingErrors.Select(error => error.Date).ShouldBe([OpeningDay, weekly, QuarterEnd]);
        figures.Notes.Count(note => note == FundUpdateNote.PricingError).ShouldBe(3);
        figures.PastYear!.BeforeTaxPercent.ShouldBe(3.30m);
    }

    /// <summary>R29: what a document would print as "Not stated". A person who starts after the quarter end is not in it.</summary>
    [Test]
    public void WhatIsMissing_IsListed()
    {
        var kit = new KeyPersonTerms("Kit Example", "Analyst", QuarterEnd.AddDays(1));

        FundUpdateFigures.Of(Example() with { Settings = null, TargetMix = null }).Missing.ShouldBe(Enum.GetValues<FundUpdateMissing>());
        FundUpdateFigures.Of(Example() with { Settings = Settings(new FundUpdateTerms("A scheme", RiskProfileUrl: "https://a.example.test", KeyPersonnel: [kit])) })
            .Missing.ShouldBe([FundUpdateMissing.Description, FundUpdateMissing.OfferRegisterUrl, FundUpdateMissing.KeyPersonnel]);
    }

    /// <summary>R18: half a dollar is rounded away from zero.</summary>
    [Test]
    public void TheTotalValue_IsInWholeUnitsOfTheCurrency() =>
        FundUpdateFigures.Of(Example() with { NetAssetValue = 838_687.50m }).TotalValue.ShouldBe(838_688m);

    [Test]
    public void AFundWithNoPrice_HasNoFigures() =>
        Should.Throw<DomainException>(() => FundUpdateFigures.Of(Example() with { Returns = new FundReturnInputs(Series()) }));
}
