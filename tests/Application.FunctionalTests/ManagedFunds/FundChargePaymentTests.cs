using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.FirmBankAccounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundChargeWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund charges R23 to R26, R39 and R40 (docs/features/fund-charges.md): the payment of the management fee after its month,
/// that of an expense when a person asks, and the cash of the fund that it needs.</summary>
[Parallelizable]
public class FundChargePaymentTests : TestBase
{
    private static string Path(FundChargeWorld world, Guid? id = null) =>
        $"{FundHttp.Path}/{world.FundId}/fund-charge-payments{(id is { } row ? $"/{row}" : "")}";

    private static async Task<HttpResponseMessage> PayAsync(FundChargeWorld world, Guid id, string? token = null) =>
        await TenantHttp.Send(
            HttpMethod.Post, $"{Path(world, id)}/pay", token ?? world.Admin,
            new { rowVersion = await FundChargeHttp.RowVersionAsync(world.Admin, Path(world, id)) });

    private static Task<HttpResponseMessage> PayExpenseAsync(FundChargeWorld world, Guid expenseId) =>
        TenantHttp.Send(HttpMethod.Post, $"{FundChargeHttp.ExpensesPath(world.FundId, expenseId)}/pay", world.Admin);

    private static async Task<decimal> ReservedAsync(FundChargeWorld world) =>
        (await FundAccountHttp.ItemAsync(world.Admin, world.CashAccountId)).GetProperty("reservedCash").GetDecimal();

    private static async Task<int> OpenAsync(FundChargeWorld world) =>
        (await FundHttp.GetAsync(world.Admin, world.FundId)).TryGetProperty("openFundChargePayments", out var open) ? open.GetInt32() : -1;

    /// <summary>R24, R26, §1.1: P1, stored by the run that values the last day of March.</summary>
    [Test]
    public async Task TheFeeOfAMonth_IsPaid_ByTheRunThatCompletesTheMonth()
    {
        var (world, _) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        (await world.RunAsync(March(30))).FundChargePayments.ShouldBe(0);
        (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldBeEmpty();

        var run = await world.RunAsync(March(31));

        (run.FundChargePayments, run.FundsProcessed, run.FundsFailed).ShouldBe((1, 1, 0));
        var payment = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (payment.Kind, payment.PeriodFrom, payment.PeriodTo, payment.Days, payment.AccruedAmount, payment.AverageBase, payment.Amount)
            .ShouldBe((FundChargeKind.ManagementFee, March(1), March(31), 31, 930.23698630m, 1_095_279.0323m, 930.24m));
        (payment.Status, payment.ValuationRunId, payment.RequestedByUserId, payment.CreatedBy)
            .ShouldBe((FundChargePaymentStatus.AwaitingPayment, run.Id, null, "system"));
        var outgoing = (await FundChargeDb.OutgoingAsync(payment)).ShouldHaveSingleItem();
        (outgoing.Kind, outgoing.Status, outgoing.Amount, outgoing.Currency.Trim(), outgoing.Reference, outgoing.ClientMoneyAccountId, outgoing.CreatedBy)
            .ShouldBe((OutgoingPaymentKind.FundCharge, OutgoingPaymentStatus.Pending, 930.24m, "NZD", payment.Reference, payment.FundBankAccountId!.Value, "system"));
        ((await ReservedAsync(world)), await OpenAsync(world)).ShouldBe((930.24m, 1));

        // The next month has not ended.
        (await world.RunAsync(April(2))).FundChargePayments.ShouldBe(0);
        (await FundChargeDb.PaymentsAsync(world.FundId)).Count.ShouldBe(1);
    }

    /// <summary>R24: the months that a run completes together are paid in one payment. It has no day to value, or it is not the
    /// first, all the same.</summary>
    [Test]
    public async Task MonthsThatAreCompleteTogether_ArePaidInOne_AndARunWithNoDayPaysWhatIsLeft()
    {
        var (world, _) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);

        await world.RunAsync(April(30));

        var payment = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (payment.PeriodFrom, payment.PeriodTo, payment.Days, payment.AccruedAmount, payment.Amount)
            .ShouldBe((March(1), April(30), 61, 1_830.23698630m, 1_830.24m));

        await FundChargeDb.RemovePaymentsAsync(world.FundId);
        var again = await world.RunAsync(April(30));

        (again.FundChargePayments, again.FundsProcessed, again.FundDaysValued).ShouldBe((1, 0, 0));
        (await FundChargeDb.PaymentsAsync(world.FundId)).Single().Amount.ShouldBe(1_830.24m);
    }

