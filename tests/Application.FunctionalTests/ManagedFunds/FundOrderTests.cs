using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Fees;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Managed-funds R24, R25, R33: an order on a fund account, from its placing to its settlement at the bank and its
/// delivery at the custodian, beside an order of a Customer in the same Instrument.</summary>
[Parallelizable]
public class FundOrderTests : TestBase
{
    /// <summary>Ned with 5,000.00 USD and the fund with 10,000.00 USD, each received at the bank account of its pool; an
    /// Instrument at 100.00; a trade fee schedule of the firm; the Trade Confirmation on for Ned.</summary>
    private sealed record World(
        FundWorld Funds, Guid Ned, Guid FundAccount, Guid Instrument,
        ClientMoneyAccount ClientMoney, ClientMoneyAccount FundBank, SafekeepingAccount Safekeeping, SafekeepingAccount FundSafekeeping)
    {
        public string Admin => Funds.Admin;

        public Task<Guid> PlaceAsync(Guid account, string side, decimal quantity) =>
            OrderHttp.PlaceAsync(Admin, account, Instrument, side, quantity);
    }

    private static async Task<World> CreateAsync()
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<FakeBrokerConnections>().SetBankAccount("USD");
        var funds = await FundWorld.CreateAsync("USD");
        var ned = await CustodialHttp.OpenCustodialAsync(funds.Admin, funds.People.Customer.PublicId);
        var world = new World(
            funds, ned, await funds.OpenAsync(), await OrderHttp.CreateInstrumentAsync(funds.Admin),
            await BankFeedHttp.ClientMoneyAccountAsync(funds.Tenant.Id), await FundOutsideHttp.BankAccountAsync(funds.Fund),
            await SafekeepingHttp.EnsureActiveAsync(funds.Tenant.Id, "USD"), await FundOutsideHttp.SafekeepingAccountAsync(funds.Fund));
        await FeeHttp.AddScheduleAsync(funds.Tenant.Id, "USD", new DateOnly(2026, 11, 1), 5.00m, new FeeBand(0m, 0.5m));
        await GrantAsync(funds.Tenant.PublicId);
        await TurnAsync(funds.Admin, funds.People.Customer.PublicId, enabled: true);
        foreach (var (bank, account, amount) in new[] { (world.ClientMoney, ned, 5_000m), (world.FundBank, world.FundAccount, 10_000m) })
        {
            BankFeedHttp.Feed.AddReceipt(bank.AccountNumber, amount, "USD", await BankFeedHttp.DepositReferenceAsync(account));
        }

