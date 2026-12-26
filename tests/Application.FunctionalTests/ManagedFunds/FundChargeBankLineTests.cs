using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankReconciliations;
using MyWealthV2.Application.FunctionalTests.FirmBankAccounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundChargeWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund charges R26 to R31 and R40 (docs/features/fund-charges.md): the payment of a charge is sent, the line of the fund
/// bank account posts the <c>Fee</c>, and a line that brings the money back reverses it.</summary>
[Parallelizable]
public class FundChargeBankLineTests : TestBase
{
    private sealed record Money(FundChargeWorld World, Guid PaymentId, ClientMoneyAccount FundBank, FirmBankAccount FirmBank)
    {
        public string Path => $"{FundHttp.Path}/{World.FundId}/fund-charge-payments/{PaymentId}";

        public async Task<FundChargePayment> NowAsync() => (await FundChargeDb.PaymentsAsync(World.FundId)).Single(row => row.PublicId == PaymentId);

        public async Task<OutgoingPayment> OutgoingAsync() => (await FundChargeDb.OutgoingAsync(await NowAsync()))[^1];

        public Task<decimal> CashAsync() => FundAccountHttp.CashAsync(World.Admin, World.CashAccountId);

        public async Task<decimal> ReservedAsync() =>
            (await FundAccountHttp.ItemAsync(World.Admin, World.CashAccountId)).GetProperty("reservedCash").GetDecimal();

        /// <summary>The debit line of the open outgoing payment on the fund bank account.</summary>
        public async Task<BankStatementLine> DebitAsync(decimal? amount = null)
        {
            var outgoing = await OutgoingAsync();
            return await ProcessAsync(new BankFeedLine(
                Fresh(), FundChargeHttp.Today, BankLineDirection.Debit, amount ?? outgoing.Amount, "NZD", FirmBank.AccountName, FirmBank.AccountNumber,
                outgoing.Reference, EndToEndId: outgoing.InstructionPublicId.ToString()));
        }

        /// <summary>The credit line that brings back what <paramref name="debit"/> paid.</summary>
        public Task<BankStatementLine> ReturnAsync(BankStatementLine debit, decimal? amount = null) =>
            ProcessAsync(new BankFeedLine(
                Fresh(), FundChargeHttp.Today, BankLineDirection.Credit, amount ?? debit.Amount, "NZD", FirmBank.AccountName, FirmBank.AccountNumber,
                null, ReturnOf: debit.OutsideId, ReturnReason: "Account closed"));

        private async Task<BankStatementLine> ProcessAsync(BankFeedLine line)
        {
            BankFeedHttp.Feed.Add(FundBank.AccountNumber, line);
            await BankFeedHttp.PullAsync();
            await BankFeedHttp.ProcessAsync();
            return await BankFeedHttp.LineAsync(line.Id!);
        }

        /// <summary>What the payment wrote on the account of the fund, oldest first.</summary>
        public async Task<List<Transaction>> PostedAsync()
        {
            using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters().AsNoTracking()
                .Include(row => row.CashLegs).Include(row => row.FeeDetails).Include(row => row.PaymentDetail)
                .Where(row => row.SourceKind == TransactionSourceKind.FundChargePayment && row.SourcePublicId == PaymentId)
                .OrderBy(row => row.Id).ToListAsync();
        }

        private static string Fresh() => "fake-" + Guid.NewGuid().ToString("N");
    }

    /// <summary>P1 of §1.1, stored by the run through <paramref name="through"/>, and accepted by the bank.</summary>
    private static async Task<Money> FeeOfMarchAsync(bool unit = false, bool send = true, DateOnly? through = null)
    {
        var (world, _) = await WithChargesAsync(unit);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        await world.RunAsync(through ?? March(31));
        if (send)
        {
            await BankFeedHttp.SendAsync();
        }

        return await MoneyAsync(world, (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem().PublicId);
    }

    private static async Task<Money> MoneyAsync(FundChargeWorld world, Guid paymentId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var firmBank = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().FirmBankAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.TenantId == world.Fund.Tenant.Id);
        return new Money(world, paymentId, await FundOutsideHttp.BankAccountAsync(world.Fund.Fund, "NZD"), firmBank);
    }

