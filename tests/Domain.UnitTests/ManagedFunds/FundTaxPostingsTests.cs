using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund tax R22 and R23 (docs/features/fund-tax.md): what the tax of a quarter writes on the register and on the ledger, with
/// the figures of §1.1.</summary>
public class FundTaxPostingsTests
{
    private const int Unit = 71;

    private readonly ManagedFund _fund = DealingFixtures.Fund();

    private static FundTaxLine LineOf(int accountId) => WorkedOut().Lines.Single(line => line.AccountId == accountId);

    private static UnitRegisterLine Issued(ManagedFund fund, decimal units, UnitPricingSettings settings) => UnitRegisterLine.Issue(
        fund, DealingFixtures.AccountOf(A), Monday, units, settings, Monday, [],
        new UnitRegisterSource(UnitRegisterLineReason.Application, 401, 501), At);

    private static UnitPricingSettings SettingsWith(ManagedFund fund, int unitDecimals) =>
        UnitPricingSettings.First(fund, UnitPricingTerms.Starting with { UnitDecimals = unitDecimals });

    // --- The register (R23) ---

    [Test]
    public void ARegisterLine_ForTax_NamesTheTaxLine()
    {
        var settings = DealingFixtures.Settings(_fund);
        var held = Issued(_fund, 400_000m, settings);

        var cancelled = UnitRegisterLine.Cancel(
            _fund, DealingFixtures.AccountOf(A), Monday, 165.4511m, settings, Monday, [held], UnitRegisterSource.ForTax(321, 801), At);
        var issued = UnitRegisterLine.Issue(
            _fund, DealingFixtures.AccountOf(A), Monday, 9.4721m, settings, Monday, [held], UnitRegisterSource.ForTaxCredit(322, 802), At);

        (cancelled.Kind, cancelled.Reason, cancelled.Date, cancelled.SignedUnits)
            .ShouldBe((UnitRegisterLineKind.Cancellation, UnitRegisterLineReason.Tax, Monday, -165.4511m));
        (cancelled.FundTaxLineId, cancelled.DealingInstructionId, cancelled.PricingErrorCompensationLineId, cancelled.TransactionId)
            .ShouldBe((321, null, null, 801));
        (issued.Kind, issued.Reason, issued.SignedUnits, issued.FundTaxLineId, issued.TransactionId)
            .ShouldBe((UnitRegisterLineKind.Issue, UnitRegisterLineReason.TaxCredit, 9.4721m, 322, 802));
    }

    [Test]
    public void ARegisterLine_ForTax_NamesOneSource_AndIsOfItsKind()
    {
        var settings = DealingFixtures.Settings(_fund);
        var held = Issued(_fund, 400_000m, settings);
        UnitRegisterLine Cancelled(UnitRegisterSource source) =>
            UnitRegisterLine.Cancel(_fund, DealingFixtures.AccountOf(A), Monday, 1m, settings, Monday, [held], source, At);
        UnitRegisterLine IssuedBy(UnitRegisterSource source) =>
            UnitRegisterLine.Issue(_fund, DealingFixtures.AccountOf(A), Monday, 1m, settings, Monday, [held], source, At);
        var (tax, credit) = (UnitRegisterSource.ForTax(321, 801), UnitRegisterSource.ForTaxCredit(322, 802));
        Should.NotThrow(() => Cancelled(tax));
        Should.NotThrow(() => IssuedBy(credit));

        Should.Throw<DomainException>(() => IssuedBy(tax));
        Should.Throw<DomainException>(() => Cancelled(credit));
        Should.Throw<DomainException>(() => Cancelled(tax with { FundTaxLineId = null }));
        Should.Throw<DomainException>(() => Cancelled(tax with { DealingInstructionId = 401 }));
        Should.Throw<DomainException>(() => IssuedBy(credit with { PricingErrorCompensationLineId = 5 }));
        Should.Throw<DomainException>(() => Cancelled(new UnitRegisterSource(UnitRegisterLineReason.Redemption, 401, 501) { FundTaxLineId = 321 }));
    }

    /// <summary>R22 and fund-units R13: a firm that lowers <c>unitDecimals</c> leaves holdings with more. All of one can be cancelled as
    /// it is, by a redemption too; a part of it cannot.</summary>
    [Test]
    public void EveryUnitOfAnAccount_CanBeCancelled_WithMoreDecimalsThanTheSettingsHaveNow()
    {
        var held = Issued(_fund, 10.1234m, SettingsWith(_fund, 4));
        UnitRegisterLine Cancelled(decimal units, UnitRegisterSource source) => UnitRegisterLine.Cancel(
            _fund, DealingFixtures.AccountOf(A), Monday, units, SettingsWith(_fund, 2), Monday, [held], source, At);
        var redemption = new UnitRegisterSource(UnitRegisterLineReason.Redemption, 402, 502);

        Cancelled(10.1234m, redemption).SignedUnits.ShouldBe(-10.1234m);
        Cancelled(10.1234m, UnitRegisterSource.ForTax(321, 801)).SignedUnits.ShouldBe(-10.1234m);
        Cancelled(10.12m, redemption).SignedUnits.ShouldBe(-10.12m);

        Should.Throw<DomainException>(() => Cancelled(10.1233m, redemption)).Message.ShouldBe("Units must be above 0, with at most 2 decimal places.");
        Should.Throw<DomainException>(() => Issued(_fund, 10.1234m, SettingsWith(_fund, 2)));
    }

