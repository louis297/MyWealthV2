using System.Net;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R28 and R32 (docs/features/fund-pricing-errors.md): the money that a fund owes to former unit
/// holders goes from its bank account to the client money account.</summary>
[Parallelizable]
public class PricingErrorMoneyTests : TestBase
{
    private static async Task<DealingSettlement> CompensationAsync(Guid fundId) =>
        (await DealingSettlementDb.OfAsync(fundId)).Where(row => row.Direction == DealingDirection.Compensation).ShouldHaveSingleItem();

    private static async Task<List<Transaction>> PostedAsync(DealingSettlement settlement) =>
        await PricingErrorDb.OfSourceAsync(TransactionSourceKind.DealingSettlement, settlement.PublicId);

    private static async Task ShouldBeUnsettledAsync(DealingWorld world, Guid errorId, decimal unsettled)
    {
        var item = await FundAccountHttp.ItemAsync(world.Admin, world.CashId);
        (Number(item, "unsettledCash"), Number(item, "withdrawableCash")).ShouldBe((unsettled, 1_010m - unsettled));
        var line = (await LinesAsync(world.Admin, world.FundId, errorId, "?remedy=Payment")).ShouldHaveSingleItem();
        Flag(line, "settled").ShouldBe(unsettled == 0m);
    }