    private static void ShouldBeUnmatched(BankStatementLine line, UnmatchedReason reason) =>
        (line.Status, line.UnmatchedReason, line.FundChargePaymentId).ShouldBe((BankStatementLineStatus.Unmatched, reason, null));

    /// <summary>R27: the firm bank account is the payee; accepted changes no fund charge payment.</summary>
    [Test]
    public async Task TheSendStep_PaysTheFirm()
    {
        var money = await FeeOfMarchAsync();

        var request = BankFeedHttp.Payments.Requests.ShouldHaveSingleItem();
        var payment = await money.NowAsync();
        (request.TrustAccountNumber, request.Amount, request.Currency, request.Reference, request.Payee, request.ReturnOfOutsideId).ShouldBe((
            money.FundBank.AccountNumber, 930.24m, "NZD", payment.Reference,
            new BankPaymentPayee(money.FirmBank.AccountNumber, money.FirmBank.AccountName), null));
        var outgoing = await money.OutgoingAsync();
        (outgoing.Status, outgoing.Attempts, outgoing.InstructionPublicId).ShouldBe((OutgoingPaymentStatus.Accepted, 1, request.InstructionId));
        payment.Status.ShouldBe(FundChargePaymentStatus.AwaitingPayment);
        (await money.ReservedAsync()).ShouldBe(930.24m);
    }

    [Test]
    public async Task ARefusedPayment_FailsAndReservesNothing_AndAFailedCallIsSentAgain()
    {
        var money = await FeeOfMarchAsync(send: false);

        BankFeedHttp.Payments.Answer(BankPaymentResult.Failed(BankFeedFailure.Timeout));
        await BankFeedHttp.SendAsync();
        ((await money.OutgoingAsync()).Status, (await money.NowAsync()).Status)
            .ShouldBe((OutgoingPaymentStatus.Pending, FundChargePaymentStatus.AwaitingPayment));

        BankFeedHttp.Payments.Answer(BankPaymentResult.Rejected(PaymentRejectReason.Refused));
        await BankFeedHttp.SendAsync();

        var outgoing = await money.OutgoingAsync();
        (outgoing.Status, outgoing.RejectReason, outgoing.Attempts).ShouldBe((OutgoingPaymentStatus.Rejected, PaymentRejectReason.Refused, 2));
        var failed = await money.NowAsync();
        (failed.Status, failed.Failure).ShouldBe((FundChargePaymentStatus.PaymentFailed, FundChargePaymentFailure.PaymentRejected));
        (await money.ReservedAsync()).ShouldBe(0m);

        await PayAgainAsync(money);
        (await money.NowAsync()).Status.ShouldBe(FundChargePaymentStatus.AwaitingPayment);
        (await FundChargeDb.OutgoingAsync(failed)).Count.ShouldBe(2);
    }

