using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Custodian;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankReconciliations;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionFeedHttp;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionHttp;
using static MyWealthV2.Application.FunctionalTests.CorporateActions.CorporateActionRuns;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed-funds R27: a split and a bonus issue reach every Custodial account of the Tenant that holds the
/// Instrument, of every custody pool. R28, R29: a dividend is paid to each pool by its own receipt, and a fund account
/// has no New Zealand tax withheld.</summary>
[Parallelizable]
public class FundCorporateActionTests : TestBase
{
    /// <summary>Ned with 100 shares of <c>ACME.SIM</c>, Olga with 10, and the fund with 1,000 and some cash.</summary>
    private sealed record World(
        FundWorld Funds, Holders Holders, Guid FundAccount, SafekeepingAccount Safekeeping, SafekeepingAccount FundSafekeeping,
        ClientMoneyAccount ClientMoney, ClientMoneyAccount FundBank)
    {
        public string Admin => Funds.Admin;

        /// <summary>A credit on the bank account that quotes the party action id of the dividend, pulled and processed.</summary>
        public async Task<BankStatementLine> ReceiveAsync(ClientMoneyAccount account, decimal amount)
        {
            var credit = BankFeedHttp.Feed.AddReceipt(
                account.AccountNumber, amount, "USD", DividendId, "Simulator Custody", "SIM-CUSTODY");
            await BankFeedHttp.RunAsync();
            return await BankFeedHttp.LineAsync(credit.Id!);
        }

        public Task<HttpResponseMessage> MatchAsync(BankStatementLine line, Guid actionId) =>
            StatementLineHttp.ActAsync(Admin, line.PublicId, "match", new() { ["corporateActionId"] = actionId, ["note"] = "Checked" });

        public async Task<Guid> ActionIdAsync() => (await ActionsOfAsync(Funds.Tenant.Id)).Single().PublicId;
    }

    private const string DividendId = "w-CA3";

    private static async Task<World> CreateAsync()
    {
        var funds = await FundWorld.CreateAsync("USD");
        var holders = await HoldersAsync(funds.People, "ACME.SIM");
        var world = new World(
            funds, holders, await funds.OpenAsync(), await SafekeepingHttp.EnsureActiveAsync(funds.Tenant.Id, "USD"),
            await FundOutsideHttp.SafekeepingAccountAsync(funds.Fund), await BankFeedHttp.ClientMoneyAccountAsync(funds.Tenant.Id),
            await FundOutsideHttp.BankAccountAsync(funds.Fund));
        await FundAccountHttp.AddCashAsync(world.FundAccount, 50_000m);
        await OrderHttp.InsertHoldingAsync(world.FundAccount, holders.InstrumentId, 1_000m);
        return world;
    }

    /// <summary>A dividend of <c>ACME.SIM</c> that went ex: 1.00 a share with 15 % foreign tax unless told otherwise, so the
    /// Customers wait for 93.50 and the fund for 850.00.</summary>
    private static async Task<Guid> GoExAsync(
        World world, decimal amount = 1.00m, DividendTaxSource taxSource = DividendTaxSource.Foreign, decimal credit = 0m,
        decimal rate = 15m, decimal? price = null)
    {
        await DeliverAsync(DividendWorld.Item(amount: amount, taxSource: taxSource, credit: credit, rate: rate, price: price));
        await DeliverAsync(DividendWorld.Item(
            version: 2, status: PartyActionStatus.Effective, amount: amount, taxSource: taxSource, credit: credit, rate: rate, price: price));
        return await world.ActionIdAsync();
    }

    private static async Task<List<(string? Role, decimal Amount, string? Tax)>> DividendLegsAsync(World world, Guid account) =>
        (await GetAsync(world.Admin, $"/transactions?accountId={account}&pageSize=100")).GetProperty("items").EnumerateArray()
        .Where(item => FundHttp.Text(item, "type") == "Dividend")
        .SelectMany(item => item.GetProperty("cash").EnumerateArray())
        .Select(leg => (FundHttp.Text(leg, "role"), leg.GetProperty("amount").GetDecimal(),
            leg.GetProperty("tax").ValueKind == JsonValueKind.Null ? null : FundHttp.Text(leg.GetProperty("tax"), "kind")))
        .ToList();

    private static async Task<List<(string Kind, string Class, decimal Amount, int Count)>> DividendItemsAsync(World world, object body)
    {
        var created = await FundHttp.JsonAsync(await BankReconciliationHttp.PostAsync(world.Admin, body), HttpStatusCode.Created);
        var run = await BankReconciliationHttp.GetAsync(world.Admin, created.GetProperty("id").GetGuid());
        return BankReconciliationHttp.Items(run).Where(item => item.Kind.StartsWith("Dividend", StringComparison.Ordinal)).ToList();
    }

