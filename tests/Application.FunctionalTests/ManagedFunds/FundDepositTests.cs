using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankReconciliations;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.MigrationBatches;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed-funds R15, R20, R22, R33: a receipt on a fund bank account is placed on an account of that fund and on no
/// other, and the item of a statement line names the fund.</summary>
[Parallelizable]
public class FundDepositTests : TestBase
{
    private const string OtherPool = "This receipt is in another bank account than the one that holds the cash of this account.";

    /// <summary>Ned's Custodial USD account, the USD account of the fund and that of a second fund of the Tenant, each with the
    /// bank account of its pool.</summary>
    private sealed record World(
        FundWorld Funds, Guid Ned, Guid FundAccount, Guid SecondFundAccount,
        ClientMoneyAccount ClientMoney, ClientMoneyAccount FundBank, ClientMoneyAccount SecondFundBank)
    {
        public string Admin => Funds.Admin;

        public static async Task<World> CreateAsync()
        {
            var funds = await FundWorld.CreateAsync("USD");
            var second = await FundOutsideHttp.InsertFundAsync(funds.Tenant.Id, "South Growth Fund", "USD");
            return new World(
                funds,
                await CustodialHttp.OpenCustodialAsync(funds.Admin, funds.People.Customer.PublicId),
                await funds.OpenAsync(),
                await funds.OpenAsync(fundId: second.PublicId),
                await BankFeedHttp.ClientMoneyAccountAsync(funds.Tenant.Id),
                await FundOutsideHttp.BankAccountAsync(funds.Fund),
                await FundOutsideHttp.BankAccountAsync(second));
        }
    }

    /// <summary>A receipt at the bank that quotes the deposit references of <paramref name="accounts"/>, pulled and processed;
    /// its item.</summary>
    private static async Task<JsonElement> ReceiveAsync(World world, ClientMoneyAccount at, decimal amount, params Guid[] accounts)
    {
        var references = new List<string>();
        foreach (var account in accounts)
        {
            references.Add(await BankFeedHttp.DepositReferenceAsync(account));
        }

        var receipt = BankFeedHttp.Feed.AddReceipt(at.AccountNumber, amount, at.Currency.Trim(), string.Join(' ', references));
        await RunAsync();
        return await ItemAsync(world, receipt);
    }

    /// <summary>One run of the job. A line that makes it throw would hold back every line after it.</summary>
    private static Task RunAsync() => Should.NotThrowAsync(BankFeedHttp.RunAsync);

    private static async Task<JsonElement> ItemAsync(World world, BankFeedLine line) =>
        await StatementLineHttp.GetAsync(world.Admin, (await BankFeedHttp.LineAsync(line.Id!)).PublicId);

    private static Guid Id(JsonElement item) => item.GetProperty("id").GetGuid();

    private static Task<HttpResponseMessage> MatchAsync(World world, JsonElement line, Guid accountId) =>
        StatementLineHttp.ActAsync(world.Admin, Id(line), "match", new() { ["accountId"] = accountId });

    private static void ShouldBeUnmatched(JsonElement item, UnmatchedReason reason)
    {
        FundHttp.Text(item, "status").ShouldBe("Unmatched", item.ToString());
        FundHttp.Text(item, "unmatchedReason").ShouldBe(reason.ToString());
    }

    /// <summary>R33: the line names its bank account in the field of its kind, and its fund.</summary>
    private static void ShouldName(JsonElement item, ClientMoneyAccount bank, ManagedFund? fund)
    {
        FundHttp.Text(item, "clientMoneyAccountId").ShouldBe(fund is null ? bank.PublicId.ToString() : null, item.ToString());
        FundHttp.Text(item, "fundBankAccountId").ShouldBe(fund is null ? null : bank.PublicId.ToString(), item.ToString());
        FundHttp.Text(item, "managedFundId").ShouldBe(fund?.PublicId.ToString());
        FundHttp.Text(item, "managedFundName").ShouldBe(fund?.Name);
    }

