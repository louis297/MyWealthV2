using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;

namespace MyWealthV2.Application.FunctionalTests.LedgerReplays;

/// <summary>Ledger-replay R37–R39: <c>GET /ledger-replays</c> and <c>GET /ledger-replays/{id}</c>.</summary>
[Parallelizable]
public class GetLedgerReplaysTests : TestBase
{
    [Test]
    public async Task ARecordThatAFlowCaused_HasNoRanBy_OnTheListAndOnTheItem()
    {
        // Reverse-in-any-order R20, R28 and §8.1: the record of example 6, caused by the break of a fill.
        var world = await BrokenTradeDecisionTests.Example6Async();
        BrokerHttp.Feed.AddBroken(world.F1, world.F1Fill);
        await BrokerHttp.RunReportsAsync();

        var row = Items(await ListAsync(world.Orders.Tenant.PublicId)).ShouldHaveSingleItem();
        var item = await ItemAsync(row.GetProperty("id").GetGuid());

        row.GetProperty("ranBy").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("ranBy").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("cause").GetString().ShouldBe("Reversal");
        item.GetProperty("account").GetProperty("custodyMode").GetString().ShouldBe("Custodial");
        item.GetProperty("quantity").GetDecimal().ShouldBe(50m);
        (item.GetProperty("costBefore").GetDecimal(), item.GetProperty("costAfter").GetDecimal()).ShouldBe((1250m, 1000m));
        Figure(item.GetProperty("projectionBefore")).ShouldBe((150m, 2250m));
        var leg = item.GetProperty("legs").EnumerateArray().ShouldHaveSingleItem();
        leg.GetProperty("transactionId").GetGuid().ShouldBe(world.F3Transaction);
        (leg.GetProperty("costBefore").GetDecimal(), leg.GetProperty("costAfter").GetDecimal()).ShouldBe((-750m, -1000m));
    }

    [Test]
    public async Task TheItemOfExample2_HasTheFieldsOfTheSpec_AndItsLegsInTheOrderOfTheWalk()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var id = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();
        var after = DateTimeOffset.UtcNow.AddSeconds(1);
        var person = await SystemAdminAsync();

        var item = await ItemAsync(id);

        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("tenantId").GetGuid().ShouldBe(tenant.PublicId);
        var account = item.GetProperty("account");
        account.GetProperty("id").GetGuid().ShouldBe(world.AccountId);
        account.GetProperty("name").GetString().ShouldBe("E2");
        account.GetProperty("customerId").GetGuid().ShouldBe(customer.PublicId);
        account.GetProperty("custodyMode").GetString().ShouldBe("External");
        account.GetProperty("currency").GetString().ShouldBe("USD");
        var instrument = item.GetProperty("instrument");
        instrument.GetProperty("id").GetGuid().ShouldBe(world.InstrumentId);
        instrument.GetProperty("symbol").GetString().ShouldBe("BBB");
        instrument.GetProperty("name").GetString().ShouldBe("BBB fund");
        instrument.GetProperty("quoteCurrency").GetString().ShouldBe("USD");
        item.GetProperty("cause").GetString().ShouldBe("Repair");
        item.GetProperty("causeTransactionId").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("replayedAt").GetDateTimeOffset().ShouldBeInRange(before, after);
        item.GetProperty("ranBy").GetProperty("id").GetGuid().ShouldBe(person.Id);
        item.GetProperty("ranBy").GetProperty("name").GetString().ShouldBe(person.Name);
        item.GetProperty("quantity").GetDecimal().ShouldBe(230m);
        item.GetProperty("costCurrency").GetString().ShouldBe("USD");
        item.GetProperty("costBefore").GetDecimal().ShouldBe(1581.25m);
        item.GetProperty("costAfter").GetDecimal().ShouldBe(1495m);
        Figure(item.GetProperty("projectionBefore")).ShouldBe((230m, 1581.25m));
        item.GetProperty("restatedLegs").GetInt32().ShouldBe(2);