    private static async Task<List<JsonElement>> EntitlementItemsAsync(string token, Guid actionId) =>
        (await GetAsync(token, $"{Root}/{actionId}/entitlements")).GetProperty("items").EnumerateArray().ToList();

    [TestCase(CorporateActionKind.Split, 2, 1, 2_000)]
    [TestCase(CorporateActionKind.Bonus, 1, 10, 1_100)]
    public async Task AShareChange_IsPostedOnTheFundAccount_AsOnAnAccountOfACustomer(
        CorporateActionKind kind, int ratioNew, int ratioHeld, decimal after)
    {
        var world = await CreateAsync();
        await AddPriceAsync(world.Holders.InstrumentId, Today, 25m);
        var order = await OrderHttp.PlaceAsync(world.Admin, world.FundAccount, world.Holders.InstrumentId, "Buy", 1m);
        await DeliverAsync(Item(kind: kind, ratioNew: ratioNew, ratioHeld: ratioHeld));
        await DeliverAsync(Item(version: 2, status: PartyActionStatus.Effective, kind: kind, ratioNew: ratioNew, ratioHeld: ratioHeld));
        var action = await world.ActionIdAsync();

        // The open order of the fund account gets the cancel of the platform, as any order in the Instrument.
        (await OrderHttp.OrderAsync(order)).Status.ShouldBe(OrderStatus.Cancelled);
        (await RunApplyAsync()).Posted.ShouldBe(3);

        var items = await EntitlementItemsAsync(world.Admin, action);
        items.Select(item => (item.GetProperty("accountId").GetGuid(), FundHttp.Text(item, "customerName"), FundHttp.Text(item, "managedFundName")))
            .ShouldBe([(world.Holders.Ned, "Ned North", null), (world.Holders.Olga, items[1].GetProperty("customerName").GetString(), null),
                (world.FundAccount, null, "North Balanced Fund")]);
        FundHttp.Text(items[2], "customerId").ShouldBeNull();
        FundHttp.Text(items[2], "managedFundId").ShouldBe(world.Funds.FundId.ToString());
        (FundHttp.Text(items[2], "status"), items[2].GetProperty("quantityBefore").GetDecimal(), items[2].GetProperty("quantityAfter").GetDecimal())
            .ShouldBe(("Posted", 1_000m, after));
        (await ItemAsync(world.Admin, action)).GetProperty("entitlements").GetProperty("total").GetInt32().ShouldBe(3);

        // An Adviser sees the entitlements of assigned Customers only.
        (await EntitlementItemsAsync(world.Funds.Adviser, action)).Select(item => item.GetProperty("accountId").GetGuid())
            .ShouldBe([world.Holders.Ned]);

        // Each custodian account reports its own movement; both are matched to the one corporate action.
        foreach (var (account, quantity) in new[] { (world.Safekeeping, 110m), (world.FundSafekeeping, after - 1_000m) })
        {
            TransferHttp.Feed.AddMovement(account.AccountNumber, CustodyMovementDirection.In, "ACME.SIM", quantity,
                kind: CustodyMovementKind.CorporateAction, corporateActionId: "w-CA1");
        }

        await TransferHttp.PullAndProcessAsync();
        foreach (var account in new[] { world.Safekeeping, world.FundSafekeeping })
        {
            (await TransferHttp.MovementsAsync(account.Id)).ShouldHaveSingleItem().Status.ShouldBe(CustodyMovementStatus.Matched);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ADividend_IsPostedPerPool_EachOnItsOwnReceipt_InEitherOrder(bool fundFirst)
    {
        var world = await CreateAsync();
        var id = await GoExAsync(world);
        var fund = (Account: world.FundBank, Amount: 850.00m, Posted: 1);
        var customers = (Account: world.ClientMoney, Amount: 93.50m, Posted: 2);
        var (first, second) = fundFirst ? (fund, customers) : (customers, fund);

        // (b) The expected amount is about the Customers' pool.
        (await ItemAsync(world.Admin, id)).GetProperty("payment").GetProperty("expectedAmount").GetDecimal().ShouldBe(93.50m);
        (await RunApplyAsync()).Posted.ShouldBe(0);

        var line = await world.ReceiveAsync(first.Account, first.Amount);
        (line.Status, line.MatchMethod).ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.Dividend));
        (await RunApplyAsync()).Posted.ShouldBe(first.Posted);
        var half = await ItemAsync(world.Admin, id);
        FundHttp.Text(half, "status").ShouldBe("Effective");
        (FundHttp.Text(half.GetProperty("payment"), "paidAt") is null).ShouldBe(fundFirst);

        // Each pool's reconciliation reads its own receipt: the received one is posted, the other has nothing yet.
        (await DividendItemsAsync(world, new { fundBankAccountId = world.FundBank.PublicId })).ShouldBeEmpty();
        (await DividendItemsAsync(world, new { clientMoneyAccountId = world.ClientMoney.PublicId })).ShouldBeEmpty();

        var other = await world.ReceiveAsync(second.Account, second.Amount);
        other.Status.ShouldBe(BankStatementLineStatus.Matched);
        object secondPool = fundFirst ? new { clientMoneyAccountId = world.ClientMoney.PublicId } : new { fundBankAccountId = world.FundBank.PublicId };
        (await DividendItemsAsync(world, secondPool)).ShouldBe([("DividendsNotPosted", "Timing", second.Amount, 1)]);
        (await RunApplyAsync()).Posted.ShouldBe(second.Posted);
        (await DividendItemsAsync(world, secondPool)).ShouldBeEmpty();

        FundHttp.Text(await ItemAsync(world.Admin, id), "status").ShouldBe("Applied");
        var items = await EntitlementItemsAsync(world.Admin, id);
        items.ShouldAllBe(item => FundHttp.Text(item, "status") == "Posted");
        items.Select(item => FundHttp.Text(item, "statementLineId"))
            .ShouldBe([null, null, (fundFirst ? line : other).PublicId.ToString()]);
        FundHttp.Text(items[0], "receivedAmount").ShouldBeNull();
        items[2].GetProperty("receivedAmount").GetDecimal().ShouldBe(850.00m);
        items[2].GetProperty("netAmount").GetDecimal().ShouldBe(850.00m);
        (await DividendLegsAsync(world, world.Holders.Ned)).ShouldContain(leg => leg.Tax == "Rwt");
    }