    [Test]
    public async Task AReceiptOnTheFundsBankAccount_ThatQuotesTheReferenceOfItsAccount_IsADeposit()
    {
        var world = await World.CreateAsync();

        var ofTheFund = await ReceiveAsync(world, world.FundBank, 500m, world.FundAccount);
        var ofNed = await ReceiveAsync(world, world.ClientMoney, 300m, world.Ned);

        FundHttp.Text(ofTheFund, "status").ShouldBe("Matched", ofTheFund.ToString());
        var match = ofTheFund.GetProperty("match");
        FundHttp.Text(match, "method").ShouldBe("Reference");
        FundHttp.Text(match, "accountId").ShouldBe(world.FundAccount.ToString());
        FundHttp.Text(match, "customerId").ShouldBeNull();
        FundHttp.Text(ofNed.GetProperty("match"), "customerId").ShouldBe(world.Funds.People.Customer.PublicId.ToString());
        var deposit = (await BankFeedHttp.TransactionsOfLineAsync(Id(ofTheFund))).Single();
        deposit.Type.ShouldBe(TransactionType.TransferIn);
        deposit.Memo.ShouldBe(Transaction.BankDepositMemo);
        deposit.CashLegs.Single().Amount.ShouldBe(500m);
        deposit.CashLegs.Single().AccountId.ShouldBe((await FundAccountHttp.FindAsync(world.FundAccount)).Id);
        (await FundAccountHttp.ItemAsync(world.Admin, world.FundAccount)).GetProperty("balance").GetDecimal().ShouldBe(500m);

        // R33: the item, the list and its two filters.
        ShouldName(ofTheFund, world.FundBank, world.Funds.Fund);
        ShouldName(ofNed, world.ClientMoney, null);
        (await StatementLineHttp.ListIdsAsync(world.Admin)).ShouldBe([Id(ofNed), Id(ofTheFund)]);
        foreach (var (query, expected) in new (string, Guid[])[]
                 {
                     ($"fundBankAccountId={world.FundBank.PublicId}", [Id(ofTheFund)]),
                     ($"clientMoneyAccountId={world.ClientMoney.PublicId}", [Id(ofNed)]),
                     ($"fundBankAccountId={world.ClientMoney.PublicId}", []),
                     ($"clientMoneyAccountId={world.FundBank.PublicId}", [])
                 })
        {
            (await StatementLineHttp.ListIdsAsync(world.Admin, $"?{query}")).ShouldBe(expected, ignoreOrder: false, query);
        }

        await FundHttp.ShouldRefuseAsync(
            await StatementLineHttp.Send(HttpMethod.Get,
                $"{StatementLineHttp.Path}?clientMoneyAccountId={world.ClientMoney.PublicId}&fundBankAccountId={world.FundBank.PublicId}", world.Admin),
            "FundBankAccountId", "Send clientMoneyAccountId or fundBankAccountId, not both.");
    }

    [Test]
    public async Task AReference_IsLookedUpAmongTheAccountsOfTheLinesPoolOnly()
    {
        var world = await World.CreateAsync();

        ShouldBeUnmatched(await ReceiveAsync(world, world.ClientMoney, 10m, world.FundAccount), UnmatchedReason.UnknownReference);
        ShouldBeUnmatched(await ReceiveAsync(world, world.FundBank, 20m, world.Ned), UnmatchedReason.UnknownReference);
        ShouldBeUnmatched(await ReceiveAsync(world, world.FundBank, 30m, world.SecondFundAccount), UnmatchedReason.UnknownReference);

        // A reference of another pool names no Account, so it does not make the line name several.
        foreach (var (bank, account) in new[] { (world.FundBank, world.FundAccount), (world.ClientMoney, world.Ned) })
        {
            var line = await ReceiveAsync(world, bank, 40m, world.Ned, world.FundAccount);
            FundHttp.Text(line, "status").ShouldBe("Matched", line.ToString());
            FundHttp.Text(line.GetProperty("match"), "accountId").ShouldBe(account.ToString());
        }

        (await FundAccountHttp.ItemAsync(world.Admin, world.SecondFundAccount)).GetProperty("balance").GetDecimal().ShouldBe(0m);
    }

