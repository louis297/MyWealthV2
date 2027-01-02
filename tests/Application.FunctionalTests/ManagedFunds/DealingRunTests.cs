using System.Net;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R13 to R20 and R22 (docs/features/fund-dealing.md): the valuation run deals the instructions of a
/// pricing day right after the price of the day is settled, and before the next day is valued.</summary>
[Parallelizable]
public class DealingRunTests : TestBase
{
    [Test]
    public async Task TheInstructionsOfADay_AreDealtAtItsPrice_AndCountFromTheNextDay()
    {
        var world = await DealingWorld.CreateAsync(new { priceMoveLimitPercent = 10m }, cash: 20_000m);
        var second = await world.Units.OpenHolderAsync("Second");
        await FundUnitDb.IssueAsync(world.FundId, second, Monday, 40_000m);
        await world.Units.ChangeAsync(1, 124_864m);
        var application = await DealingDb.ApplyAsync(world.FundId, world.CashId, 10_000m, Day(1));
        var units = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 12_345.6789m, Day(1));
        var amount = await DealingDb.RedeemAsync(world.FundId, second, RedemptionForm.Amount, 5_000m, Day(1));
        var later = await DealingDb.ApplyAsync(world.FundId, world.CashId, 100m, Day(2));
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var run = await world.Units.RunAsync(1);