    [TestCase(DividendTaxSource.Foreign, 1.00, 0, 15, 850.00)]
    [TestCase(DividendTaxSource.NewZealand, 0.72, 0.28, 0, 720.00)]
    public async Task ADividend_OnAFundAccount_HasNoNewZealandTax_AndKeepsItsForeignTax(
        DividendTaxSource taxSource, decimal amount, decimal credit, decimal rate, decimal net)
    {
        var world = await CreateAsync();
        await GoExAsync(world, amount, taxSource, credit, rate);
        await world.ReceiveAsync(world.FundBank, net);

        (await RunApplyAsync()).Posted.ShouldBe(1);

        List<(string?, decimal, string?)> expected = [("Principal", amount * 1_000m, null)];
        if (rate > 0m)
        {
            expected.Add(("Tax", -150.00m, "ForeignWithholding"));
        }

        (await DividendLegsAsync(world, world.FundAccount)).ShouldBe(expected, ignoreOrder: true);
        var posting = (await GetAsync(world.Admin, $"/transactions?accountId={world.FundAccount}&pageSize=100")).GetProperty("items")
            .EnumerateArray().Single(item => FundHttp.Text(item, "type") == "Dividend");
        posting.GetProperty("dividend").GetProperty("imputationCredit").GetDecimal().ShouldBe(credit * 1_000m);
        (await FundAccountHttp.CashAsync(world.Admin, world.FundAccount)).ShouldBe(50_000m - 25_000m + net);
    }

