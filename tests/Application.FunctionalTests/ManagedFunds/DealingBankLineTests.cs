using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundUnitWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund dealing R12 and R27 to R30 (docs/features/fund-dealing.md): the lines of the two bank accounts pay a dealing
/// settlement and receive it, in either order, and bring it back.</summary>
[Parallelizable]
public class DealingBankLineTests : TestBase
{
    private sealed record Money(DealingWorld World, DealingSettlement Settlement, Guid Instruction, ClientMoneyAccount Payer, ClientMoneyAccount Receiver)
    {
        public Guid FundAccount => World.Units.CashAccountId;

        public Task<DealingSettlement> NowAsync() => DealingSettlementDb.FindAsync(Settlement.Id);

        public async Task<OutgoingPayment> PaymentAsync() => (await DealingSettlementDb.PaymentsAsync(Settlement.Id))[^1];

        public Task<decimal> FundCashAsync() => FundAccountHttp.CashAsync(World.Admin, FundAccount);

        /// <summary>The debit line of the open payment on the bank account that pays.</summary>
        public async Task<BankStatementLine> DebitAsync(decimal? amount = null) =>
            await ProcessAsync(Payer, new BankFeedLine(
                Fresh(), Today, BankLineDirection.Debit, amount ?? Settlement.Amount, "NZD", Receiver.AccountName, Receiver.AccountNumber,
                Settlement.Reference, EndToEndId: (await PaymentAsync()).InstructionPublicId.ToString()));

        /// <summary>The credit line with the reference on the bank account that receives.</summary>
        public Task<BankStatementLine> CreditAsync(decimal? amount = null, ClientMoneyAccount? on = null) =>
            ProcessAsync(on ?? Receiver, new BankFeedLine(
                Fresh(), Today, BankLineDirection.Credit, amount ?? Settlement.Amount, "NZD", Payer.AccountName, Payer.AccountNumber,
                $" {Settlement.Reference.ToLowerInvariant()} "));

        /// <summary>The credit line that brings back what <paramref name="debit"/> paid.</summary>
        public Task<BankStatementLine> ReturnAsync(BankStatementLine debit) =>
            ProcessAsync(Payer, new BankFeedLine(
                Fresh(), Today, BankLineDirection.Credit, debit.Amount, "NZD", Receiver.AccountName, Receiver.AccountNumber,
                Settlement.Reference, ReturnOf: debit.OutsideId, ReturnReason: "Account blocked"));

        public static async Task<BankStatementLine> ProcessAsync(ClientMoneyAccount on, BankFeedLine line)
        {
            BankFeedHttp.Feed.Add(on.AccountNumber, line);
            await BankFeedHttp.RunAsync();
            return await BankFeedHttp.LineAsync(line.Id!);
        }

        /// <summary>What the settlement wrote on the account of the fund, oldest first.</summary>
        public async Task<List<Transaction>> PostedAsync()
        {
            using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters().AsNoTracking()
                .Include(row => row.CashLegs).Include(row => row.BankReceiptDetail).Include(row => row.PaymentDetail)
                .Where(row => row.SourceKind == TransactionSourceKind.DealingSettlement && row.SourcePublicId == Settlement.PublicId)
                .OrderBy(row => row.Id).ToListAsync();
        }

        private static string Fresh() => "fake-" + Guid.NewGuid().ToString("N");

        private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    }