    [Test]
    public async Task TheChecksOnTheAccount_HoldForAFundAccount()
    {
        var world = await World.CreateAsync();
        await BankFeedHttp.ClientMoneyAccountAsync(world.Funds.Tenant.Id, "NZD");
        var both = await FundOutsideHttp.InsertFundAsync(world.Funds.Tenant.Id, "Both Currencies Fund", "USD", "NZD");
        var inUsd = await world.Funds.OpenAsync(fundId: both.PublicId);

        ShouldBeUnmatched(
            await ReceiveAsync(world, await FundOutsideHttp.BankAccountAsync(both, "NZD"), 10m, inUsd), UnmatchedReason.CurrencyMismatch);
        ShouldBeUnmatched(await ReceiveAsync(world, world.FundBank, 10.123m, world.FundAccount), UnmatchedReason.AmountPrecision);
        (await FundAccountHttp.SetOpenAsync(world.Admin, world.FundAccount, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ShouldBeUnmatched(await ReceiveAsync(world, world.FundBank, 10m, world.FundAccount), UnmatchedReason.AccountClosed);
    }

    [Test]
    public async Task AMatchByHand_StaysInsideThePool_AndIsUndone()
    {
        var world = await World.CreateAsync();
        var ofTheFund = await ReceiveAsync(world, world.FundBank, 500m);
        var ofTheCustomers = await ReceiveAsync(world, world.ClientMoney, 300m);

        foreach (var (line, account) in new[]
                 {
                     (ofTheFund, world.Ned), (ofTheFund, world.SecondFundAccount), (ofTheCustomers, world.FundAccount)
                 })
        {
            await FundHttp.ShouldRefuseAsync(await MatchAsync(world, line, account), "AccountId", OtherPool);
        }

        var matched = await MatchAsync(world, ofTheFund, world.FundAccount);
        matched.StatusCode.ShouldBe(HttpStatusCode.NoContent, await matched.Content.ReadAsStringAsync());
        var item = await StatementLineHttp.GetAsync(world.Admin, Id(ofTheFund));
        FundHttp.Text(item.GetProperty("match"), "method").ShouldBe("Manual");
        FundHttp.Text(item.GetProperty("match"), "accountId").ShouldBe(world.FundAccount.ToString());
        (await FundAccountHttp.ItemAsync(world.Admin, world.FundAccount)).GetProperty("balance").GetDecimal().ShouldBe(500m);

        var undone = await StatementLineHttp.ActAsync(world.Admin, Id(ofTheFund), "unmatch", new() { ["note"] = "Wrong fund" });
        undone.StatusCode.ShouldBe(HttpStatusCode.NoContent, await undone.Content.ReadAsStringAsync());
        (await BankFeedHttp.TransactionsOfLineAsync(Id(ofTheFund))).Select(row => row.Type)
            .ShouldBe([TransactionType.TransferIn, TransactionType.Reversal]);
        (await FundAccountHttp.ItemAsync(world.Admin, world.FundAccount)).GetProperty("balance").GetDecimal().ShouldBe(0m);
        (await FundAccountHttp.ItemAsync(world.Admin, world.Ned)).GetProperty("balance").GetDecimal().ShouldBe(0m);
    }

    [Test]
    public async Task AReturnAndARecall_AreOfTheFundsBankAccount()
    {
        var world = await World.CreateAsync();
        var wrong = await ReceiveAsync(world, world.FundBank, 70m);
        foreach (var (action, body) in new[]
                 {
                     ("ignore", new Dictionary<string, object?> { ["note"] = "Not ours" }), ("reopen", []),
                     ("request-return", new Dictionary<string, object?> { ["note"] = "Not ours" })
                 })
        {
            var answer = await StatementLineHttp.ActAsync(world.Admin, Id(wrong), action, body);
            answer.StatusCode.ShouldBe(HttpStatusCode.NoContent, $"{action}: {await answer.Content.ReadAsStringAsync()}");
        }

        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var payment = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
                .OutgoingPayments.IgnoreQueryFilters().AsNoTracking().SingleAsync();
            payment.ClientMoneyAccountId.ShouldBe(world.FundBank.Id);
            payment.Amount.ShouldBe(70m);
        }

        // The payer's bank takes a deposit back: it is reversed on the fund account (bank-returns R3).
        var deposit = await ReceiveAsync(world, world.FundBank, 500m, world.FundAccount);
        FundHttp.Text(deposit, "status").ShouldBe("Matched", deposit.ToString());
        var stored = (await BankFeedHttp.LinesAsync(world.FundBank.Id)).Single(line => line.Amount == 500m);
        var recall = BankFeedHttp.Feed.Add(world.FundBank.AccountNumber, new BankFeedLine(
            "recall-1", DateOnly.FromDateTime(DateTime.UtcNow), BankLineDirection.Debit, 500m, "USD", "J SMITH", null, null,
            ReturnOf: stored.OutsideId));
        await RunAsync();

        FundHttp.Text(await ItemAsync(world, recall), "status").ShouldBe("Matched");
        (await FundAccountHttp.ItemAsync(world.Admin, world.FundAccount)).GetProperty("balance").GetDecimal().ShouldBe(0m);
    }

    [Test]
    public async Task AReceiptOfAFund_FundsNoMigrationBatch()
    {
        var world = await World.CreateAsync();
        var batch = await MigrationBatchHttp.CreateIdAsync(world.Admin, MigrationBatchHttp.Body(
            [MigrationBatchHttp.Entry(world.Ned, 500m)], MigrationBatchHttp.Totals(1, [MigrationBatchHttp.Money("USD", 500m)])));
        var line = await ReceiveAsync(world, world.FundBank, 500m);

        await FundHttp.ShouldRefuseAsync(
            await MigrationBatchHttp.MatchAsync(world.Admin, Id(line), batch),
            "MigrationBatchId", "A receipt of a managed fund cannot fund a migration batch.");

        FundHttp.Text(await StatementLineHttp.GetAsync(world.Admin, Id(line)), "status").ShouldBe("Unmatched");
    }

    /// <summary>R32: the other bank account that an item names is one of the fund's own, by its own field.</summary>
    [Test]
    public async Task AfterTheFundChangesItsBankAccount_TheRunNamesTheOldOne_AndNeverTheCustomers()
    {
        var world = await World.CreateAsync();
        await ReceiveAsync(world, world.FundBank, 500m, world.FundAccount);
        await ReceiveAsync(world, world.ClientMoney, 300m, world.Ned);
        var (tenantId, fundId) = (world.Funds.Tenant.PublicId, world.Funds.FundId);
        (await FundOutsideHttp.SetActiveAsync(world.Funds.System, tenantId, fundId, FundOutsideHttp.Bank, world.FundBank.PublicId, active: false))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await FundOutsideHttp.AddAsync(world.Funds.System, tenantId, fundId, FundOutsideHttp.Bank);
        var replaced = await FundOutsideHttp.BankAccountAsync(world.Funds.Fund);
        await ReceiveAsync(world, replaced, 200m, world.FundAccount);

        var created = await FundHttp.JsonAsync(
            await StatementLineHttp.Send(HttpMethod.Post, BankReconciliationHttp.Path, world.Admin, new { fundBankAccountId = replaced.PublicId }),
            HttpStatusCode.Created);
        var run = await FundHttp.JsonAsync(
            await StatementLineHttp.Send(HttpMethod.Get, $"{BankReconciliationHttp.Path}/{Id(created)}", world.Admin), HttpStatusCode.OK);

        run.GetProperty("custodialCash").GetDecimal().ShouldBe(700m);
        var item = run.GetProperty("items").EnumerateArray().Single();
        FundHttp.Text(item, "kind").ShouldBe("OtherClientMoneyAccount");
        item.GetProperty("amount").GetDecimal().ShouldBe(-500m);
        FundHttp.Text(item, "fundBankAccountId").ShouldBe(world.FundBank.PublicId.ToString());
        FundHttp.Text(item, "clientMoneyAccountId").ShouldBeNull();
    }
}
