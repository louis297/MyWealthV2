using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Customer-performance R13, R15, R17: a leg with no value, in a currency that is not folded on its day.</summary>
public class AccountReturnNoValueTests
{
    private static IReadOnlyList<ReturnFlow> Unvalued(Guid transactionId, LegEffect effect) =>
        Flows.Select(flow => flow.TransactionId == transactionId && flow.Effect == effect ? flow with { Amount = null } : flow).ToList();

    private static ReturnFlow Extra(LegEffect effect, decimal amount, TransactionType type) =>
        Leg(Jun(23), 10, U1, "USD", effect, amount, null, Guid.NewGuid(), type);

    [Test]
    public void AnExternalFlowWithNoValue_LeavesThePeriodWithoutAReturn()
    {
        var result = Compute(Jun(15), Jul(5), Unvalued(T5, LegEffect.Flow));

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.FlowNotValued);
        (result.MoneyWeightedNet.Status, result.MoneyWeightedGross.Status).ShouldBe((ReturnStatus.FlowNotValued, ReturnStatus.FlowNotValued));
        // Account-performance R23: money in and money out need every flow valued.
        (result.Amounts.MoneyIn, result.Amounts.MoneyOut, result.Amounts.Gain).ShouldBe((null, null, null));
        result.Days.Single(day => day.Date == Jun(22)).MoneyIn.ShouldBeNull();
    }

    [Test]
    public void AnAdvisoryFeeWithNoValue_LeavesThePeriodWithoutAReturn_NetToo()
    {
        var result = Compute(Jun(15), Jul(5), Unvalued(T8, LegEffect.AdvisoryFee));

        result.TimeWeighted.Status.ShouldBe(ReturnStatus.FlowNotValued);
        (result.MoneyWeightedNet.Status, result.MoneyWeightedGross.Status).ShouldBe((ReturnStatus.FlowNotValued, ReturnStatus.FlowNotValued));
        (result.Amounts.AdvisoryFees, result.Amounts.Gain, result.Amounts.GainBeforeAdvisoryFees).ShouldBe((null, 1_501.58m, null));
        result.Amounts.Fees.ShouldBeNull();
        result.Days.Single(day => day.Date == Jul(2)).AdvisoryFee.ShouldBeNull();
        result.Days.Single(day => day.Date == Jul(1)).AdvisoryFee.ShouldBe(0.00m);
    }

    [Test]
    public void ATradeFeeWithNoValue_LeavesItsSumWithout_AndTheReturnsStand()
    {
        var result = Compute(Jun(15), Jul(5), Unvalued(T4, LegEffect.TradeFee));

        result.Amounts.TradeFees.ShouldBeNull();
        result.Amounts.Fees.ShouldBeNull();
        result.TimeWeighted.Status.ShouldBe(ReturnStatus.Ok);
        result.TimeWeighted.Net.ReturnPercent.ShouldBe(2.4703m);
        result.MoneyWeightedNet.ReturnPercent.ShouldBe(2.4664m);
        (result.Amounts.MoneyIn, result.Amounts.Gain).ShouldBe((63_460.00m, 1_501.58m));
    }

    [TestCase(LegEffect.Income, TransactionType.Dividend, 50.00)]
    [TestCase(LegEffect.ForeignTax, TransactionType.Dividend, -7.50)]
    public void AnIncomeOrAForeignTaxLegWithNoValue_LeavesItsSumWithout(LegEffect effect, TransactionType type, decimal amount)
    {
        var result = Compute(Jun(15), Jul(5), [.. Flows, Extra(effect, amount, type)]);

        var amounts = result.Amounts;
        (effect == LegEffect.Income ? amounts.Income : amounts.ForeignTax).ShouldBeNull();
        (effect == LegEffect.Income ? amounts.ForeignTax : amounts.Income).ShouldBe(0.00m);
        result.TimeWeighted.Status.ShouldBe(ReturnStatus.Ok);
        result.TimeWeighted.Net.ReturnPercent.ShouldBe(2.4703m);
    }

    [Test]
    public void AWithholdingTaxLegWithNoValue_LeavesItsSumWithout_AndThePeriodWithoutAReturn()
    {
        var result = Compute(Jun(15), Jul(5), [.. Flows, Extra(LegEffect.WithholdingTax, -16.50m, TransactionType.Dividend)]);

        result.Amounts.WithholdingTax.ShouldBeNull();
        result.TimeWeighted.Status.ShouldBe(ReturnStatus.FlowNotValued);
    }
}
