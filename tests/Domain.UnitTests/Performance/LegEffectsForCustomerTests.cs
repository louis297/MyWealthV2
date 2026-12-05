using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Customer-performance R11: a transfer or a conversion between two Custodial accounts of one Customer is an
/// internal movement and no flow; every other leg keeps the effect it has to an account.</summary>
public class LegEffectsForCustomerTests
{
    [TestCase(TransactionType.InternalTransfer)]
    [TestCase(TransactionType.FxConversion)]
    public void AFlowLeg_OfATransferOrAConversion_WithItsOtherLegOnTheCustomer_IsInternal(TransactionType type) =>
        LegEffects.ForCustomer(LegEffect.Flow, type, otherLegOnCustomer: true).ShouldBe(LegEffect.Internal);

    [TestCase(TransactionType.InternalTransfer)]
    [TestCase(TransactionType.FxConversion)]
    public void AFlowLeg_OfATransferOrAConversion_WithItsOtherLegElsewhere_StaysAFlow(TransactionType type) =>
        LegEffects.ForCustomer(LegEffect.Flow, type, otherLegOnCustomer: false).ShouldBe(LegEffect.Flow);

    [TestCase(TransactionType.InternalTransfer)]
    [TestCase(TransactionType.FxConversion)]
    public void AReversal_IsReadByItsOriginalsType(TransactionType original)
    {
        // The caller passes the original's type for a Reversal; the Reversal's own type is never internal.
        LegEffects.ForCustomer(LegEffect.Flow, original, otherLegOnCustomer: true).ShouldBe(LegEffect.Internal);
        LegEffects.ForCustomer(LegEffect.Flow, TransactionType.Reversal, otherLegOnCustomer: true).ShouldBe(LegEffect.Flow);
    }

    [Test]
    public void EveryOtherType_KeepsItsEffect([Values] TransactionType type, [Values] bool otherLegOnCustomer)
    {
        if (type is TransactionType.InternalTransfer or TransactionType.FxConversion)
        {
            return;
        }

        LegEffects.ForCustomer(LegEffect.Flow, type, otherLegOnCustomer).ShouldBe(LegEffect.Flow);
    }

    [Test]
    public void EveryOtherEffect_IsUnchanged(
        [Values(LegEffect.None, LegEffect.WithholdingTax, LegEffect.AdvisoryFee, LegEffect.TradeFee, LegEffect.Income, LegEffect.ForeignTax)]
        LegEffect effect,
        [Values(TransactionType.InternalTransfer, TransactionType.FxConversion, TransactionType.TransferIn)] TransactionType type) =>
        LegEffects.ForCustomer(effect, type, otherLegOnCustomer: true).ShouldBe(effect);

    [Test]
    public void AnInternalLeg_IsAnExternalFlowInNoFigure()
    {
        LegEffects.IsExternal(LegEffect.Internal, gross: false).ShouldBeFalse();
        LegEffects.IsExternal(LegEffect.Internal, gross: true).ShouldBeFalse();
    }
}
