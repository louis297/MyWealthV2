using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Fund-dealing R35: the deals whose money the bank has not moved yet, and the open dealing settlements of a run.</summary>
public class BankReconciliationDealingTests
{
    private static readonly DateTimeOffset At = new(2027, 2, 18, 13, 5, 0, TimeSpan.Zero);

    /// <summary>13,395.06 credited to the seller of units and 5,000.00 taken from the buyer, both dealt and not paid yet.</summary>
    [Test]
    public void DealsThatAreNotPaid_AreTiming_WithTheOppositeSign_AndTheRunAgrees()
    {
        var run = Compute(Inputs(bank: 50_000m, custodial: 58_395.06m) with { UnsettledUnitDeals = 8_395.06m, UnsettledUnitDealsCount = 2 });

        run.Status.ShouldBe(BankReconciliationStatus.Agreed);
        run.Items.Select(item => (item.Kind, item.Class, item.Amount, item.Count))
            .ShouldBe([(ReconciliationItemKind.UnitDealingUnsettled, ReconciliationItemClass.Timing, -8_395.06m, 2)]);
        run.Items.Sum(item => item.Amount).ShouldBe(run.Difference!.Value);
    }

    [Test]
    public void TheOpenDealingSettlements_AreRecorded_AndAreNotItems()
    {
        var run = Compute(Inputs(bank: 5_000m, custodial: 5_000m) with { OpenDealingSettlementsCount = 2, OpenDealingSettlementsAmount = 18_395.06m });
        var noBalance = Compute(Inputs(bank: null, custodial: 5_000m) with { OpenDealingSettlementsCount = 1, OpenDealingSettlementsAmount = 990m });

        (run.OpenDealingSettlementsCount, run.OpenDealingSettlementsAmount, run.Items.Count).ShouldBe((2, 18_395.06m, 0));
        (noBalance.OpenDealingSettlementsCount, noBalance.OpenDealingSettlementsAmount).ShouldBe((1, 990m));
    }

    private static BankReconciliation Compute(ReconciliationInputs inputs) =>
        BankReconciliation.Compute(inputs, ReconciliationTrigger.Scheduled, null, At);

    private static ReconciliationInputs Inputs(decimal? bank, decimal custodial) => new()
    {
        TenantId = 3,
        ClientMoneyAccountId = 40,
        Currency = "NZD",
        StatementBalance = bank,
        BalanceAt = bank is null ? null : At,
        OpeningBalance = bank is null ? null : 0m,
        StatementLinesTotal = bank ?? 0m,
        CustodialCash = custodial
    };
}
