using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundChargeFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund charges R13 to R17 (docs/features/fund-charges.md): the accrual row of a management fee and of an
/// expense.</summary>
public class FundChargeAccrualTests
{
    private static readonly DateOnly Tuesday = First.AddDays(1);
    private static readonly DateTimeOffset At = new(2027, 3, 4, 13, 0, 30, TimeSpan.Zero);

    [Test]
    public void TheFeeOfADay_IsOnTheAssetsOfItsFundValuation_WithTheRateItUsed()
    {
        var row = FundChargeAccrual.ForManagementFee(Valuation(Tuesday, 1_100_000.00m), Rate(), At)!;

        (row.TenantId, row.ManagedFundId, row.Date, row.Kind).ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId, Tuesday, FundChargeKind.ManagementFee));
        (row.Base, row.RatePercent, row.ManagementFeeRateId, row.FundExpenseId).ShouldBe((1_100_000.00m, 1m, RateId, null));
        (row.Amount, row.Complete, row.AccruedAt).ShouldBe((30.13698630m, true, At));
    }

    [Test]
    public void ARateOf0_AndAssetsOf0_HaveNoRow()
    {
        FundChargeAccrual.ForManagementFee(Valuation(Tuesday, 1_100_000.00m), Rate(0m), At).ShouldBeNull();
        FundChargeAccrual.ForManagementFee(Valuation(Tuesday, 0m), Rate(), At).ShouldBeNull();
    }

    [Test]
    public void AnIncompleteDay_IsAccruedOnWhatWasCounted_AndMarked()
    {
        var valuation = Valuation(Tuesday, 1_095_000.00m, complete: false);

        var fee = FundChargeAccrual.ForManagementFee(valuation, Rate(), At)!;
        (fee.Amount, fee.Complete).ShouldBe((30m, false));
        FundChargeAccrual.ForExpense(valuation, Expense(), At).Complete.ShouldBeTrue();
    }

    [Test]
    public void AnExpense_AccruesItsDailyAmount_WhateverTheAssets()
    {
        var row = FundChargeAccrual.ForExpense(Valuation(Tuesday, 0m), Expense(), At);

        (row.Kind, row.FundExpenseId, row.Amount).ShouldBe((FundChargeKind.Expense, ExpenseId, 20.00000000m));
        (row.Base, row.RatePercent, row.ManagementFeeRateId, row.Complete, row.Date).ShouldBe((null, null, null, true, Tuesday));
    }

    [Test]
    public void AnExpenseThatDoesNotAccrueOnTheDay_OrIsOfAnotherFund_IsRefused()
    {
        Should.Throw<DomainException>(() => FundChargeAccrual.ForExpense(Valuation(First.AddDays(-1), 10m), Expense(), At));
        Should.Throw<DomainException>(() => FundChargeAccrual.ForExpense(Valuation(Tuesday, 10m), Expense(approved: false), At));
        Should.Throw<DomainException>(() => FundChargeAccrual.ForExpense(
            Valuation(Tuesday, 10m), Expense(fund: DealingFixtures.Fund(id: 99)), At));
    }

    [Test]
    public void ARateOfAnotherFund_OrOfALaterDay_IsRefused()
    {
        var other = ManagementFeeRate.From(DealingFixtures.Fund(id: 99), First, 1m, First.AddDays(-1));

        Should.Throw<DomainException>(() => FundChargeAccrual.ForManagementFee(Valuation(Tuesday, 10_000m), other, At));
        Should.Throw<DomainException>(() => FundChargeAccrual.ForManagementFee(Valuation(First.AddDays(-1), 10_000m), Rate(), At));
    }
}
