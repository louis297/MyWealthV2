using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Account-performance R7, R8, R10, R11: what each leg is to a return, row by row of the table of R7.</summary>
public class LegEffectsTests
{
    [TestCase(TaxKind.Rwt, LegEffect.WithholdingTax)]
    [TestCase(TaxKind.Nrwt, LegEffect.WithholdingTax)]
    [TestCase(TaxKind.ForeignWithholding, LegEffect.ForeignTax)]
    public void ATaxLeg_IsByItsKind(TaxKind kind, LegEffect expected)
    {
        LegEffects.OfCash(TransactionType.Interest, CashLegRole.Tax, kind, null, null).ShouldBe(expected);
        LegEffects.OfCash(TransactionType.Dividend, CashLegRole.Tax, kind, null, null).ShouldBe(expected);
    }

    [Test]
    public void AFeeLeg_IsAdvisoryOrTradeFee_ByItsKind()
    {
        LegEffects.OfCash(TransactionType.Fee, CashLegRole.Fee, null, FeeKind.Advisory, null).ShouldBe(LegEffect.AdvisoryFee);
        LegEffects.OfCash(TransactionType.Buy, CashLegRole.Fee, null, FeeKind.Brokerage, null).ShouldBe(LegEffect.TradeFee);
        LegEffects.OfCash(TransactionType.Sell, CashLegRole.Fee, null, FeeKind.Brokerage, null).ShouldBe(LegEffect.TradeFee);
    }

    [Test]
    public void AFeeLeg_OfAnUnknownKind_IsNone()
    {
        LegEffects.OfCash(TransactionType.Fee, CashLegRole.Fee, null, (FeeKind)99, null).ShouldBe(LegEffect.None);
        LegEffects.OfCash(TransactionType.Fee, CashLegRole.Fee, null, null, null).ShouldBe(LegEffect.None);
    }

    [TestCase(TransactionType.Interest)]
    [TestCase(TransactionType.Dividend)]
    public void APrincipalLeg_OfIncome_IsIncome(TransactionType type) =>
        LegEffects.OfCash(type, CashLegRole.Principal, null, null, null).ShouldBe(LegEffect.Income);

    [TestCase(TransactionType.TransferIn)]
    [TestCase(TransactionType.TransferOut)]
    [TestCase(TransactionType.Opening)]
    [TestCase(TransactionType.CloseOut)]
    [TestCase(TransactionType.InternalTransfer)]
    [TestCase(TransactionType.FxConversion)]
    public void APrincipalLeg_OfMoneyFromOutside_IsAFlow(TransactionType type) =>
        LegEffects.OfCash(type, CashLegRole.Principal, null, null, null).ShouldBe(LegEffect.Flow);

    [TestCase(AdjustmentReason.EntryError, LegEffect.Flow)]
    [TestCase(AdjustmentReason.ReconciliationBreak, LegEffect.Flow)]
    [TestCase(AdjustmentReason.Other, LegEffect.Flow)]
    [TestCase(AdjustmentReason.CorporateAction, LegEffect.None)]
    public void ACashAdjustment_IsAFlow_UnlessItIsACorporateAction(AdjustmentReason reason, LegEffect expected) =>
        LegEffects.OfCash(TransactionType.Adjustment, CashLegRole.Principal, null, null, reason).ShouldBe(expected);

    [TestCase(TransactionType.Buy)]
    [TestCase(TransactionType.Sell)]
    [TestCase(TransactionType.StockIn)]
    [TestCase(TransactionType.Fee)]
    [TestCase(TransactionType.Split)]
    [TestCase(TransactionType.UnitIssue)]
    [TestCase(TransactionType.UnitCancellation)]
    public void APrincipalLeg_OfAnyOtherType_IsNone(TransactionType type) =>
        LegEffects.OfCash(type, CashLegRole.Principal, null, null, null).ShouldBe(LegEffect.None);

    [Test]
    public void AReinvestmentLeg_IsNone() =>
        LegEffects.OfCash(TransactionType.Dividend, CashLegRole.Reinvestment, null, null, null).ShouldBe(LegEffect.None);

    [TestCase(TransactionType.StockIn)]
    [TestCase(TransactionType.StockOut)]
    [TestCase(TransactionType.OpeningHoldings)]
    public void ASecurityLeg_OfSharesFromOutside_IsAFlow(TransactionType type)
    {
        LegEffects.OfSecurity(type, null, 100m).ShouldBe(LegEffect.Flow);
        LegEffects.OfSecurity(type, null, -100m).ShouldBe(LegEffect.Flow);
    }

