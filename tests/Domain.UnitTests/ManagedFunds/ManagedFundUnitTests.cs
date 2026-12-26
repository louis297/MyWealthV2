using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund units R3 to R6, R8, R33 and R35 (docs/features/fund-units.md): the unit of a fund, the day it is priced
/// through, and the unit Instrument.</summary>
public class ManagedFundUnitTests
{
    private static readonly DateOnly Start = new(2027, 2, 1);

    private static ManagedFund Fund() => ManagedFund.Open(
        7, "North Balanced Fund", Currency.Create("NZD", "New Zealand Dollar", 2), Start, null, null, new DateOnly(2027, 1, 20));

    private static ManagedFund WithUnit()
    {
        var fund = Fund();
        fund.SetUpUnit(1.0000m, 4);
        return fund;
    }

    [Test]
    public void AFund_StartsWithNoUnit()
    {
        var fund = Fund();

        (fund.HasUnit, fund.LaunchPrice, fund.PricedThrough).ShouldBe((false, null, null));
        Should.Throw<ManagedFundStatusException>(fund.EnsureHasUnit).Message.ShouldBe("The fund has no unit.");
    }

    [Test]
    public void TheUnits_AreSetUpOnce()
    {
        var fund = WithUnit();

        (fund.HasUnit, fund.LaunchPrice, fund.PricedThrough, fund.NextDayToPrice).ShouldBe((true, 1.0000m, null, Start));
        Should.NotThrow(fund.EnsureHasUnit);
        Should.Throw<ManagedFundStatusException>(() => fund.SetUpUnit(2m, 4)).Message.ShouldBe("The fund already has a unit.");
        fund.LaunchPrice.ShouldBe(1.0000m);
    }

    /// <summary>R4: that the fund is Open is asked before anything else.</summary>
    [Test]
    public void TheUnits_AreNotSetUp_OnAClosedFund()
    {
        var fund = Fund();
        fund.Close(hasOpenAccount: false);
        Should.Throw<ManagedFundStatusException>(() => fund.SetUpUnit(0m, 4)).Message.ShouldBe("The fund is closed.");

        var withUnit = WithUnit();
        withUnit.Close(hasOpenAccount: false);
        Should.Throw<ManagedFundStatusException>(() => withUnit.SetUpUnit(1m, 4)).Message.ShouldBe("The fund is closed.");
    }

    [TestCase(0.0001, 4, true)]
    [TestCase(1_000_000, 0, true)]
    [TestCase(1.5, 0, false)]
    [TestCase(1.00001, 4, false)]
    [TestCase(0, 4, false)]
    [TestCase(-1, 4, false)]
    [TestCase(1_000_000.01, 4, false)]
    public void ALaunchPrice_IsAboveZero_WithTheDecimalsOfAPrice(decimal launchPrice, int decimals, bool taken)
    {
        var fund = Fund();

        (ManagedFund.LaunchPriceRefusal(launchPrice, decimals) is null).ShouldBe(taken);
        if (taken)
        {
            fund.SetUpUnit(launchPrice, decimals);
            fund.LaunchPrice.ShouldBe(launchPrice);
        }
        else
        {
            Should.Throw<DomainException>(() => fund.SetUpUnit(launchPrice, decimals));
            fund.HasUnit.ShouldBeFalse();
        }
    }

    /// <summary>R33: a day that was valued before the fund had a unit is never priced.</summary>
    [Test]
    public void AFundThatIsValuedAlready_IsPricedFromTheNextDay()
    {
        var fund = Fund();
        fund.MarkValued(Start);
        fund.MarkValued(Start.AddDays(1));

        fund.SetUpUnit(1m, 4);

        (fund.PricedThrough, fund.NextDayToPrice, fund.WaitsForPrice).ShouldBe((Start.AddDays(1), Start.AddDays(2), false));
        Should.Throw<DomainException>(() => fund.MarkPriced(Start.AddDays(1)));
    }