    /// <summary>R24: counted as failed, not as waiting too, and the next run does it.</summary>
    [Test]
    public async Task AStepThatFails_CountsTheFundAsFailed_AndTheNextRunPays()
    {
        var (world, _) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);

        var failed = await FundChargeDb.RunFailingAsync(world.Fund.Tenant.Id, March(31));
        (failed.FundsProcessed, failed.FundsFailed, failed.FundsWaiting, failed.FundChargePayments).ShouldBe((1, 1, 0, 0));
        failed.FundDaysValued.ShouldBe(38);

        var withNoDay = await FundChargeDb.RunFailingAsync(world.Fund.Tenant.Id, March(31));
        (withNoDay.FundsProcessed, withNoDay.FundsFailed, withNoDay.FundsWaiting, withNoDay.FundChargePayments).ShouldBe((1, 1, 0, 0));

        (await world.RunAsync(March(31))).FundChargePayments.ShouldBe(1);
    }

    [Test]
    public async Task AFundWithNoRate_AndAMonthThatAccruedNothing_HaveNoPayment()
    {
        var world = await CreateAsync(unit: false);
        await FundChargeDb.AddRateAsync(world.FundId, April(1), 1m);

        (await world.RunAsync(March(31))).FundChargePayments.ShouldBe(0);

        (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldBeEmpty();
        (await ReservedAsync(world), await OpenAsync(world)).ShouldBe((0m, 0));
    }

    /// <summary>§8.1: the item, and the run item of R24.</summary>
    [Test]
    public async Task ThePayment_IsReadWithItsAccountsAndWhatWasSent()
    {
        var (world, _) = await WithChargesAsync(unit: false);
        var firmBank = await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId, accountNumber: "02-0500-0769031-00");
        var run = await world.RunAsync(March(31));
        var stored = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        var fundBank = await FundOutsideHttp.BankAccountAsync(world.Fund.Fund, "NZD");

        var item = await FundChargeHttp.GetAsync(world.Admin, Path(world, stored.PublicId));

        item.EnumerateObject().Select(field => field.Name).ShouldBe([
            "id", "kind", "fundExpenseId", "fundExpenseName", "periodFrom", "periodTo", "days", "accruedAmount", "averageBase", "currency",
            "amount", "reference", "status", "failure", "paidAt", "createdAt", "payingAccount", "payee", "requestedBy", "transactionId",
            "payments", "rowVersion"]);
        (item.GetProperty("id").GetGuid(), FundHttp.Text(item, "kind"), FundHttp.Text(item, "periodFrom"), FundHttp.Text(item, "periodTo"))
            .ShouldBe((stored.PublicId, "ManagementFee", "2021-03-01", "2021-03-31"));
        (item.GetProperty("days").GetInt32(), item.GetProperty("accruedAmount").GetDecimal(), item.GetProperty("averageBase").GetDecimal(), item.GetProperty("amount").GetDecimal())
            .ShouldBe((31, 930.23698630m, 1_095_279.0323m, 930.24m));
        (FundHttp.Text(item, "currency"), FundHttp.Text(item, "reference"), FundHttp.Text(item, "status")).ShouldBe(("NZD", stored.Reference, "AwaitingPayment"));
        new[] { "fundExpenseId", "fundExpenseName", "failure", "paidAt", "requestedBy", "transactionId" }
            .ShouldAllBe(field => item.GetProperty(field).ValueKind == JsonValueKind.Null);
        var (paying, payee) = (item.GetProperty("payingAccount"), item.GetProperty("payee"));
        (paying.GetProperty("id").GetGuid(), FundHttp.Text(paying, "accountName"), FundHttp.Text(paying, "accountNumber"))
            .ShouldBe((fundBank.PublicId, fundBank.AccountName, "****" + LettersAndDigits(fundBank.AccountNumber)[^4..]));
        (payee.GetProperty("id").GetGuid(), FundHttp.Text(payee, "accountName")).ShouldBe((firmBank, "Demo Wealth Limited"));
        FundHttp.Text(payee, "accountNumber")!.ShouldStartWith("****");
        var sent = item.GetProperty("payments").EnumerateArray().ShouldHaveSingleItem();
        (FundHttp.Text(sent, "status"), sent.GetProperty("attempts").GetInt32(), sent.GetProperty("lastFailure").ValueKind)
            .ShouldBe(("Pending", 0, JsonValueKind.Null));

        (await FundChargeHttp.GetAsync(world.Admin, $"/valuation-runs/{run.PublicId}")).GetProperty("fundChargePayments").GetInt32().ShouldBe(1);

        static string LettersAndDigits(string number) => new(number.Where(char.IsLetterOrDigit).ToArray());
    }

    /// <summary>R25: 740.00 through 04-06, and then only what has accrued since.</summary>
    [Test]
    public async Task AnExpense_IsPaidWhenAPersonAsks_ThroughTheLastStoredDay()
    {
        var (world, expense) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        await world.RunAsync(April(6));

        var response = await PayExpenseAsync(world, expense);

        var id = await FundChargeHttp.CreatedAsync(response);
        response.Headers.Location!.ToString().ShouldEndWith($"/managed-funds/{world.FundId}/fund-charge-payments/{id}");
        var item = await FundChargeHttp.GetAsync(world.Admin, Path(world, id));
        (FundHttp.Text(item, "kind"), item.GetProperty("fundExpenseId").GetGuid(), FundHttp.Text(item, "fundExpenseName"))
            .ShouldBe(("Expense", expense, "Supervisor fee, year to February 2028"));
        (FundHttp.Text(item, "periodFrom"), FundHttp.Text(item, "periodTo"), item.GetProperty("days").GetInt32(), item.GetProperty("amount").GetDecimal())
            .ShouldBe(("2021-03-01", "2021-04-06", 37, 740.00m));
        (item.GetProperty("averageBase").ValueKind, FundHttp.Text(item, "status")).ShouldBe((JsonValueKind.Null, "AwaitingPayment"));
        FundHttp.Text(item.GetProperty("requestedBy"), "name").ShouldNotBeNullOrEmpty();
        var stored = (await FundChargeDb.PaymentsAsync(world.FundId)).Single(row => row.PublicId == id);
        (stored.ValuationRunId, stored.CreatedBy == "system").ShouldBe((null, false));
        (await ReservedAsync(world), await OpenAsync(world)).ShouldBe((930.24m + 740.00m, 2));

        await FundHttp.ShouldRefuseAsync(await PayExpenseAsync(world, expense), "", "Nothing of this expense is accrued and unpaid.");
        (await FundChargeHttp.GetAsync(world.Admin, FundChargeHttp.ExpensesPath(world.FundId, expense))).GetProperty("payableAmount").GetDecimal()
            .ShouldBe(0m);

        await world.RunAsync(April(8));
        (await FundChargeHttp.GetAsync(world.Admin, FundChargeHttp.ExpensesPath(world.FundId, expense))).GetProperty("payableAmount").GetDecimal()
            .ShouldBe(40.00m);
        var second = await FundChargeHttp.GetAsync(world.Admin, Path(world, await FundChargeHttp.CreatedAsync(await PayExpenseAsync(world, expense))));
        (FundHttp.Text(second, "periodFrom"), FundHttp.Text(second, "periodTo"), second.GetProperty("amount").GetDecimal())
            .ShouldBe(("2021-04-07", "2021-04-08", 40.00m));
    }

    [Test]
    public async Task AnExpense_WithNothingAccrued_IsNotPaid()
    {
        var world = await CreateAsync(unit: false);
        var proposed = await FundChargeDb.AddExpenseAsync(world.FundId, March(1), approved: false);
        var later = await FundChargeDb.AddExpenseAsync(world.FundId, March(10), name: "Audit fee");

        await FundHttp.ShouldRefuseAsync(await PayExpenseAsync(world, later), "", "Nothing of this expense is accrued and unpaid.");
        await world.RunAsync(March(5));
        foreach (var expense in new[] { proposed, later })
        {
            await FundHttp.ShouldRefuseAsync(await PayExpenseAsync(world, expense), "", "Nothing of this expense is accrued and unpaid.");
        }

        (await PayExpenseAsync(world, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>R26: the fund cannot cover it, so nothing is sent and nothing reserved, until a person has it paid.</summary>
    [Test]
    public async Task APaymentTheFundCannotCover_AwaitsItsCash_AndIsPaidWhenAPersonAsks()
    {
        var (world, _) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        await world.SpendAsync(1_094_590m);

        await world.RunAsync(March(31));

        var waiting = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (waiting.Status, waiting.Failure, waiting.FundBankAccountId is null, waiting.FirmBankAccountId is null)
            .ShouldBe((FundChargePaymentStatus.AwaitingCash, null, false, false));
        (await FundChargeDb.OutgoingAsync(waiting)).ShouldBeEmpty();
        (await ReservedAsync(world), await OpenAsync(world)).ShouldBe((0m, 1));
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, waiting.PublicId), "Status", "The fund account can pay 410.00 NZD and this payment is 930.24 NZD.");

        await FundAccountHttp.AddCashAsync(world.CashAccountId, 520.24m);
        (await PayAsync(world, waiting.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var started = (await FundChargeDb.PaymentsAsync(world.FundId)).Single();
        started.Status.ShouldBe(FundChargePaymentStatus.AwaitingPayment);
        (await FundChargeDb.OutgoingAsync(started)).Single().Amount.ShouldBe(930.24m);
        (await ReservedAsync(world)).ShouldBe(930.24m);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, waiting.PublicId), "Status", "This payment is AwaitingPayment and cannot be paid again.");
    }

    /// <summary>R26: the unit holders who are owed money come before the firm, and a redemption that is paid later leaves what is
    /// being paid to the firm.</summary>
    [Test]
    public async Task WhatIsOwedToTheUnitHolders_ComesFirst()
    {
        var (world, _) = await WithChargesAsync();
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        await world.SpendAsync(1_093_000m);
        await DealingDb.RedeemAsync(world.FundId, world.HolderId!.Value, RedemptionForm.Units, 1_500m, March(31));

        await world.RunAsync(March(31));

        var redemption = (await DealingSettlementDb.OfAsync(world.FundId)).ShouldHaveSingleItem();
        redemption.Status.ShouldBe(DealingSettlementStatus.AwaitingPayment);
        var fee = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (fee.Status, fee.Amount).ShouldBe((FundChargePaymentStatus.AwaitingCash, 930.24m));

        // The fee gets its cash and is being paid; the next redemption cannot take it.
        await FundAccountHttp.AddCashAsync(world.CashAccountId, 600m);
        (await PayAsync(world, fee.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await DealingDb.RedeemAsync(world.FundId, world.HolderId!.Value, RedemptionForm.Units, 500m, April(1));
        await world.RunAsync(April(1));

        (await DealingSettlementDb.OfAsync(world.FundId))[^1].Status.ShouldBe(DealingSettlementStatus.AwaitingCash);
    }

    /// <summary>R26: with no bank account on a side the payment fails, and is paid once there is one.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task WithNoActiveBankAccountOnASide_ThePaymentFails(bool ofTheFund)
    {
        var (world, _) = await WithChargesAsync(unit: false);
        var fundBank = await FundOutsideHttp.BankAccountAsync(world.Fund.Fund, "NZD");
        if (ofTheFund)
        {
            await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
            await DealingSettlementDb.SetActiveAsync(fundBank.Id, active: false);
        }

        await world.RunAsync(March(31));

        var failed = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (failed.Status, failed.Failure, failed.FundBankAccountId is null, failed.FirmBankAccountId is null)
            .ShouldBe((FundChargePaymentStatus.PaymentFailed, FundChargePaymentFailure.NoBankAccount, ofTheFund, !ofTheFund));
        (await FundChargeDb.OutgoingAsync(failed)).ShouldBeEmpty();
        var item = await FundChargeHttp.GetAsync(world.Admin, Path(world, failed.PublicId));
        item.GetProperty(ofTheFund ? "payingAccount" : "payee").ValueKind.ShouldBe(JsonValueKind.Null);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, failed.PublicId), "Status",
            ofTheFund ? "The fund has no active bank account in NZD." : "The firm has no active bank account in NZD.");

        if (ofTheFund)
        {
            await DealingSettlementDb.SetActiveAsync(fundBank.Id, active: true);
        }
        else
        {
            await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        }

        (await PayAsync(world, failed.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FundChargeDb.PaymentsAsync(world.FundId)).Single().Status.ShouldBe(FundChargePaymentStatus.AwaitingPayment);
    }

    [Test]
    public async Task ThePayments_AreListedByTheirLastDay_WithTheirFilters()
    {
        var (world, expense) = await WithChargesAsync(unit: false);
        await FirmBankHttp.CreateAsync(world.Fund.System, world.Fund.Tenant.PublicId);
        await world.RunAsync(April(2));
        var ofExpense = await FundChargeHttp.CreatedAsync(await PayExpenseAsync(world, expense));
        var fee = (await FundChargeDb.PaymentsAsync(world.FundId)).Single(row => row.Kind == FundChargeKind.ManagementFee);
        await FundChargeDb.SetPaidAsync(fee);

        (await IdsAsync("")).ShouldBe([ofExpense, fee.PublicId]);
        (await IdsAsync("?kind=ManagementFee")).ShouldBe([fee.PublicId]);
        (await IdsAsync($"?fundExpenseId={expense}")).ShouldBe([ofExpense]);
        (await IdsAsync("?status=Paid,PaymentFailed")).ShouldBe([fee.PublicId]);
        (await IdsAsync("?open=true")).ShouldBe([ofExpense]);
        (await IdsAsync("?page=2&pageSize=1")).ShouldBe([fee.PublicId]);
        (await FundChargeHttp.ItemsAsync(world.Admin, Path(world)))[0].EnumerateObject().Select(field => field.Name).ShouldBe([
            "id", "kind", "fundExpenseId", "fundExpenseName", "periodFrom", "periodTo", "days", "accruedAmount", "averageBase", "currency",
            "amount", "reference", "status", "failure", "paidAt", "createdAt"]);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{Path(world)}?status=Open", world.Admin), "Status",
            "Status must be one or more of AwaitingCash, AwaitingPayment, PaymentFailed, Paid, comma-separated.");
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{Path(world)}?kind=Fee", world.Admin), "Kind", "Kind must be ManagementFee or Expense.");
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, fee.PublicId), "Status", "This payment is Paid and cannot be paid again.");

        async Task<List<Guid>> IdsAsync(string query) =>
            (await FundChargeHttp.ItemsAsync(world.Admin, Path(world) + query)).Select(item => item.GetProperty("id").GetGuid()).ToList();
    }

    /// <summary>R1: the request to pay an expense has no body, so a Tenant could only be named in the query.</summary>
    [Test]
    public async Task ARequestToPayAnExpense_ThatNamesATenant_IsRefused()
    {
        var (world, expense) = await WithChargesAsync(unit: false);
        await world.RunAsync(March(2));

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(
                HttpMethod.Post, $"{FundChargeHttp.ExpensesPath(world.FundId, expense)}/pay?tenantId={world.Fund.Tenant.PublicId}", world.Admin),
            "TenantId", "TenantId cannot be set.");

        (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ATenantAdminPays_TheOfficerAndTheSystemAdminRead_AndNobodyElseDoes()
    {
        var (world, expense) = await WithChargesAsync(unit: false);
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        await world.RunAsync(March(31));
        var id = (await FundChargeDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem().PublicId;
        var body = new { rowVersion = FundChargeHttp.AnyRowVersion };
        (HttpMethod Method, string Path, object? Body)[] reads = [(HttpMethod.Get, Path(world), null), (HttpMethod.Get, Path(world, id), null)];
        (HttpMethod Method, string Path, object? Body)[] writes =
            [(HttpMethod.Post, $"{Path(world, id)}/pay", body), (HttpMethod.Post, $"{FundChargeHttp.ExpensesPath(world.FundId, expense)}/pay", null)];

        foreach (var (method, path, content) in reads.Concat(writes))
        {
            var isRead = method == HttpMethod.Get;
            (await TenantHttp.Send(method, path, null, content)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
            foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer })
            {
                (await TenantHttp.Send(method, path, token, content)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, path);
            }

            foreach (var token in new[] { world.Fund.Officer, world.Fund.System })
            {
                (await TenantHttp.Send(method, path, token, content)).StatusCode.ShouldBe(isRead ? HttpStatusCode.OK : HttpStatusCode.Forbidden, path);
            }

            (await TenantHttp.Send(method, path, other.Admin, content)).StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
        }

        (await TenantHttp.Send(HttpMethod.Post, $"{Path(world, id)}/pay", world.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TenantHttp.Send(HttpMethod.Post, $"{Path(world, Guid.NewGuid())}/pay", world.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Post, $"{Path(world, id)}/pay", world.Admin, new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(
                HttpMethod.Post, $"{Path(world, id)}/pay", world.Admin, new { body.rowVersion, tenantId = world.Fund.Tenant.PublicId }),
            "TenantId", "TenantId cannot be set.");
    }
}