        var legs = item.GetProperty("legs").EnumerateArray().ToList();
        legs.Select(leg => leg.GetProperty("transactionId").GetGuid()).ShouldBe([world.B["B2"], world.B["B7"]]);
        legs.Select(leg => leg.GetProperty("bookedAt").GetDateTimeOffset())
            .ShouldBe([new DateTimeOffset(2026, 3, 10, 1, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 3, 27, 1, 0, 0, TimeSpan.Zero)]);
        legs.Select(leg => leg.GetProperty("type").GetString()).ShouldBe(["Sell", "Sell"]);
        legs.Select(leg => leg.GetProperty("quantity").GetDecimal()).ShouldBe([-40m, -90m]);
        legs.Select(leg => leg.GetProperty("costBefore").GetDecimal()).ShouldBe([-400m, -618.75m]);
        legs.Select(leg => leg.GetProperty("costAfter").GetDecimal()).ShouldBe([-520m, -585m]);
    }

    [Test]
    public async Task TheLegs_AreInTheOrderOfTheWalk_NotOfWriting()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Walk", "Brokerage", "USD");
        var aaa = await Custody.CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-01-01T01:00:00Z", cost: 1000m));
        var late = await PostAsync(token, Security(account, "StockOut", aaa, 50m, "2026-01-20T01:00:00Z"));
        // Written as before the entry check, which places these two by date.
        await InsertSecurityAsync(account, "StockIn", aaa, 100m, "2026-01-05T01:00:00Z", cost: 3000m);
        var early = await InsertSecurityAsync(account, "StockOut", aaa, 10m, "2026-01-10T01:00:00Z");
        var id = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();

        var item = await ItemAsync(id);

        item.GetProperty("legs").EnumerateArray().Select(leg => leg.GetProperty("transactionId").GetGuid()).ShouldBe([early, late]);
    }

    [Test]
    public async Task Example4_HasNoRowBefore()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await Example4Async(tokens.AccessToken, customer.PublicId);
        var id = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();

        var item = await ItemAsync(id);

        item.GetProperty("projectionBefore").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("quantity").GetDecimal().ShouldBe(0m);
        item.GetProperty("costBefore").GetDecimal().ShouldBe(-450m);
        item.GetProperty("costAfter").GetDecimal().ShouldBe(0m);
        Items(await ListAsync(tenant.PublicId)).Single().GetProperty("projectionBefore").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheList_IsNewestFirst_WithTheFieldsOfTheItemAndNoLegs()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var older = await Example2Async(tokens.AccessToken, customer.PublicId, "Older");
        var first = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();
        var newer = await Example1Async(tokens.AccessToken, customer.PublicId, "Newer");
        var second = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();

        var list = await ListAsync(tenant.PublicId);

        list.GetProperty("page").GetInt32().ShouldBe(1);
        list.GetProperty("pageSize").GetInt32().ShouldBe(20);
        list.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var items = Items(list);
        items.Select(item => item.GetProperty("id").GetGuid()).ShouldBe([second, first]);
        items.Select(AccountOf).ShouldBe([newer.AccountId, older.AccountId]);
        items.Select(item => item.TryGetProperty("legs", out var legs)).ShouldAllBe(hasLegs => !hasLegs);
        var itemOfFirst = await ItemAsync(first);
        foreach (var name in new[] { "id", "tenantId", "account", "instrument", "cause", "causeTransactionId", "replayedAt", "ranBy", "quantity", "costCurrency", "costBefore", "costAfter", "projectionBefore", "restatedLegs" })
        {
            items[1].GetProperty(name).GetRawText().ShouldBe(itemOfFirst.GetProperty(name).GetRawText(), name);
        }
    }

    [Test]
    public async Task TheFilters_AccountIdAndInstrumentId_AloneAndTogether()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var bbb = await Example2Async(tokens.AccessToken, customer.PublicId, "Both");
        var aaa = await Example1Async(tokens.AccessToken, customer.PublicId, accountId: bbb.AccountId);
        var other = await Example1Async(tokens.AccessToken, customer.PublicId, "Other", "OTH");
        var rebuilt = Rebuilt(await RepairAsync(tenant.PublicId));
        rebuilt.Count.ShouldBe(3);
        Guid IdOf(Guid account, Guid instrument) =>
            rebuilt.Single(row => AccountOf(row) == account && InstrumentOf(row) == instrument).GetProperty("id").GetGuid();

        Ids(await ListAsync(tenant.PublicId, bbb.AccountId))
            .ShouldBe([IdOf(bbb.AccountId, aaa.InstrumentId), IdOf(bbb.AccountId, bbb.InstrumentId)], ignoreOrder: true);
        Ids(await ListAsync(tenant.PublicId, instrumentId: other.InstrumentId)).ShouldBe([IdOf(other.AccountId, other.InstrumentId)]);
        Ids(await ListAsync(tenant.PublicId, bbb.AccountId, bbb.InstrumentId)).ShouldBe([IdOf(bbb.AccountId, bbb.InstrumentId)]);
        Ids(await ListAsync(tenant.PublicId, other.AccountId, bbb.InstrumentId)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheList_IsPaged()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await Example2Async(tokens.AccessToken, customer.PublicId, "One");
        await Example1Async(tokens.AccessToken, customer.PublicId, "Two");
        await Example4Async(tokens.AccessToken, customer.PublicId, "Three");
        await RepairAsync(tenant.PublicId);
        var all = Ids(await ListAsync(tenant.PublicId));

        var page = await ListAsync(tenant.PublicId, page: 2, pageSize: 2);

        all.Count.ShouldBe(3);
        page.GetProperty("page").GetInt32().ShouldBe(2);
        page.GetProperty("pageSize").GetInt32().ShouldBe(2);
        page.GetProperty("totalCount").GetInt32().ShouldBe(3);
        Ids(page).ShouldBe([all[2]]);
    }

    [Test]
    public async Task ATenantAdminsList_HoldsARecordOfEachCause_WithItsPerson_AndEqualsTheListOfASystemAdmin()
    {
        // tenant-admin-ledger-reads R9, R11: Entry and Reversal by the person of the firm, Repair by the SystemAdmin.
        var world = await Transactions.BackdatedHttp.BackdatedExample1Async();
        var t5 = await Valuations.ValuationHttp.PostAsync(world.Token, Transactions.BackdatedHttp.T5(world));
        var x1 = await Transactions.BackdatedHttp.CreatedAsync(await Custody.CustodialHttp.ReverseAsync(world.Token, t5));
        var e2 = await Example2Async(world.Token, world.CustomerId);
        await RepairAsync(world.TenantPublicId, e2.AccountId);
        var system = await SystemAdminAsync();

        var asTenantAdmin = await ReadOkAsync(await GetListAsync(world.Token, null));
        var asSystemAdmin = await ListAsync(world.TenantPublicId);

        var items = Items(asTenantAdmin);
        items.Select(item => item.GetProperty("cause").GetString()).ShouldBe(["Repair", "Reversal", "Entry"]);
        items[0].GetProperty("ranBy").GetProperty("id").GetGuid().ShouldBe(system.Id);
        items[0].GetProperty("ranBy").GetProperty("name").GetString().ShouldBe(system.Name);
        items[1].GetProperty("causeTransactionId").GetGuid().ShouldBe(x1);
        items[2].GetProperty("causeTransactionId").GetGuid().ShouldBe(t5);
        items[1].GetProperty("ranBy").GetProperty("id").GetGuid().ShouldNotBe(system.Id);
        items[2].GetProperty("ranBy").GetProperty("id").GetGuid().ShouldBe(items[1].GetProperty("ranBy").GetProperty("id").GetGuid());
        asTenantAdmin.GetRawText().ShouldBe(asSystemAdmin.GetRawText());
    }

    [Test]
    public async Task ATenantAdminsList_HoldsARecordThatAFlowCaused_WithNoRanBy()
    {
        // tenant-admin-ledger-reads R11; reverse-in-any-order R28: the break of a fill on a Custodial account.
        var world = await BrokenTradeDecisionTests.Example6Async();
        BrokerHttp.Feed.AddBroken(world.F1, world.F1Fill);
        await BrokerHttp.RunReportsAsync();

        var row = Items(await ReadOkAsync(await GetListAsync(world.Orders.TenantAdmin, null))).ShouldHaveSingleItem();

        row.GetProperty("cause").GetString().ShouldBe("Reversal");
        row.GetProperty("ranBy").ValueKind.ShouldBe(JsonValueKind.Null);
        row.GetProperty("account").GetProperty("custodyMode").GetString().ShouldBe("Custodial");
    }

    [Test]
    public async Task ATenantAdminsList_TakesTheFiltersAloneAndTogether_AndIsPaged()
    {
        // tenant-admin-ledger-reads R9: the filters, the paging and the order of ledger-replay R37.
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var bbb = await Example2Async(token, customer.PublicId, "Both");
        var aaa = await Example1Async(token, customer.PublicId, accountId: bbb.AccountId);
        var other = await Example1Async(token, customer.PublicId, "Other", "OTH");
        var rebuilt = Rebuilt(await RepairAsync(tenant.PublicId));
        rebuilt.Count.ShouldBe(3);
        Guid IdOf(Guid account, Guid instrument) =>
            rebuilt.Single(row => AccountOf(row) == account && InstrumentOf(row) == instrument).GetProperty("id").GetGuid();
        async Task<JsonElement> Read(Guid? accountId = null, Guid? instrumentId = null, int? page = null, int? pageSize = null) =>
            await ReadOkAsync(await GetListAsync(token, null, accountId?.ToString(), instrumentId?.ToString(), page, pageSize));

        Ids(await Read(bbb.AccountId))
            .ShouldBe([IdOf(bbb.AccountId, aaa.InstrumentId), IdOf(bbb.AccountId, bbb.InstrumentId)], ignoreOrder: true);
        Ids(await Read(instrumentId: other.InstrumentId)).ShouldBe([IdOf(other.AccountId, other.InstrumentId)]);
        Ids(await Read(bbb.AccountId, bbb.InstrumentId)).ShouldBe([IdOf(bbb.AccountId, bbb.InstrumentId)]);
        Ids(await Read(other.AccountId, bbb.InstrumentId)).ShouldBeEmpty();
        var all = Ids(await Read());
        all.ShouldBe(Ids(await ListAsync(tenant.PublicId)));
        var page = await Read(page: 2, pageSize: 2);
        page.GetProperty("totalCount").GetInt32().ShouldBe(3);
        Ids(page).ShouldBe([all[2]]);
    }

    [Test]
    public async Task ARecordReadByATenantAdmin_EqualsTheOneASystemAdminReads_WithItsLegsInTheOrderOfTheWalk()
    {
        // tenant-admin-ledger-reads R10, R11; ledger-replay R38: the item of example 2, with the SystemAdmin as ranBy.
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var id = Rebuilt(await RepairAsync(tenant.PublicId)).Single().GetProperty("id").GetGuid();
        var system = await SystemAdminAsync();

        var asTenantAdmin = await ReadOkAsync(await GetItemAsync(tokens.AccessToken, id));

        asTenantAdmin.GetRawText().ShouldBe((await ItemAsync(id)).GetRawText());
        asTenantAdmin.GetProperty("ranBy").GetProperty("name").GetString().ShouldBe(system.Name);
        asTenantAdmin.GetProperty("legs").EnumerateArray().Select(leg => leg.GetProperty("transactionId").GetGuid())
            .ShouldBe([world.B["B2"], world.B["B7"]]);
    }

    private static List<Guid> Ids(JsonElement list) => Items(list).Select(item => item.GetProperty("id").GetGuid()).ToList();

    [Test]
    public async Task AnEntryAndAReversal_NameTheTransactionThatCausedThem_OnTheListAndTheItem()
    {
        var world = await Transactions.BackdatedHttp.BackdatedExample1Async();
        var t5 = await Valuations.ValuationHttp.PostAsync(world.Token, Transactions.BackdatedHttp.T5(world));
        var x1 = await Transactions.BackdatedHttp.CreatedAsync(await Custody.CustodialHttp.ReverseAsync(world.Token, t5));

        var items = Items(await ListAsync(world.TenantPublicId));

        items.Select(item => item.GetProperty("causeTransactionId").ValueKind).ShouldBe([JsonValueKind.String, JsonValueKind.String]);
        items.Select(item => (item.GetProperty("cause").GetString(), item.GetProperty("causeTransactionId").GetGuid()))
            .ShouldBe([("Reversal", x1), ("Entry", t5)]);
        var entry = await ItemAsync(items[1].GetProperty("id").GetGuid());
        entry.GetProperty("cause").GetString().ShouldBe("Entry");
        entry.GetProperty("causeTransactionId").GetGuid().ShouldBe(t5);
        entry.GetProperty("legs").EnumerateArray().Select(leg => (leg.GetProperty("costBefore").GetDecimal(), leg.GetProperty("costAfter").GetDecimal()))
            .ShouldBe([(-400m, -520m), (-300m, -390m)]);
        var reversal = await ItemAsync(items[0].GetProperty("id").GetGuid());
        reversal.GetProperty("causeTransactionId").GetGuid().ShouldBe(x1);
        reversal.GetProperty("projectionBefore").GetProperty("quantity").GetDecimal().ShouldBe(130m);
    }
}