    /// <summary>R33: one day at a time, from the start day, and never past the day that is valued.</summary>
    [Test]
    public void ThePricedDay_MovesOneDayAtATime_AndNeverPastTheValuedDay()
    {
        var fund = WithUnit();
        Should.Throw<DomainException>(() => fund.MarkPriced(Start));

        fund.MarkValued(Start);
        Should.Throw<DomainException>(() => fund.MarkPriced(Start.AddDays(1)));
        Should.Throw<DomainException>(() => fund.MarkPriced(Start.AddDays(-1)));
        fund.MarkPriced(Start);
        (fund.PricedThrough, fund.NextDayToPrice).ShouldBe((Start, Start.AddDays(1)));
        Should.Throw<DomainException>(() => fund.MarkPriced(Start));
        Should.Throw<DomainException>(() => fund.MarkPriced(Start.AddDays(1)));
    }

    /// <summary>R35: the next day is not valued before the price of the last one is settled.</summary>
    [Test]
    public void AFundWithAUnit_IsNotValued_WhileAPriceIsHeld()
    {
        var fund = WithUnit();
        fund.WaitsForPrice.ShouldBeFalse();
        fund.MarkValued(Start);

        fund.WaitsForPrice.ShouldBeTrue();
        Should.Throw<DomainException>(() => fund.MarkValued(Start.AddDays(1)));
        fund.ValuedThrough.ShouldBe(Start);

        fund.MarkPriced(Start);
        fund.WaitsForPrice.ShouldBeFalse();
        fund.MarkDealt(Start);
        fund.MarkValued(Start.AddDays(1));
        fund.ValuedThrough.ShouldBe(Start.AddDays(1));
    }

    [Test]
    public void AFundWithNoUnit_IsValuedAsBefore_AndNeverPriced()
    {
        var fund = Fund();
        fund.MarkValued(Start);
        fund.MarkValued(Start.AddDays(1));

        (fund.ValuedThrough, fund.PricedThrough, fund.WaitsForPrice).ShouldBe((Start.AddDays(1), null, false));
        Should.Throw<DomainException>(() => fund.MarkPriced(Start));
    }

    /// <summary>R33: a price is settled on a Closed fund as on an Open one.</summary>
    [Test]
    public void AClosedFundWithAUnit_IsPriced()
    {
        var fund = WithUnit();
        fund.Close(hasOpenAccount: false);
        fund.MarkValued(Start);
        fund.MarkPriced(Start);

        fund.PricedThrough.ShouldBe(Start);
    }

    [Test]
    public void TheUnitInstrument_HasTheNameAndTheCurrencyOfItsFund_AndIsNotForeign()
    {
        var unit = Instrument.CreateUnit(Fund(), " nbf ", 2027);

        (unit.TenantId, unit.Symbol, unit.Name, unit.QuoteCurrency, unit.IsActive).ShouldBe((7, "NBF", "North Balanced Fund", "NZD", true));
        (unit.IsFundUnit, unit.IssuerCountry).ShouldBe((true, "NZ"));
        unit.FifTreatments.Select(row => (row.TaxYear, row.Treatment, row.Note)).ShouldBe([(2027, FifTreatment.NotForeign, null)]);
        unit.AssetCategories.ShouldBeEmpty();
        unit.DomainEvents.ShouldBeEmpty();
        Should.Throw<DomainException>(() => Instrument.CreateUnit(Fund(), "N B F", 2027));
    }

    [Test]
    public void AUnitInstrument_IsChangedOnlyByItsFund()
    {
        var unit = Instrument.CreateUnit(Fund(), "NBF", 2027);

        foreach (var change in new Action[] { () => unit.Rename("Other", null), () => unit.Rename(null, "OTHER"), unit.Disable, unit.Enable })
        {
            Should.Throw<DomainException>(change).Message.ShouldBe("The unit of a managed fund is changed on its fund.");
        }

        (unit.Name, unit.Symbol, unit.IsActive).ShouldBe(("North Balanced Fund", "NBF", true));
        unit.RenameForFund(" North Growth Fund ");
        unit.Name.ShouldBe("North Growth Fund");
        unit.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void AnotherInstrument_IsNoUnit_AndTakesNoNameOfAFund()
    {
        var share = Instrument.Create(7, "ACME", "Acme", Currency.Create("NZD", "New Zealand Dollar", 2));

        (share.IsFundUnit, share.ManagedFundId).ShouldBe((false, null));
        Should.Throw<DomainException>(() => share.RenameForFund("North Growth Fund"));
        share.Rename("Acme Limited", null);
        share.Name.ShouldBe("Acme Limited");
    }
}