    /// <summary>R28, R30: the <c>Fee</c> on the account of the fund, and what each read says about it.</summary>
    [Test]
    public async Task TheDebitLine_PostsTheFee_AndIsTheEnd()
    {
        var money = await FeeOfMarchAsync();
        var cash = await money.CashAsync();

        var line = await money.DebitAsync();

        var fee = (await money.PostedAsync()).ShouldHaveSingleItem();
        (line.Status, line.MatchMethod, line.MatchedAccountId is null, line.MatchedTransactionId, line.FundChargePaymentId is null)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.FundCharge, false, fee.Id, false));
        var paid = await money.NowAsync();
        (paid.Status, paid.FeeTransactionId, paid.PaidAt is null).ShouldBe((FundChargePaymentStatus.Paid, fee.Id, false));
        (await money.OutgoingAsync()).Status.ShouldBe(OutgoingPaymentStatus.Paid);
        (await money.CashAsync(), await money.ReservedAsync()).ShouldBe((cash - 930.24m, 0m));
        (fee.Type, fee.Memo, fee.CreatedBy, fee.CashLegs.Single().Amount, fee.CashLegs.Single().Role, fee.CashLegs.Single().CreatedBy)
            .ShouldBe((TransactionType.Fee, "Management fee", "system", -930.24m, CashLegRole.Fee, "system"));
        (fee.FeeDetails.Single().Kind, fee.FeeDetails.Single().BasisAmount, fee.FeeDetails.Single().FundChargePaymentId)
            .ShouldBe((FeeKind.Management, 1_095_279.0323m, paid.Id));
        fee.PaymentDetail!.PayeeName.ShouldBe("Demo Wealth Limited");

        // R39, R40: the payment, the statement line and the Transaction name each other.
        var item = await FundChargeHttp.GetAsync(money.World.Admin, money.Path);
        (FundHttp.Text(item, "status"), item.GetProperty("transactionId").GetGuid(), item.GetProperty("paidAt").ValueKind)
            .ShouldBe(("Paid", fee.PublicId, JsonValueKind.String));
        var lineItem = await FundChargeHttp.GetAsync(money.World.Admin, $"/statement-lines/{line.PublicId}");
        FundHttp.Text(lineItem, "fundChargePaymentId").ShouldBe(money.PaymentId.ToString());
        FundHttp.Text(lineItem.GetProperty("match"), "method").ShouldBe("FundCharge");
        var posting = await FundChargeHttp.GetAsync(money.World.Admin, $"/transactions/{fee.PublicId}");
        var charge = posting.GetProperty("fundCharge");
        charge.EnumerateObject().Select(field => field.Name).ShouldBe(
            ["managedFundId", "managedFundName", "fundChargePaymentId", "kind", "fundExpenseName", "periodFrom", "periodTo"]);
        (FundHttp.Text(charge, "managedFundId"), FundHttp.Text(charge, "managedFundName"), FundHttp.Text(charge, "fundChargePaymentId"))
            .ShouldBe((money.World.FundId.ToString(), money.World.Fund.Fund.Name, money.PaymentId.ToString()));
        (FundHttp.Text(charge, "kind"), charge.GetProperty("fundExpenseName").ValueKind, FundHttp.Text(charge, "periodFrom"), FundHttp.Text(charge, "periodTo"))
            .ShouldBe(("ManagementFee", JsonValueKind.Null, "2021-03-01", "2021-03-31"));
        var legFee = posting.GetProperty("cash")[0].GetProperty("fee");
        (FundHttp.Text(legFee, "kind"), legFee.GetProperty("scheduleId").ValueKind, legFee.GetProperty("chargeId").ValueKind)
            .ShouldBe(("Management", JsonValueKind.Null, JsonValueKind.Null));
        FundHttp.Text(posting.GetProperty("source"), "kind").ShouldBe("FundChargePayment");
        var listed = await FundChargeHttp.ItemsAsync(money.World.Admin, "/transactions?pageSize=100");
        listed.Count(row => row.GetProperty("fundCharge").ValueKind == JsonValueKind.Object).ShouldBe(1);

        // R30: a hand reverse is refused, and the line takes no action.
        var reverse = await TenantHttp.Send(
            HttpMethod.Post, $"/transactions/{fee.PublicId}/reverse", money.World.Admin, new { rowVersion = FundHttp.Text(posting, "rowVersion") });
        reverse.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await reverse.Content.ReadAsStringAsync());
        (await money.PostedAsync()).Count.ShouldBe(1);
    }

    /// <summary>§1.1, 04-02: the fee is paid on that day, and the net asset value and the price are those of a day of charges.</summary>
    [Test]
    public async Task APayment_MovesNoPrice()
    {
        var money = await FeeOfMarchAsync(unit: true, through: April(1));
        await money.DebitAsync();
        await FundChargeDb.BookOnAsync(money.PaymentId, TransactionType.Fee, April(2));

        await money.World.RunAsync(April(2));

        var valuation = (await FundValuationDb.StoredAsync(money.World.FundId))[^1];
        (valuation.Date, valuation.Assets, valuation.Liabilities, valuation.NetAssetValue).ShouldBe((April(2), 1_094_069.76m, 719.97m, 1_093_349.79m));
        valuation.Lines.Where(line => line.Kind != FundValuationLineKind.Account).Select(line => (line.Kind, line.Amount)).ShouldBe(
            [(FundValuationLineKind.ManagementFeePayable, 59.97m), (FundValuationLineKind.ExpensePayable, 660.00m)]);
        (await FundChargeDb.AccrualsAsync(money.World.FundId, FundChargeKind.ManagementFee))[^1].Amount.ShouldBe(29.97451397m);
        (await FundUnitDb.PricesAsync(money.World.FundId))[^1].Price.ShouldBe(1.0917m);
        var line = (await FundChargeHttp.GetAsync(money.World.Admin, $"{FundHttp.Path}/{money.World.FundId}/valuations/2021-04-02"))
            .GetProperty("lines").EnumerateArray().Single(row => FundHttp.Text(row, "kind") == "ManagementFeePayable");
        (line.GetProperty("accrued").GetDecimal(), line.GetProperty("paid").GetDecimal()).ShouldBe((990.21150027m, 930.24m));
    }

    /// <summary>R18, R29: the fund has the money again and owes it again from the day of the Reversal.</summary>
    [Test]
    public async Task APaymentThatComesBack_IsReversed_AndOwedAgain_AndPaidAgain()
    {
        var money = await FeeOfMarchAsync(through: April(1));
        var cash = await money.CashAsync();
        var debit = await money.DebitAsync();

        var line = await money.ReturnAsync(debit);

        var posted = await money.PostedAsync();
        posted.Select(row => (row.Type, row.CashLegs.Single().Amount)).ShouldBe([(TransactionType.Fee, -930.24m), (TransactionType.Reversal, 930.24m)]);
        posted[0].ReversedByTransactionId.ShouldBe(posted[1].Id);
        (line.Status, line.MatchMethod, line.RelatedLineId, line.MatchedTransactionId, line.FundChargePaymentId is null)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.PaymentReturn, debit.Id, posted[1].Id, false));
        var failed = await money.NowAsync();
        (failed.Status, failed.Failure, failed.PaidAt, failed.FeeTransactionId)
            .ShouldBe((FundChargePaymentStatus.PaymentFailed, FundChargePaymentFailure.PaymentReturned, null, null));
        (await money.OutgoingAsync()).Status.ShouldBe(OutgoingPaymentStatus.Returned);
        (await money.CashAsync(), await money.ReservedAsync()).ShouldBe((cash, 0m));

        // Paid on 04-02 and back on 04-03: the second day owes the whole again.
        await FundChargeDb.BookOnAsync(money.PaymentId, TransactionType.Fee, April(2));
        await FundChargeDb.BookOnAsync(money.PaymentId, TransactionType.Reversal, April(3));
        await money.World.RunAsync(April(3));
        var valuations = await FundValuationDb.StoredAsync(money.World.FundId);
        valuations[^2..].Select(row => row.Lines.Single(item => item.Kind == FundValuationLineKind.ManagementFeePayable).Amount)
            .ShouldBe([59.97m, 1_020.21m]);

        await PayAgainAsync(money);
        await BankFeedHttp.SendAsync();
        (await money.DebitAsync()).MatchMethod.ShouldBe(StatementLineMatchMethod.FundCharge);
        ((await money.NowAsync()).Status, await money.CashAsync(), (await money.PostedAsync()).Count).ShouldBe((FundChargePaymentStatus.Paid, cash - 930.24m, 3));

        // The first debit line cannot bring back the second payment.
        ShouldBeUnmatched(await money.ReturnAsync(debit), UnmatchedReason.PaymentMismatch);
    }

    [Test]
    public async Task ALineThatDoesNotFit_IsLeftForAPerson()
    {
        var money = await FeeOfMarchAsync(send: false);
        ShouldBeUnmatched(await money.DebitAsync(), UnmatchedReason.PaymentMismatch);
        await BankFeedHttp.SendAsync();

        ShouldBeUnmatched(await money.DebitAsync(930.23m), UnmatchedReason.PaymentMismatch);
        (await money.NowAsync()).Status.ShouldBe(FundChargePaymentStatus.AwaitingPayment);

        var debit = await money.DebitAsync();
        debit.Status.ShouldBe(BankStatementLineStatus.Matched);
        ShouldBeUnmatched(await money.DebitAsync(), UnmatchedReason.PaymentMismatch);
        ShouldBeUnmatched(await money.ReturnAsync(debit, 930.23m), UnmatchedReason.PaymentMismatch);
        (await money.NowAsync()).Status.ShouldBe(FundChargePaymentStatus.Paid);
        (await money.PostedAsync()).ShouldHaveSingleItem();
    }

    /// <summary>P2 of §1.1.</summary>
    [Test]
    public async Task AnExpense_IsPaidAsAFundExpense()
    {
        var (world, expense) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        await world.RunAsync(March(10));
        var id = await FundChargeHttp.CreatedAsync(
            await TenantHttp.Send(HttpMethod.Post, $"{FundChargeHttp.ExpensesPath(world.FundId, expense)}/pay", world.Admin));
        await BankFeedHttp.SendAsync();
        var money = await MoneyAsync(world, id);

        await money.DebitAsync();

        var fee = (await money.PostedAsync()).ShouldHaveSingleItem();
        (fee.Memo, fee.CashLegs.Single().Amount, fee.FeeDetails.Single().Kind, fee.FeeDetails.Single().BasisAmount)
            .ShouldBe(("Fund expense", -200.00m, FeeKind.FundExpense, 7_320.00m));
        var charge = (await FundChargeHttp.GetAsync(world.Admin, $"/transactions/{fee.PublicId}")).GetProperty("fundCharge");
        (FundHttp.Text(charge, "kind"), FundHttp.Text(charge, "fundExpenseName")).ShouldBe(("Expense", "Supervisor fee, year to February 2028"));
        var item = await FundChargeHttp.GetAsync(world.Admin, FundChargeHttp.ExpensesPath(world.FundId, expense));
        (item.GetProperty("accruedAmount").GetDecimal(), item.GetProperty("paidAmount").GetDecimal(), item.GetProperty("payableAmount").GetDecimal())
            .ShouldBe((200m, 200m, 0m));
    }

    /// <summary>R31: what is being paid is reserved, and what was paid is explained by its line.</summary>
    [Test]
    public async Task ABankReconciliationOfTheFund_HasNoItemForAFundCharge()
    {
        var money = await FeeOfMarchAsync();
        var before = await ReconcileAsync(money);
        before.GetProperty("reservedCash").GetDecimal().ShouldBe(930.24m);

        await money.DebitAsync();
        var after = await ReconcileAsync(money);

        after.GetProperty("reservedCash").GetDecimal().ShouldBe(0m);
        BankReconciliationHttp.Items(after).ShouldBe(BankReconciliationHttp.Items(before));
        after.GetProperty("difference").GetDecimal().ShouldBe(before.GetProperty("difference").GetDecimal());
    }

    private static async Task<JsonElement> ReconcileAsync(Money money)
    {
        await BankFeedHttp.PullAsync();
        var created = await FundHttp.JsonAsync(
            await BankReconciliationHttp.PostAsync(money.World.Admin, new { fundBankAccountId = money.FundBank.PublicId }), HttpStatusCode.Created);
        return await BankReconciliationHttp.GetAsync(money.World.Admin, created.GetProperty("id").GetGuid());
    }

    private static async Task PayAgainAsync(Money money) =>
        (await TenantHttp.Send(
            HttpMethod.Post, $"{money.Path}/pay", money.World.Admin,
            new { rowVersion = await FundChargeHttp.RowVersionAsync(money.World.Admin, money.Path) }))
        .StatusCode.ShouldBe(HttpStatusCode.NoContent);
}