    [TestCase(TransactionType.StockIn)]
    [TestCase(TransactionType.OpeningHoldings)]
    public void ASecurityLeg_WithAQuantityOf0_IsNone(TransactionType type) =>
        LegEffects.OfSecurity(type, null, 0m).ShouldBe(LegEffect.None);

    [TestCase(AdjustmentReason.EntryError, LegEffect.Flow)]
    [TestCase(AdjustmentReason.ReconciliationBreak, LegEffect.Flow)]
    [TestCase(AdjustmentReason.Other, LegEffect.Flow)]
    [TestCase(AdjustmentReason.CorporateAction, LegEffect.None)]
    public void ASecurityAdjustment_IsAFlow_UnlessItIsACorporateAction(AdjustmentReason reason, LegEffect expected) =>
        LegEffects.OfSecurity(TransactionType.Adjustment, reason, 5m).ShouldBe(expected);

    [Test]
    public void ASecurityAdjustment_OfTheCostAlone_IsNone() =>
        LegEffects.OfSecurity(TransactionType.Adjustment, AdjustmentReason.EntryError, 0m).ShouldBe(LegEffect.None);

    [TestCase(TransactionType.Buy)]
    [TestCase(TransactionType.Sell)]
    [TestCase(TransactionType.Dividend)]
    [TestCase(TransactionType.Split)]
    [TestCase(TransactionType.Bonus)]
    [TestCase(TransactionType.Scrip)]
    [TestCase(TransactionType.UnitIssue)]
    [TestCase(TransactionType.UnitCancellation)]
    public void ASecurityLeg_OfAnyOtherType_IsNone(TransactionType type) =>
        LegEffects.OfSecurity(type, null, 100m).ShouldBe(LegEffect.None);

    /// <summary>Fund-tax R31: the units are the tax of the unit holder, which the fund pays for them. Units that anything else moved are
    /// exchanged for money or replace what was lost.</summary>
    [TestCase(TransactionType.UnitCancellation, -165.4511)]
    [TestCase(TransactionType.UnitIssue, 40.3071)]
    public void UnitsThatTaxMoved_AreWithholdingTax(TransactionType type, double quantity)
    {
        LegEffects.OfSecurity(type, null, (decimal)quantity, TransactionSourceKind.FundTax).ShouldBe(LegEffect.WithholdingTax);
        LegEffects.OfSecurity(type, null, 0m, TransactionSourceKind.FundTax).ShouldBe(LegEffect.None);
        foreach (var source in new[] { TransactionSourceKind.DealingInstruction, TransactionSourceKind.PricingErrorCompensation })
        {
            LegEffects.OfSecurity(type, null, (decimal)quantity, source).ShouldBe(LegEffect.None);
        }
    }

    [Test]
    public void EveryTransactionType_HasAnEffect_ForEachLegKind()
    {
        // A later type says in its own spec which row it is; every type now gives an answer without throwing.
        foreach (var type in Enum.GetValues<TransactionType>())
        {
            foreach (var role in Enum.GetValues<CashLegRole>())
            {
                Should.NotThrow(() => LegEffects.OfCash(type, role, TaxKind.Rwt, FeeKind.Brokerage, AdjustmentReason.Other));
            }

            Should.NotThrow(() => LegEffects.OfSecurity(type, AdjustmentReason.Other, 1m));
        }
    }

    [Test]
    public void AReversal_IsReadByItsOriginalsType_WithTheSameEffect()
    {
        // R8: the caller passes the original's type; the effect does not depend on the sign of the leg.
        LegEffects.OfCash(TransactionType.TransferIn, CashLegRole.Principal, null, null, null).ShouldBe(LegEffect.Flow);
        LegEffects.OfCash(TransactionType.Dividend, CashLegRole.Tax, TaxKind.Rwt, null, null).ShouldBe(LegEffect.WithholdingTax);
        LegEffects.OfSecurity(TransactionType.StockIn, null, -100m).ShouldBe(LegEffect.Flow);
        LegEffects.OfCash(TransactionType.Reversal, CashLegRole.Principal, null, null, null).ShouldBe(LegEffect.None);
    }

    [TestCase(LegEffect.Flow, true, true)]
    [TestCase(LegEffect.WithholdingTax, true, true)]
    [TestCase(LegEffect.AdvisoryFee, false, true)]
    [TestCase(LegEffect.TradeFee, false, false)]
    [TestCase(LegEffect.Income, false, false)]
    [TestCase(LegEffect.ForeignTax, false, false)]
    [TestCase(LegEffect.None, false, false)]
    public void IsExternal_NetAndGross(LegEffect effect, bool net, bool gross)
    {
        LegEffects.IsExternal(effect, gross: false).ShouldBe(net);
        LegEffects.IsExternal(effect, gross: true).ShouldBe(gross);
    }
}