    [Test]
    public async Task TheMoneyOfACompensation_LeavesTheFund_AndCanLeaveTheCustomerOnceItArrived()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        var cash = await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId);

        await world.Units.RunAsync(4);

        var settlement = await CompensationAsync(world.FundId);
        (settlement.PricingDay, settlement.Currency.Trim(), settlement.Amount, settlement.Status, settlement.CreatedBy)
            .ShouldBe((FundUnitWorld.Day(4), "NZD", 10m, DealingSettlementStatus.AwaitingPayment, "system"));
        var line = await PricingErrorDb.LineAsync(id, world.CashId);
        (line.Remedy, line.DealingSettlementId).ShouldBe((CompensationRemedy.Payment, settlement.Id));
        var read = (await LinesAsync(world.Admin, world.FundId, id, "?remedy=Payment")).ShouldHaveSingleItem();
        read.GetProperty("dealingSettlementId").GetGuid().ShouldBe(settlement.PublicId);
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        (settlement.PayingAccountId, settlement.ReceivingAccountId).ShouldBe((fundBank.Id, clientMoney.Id));
        var payment = (await DealingSettlementDb.PaymentsAsync(settlement.Id)).ShouldHaveSingleItem();
        (payment.ClientMoneyAccountId, payment.Amount, payment.Reference).ShouldBe((fundBank.Id, 10m, settlement.Reference));
        (await world.ReservedAsync(world.Units.CashAccountId)).Cash.ShouldBe(10m);
        await ShouldBeUnsettledAsync(world, id, 10m);

        await DealingSettlementDb.PayAsync(world, settlement, received: false);

        (await world.ReservedAsync(world.Units.CashAccountId)).Cash.ShouldBe(0m);
        (await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId)).ShouldBe(cash - 10m);
        var posted = (await PostedAsync(settlement)).ShouldHaveSingleItem();
        (posted.Type, posted.Memo, posted.CashLegs.Single().Amount).ShouldBe((TransactionType.TransferOut, "Compensation", -10m));
        await ShouldBeUnsettledAsync(world, id, 10m);

        BankFeedHttp.Feed.AddReceipt(clientMoney.AccountNumber, 10m, "NZD", settlement.Reference);
        await BankFeedHttp.RunAsync();

        (await DealingSettlementDb.FindAsync(settlement.Id)).Status.ShouldBe(DealingSettlementStatus.Completed);
        await ShouldBeUnsettledAsync(world, id, 0m);
        (await PostedAsync(settlement)).Count.ShouldBe(1);
    }

    /// <summary>R32, fund-dealing R29: the fund has the money again, owes it again, and pays it when a person asks.</summary>
    [Test]
    public async Task ACompensationThatComesBack_IsReversed_AndPaidAgain()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        await world.Units.RunAsync(4);
        var settlement = await CompensationAsync(world.FundId);
        var cash = await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId);

        await DealingSettlementDb.PayAsync(world, settlement, received: false, returned: true);

        var failed = await DealingSettlementDb.FindAsync(settlement.Id);
        (failed.Status, failed.Failure).ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.PaymentReturned));
        (await PostedAsync(settlement)).Select(row => (row.Type, row.CashLegs.Single().Amount))
            .ShouldBe([(TransactionType.TransferOut, -10m), (TransactionType.Reversal, 10m)]);
        (await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId)).ShouldBe(cash);
        (await world.ReservedAsync(world.Units.CashAccountId)).Cash.ShouldBe(10m);

        (await PayAsync(world, settlement)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await DealingSettlementDb.PayAsync(world, settlement);

        (await DealingSettlementDb.FindAsync(settlement.Id)).Status.ShouldBe(DealingSettlementStatus.Completed);
        await ShouldBeUnsettledAsync(world, id, 0m);
    }

    /// <summary>R32, fund-dealing R25: it waits for the fund's cash, and a later redemption waits behind it.</summary>
    [Test]
    public async Task ACompensationTheFundCannotPay_AwaitsItsCash_WhichIsReserved()
    {
        var (world, _) = await FormerHolderWorld.CreateAsync();
        var left = await FundAccountHttp.CashAsync(world.Admin, world.Units.CashAccountId);
        await DealingSettlementDb.SpendAsync(world, left - 4m);

        await world.Units.RunAsync(4);

        var settlement = await CompensationAsync(world.FundId);
        settlement.Status.ShouldBe(DealingSettlementStatus.AwaitingCash);
        (await DealingSettlementDb.PaymentsAsync(settlement.Id)).ShouldBeEmpty();
        (await world.ReservedAsync(world.Units.CashAccountId)).Cash.ShouldBe(10m);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, settlement), "Status", "The fund account can pay 4.00 NZD and this settlement is 10.00 NZD.");

        await PostedBeforeTheEntryCheck.InsertCashAsync(world.Units.CashAccountId, "TransferIn", 11m, DateTimeOffset.UtcNow.ToString("o"));
        (await PayAsync(world, settlement)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await DealingSettlementDb.FindAsync(settlement.Id)).Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);
        var (_, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        (await DealingSettlementDb.PaymentsAsync(settlement.Id)).ShouldHaveSingleItem().ClientMoneyAccountId.ShouldBe(fundBank.Id);

        // 15.00 in the account and 10.00 of it being paid: 6.00 for a redemption is too much.
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 6m, FundUnitWorld.Day(7));
        await world.Units.RunAsync(7);
        (await DealingSettlementDb.OfAsync(world.FundId))[^1].Status.ShouldBe(DealingSettlementStatus.AwaitingCash);
    }

    /// <summary>R32, R44: one settlement for the day, over every pricing error.</summary>
    [Test]
    public async Task TheCompensationsOfADay_AreOneSettlement_WhichNamesItsLines()
    {
        var world = await PricingErrorWorld.CreateAsync(minimumCompensation: 0m);
        var first = await RecordAsync(world.Admin, world.FundId, Body(null, (PricingErrorWorld.June(8), 1_102_160.00m)));
        var second = await RecordAsync(world.Admin, world.FundId, Body(null, (PricingErrorWorld.June(9), 1_121_550.00m)));
        await DecideAsync(world.Fund, first);
        await DecideAsync(world.Fund, second);
        await DealingDb.RedeemAsync(world.FundId, world.Sam.AccountId, RedemptionForm.All, null, PricingErrorWorld.June(18));
        await DealingDb.RedeemAsync(world.FundId, world.Riley.AccountId, RedemptionForm.All, null, PricingErrorWorld.June(18));

        await world.RunAsync(PricingErrorWorld.June(18));

        var settlement = await CompensationAsync(world.FundId);
        settlement.Amount.ShouldBe(114.70m);
        var path = $"{FundHttp.Path}/{world.FundId}/dealing-settlements";
        var listed = (await ReadAsync(world.Admin, $"{path}?direction=compensation")).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        (listed.GetProperty("id").GetGuid(), FundHttp.Text(listed, "direction"), Number(listed, "instructionCount")).ShouldBe((settlement.PublicId, "Compensation", 0m));
        var item = await ReadAsync(world.Admin, $"{path}/{settlement.PublicId}");
        (item.GetProperty("instructions").GetArrayLength(), Number(item, "instructionCount")).ShouldBe((0, 0m));
        (FundHttp.Text(item.GetProperty("payingAccount"), "kind"), FundHttp.Text(item.GetProperty("receivingAccount"), "kind"))
            .ShouldBe(("FundBankAccount", "ClientMoneyAccount"));
        var lines = item.GetProperty("compensationLines").EnumerateArray().ToList();
        Fields(lines[0]).ShouldBe(["id", "pricingErrorId", "accountName", "customerName", "amount"]);
        lines.Select(line => (line.GetProperty("pricingErrorId").GetGuid(), FundHttp.Text(line, "accountName"), FundHttp.Text(line, "customerName"), Number(line, "amount")))
            .ShouldBe([
                (first, "Sam custodial NZD", "Sam Patel", 97.66m), (first, "Taylor custodial NZD", "Taylor Reid", 14.65m),
                (second, "Riley custodial NZD", "Riley Chen", 2.39m)
            ]);

        // The money of the redemptions of the day is a settlement of its own, with no compensation line.
        var redemptions = (await ReadAsync(world.Admin, $"{path}?direction=Redemptions")).GetProperty("items").EnumerateArray().First();
        var other = await ReadAsync(world.Admin, $"{path}/{redemptions.GetProperty("id").GetGuid()}");
        (Number(other, "instructionCount"), other.GetProperty("compensationLines").GetArrayLength()).ShouldBe((2m, 0));
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{path}?direction=Sideways", world.Admin), "Direction",
            "Direction must be Applications, Redemptions or Compensation.");
    }

    private static async Task<HttpResponseMessage> PayAsync(DealingWorld world, DealingSettlement settlement)
    {
        var path = $"{FundHttp.Path}/{world.FundId}/dealing-settlements/{settlement.PublicId}";
        var rowVersion = FundHttp.Text(await ReadAsync(world.Admin, path), "rowVersion");
        return await TenantHttp.Send(HttpMethod.Post, $"{path}/pay", world.Admin, new { rowVersion });
    }
}