        await BankFeedHttp.RunAsync();
        return world;
    }

    private static async Task<JsonElement> GetAsync(World world, string path) =>
        await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Get, path, world.Admin), HttpStatusCode.OK);

    private static async Task<List<JsonElement>> ItemsAsync(World world, string path) =>
        (await GetAsync(world, path)).GetProperty("items").EnumerateArray().ToList();

    private static Guid Id(JsonElement item) => item.GetProperty("id").GetGuid();

    private static void ShouldNameTheFund(World world, JsonElement item, bool ofTheFund)
    {
        FundHttp.Text(item, "managedFundId").ShouldBe(ofTheFund ? world.Funds.FundId.ToString() : null, item.ToString());
        FundHttp.Text(item, "managedFundName").ShouldBe(ofTheFund ? "North Balanced Fund" : null);
    }

    /// <summary>An order that the broker filled in one part at <paramref name="price"/>; its id and that of the fill report.</summary>
    private static async Task<(Guid Order, string Fill)> FillAsync(World world, Guid account, string side, decimal quantity, decimal price)
    {
        var id = await world.PlaceAsync(account, side, quantity);
        await BrokerHttp.SendAsync();
        var fill = BrokerHttp.Feed.AddFill(id, quantity, price);
        await BrokerHttp.RunReportsAsync();
        return (id, fill.Id!);
    }

    [Test]
    public async Task AnOrder_CarriesTheAccountsOfTheFund_AndNoFeeSchedule()
    {
        var world = await CreateAsync();
        var body = OrderHttp.Body(world.FundAccount, world.Instrument, "Buy", 10m);

        var preview = await FundHttp.JsonAsync(
            await OrderHttp.Send(HttpMethod.Post, $"{OrderHttp.Path}/preview", world.Admin, body), HttpStatusCode.OK);
        var ofTheFund = await world.PlaceAsync(world.FundAccount, "Buy", 10m);
        var ofNed = await world.PlaceAsync(world.Ned, "Buy", 10m);

        preview.GetProperty("maximumFee").GetDecimal().ShouldBe(0m);
        preview.GetProperty("availableCash").GetDecimal().ShouldBe(10_000m);
        var order = await OrderHttp.OrderAsync(ofTheFund);
        (order.TradeFeeScheduleId, order.ClientMoneyAccountId, order.SafekeepingAccountId)
            .ShouldBe(((int?)null, world.FundBank.Id, world.FundSafekeeping.Id));
        order.ReservedCash.ShouldBe(preview.GetProperty("maximumGross").GetDecimal());
        var other = await OrderHttp.OrderAsync(ofNed);
        other.TradeFeeScheduleId.ShouldNotBeNull();
        (other.ClientMoneyAccountId, other.SafekeepingAccountId).ShouldBe((world.ClientMoney.Id, world.Safekeeping.Id));

        // R15: the item and the list name the fund as the owner.
        var items = await OrderHttp.ListAsync(world.Admin);
        items.Select(Id).ShouldBe([ofNed, ofTheFund]);
        foreach (var item in new[] { items[1], await OrderHttp.GetAsync(world.Admin, ofTheFund) })
        {
            FundHttp.Text(item, "customerId").ShouldBeNull();
            ShouldNameTheFund(world, item, ofTheFund: true);
        }

        FundHttp.Text(items[0], "customerId").ShouldBe(world.Funds.People.Customer.PublicId.ToString());
        ShouldNameTheFund(world, items[0], ofTheFund: false);
        (await OrderHttp.ListIdsAsync(world.Admin, $"?customerId={world.Funds.People.Customer.PublicId}")).ShouldBe([ofNed]);

        var cancelled = await OrderHttp.CancelAsync(world.Admin, ofTheFund);
        cancelled.StatusCode.ShouldBe(HttpStatusCode.NoContent, await cancelled.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AnOrder_IsRefusedForAnAdviceRecord_ForAClosedAccount_AndForACallerWithoutTheFund()
    {
        var world = await CreateAsync();
        var body = OrderHttp.Body(world.FundAccount, world.Instrument, "Buy", 1m);

        var advised = new Dictionary<string, object?>(body) { ["adviceRecordId"] = Guid.NewGuid() };
        await FundHttp.ShouldRefuseAsync(
            await OrderHttp.PostAsync(world.Admin, advised), "AdviceRecordId",
            "AdviceRecordId must be a given advice record of the account's customer.");
        (await OrderHttp.PostAsync(world.Funds.Adviser, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "USD");
        (await OrderHttp.PostAsync(south.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await OrderHttp.SetAccountStatusAsync(world.FundAccount, AccountStatus.Closed);
        await FundHttp.ShouldRefuseAsync(
            await OrderHttp.PostAsync(world.Admin, body), string.Empty,
            "Cannot post a transaction while the account is closed. Reopen the account first.");
        (await OrderHttp.OrderCountAsync(world.FundAccount)).ShouldBe(0);
    }

    [Test]
    public async Task ABuy_IsPosted_SettledAndDelivered_AtTheFundsOwnAccounts()
    {
        var world = await CreateAsync();
        var (ofTheFund, fundFill) = await FillAsync(world, world.FundAccount, "Buy", 10m, 100.12m);
        var (ofNed, nedFill) = await FillAsync(world, world.Ned, "Buy", 4m, 100.12m);
        await DeliverEventsAsync();

        // R24: the Buy has no fee leg, and the only confirmation is Ned's.
        var fill = await Reports.TradeConfirmation.TradeConfirmationHttp.FillAsync(ofTheFund);
        fill.Status.ShouldBe(OrderFillStatus.Posted);
        var buy = await TransactionAsync(fill.TransactionId!.Value);
        buy.Type.ShouldBe(TransactionType.Buy);
        buy.CashLegs.Select(leg => (leg.Role, leg.Amount)).ShouldBe([(CashLegRole.Principal, -1_001.20m)]);
        SnapshotOf((await ExecutionsAsync(world.Funds.Tenant.Id)).ShouldHaveSingleItem()).OrderId.ShouldBe(ofNed);

        // R25: the broker settles each pool with its own bank account.
        BrokerHttp.Feed.AddSettled(ofTheFund, fundFill, settlementId: "w-S1");
        BrokerHttp.Feed.AddSettlement("w-S1", world.FundBank.AccountNumber, -1_001.20m, 1);
        BrokerHttp.Feed.AddSettled(ofNed, nedFill, settlementId: "w-S2");
        BrokerHttp.Feed.AddSettlement("w-S2", world.ClientMoney.AccountNumber, -400.48m, 1);
        await BrokerHttp.RunReportsAsync();
        await BankFeedHttp.SendAsync();
        BankFeedHttp.Payments.Requests.Select(request => (request.TrustAccountNumber, request.Amount)).ShouldBe(
            [(world.FundBank.AccountNumber, 1_001.20m), (world.ClientMoney.AccountNumber, 400.48m)], ignoreOrder: true);
        foreach (var request in BankFeedHttp.Payments.Requests.ToList())
        {
            BankFeedHttp.Feed.Add(request.TrustAccountNumber, new BankFeedLine(
                $"debit-{request.InstructionId}", DateOnly.FromDateTime(DateTime.UtcNow), BankLineDirection.Debit, request.Amount, "USD",
                "SIMULATOR BROKER", "BRK-SIM-USD", request.Reference, EndToEndId: request.InstructionId.ToString()));
        }

        await BankFeedHttp.RunAsync();
        var settlements = await ItemsAsync(world, "/trade-settlements");
        settlements.Count.ShouldBe(2);
        settlements.ShouldAllBe(item => FundHttp.Text(item, "status") == "Completed");
        await ShouldListByAccountAsync(world, "/trade-settlements", "clientMoneyAccount", world.ClientMoney.PublicId,
            "fundBankAccount", world.FundBank.PublicId, objects: true);

        // The custodian delivers each fill to the safekeeping account of its order, and to no other.
        var wrong = Deliver(world.Safekeeping, 10m, fundFill);
        Deliver(world.FundSafekeeping, 10m, fundFill);
        Deliver(world.Safekeeping, 4m, nedFill);
        await TransferHttp.PullAndProcessAsync();
        (await TransferHttp.MovementAsync(wrong)).UnmatchedReason.ShouldBe(CustodyUnmatchedReason.UnknownTrade);
        var movements = await ItemsAsync(world, "/custody-movements?status=Matched");
        movements.Select(item => FundHttp.Text(item, "orderId")).ShouldBe([ofNed.ToString(), ofTheFund.ToString()], ignoreOrder: true);
        await ShouldListByAccountAsync(world, "/custody-movements", "safekeepingAccountId", world.Safekeeping.PublicId,
            "fundSafekeepingAccountId", world.FundSafekeeping.PublicId, objects: false);

        // R32, R33: at the end the two reconciliations of the fund agree, with nothing to explain.
        TransferHttp.Feed.SetPositions(world.FundSafekeeping.AccountNumber, [new("ACME", "USD", 10m)]);
        await TransferHttp.PullAsync();
        foreach (var (path, body, rows) in new (string, object, string)[]
                 {
                     ("/bank-reconciliations", new { fundBankAccountId = world.FundBank.PublicId }, "items"),
                     ("/custodian-reconciliations", new { fundSafekeepingAccountId = world.FundSafekeeping.PublicId }, "lines")
                 })
        {
            var created = await FundHttp.JsonAsync(await TenantHttp.Send(HttpMethod.Post, path, world.Admin, body), HttpStatusCode.Created);
            var run = await GetAsync(world, $"{path}/{Id(created)}");
            FundHttp.Text(run, "status").ShouldBe("Agreed", run.ToString());
            run.GetProperty(rows).EnumerateArray().Count(row => FundHttp.Text(row, "class") != "Agreed").ShouldBe(0, run.ToString());
        }
    }

    [Test]
    public async Task ASell_BringsTheMoneyBackToTheFundsBankAccount()
    {
        var world = await CreateAsync();
        await FillAsync(world, world.FundAccount, "Buy", 10m, 100m);
        var (sale, saleFill) = await FillAsync(world, world.FundAccount, "Sell", 4m, 110m);
        BrokerHttp.Feed.AddSettled(sale, saleFill, settlementId: "w-S3");
        BrokerHttp.Feed.AddSettlement("w-S3", world.FundBank.AccountNumber, 440m, 1);
        await BrokerHttp.RunReportsAsync();

        // R20: the same reference on the client money account is not this settlement's cash.
        var elsewhere = BankFeedHttp.Feed.AddReceipt(world.ClientMoney.AccountNumber, 440m, "USD", "w-S3");
        var here = BankFeedHttp.Feed.AddReceipt(world.FundBank.AccountNumber, 440m, "USD", "w-S3");
        await BankFeedHttp.RunAsync();

        (await BankFeedHttp.LineAsync(elsewhere.Id!)).Status.ShouldBe(BankStatementLineStatus.Unmatched);
        (await BankFeedHttp.LineAsync(here.Id!)).MatchMethod.ShouldBe(StatementLineMatchMethod.Settlement);
        FundHttp.Text((await ItemsAsync(world, "/trade-settlements")).Single(), "status").ShouldBe("Completed");
        (await FundAccountHttp.CashAsync(world.Admin, world.FundAccount)).ShouldBe(9_440m);
    }

    private static string Deliver(SafekeepingAccount account, decimal quantity, string fill) =>
        TransferHttp.Feed.AddMovement(
            account.AccountNumber, CustodyMovementDirection.In, "ACME", quantity, kind: CustodyMovementKind.Trade, tradeReference: fill).Id!;

    private static async Task<Transaction> TransactionAsync(int id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Transactions.IgnoreQueryFilters().AsNoTracking().Include(row => row.CashLegs).SingleAsync(row => row.Id == id);
    }

    /// <summary>R33: the list has the rows of both kinds, each with its account in the field of its kind and its fund; each of
    /// the two filters finds the rows of its own kind; both together → 400.</summary>
    private static async Task ShouldListByAccountAsync(
        World world, string path, string customersField, Guid customersId, string fundField, Guid fundId, bool objects)
    {
        var (customersQuery, fundQuery) = objects ? ($"{customersField}Id", $"{fundField}Id") : (customersField, fundField);
        string? IdOf(JsonElement item, string field) =>
            !objects ? FundHttp.Text(item, field)
            : item.TryGetProperty(field, out var account) && account.ValueKind == JsonValueKind.Object ? FundHttp.Text(account, "id") : null;
        var all = await ItemsAsync(world, path);
        foreach (var (ofFund, query, id) in new[] { (true, fundQuery, fundId), (false, customersQuery, customersId) })
        {
            var expected = all.Where(item => FundHttp.Text(item, "managedFundId") is not null == ofFund).ToList();
            expected.ShouldNotBeEmpty();
            foreach (var item in expected)
            {
                ShouldNameTheFund(world, item, ofFund);
                IdOf(item, fundField).ShouldBe(ofFund ? id.ToString() : null, item.ToString());
                IdOf(item, customersField).ShouldBe(ofFund ? null : id.ToString(), item.ToString());
            }

            (await ItemsAsync(world, $"{path}?{query}={id}")).Select(Id).ShouldBe(expected.Select(Id));
            (await ItemsAsync(world, $"{path}?{query}={(ofFund ? customersId : fundId)}")).ShouldBeEmpty();
        }

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{path}?{customersQuery}={customersId}&{fundQuery}={fundId}", world.Admin),
            string.Concat(fundQuery[..1].ToUpperInvariant(), fundQuery.AsSpan(1)), $"Send {customersQuery} or {fundQuery}, not both.");
    }
}