        (run.InstructionsDealt, run.InstructionsRejected, run.FundsProcessed, run.FundsFailed).ShouldBe((3, 0, 1, 0));
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(1), Day(1), Day(1)));
        (await DealingHttp.FindAsync(later)).Status.ShouldBe(DealingInstructionStatus.Waiting);

        var unitId = (await FundUnitDb.UnitAsync(world.FundId)).Id;
        var lines = (await DealingDb.LinesAsync(world.FundId)).TakeLast(3).ToList();
        foreach (var (id, line, type, dealtUnits, money) in new[]
                 {
                     (application, lines[0], TransactionType.UnitIssue, 9_245.5621m, 10_000m),
                     (units, lines[1], TransactionType.UnitCancellation, 12_345.6789m, 13_353.08m),
                     (amount, lines[2], TransactionType.UnitCancellation, 4_622.7811m, 5_000m)
                 })
        {
            var dealt = await DealingHttp.FindAsync(id);
            (dealt.Status, dealt.Units, dealt.Price, dealt.Amount, dealt.AllUnits).ShouldBe((DealingInstructionStatus.Dealt, dealtUnits, 1.0816m, money, false));
            dealt.DealtAt!.Value.ShouldBeGreaterThan(before);

            // R20, R21: booked at the time of the deal, with the pricing day in its detail.
            var sign = type == TransactionType.UnitIssue ? 1 : -1;
            var transaction = await DealingDb.TransactionAsync(dealt);
            (transaction.Type, transaction.SourceKind, transaction.SourcePublicId, transaction.BookedAt, transaction.CreatedBy)
                .ShouldBe((type, TransactionSourceKind.DealingInstruction, id, dealt.DealtAt.Value, "system"));
            transaction.CashLegs.ShouldHaveSingleItem().Amount.ShouldBe(-sign * money);
            var leg = transaction.SecurityLegs.ShouldHaveSingleItem();
            (leg.InstrumentId, leg.Quantity).ShouldBe((unitId, sign * dealtUnits));
            var detail = transaction.UnitDealingDetail!;
            (detail.ManagedFundId, detail.PricingDay, detail.UnitPrice, detail.Units).ShouldBe((dealt.ManagedFundId, Day(1), 1.0816m, dealtUnits));

            // R19: one line, dated on the pricing day.
            (line.Id, line.Date, line.SignedUnits, line.DealingInstructionId, line.TransactionId)
                .ShouldBe((dealt.UnitRegisterLineId!.Value, Day(1), sign * dealtUnits, dealt.Id, transaction.Id));
            line.Reason.ShouldBe(sign == 1 ? UnitRegisterLineReason.Application : UnitRegisterLineReason.Redemption);
        }

        // R15, R16: the holding has the cost of a buy and gives up that of a sell. Nothing is reserved any more but the later one.
        var issued = (await DealingDb.HoldingAsync(world.CashId))!;
        (issued.Quantity, issued.CostAmount).ShouldBe((9_245.5621m, 10_000m));
        var left = (await DealingDb.HoldingAsync(world.HolderId))!;
        (left.Quantity, left.CostAmount).ShouldBe((987_654.3211m, 987_654.3211m));
        (await world.ReservedAsync(world.CashId)).Cash.ShouldBe(100m);
        (await CustodialHttp.CashBalanceAsync(world.Admin, world.CashId)).ShouldBe(10_000m);
        (await CustodialHttp.CashBalanceAsync(world.Admin, world.HolderId)).ShouldBe(13_353.08m);

        // The units are on issue at the end of the day, so the next day divides by them, and the register agrees.
        (await world.Units.RunAsync(2)).InstructionsDealt.ShouldBe(1);
        var next = (await FundUnitDb.PricesAsync(world.FundId))[^1];
        (next.Date, next.Status, next.UnitsOnIssue).ShouldBe((Day(2), UnitPriceStatus.Published, 1_032_277.1021m));
        (await DealingHttp.FindAsync(later)).Price.ShouldBe(next.Price);
    }

    /// <summary>R13, R14: nothing is dealt while a price is held, and the decision alone deals nothing. The next run deals
    /// first, also when it has no day to value.</summary>
    [Test]
    public async Task WhileAPriceIsHeld_InstructionsWait_AndTheNextRunAfterTheDecisionDealsThem()
    {
        var world = await DealingWorld.CreateAsync();
        await world.Units.ChangeAsync(1, 60_000m);
        var first = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        var second = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(2));

        var held = await world.Units.RunAsync(2);
        (held.FundsWaiting, held.InstructionsDealt).ShouldBe((1, 0));
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(1), Monday, Monday));

        (await FundUnitHttp.DecideAsync(world.Admin, world.FundId, Day(1), "release", new { reason = "The market moved." })).IsSuccessStatusCode.ShouldBeTrue();
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(1), Day(1), Monday));
        (await DealingHttp.FindAsync(first)).Status.ShouldBe(DealingInstructionStatus.Waiting);

        var behind = await world.Units.RunAsync(1);
        (behind.FundsProcessed, behind.FundDaysValued, behind.InstructionsDealt).ShouldBe((1, 0, 1));
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(1), Day(1), Day(1)));
        (await DealingHttp.FindAsync(first)).Price.ShouldBe(1.06m);
        (await DealingHttp.FindAsync(second)).Status.ShouldBe(DealingInstructionStatus.Waiting);

        (await world.Units.RunAsync(2)).InstructionsDealt.ShouldBe(1);
        (await DealingHttp.FindAsync(second)).Price.ShouldBe((await FundUnitDb.PricesAsync(world.FundId))[^1].Price);
    }

    /// <summary>R18: a day that a TenantAdmin passed over.</summary>
    [Test]
    public async Task ADayPassedOver_MovesItsInstructionsToTheNextPricingDay()
    {
        var world = await DealingWorld.CreateAsync();
        await world.Units.ChangeAsync(1, 60_000m);
        await world.Units.ChangeAsync(2, -50_000m);
        var id = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await world.Units.RunAsync(1);
        (await FundUnitHttp.DecideAsync(world.Admin, world.FundId, Day(1), "pass", new { reason = "The value is wrong." })).IsSuccessStatusCode.ShouldBeTrue();

        var moved = await world.Units.RunAsync(1);

        (moved.InstructionsDealt, moved.InstructionsRejected).ShouldBe((0, 0));
        var waiting = await DealingHttp.FindAsync(id);
        (waiting.Status, waiting.PricingDay, waiting.FirstPricingDay, waiting.CutOffAt)
            .ShouldBe((DealingInstructionStatus.Waiting, Day(2), Day(1), FundValuationDb.At(Day(1))));
        (await world.ReservedAsync(world.CashId)).Cash.ShouldBe(1_000m);

        await world.Units.RunAsync(2);
        var dealt = await DealingHttp.FindAsync(id);
        (dealt.Status, dealt.Price).ShouldBe((DealingInstructionStatus.Dealt, 1.01m));
    }

    /// <summary>R18: a day that is no pricing day any more, here a Saturday.</summary>
    [Test]
    public async Task ADayThatIsNotAPricingDay_MovesItsInstructionsOn()
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.All, null, Day(5));

        await world.Units.RunAsync(6);

        var waiting = await DealingHttp.FindAsync(id);
        (waiting.Status, waiting.PricingDay, waiting.FirstPricingDay).ShouldBe((DealingInstructionStatus.Waiting, Day(7), Day(5)));
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(6), Day(6), Day(6)));
    }

    /// <summary>R16: a firm that lowers its unit decimals from the very pricing day that a redemption waits for, or from the day it is
    /// moved on to, still redeems the units that were asked for, and the fund goes on.</summary>
    [TestCase(1)]
    [TestCase(5)]
    public async Task ARedemptionByUnits_IsDealtAsAsked_WithFewerDecimals(int day)
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 12_345.6789m, Day(day));
        // Day 5 is a Saturday: what waits for it moves on to the Monday, day 7.
        var dealtOn = day == 5 ? 7 : day;
        await FundUnitDb.AddUnitDecimalsAsync(world.FundId, Day(dealtOn), 2);

        var run = await world.Units.RunAsync(dealtOn);

        (run.FundsFailed, run.InstructionsDealt).ShouldBe((0, 1));
        var dealt = await DealingHttp.FindAsync(id);
        (dealt.Status, dealt.PricingDay, dealt.Units, dealt.AllUnits).ShouldBe((DealingInstructionStatus.Dealt, Day(dealtOn), 12_345.6789m, false));
        (await DealingDb.LinesAsync(world.FundId))[^1].SignedUnits.ShouldBe(-12_345.6789m);
        (await DealingDb.HoldingAsync(world.HolderId))!.Quantity.ShouldBe(987_654.3211m);
        (await world.Units.RunAsync(dealtOn + 1)).FundsFailed.ShouldBe(0);
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(dealtOn + 1), Day(dealtOn + 1), Day(dealtOn + 1)));
    }

    /// <summary>R17: nothing is posted, the reservation is released, and it is not tried again.</summary>
    [Test]
    public async Task AnInstructionWithNoUnitToMove_IsRejected()
    {
        var world = await DealingWorld.CreateAsync(new { unitDecimals = 0 });
        var tooSmall = await DealingDb.ApplyAsync(world.FundId, world.CashId, 0.50m, Day(1));
        var nothing = await DealingDb.RedeemAsync(world.FundId, world.CashId, RedemptionForm.All, null, Day(1));
        var (transactions, lines) = (await CustodialHttp.TransactionCountAsync(world.CashId), (await DealingDb.LinesAsync(world.FundId)).Count);

        var run = await world.Units.RunAsync(1);

        (run.InstructionsDealt, run.InstructionsRejected, run.FundsFailed).ShouldBe((0, 2, 0));
        foreach (var id in new[] { tooSmall, nothing })
        {
            var rejected = await DealingHttp.FindAsync(id);
            (rejected.Status, rejected.RejectedReason, rejected.DealtAt, rejected.TransactionId)
                .ShouldBe((DealingInstructionStatus.Rejected, DealingRejectedReason.NoUnits, null, null));
        }

        (await world.ReservedAsync(world.CashId)).Cash.ShouldBe(0m);
        (await CustodialHttp.TransactionCountAsync(world.CashId)).ShouldBe(transactions);
        (await DealingDb.LinesAsync(world.FundId)).Count.ShouldBe(lines);
        (await world.Units.RunAsync(2)).InstructionsRejected.ShouldBe(0);
    }

    /// <summary>R15: who may invest was decided when the instruction was entered.</summary>
    [Test]
    public async Task AnApplication_IsDealt_WhenItsCustomerIsRestrictedAndDisabledSince()
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1));
        await RestrictionHttp.RestrictAsync(world.Admin, world.Fund.People.Customer.PublicId);
        await BankFeedHttp.SetCustomerDisabledAsync(world.Fund.People.Customer.Id, disabled: true);

        (await world.Units.RunAsync(1)).InstructionsDealt.ShouldBe(1);

        (await DealingHttp.FindAsync(id)).Status.ShouldBe(DealingInstructionStatus.Dealt);
    }

    /// <summary>R22: the fund stops at the instruction that failed, and the next run goes on there.</summary>
    [Test]
    public async Task AFailure_StopsTheFundAtThatInstruction()
    {
        var world = await DealingWorld.CreateAsync();
        var ids = new List<Guid>();
        for (var number = 0; number < 3; number++)
        {
            ids.Add(await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1)));
        }

        var transactions = await CustodialHttp.TransactionCountAsync(world.CashId);

        var failed = await DealingDb.RunFailingAsync(world.Fund.Tenant.Id, Day(2), ids[1]);

        (failed.FundsProcessed, failed.FundsFailed, failed.FundDaysValued, failed.InstructionsDealt).ShouldBe((1, 1, 1, 1));
        (await StatusesAsync(ids)).ShouldBe([DealingInstructionStatus.Dealt, DealingInstructionStatus.Waiting, DealingInstructionStatus.Waiting]);
        (await CustodialHttp.TransactionCountAsync(world.CashId)).ShouldBe(transactions + 1);
        (await DealingDb.HoldingAsync(world.CashId))!.Quantity.ShouldBe(1_000m);
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(1), Day(1), Monday));

        var again = await world.Units.RunAsync(2);

        (again.FundsFailed, again.FundDaysValued, again.InstructionsDealt).ShouldBe((0, 1, 2));
        (await StatusesAsync(ids)).ShouldAllBe(status => status == DealingInstructionStatus.Dealt);
        (await DealingDb.HoldingAsync(world.CashId))!.Quantity.ShouldBe(3_000m);
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((Day(2), Day(2), Day(2)));
    }

    /// <summary>R21: neither Transaction of a deal is reversed by hand.</summary>
    [Test]
    public async Task TheTransactionOfADeal_IsNotReversedByHand()
    {
        var world = await DealingWorld.CreateAsync();
        var id = await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 10m, Day(1));
        (await world.Units.RunAsync(1)).InstructionsDealt.ShouldBe(1);

        var issue = (await DealingDb.LinesAsync(world.FundId))[0].TransactionId;
        var cancellation = (await DealingHttp.FindAsync(id)).TransactionId!.Value;
        foreach (var transaction in new[] { issue, cancellation })
        {
            await FundHttp.ShouldRefuseAsync(
                await CustodialHttp.ReverseAsync(world.Admin, await DealingDb.TransactionIdAsync(transaction)), "",
                "An issue or a cancellation of units is corrected by its fund.");
        }
    }

    private static async Task<List<DealingInstructionStatus>> StatusesAsync(IEnumerable<Guid> ids)
    {
        var statuses = new List<DealingInstructionStatus>();
        foreach (var id in ids)
        {
            statuses.Add((await DealingHttp.FindAsync(id)).Status);
        }

        return statuses;
    }
}