    [Test]
    public async Task AReceiptOfTheFund_ThatDoesNotFit_WaitsForAMatchByHand()
    {
        var world = await CreateAsync();
        var id = await GoExAsync(world);

        var line = await world.ReceiveAsync(world.FundBank, 849.97m);
        (line.Status, line.UnmatchedReason).ShouldBe((BankStatementLineStatus.Unmatched, UnmatchedReason.DividendMismatch));
        (await world.MatchAsync(line, id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RunApplyAsync()).Posted.ShouldBe(1);
        (await EntitlementItemsAsync(world.Admin, id))[2].GetProperty("receivedAmount").GetDecimal().ShouldBe(849.97m);
        (await DividendItemsAsync(world, new { fundBankAccountId = world.FundBank.PublicId }))
            .ShouldBe([("DividendDifference", "Known", -0.03m, 1)]);

        // One receipt: a second line of the same dividend waits, and no hand can match it. A matched receipt stays.
        var again = await world.ReceiveAsync(world.FundBank, 850.00m);
        again.UnmatchedReason.ShouldBe(UnmatchedReason.DividendMismatch);
        await FundHttp.ShouldRefuseAsync(
            await world.MatchAsync(again, id), "CorporateActionId", "This fund has no dividend entitlement that waits for its payment.");
        (await StatementLineHttp.ActAsync(world.Admin, line.PublicId, "unmatch", new() { ["note"] = "Wrong" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // The Customers still wait for theirs, and take it.
        var customers = await world.ReceiveAsync(world.ClientMoney, 93.50m);
        customers.Status.ShouldBe(BankStatementLineStatus.Matched);
        (await RunApplyAsync()).Posted.ShouldBe(2);
    }

    /// <summary>Dividends R49: the item says what each fund is owed beside what the Customers are, so that a person can match the
    /// receipt of the fund. Whoever cannot see the account of a fund does not read it.</summary>
    [Test]
    public async Task TheItemOfADividend_SaysWhatEachFundIsOwed_AndWhatItReceived()
    {
        var world = await CreateAsync();
        var second = await FundOutsideHttp.InsertFundAsync(world.Funds.Tenant.Id, "South Growth Fund", "USD");
        var account = await world.Funds.OpenAsync(fundId: second.PublicId);
        await FundAccountHttp.AddCashAsync(account, 50_000m);
        await OrderHttp.InsertHoldingAsync(account, world.Holders.InstrumentId, 200m);
        await DeliverAsync(DividendWorld.Item(rate: 15m));
        var id = await world.ActionIdAsync();
        FundPayments(await ItemAsync(world.Admin, id)).ShouldBeEmpty();

        await DeliverAsync(DividendWorld.Item(version: 2, status: PartyActionStatus.Effective, rate: 15m));
        FundPayments(await ItemAsync(world.Admin, id)).ShouldBe([
            (world.Funds.FundId, "North Balanced Fund", "Pending", 850.00m, null),
            (second.PublicId, "South Growth Fund", "Pending", 170.00m, null)
        ]);

        await world.ReceiveAsync(world.FundBank, 849.99m);
        (await RunApplyAsync()).Posted.ShouldBe(1);
        var list = (await GetAsync(world.Admin, $"{Root}?kind=Dividend&status=Effective")).GetProperty("items").EnumerateArray().Single();
        FundPayments(list).ShouldBe([
            (world.Funds.FundId, "North Balanced Fund", "Posted", 850.00m, 849.99m),
            (second.PublicId, "South Growth Fund", "Pending", 170.00m, null)
        ]);
        FundPayments(await ItemAsync(world.Funds.Adviser, id)).ShouldBeEmpty();
    }

    /// <summary>Dividends R67 to R69: the fund was paid and the Customers were not, so only theirs is ended. What the fund received is
    /// booked, and the dividend is Applied: its ex-date is taken.</summary>
    [Test]
    public async Task TheEndOfADividend_LeavesTheFundThatHasItsReceipt()
    {
        var world = await CreateAsync();
        var id = await GoExAsync(world);
        await world.ReceiveAsync(world.FundBank, 850.00m);

        await EndAsync(world.Admin, world.Funds.SecondAdmin, id);

        var item = await ItemAsync(world.Admin, id);
        (FundHttp.Text(item, "status"), item.GetProperty("payment").GetProperty("expectedAmount").GetDecimal()).ShouldBe(("Effective", 0m));
        FundPayments(item).ShouldBe([(world.Funds.FundId, "North Balanced Fund", "Pending", 850.00m, 850.00m)]);
        (await world.ReceiveAsync(world.ClientMoney, 93.50m)).UnmatchedReason.ShouldBe(UnmatchedReason.DividendMismatch);
        (await RunApplyAsync()).Posted.ShouldBe(1);
        (await EntitlementItemsAsync(world.Admin, id)).Select(row => (FundHttp.Text(row, "status"), FundHttp.Text(row, "reason")))
            .ShouldBe([("NotApplied", "Ended"), ("NotApplied", "Ended"), ("Posted", null)]);
        FundHttp.Text(await ItemAsync(world.Admin, id), "status").ShouldBe("Applied");
    }

    /// <summary>Managed-funds R28, dividends R68, R70: a fund whose dividend is ended is owed nothing, and its account can be
    /// closed.</summary>
    [Test]
    public async Task TheEndOfADividend_LeavesAFundAccountThatCanBeClosed()
    {
        var world = await CreateAsync();
        var id = await GoExAsync(world);
        var account = await FundAccountHttp.FindAsync(world.FundAccount);
        (await PendingDividendsAsync()).ShouldBe(1);

        await EndAsync(world.Admin, world.Funds.SecondAdmin, id);

        FundPayments(await ItemAsync(world.Admin, id)).ShouldBe([(world.Funds.FundId, "North Balanced Fund", "NotApplied", 0m, null)]);
        (await PendingDividendsAsync()).ShouldBe(0);
        (await EntitlementsAsync(id)).Single(row => row.AccountId == account.Id).Reason.ShouldBe(EntitlementReason.Ended);
        (await world.ReceiveAsync(world.FundBank, 850.00m)).UnmatchedReason.ShouldBe(UnmatchedReason.DividendMismatch);

        async Task<int> PendingDividendsAsync() =>
            (await FundAccountHttp.ItemAsync(world.Admin, world.FundAccount)).GetProperty("pendingDividends").GetInt32();
    }

    private static List<(Guid Fund, string? Name, string? Status, decimal Expected, decimal? Received)> FundPayments(JsonElement item) =>
        item.GetProperty("fundPayments").EnumerateArray()
            .Select(row => (row.GetProperty("managedFundId").GetGuid(), FundHttp.Text(row, "managedFundName"), FundHttp.Text(row, "status"),
                row.GetProperty("expectedAmount").GetDecimal(),
                row.GetProperty("receivedAmount") is { ValueKind: JsonValueKind.Number } received ? received.GetDecimal() : (decimal?)null))
            .ToList();

    [Test]
    public async Task ADividendThatOnlyTheFundIsEntitledTo_ExpectsNothingFromTheCustomers_AndIsAppliedWithTheFund()
    {
        var world = await CreateAsync();
        foreach (var (account, quantity) in new[] { (world.Holders.Ned, 100m), (world.Holders.Olga, 10m) })
        {
            await Custody.CustodialHttp.InsertManualTradeAsync(account, "Sell", world.Holders.InstrumentId, quantity);
        }

        var id = await GoExAsync(world);
        (await ItemAsync(world.Admin, id)).GetProperty("payment").GetProperty("expectedAmount").GetDecimal().ShouldBe(0m);

        var wrong = await world.ReceiveAsync(world.ClientMoney, 850.00m);
        wrong.UnmatchedReason.ShouldBe(UnmatchedReason.DividendMismatch);
        await FundHttp.ShouldRefuseAsync(
            await world.MatchAsync(wrong, id), "CorporateActionId", "Only a dividend that waits for its payment can take a receipt.");

        await world.ReceiveAsync(world.FundBank, 850.02m);
        (await RunApplyAsync()).Posted.ShouldBe(1);
        FundHttp.Text(await ItemAsync(world.Admin, id), "status").ShouldBe("Applied");
    }

    [Test]
    public async Task AFundAccount_NeverReinvests_AndItsSharesAreNotThoseOfTheCustomers()
    {
        var world = await CreateAsync();
        await DividendReinvestmentTests.ElectAsync(world.Funds.People, world.Holders.Ned);
        var rowVersion = await FundAccountHttp.RowVersionAsync(world.Admin, world.FundAccount);
        await FundHttp.ShouldRefuseAsync(
            await AccountHttp.Send(HttpMethod.Put, $"/accounts/{world.FundAccount}/dividend-reinvestment", world.Admin,
                new { reinvest = true, rowVersion }),
            "AccountId", "Dividends are not reinvested on a fund account.");

        var id = await GoExAsync(world, price: 25m);
        (await EntitlementItemsAsync(world.Admin, id)).Select(item => item.GetProperty("reinvests").GetBoolean()).ShouldBe([true, false, false]);
        await SendElectionsAsync();

        // The custodian brings shares into the fund's account for this dividend: the Customers' election still waits.
        foreach (var (account, shares) in new[] { (world.FundSafekeeping, 9m), (world.Safekeeping, 2.68m) })
        {
            TransferHttp.Feed.AddMovement(account.AccountNumber, CustodyMovementDirection.In, "ACME.SIM", shares,
                kind: CustodyMovementKind.CorporateAction, corporateActionId: DividendId);
            await TransferHttp.PullAndProcessAsync();
            (await TransferHttp.MovementsAsync(account.Id)).ShouldHaveSingleItem().Status.ShouldBe(CustodyMovementStatus.Matched);
            (await ActionsOfAsync(world.Funds.Tenant.Id)).Single().SharesReceived.ShouldBe(shares == 9m ? null : 2.68m);
        }
    }

    private static async Task SendElectionsAsync()
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SendReinvestmentElections>().RunAsync(SafekeepingHttp.Connection);
    }
}