    /// <summary>Fund-dealing R16: the decimals of a redemption by units were checked when it was entered, so the units it asked for go as
    /// they are, and no others.</summary>
    [Test]
    public void TheUnitsThatARedemptionAskedFor_CanBeCancelled_WithMoreDecimalsThanTheSettingsHaveNow()
    {
        var held = Issued(_fund, 10.1234m, SettingsWith(_fund, 4));
        UnitRegisterLine Cancelled(decimal units, decimal? requested) => UnitRegisterLine.Cancel(
            _fund, DealingFixtures.AccountOf(A), Monday, units, SettingsWith(_fund, 2), Monday, [held],
            new UnitRegisterSource(UnitRegisterLineReason.Redemption, 402, 502) { RequestedUnits = requested }, At);

        Should.NotThrow(() => Cancelled(3.4567m, 3.4567m)).SignedUnits.ShouldBe(-3.4567m);

        foreach (var requested in new decimal?[] { null, 3.45m, 3.4568m })
        {
            Should.Throw<DomainException>(() => Cancelled(3.4567m, requested)).Message.ShouldBe("Units must be above 0, with at most 2 decimal places.");
        }
    }

    // --- The ledger (R23) ---

    [Test]
    public void ACancellationForTax_ReleasesCost_AndMovesNoCash()
    {
        var line = LineOf(A);

        var posted = Transaction.PostUnitCancellation(
            DealingFixtures.AccountOf(A), line, Unit, Monday, 1.0420m, 165.4511m, At, currentQuantity: 400_000m, currentCost: 400_000m);

        (posted.TenantId, posted.Type, posted.BookedAt, posted.Memo, posted.Reference)
            .ShouldBe((DealingFixtures.TenantId, TransactionType.UnitCancellation, At, "PIE tax", null));
        posted.Source.ShouldBe(TransactionSource.FundTax(line.PublicId));
        posted.CashLegs.ShouldBeEmpty();
        var units = posted.SecurityLegs.ShouldHaveSingleItem();
        (units.AccountId, units.InstrumentId, units.Quantity, units.CostAmount, units.CostCurrency).ShouldBe((A, Unit, -165.4511m, -165.4511m, "NZD"));
        var detail = posted.UnitDealingDetail.ShouldNotBeNull();
        (detail.ManagedFundId, detail.PricingDay, detail.UnitPrice, detail.Units).ShouldBe((DealingFixtures.FundId, Monday, 1.0420m, 165.4511m));
        posted.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<TransactionPosted>();
    }

    [Test]
    public void AnIssueForATaxCredit_CostsNothing()
    {
        var line = LineOf(B);

        var posted = Transaction.PostUnitIssue(DealingFixtures.AccountOf(B), line, Unit, Monday, 1.0420m, 9.4721m, At);

        (posted.Type, posted.Memo, posted.Source).ShouldBe((TransactionType.UnitIssue, "PIE tax credit", TransactionSource.FundTax(line.PublicId)));
        posted.CashLegs.ShouldBeEmpty();
        var units = posted.SecurityLegs.ShouldHaveSingleItem();
        (units.AccountId, units.Quantity, units.CostAmount).ShouldBe((B, 9.4721m, 0m));
        posted.UnitDealingDetail.ShouldNotBeNull().PricingDay.ShouldBe(Monday);
    }

    [Test]
    public void TheUnitsOfATaxLine_ArePostedOnItsOwnAccount_AndNeverMoreThanItHolds()
    {
        Should.Throw<DomainException>(() => Transaction.PostUnitIssue(DealingFixtures.AccountOf(A), LineOf(B), Unit, Monday, 1.0420m, 1m, At));
        Should.Throw<DomainException>(() => Transaction.PostUnitCancellation(
            DealingFixtures.AccountOf(B), LineOf(A), Unit, Monday, 1.0420m, 1m, At, 10m, 10m));
        Should.Throw<DomainException>(() => Transaction.PostUnitCancellation(
            DealingFixtures.AccountOf(A), LineOf(A), Unit, Monday, 1.0420m, 11m, At, 10m, 10m));
    }

    [Test]
    public void TheUnitsOfATaxLine_AreNotReversed()
    {
        foreach (var posted in new[]
                 {
                     Transaction.PostUnitIssue(DealingFixtures.AccountOf(B), LineOf(B), Unit, Monday, 1.0420m, 9.4721m, At),
                     Transaction.PostUnitCancellation(DealingFixtures.AccountOf(A), LineOf(A), Unit, Monday, 1.0420m, 165.4511m, At, 400_000m, 400_000m)
                 })
        {
            Should.Throw<DomainException>(() => posted.Reverse(TransactionSource.Manual, At, new Dictionary<int, decimal>()))
                .Message.ShouldBe("A cancellation or an issue of units for tax is corrected by its fund.");
        }
    }

    [Test]
    public void TheSourceOfTheTax_NeedsAnId()
    {
        var id = Guid.NewGuid();
        (TransactionSource.FundTax(id).Kind, TransactionSource.FundTax(id).PublicId).ShouldBe((TransactionSourceKind.FundTax, id));
        Should.Throw<DomainException>(() => TransactionSource.FundTax(Guid.Empty));
    }
}