    /// <summary>1,000.00 in, or 2,000.00 out, dealt for the Tuesday, and its payment accepted by the bank.</summary>
    private static async Task<Money> SentAsync(DealingDirection direction, bool send = true)
    {
        var world = await DealingWorld.CreateAsync();
        var instruction = direction == DealingDirection.Applications
            ? await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, Day(1))
            : await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, Day(1));
        await world.Units.RunAsync(1);
        if (send)
        {
            await BankFeedHttp.SendAsync();
        }

        var settlement = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        var (clientMoney, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        return direction == DealingDirection.Applications
            ? new Money(world, settlement, instruction, clientMoney, fundBank)
            : new Money(world, settlement, instruction, fundBank, clientMoney);
    }

    private static void ShouldBeMatched(BankStatementLine line, Money money) =>
        (line.Status, line.MatchMethod, line.DealingSettlementId, line.MatchedAccountId, line.MatchedTransactionId)
        .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.DealingSettlement, money.Settlement.Id, null, null));

    private static void ShouldBeUnmatched(BankStatementLine line, UnmatchedReason reason) =>
        (line.Status, line.UnmatchedReason, line.DealingSettlementId).ShouldBe((BankStatementLineStatus.Unmatched, reason, null));

    [TestCase(true)]
    [TestCase(false)]
    public async Task TheMoneyOfApplications_ComesIntoTheFund_InEitherOrder(bool debitFirst)
    {
        var money = await SentAsync(DealingDirection.Applications);
        var cash = await money.FundCashAsync();

        var first = debitFirst ? await money.DebitAsync() : await money.CreditAsync();
        var between = await money.NowAsync();
        (between.Status, between.PaidAt is null, between.ReceivedAt is null)
            .ShouldBe((debitFirst ? DealingSettlementStatus.AwaitingReceipt : DealingSettlementStatus.AwaitingPayment, !debitFirst, debitFirst));
        var second = debitFirst ? await money.CreditAsync() : await money.DebitAsync();

        ShouldBeMatched(first, money);
        ShouldBeMatched(second, money);
        (await money.NowAsync()).Status.ShouldBe(DealingSettlementStatus.Completed);
        (await money.PaymentAsync()).Status.ShouldBe(OutgoingPaymentStatus.Paid);

        // R28: only the fund's side writes something, once.
        (await money.FundCashAsync()).ShouldBe(cash + 1_000m);
        var posted = (await money.PostedAsync()).ShouldHaveSingleItem();
        (posted.Type, posted.Memo, posted.CreatedBy, posted.CashLegs.Single().Amount, posted.CashLegs.Single().Role)
            .ShouldBe((TransactionType.TransferIn, "Applications", "system", 1_000m, CashLegRole.Principal));
        (posted.BankReceiptDetail!.PayerName, posted.PaymentDetail).ShouldBe((money.Payer.AccountName, null));
    }

    /// <summary>R27, R30: the fund's cash falls and its reservation goes with the debit line. The Customer can withdraw the money
    /// from the credit line on.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TheMoneyOfRedemptions_LeavesTheFund_AndCanLeaveTheCustomerOnceItArrived(bool debitFirst)
    {
        var money = await SentAsync(DealingDirection.Redemptions);
        var cash = await money.FundCashAsync();
        (await money.World.ReservedAsync(money.FundAccount)).Cash.ShouldBe(2_000m);
        await ShouldBeUnsettledAsync(money, 2_000m, withdrawable: 0m);

        if (debitFirst)
        {
            ShouldBeMatched(await money.DebitAsync(), money);
            (await money.World.ReservedAsync(money.FundAccount)).Cash.ShouldBe(0m);
            await ShouldBeUnsettledAsync(money, 2_000m, withdrawable: 0m);
            ShouldBeMatched(await money.CreditAsync(), money);
        }
        else
        {
            ShouldBeMatched(await money.CreditAsync(), money);
            (await money.World.ReservedAsync(money.FundAccount)).Cash.ShouldBe(2_000m);
            await ShouldBeUnsettledAsync(money, 0m, withdrawable: 2_000m);
            ShouldBeMatched(await money.DebitAsync(), money);
        }

        await ShouldBeUnsettledAsync(money, 0m, withdrawable: 2_000m);
        (await money.World.ReservedAsync(money.FundAccount)).Cash.ShouldBe(0m);
        (await money.NowAsync()).Status.ShouldBe(DealingSettlementStatus.Completed);
        (await money.FundCashAsync()).ShouldBe(cash - 2_000m);
        var posted = (await money.PostedAsync()).ShouldHaveSingleItem();
        (posted.Type, posted.Memo, posted.CreatedBy, posted.CashLegs.Single().Amount)
            .ShouldBe((TransactionType.TransferOut, "Redemptions", "system", -2_000m));
        (posted.PaymentDetail!.PayeeName, posted.BankReceiptDetail).ShouldBe((money.Receiver.AccountName, null));
    }

    private static async Task ShouldBeUnsettledAsync(Money money, decimal unsettled, decimal withdrawable)
    {
        var item = await FundAccountHttp.ItemAsync(money.World.Admin, money.World.HolderId);
        (item.GetProperty("unsettledCash").GetDecimal(), item.GetProperty("withdrawableCash").GetDecimal()).ShouldBe((unsettled, withdrawable));
        (await DealingHttp.GetAsync(money.World.Admin, money.Instruction)).GetProperty("settled").GetBoolean().ShouldBe(unsettled == 0m);
        (await DealingHttp.ListAsync(money.World.Admin)).GetProperty("items").EnumerateArray()
            .Single(row => row.GetProperty("id").GetGuid() == money.Instruction).TryGetProperty("settled", out var settled).ShouldBeTrue();
        settled.GetBoolean().ShouldBe(unsettled == 0m);
    }

    /// <summary>R27, R28: another amount, a payment that was never sent, and a second receipt.</summary>
    [Test]
    public async Task ALineThatDoesNotFit_IsLeftForAPerson()
    {
        var money = await SentAsync(DealingDirection.Applications);

        ShouldBeUnmatched(await money.DebitAsync(999.99m), UnmatchedReason.PaymentMismatch);
        ShouldBeUnmatched(await money.CreditAsync(1_000.01m), UnmatchedReason.SettlementMismatch);
        (await money.NowAsync()).Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);

        ShouldBeMatched(await money.CreditAsync(), money);
        ShouldBeUnmatched(await money.CreditAsync(), UnmatchedReason.SettlementMismatch);
        ShouldBeMatched(await money.DebitAsync(), money);
        ShouldBeUnmatched(await money.DebitAsync(), UnmatchedReason.PaymentMismatch);
        (await money.PostedAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task APaymentThatWasNeverSent_IsNotPaid()
    {
        var money = await SentAsync(DealingDirection.Applications, send: false);
        var debit = new BankFeedLine(
            "fake-" + Guid.NewGuid().ToString("N"), DateOnly.FromDateTime(DateTime.UtcNow), BankLineDirection.Debit, 1_000m, "NZD", null, null, null,
            EndToEndId: (await money.PaymentAsync()).InstructionPublicId.ToString());
        BankFeedHttp.Feed.Add(money.Payer.AccountNumber, debit);

        await BankFeedHttp.PullAsync();
        await BankFeedHttp.ProcessAsync();

        ShouldBeUnmatched(await BankFeedHttp.LineAsync(debit.Id!), UnmatchedReason.PaymentMismatch);
    }

    /// <summary>R28: the reference is of the settlement only on the bank account that receives it.</summary>
    [Test]
    public async Task TheReferenceOnAnotherBankAccount_IsAnyReceipt()
    {
        var money = await SentAsync(DealingDirection.Applications);

        var line = await money.CreditAsync(on: money.Payer);

        (line.Status, line.UnmatchedReason == UnmatchedReason.SettlementMismatch).ShouldBe((BankStatementLineStatus.Unmatched, false));
        (await money.NowAsync()).ReceivedAt.ShouldBeNull();
    }

    /// <summary>R29: the fund has the money again, owes it again, and pays it again.</summary>
    [Test]
    public async Task APaymentOfRedemptionsThatComesBack_IsReversed_AndPaidAgain()
    {
        var money = await SentAsync(DealingDirection.Redemptions);
        var cash = await money.FundCashAsync();
        var debit = await money.DebitAsync();

        var line = await money.ReturnAsync(debit);

        (line.Status, line.MatchMethod, line.DealingSettlementId, line.RelatedLineId, line.MatchedTransactionId)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.PaymentReturn, money.Settlement.Id, debit.Id, null));
        var failed = await money.NowAsync();
        (failed.Status, failed.Failure, failed.PaidAt).ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.PaymentReturned, null));
        (await money.PaymentAsync()).Status.ShouldBe(OutgoingPaymentStatus.Returned);
        (await money.FundCashAsync()).ShouldBe(cash);
        (await money.World.ReservedAsync(money.FundAccount)).Cash.ShouldBe(2_000m);
        var posted = await money.PostedAsync();
        posted.Select(row => (row.Type, row.CashLegs.Single().Amount))
            .ShouldBe([(TransactionType.TransferOut, -2_000m), (TransactionType.Reversal, 2_000m)]);
        posted[0].ReversedByTransactionId.ShouldBe(posted[1].Id);

        await PayAgainAsync(money);
        await BankFeedHttp.SendAsync();
        ShouldBeMatched(await money.DebitAsync(), money);
        ShouldBeMatched(await money.CreditAsync(), money);

        (await money.NowAsync()).Status.ShouldBe(DealingSettlementStatus.Completed);
        (await money.FundCashAsync()).ShouldBe(cash - 2_000m);
        (await money.PostedAsync()).Count.ShouldBe(3);
    }

    [Test]
    public async Task APaymentOfApplicationsThatComesBack_FailsTheSettlement_AndWritesNothing()
    {
        var money = await SentAsync(DealingDirection.Applications);

        var line = await money.ReturnAsync(await money.DebitAsync());

        (line.Status, line.MatchMethod).ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.PaymentReturn));
        (await money.NowAsync()).Failure.ShouldBe(DealingSettlementFailure.PaymentReturned);
        (await money.PostedAsync()).ShouldBeEmpty();
    }

    /// <summary>R29: money that was received did not come back. The line that takes it back from the receiver is a person's
    /// too, because the fund may have used it.</summary>
    [Test]
    public async Task AReturnAfterTheReceipt_IsLeftForAPerson_OnBothSides()
    {
        var money = await SentAsync(DealingDirection.Applications);
        var debit = await money.DebitAsync();
        var credit = await money.CreditAsync();
        var cash = await money.FundCashAsync();

        ShouldBeUnmatched(await money.ReturnAsync(debit), UnmatchedReason.PaymentMismatch);
        var recall = await Money.ProcessAsync(money.Receiver, new BankFeedLine(
            "fake-" + Guid.NewGuid().ToString("N"), DateOnly.FromDateTime(DateTime.UtcNow), BankLineDirection.Debit, 1_000m, "NZD",
            null, null, null, ReturnOf: credit.OutsideId));
        ShouldBeUnmatched(recall, UnmatchedReason.RecallNotCovered);

        (await money.NowAsync()).Status.ShouldBe(DealingSettlementStatus.Completed);
        (await money.FundCashAsync()).ShouldBe(cash);
    }

    /// <summary>R28, R45: the item names the settlement, and the line accepts no action.</summary>
    [Test]
    public async Task TheLineItem_NamesTheSettlement_AndCannotBeUnmatched()
    {
        var money = await SentAsync(DealingDirection.Applications);
        var line = await money.CreditAsync();
        var path = $"/statement-lines/{line.PublicId}";

        var item = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, money.World.Admin), HttpStatusCode.OK);

        FundHttp.Text(item, "dealingSettlementId").ShouldBe(money.Settlement.PublicId.ToString());
        FundHttp.Text(item.GetProperty("match"), "method").ShouldBe("DealingSettlement");
        var response = await TenantHttp.Send(
            HttpMethod.Post, $"{path}/unmatch", money.World.Admin, new { rowVersion = FundHttp.Text(item, "rowVersion"), note = "Wrong" });
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("This line is the money of a dealing settlement and cannot be unmatched.");
    }

    /// <summary>R45: the line of the paying side is on the bank account of the Customers, so the item gives the fund of the
    /// settlement beside it; a line of no settlement gives none.</summary>
    [Test]
    public async Task TheLineOnTheAccountOfTheCustomers_NamesTheFundOfItsSettlement()
    {
        var money = await SentAsync(DealingDirection.Applications);
        var debit = await money.DebitAsync();

        var item = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Get, $"/statement-lines/{debit.PublicId}", money.World.Admin), HttpStatusCode.OK);

        item.GetProperty("managedFundId").ValueKind.ShouldBe(JsonValueKind.Null);
        FundHttp.Text(item, "dealingSettlementId").ShouldBe(money.Settlement.PublicId.ToString());
        FundHttp.Text(item, "dealingSettlementFundId").ShouldBe(money.World.FundId.ToString());
    }

    private static async Task PayAgainAsync(Money money)
    {
        var path = $"{FundHttp.Path}/{money.World.FundId}/dealing-settlements/{money.Settlement.PublicId}";
        var item = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, money.World.Admin), HttpStatusCode.OK);
        (await TenantHttp.Send(HttpMethod.Post, $"{path}/pay", money.World.Admin, new { rowVersion = FundHttp.Text(item, "rowVersion") }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
