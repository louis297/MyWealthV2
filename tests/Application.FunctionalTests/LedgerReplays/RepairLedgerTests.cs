using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.TaxYears;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;

namespace MyWealthV2.Application.FunctionalTests.LedgerReplays;

/// <summary>Ledger-replay R3–R36 through <c>POST /ledger-replays</c>, with the examples of §1.1.</summary>
[Parallelizable]
public class RepairLedgerTests : TestBase
{
    [Test]
    public async Task Example2_RestatesB2AndB7_WritesTheRow_AndTheCheckThenAgrees()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var others = world.B.Where(pair => pair.Key is not ("B2" or "B7")).ToDictionary(pair => pair.Key, pair => pair.Value);
        var before = new Dictionary<string, decimal>();
        foreach (var (key, id) in others)
        {
            before[key] = await LegCostAsync(id);
        }

        var result = await RepairAsync(tenant.PublicId);

        result.GetProperty("tenantId").GetGuid().ShouldBe(tenant.PublicId);
        result.GetProperty("accountId").ValueKind.ShouldBe(JsonValueKind.Null);
        result.GetProperty("instrumentId").ValueKind.ShouldBe(JsonValueKind.Null);
        result.GetProperty("checked").GetInt32().ShouldBe(1);
        result.GetProperty("unchanged").GetInt32().ShouldBe(0);
        NotRebuilt(result).ShouldBeEmpty();
        var rebuilt = Rebuilt(result).ShouldHaveSingleItem();
        rebuilt.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        var account = rebuilt.GetProperty("account");
        account.GetProperty("id").GetGuid().ShouldBe(world.AccountId);
        account.GetProperty("name").GetString().ShouldBe("E2");
        account.GetProperty("customerId").GetGuid().ShouldBe(customer.PublicId);
        account.GetProperty("custodyMode").GetString().ShouldBe("External");
        account.GetProperty("currency").GetString().ShouldBe("USD");
        var instrument = rebuilt.GetProperty("instrument");
        instrument.GetProperty("id").GetGuid().ShouldBe(world.InstrumentId);
        instrument.GetProperty("symbol").GetString().ShouldBe("BBB");
        instrument.GetProperty("name").GetString().ShouldBe("BBB fund");
        instrument.GetProperty("quoteCurrency").GetString().ShouldBe("USD");
        rebuilt.GetProperty("quantity").GetDecimal().ShouldBe(230m);
        rebuilt.GetProperty("costCurrency").GetString().ShouldBe("USD");
        rebuilt.GetProperty("costBefore").GetDecimal().ShouldBe(1581.25m);
        rebuilt.GetProperty("costAfter").GetDecimal().ShouldBe(1495m);
        rebuilt.GetProperty("restatedLegs").GetInt32().ShouldBe(2);

        (await LegCostAsync(world.B["B2"])).ShouldBe(-520m);
        (await LegCostAsync(world.B["B7"])).ShouldBe(-585m);
        foreach (var (key, id) in others)
        {
            (await LegCostAsync(id)).ShouldBe(before[key], key);
        }

        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((230m, 1495m));
        (await LegRowsAsync(world.B["B2"])).ShouldBe([(-400m, -520m)]);
        (await LegRowsAsync(world.B["B7"])).ShouldBe([(-618.75m, -585m)]);
        (await RecordCountAsync(tenant.Id)).ShouldBe(1);
        (await ReadAsync(tenant.PublicId)).GetProperty("agrees").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Example2_ChangesNothingButTheTwoLegsAndTheRow_AndNotTheTaxYear()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var untouched = await UntouchedStateAsync(tenant.Id, world.B["B2"], world.B["B7"]);
        var taxYear = await TaxYearAsync(tokens.AccessToken, customer.PublicId);
        var b2 = await LegAsync(world.B["B2"]);

        await RepairAsync(tenant.PublicId);

        (await UntouchedStateAsync(tenant.Id, world.B["B2"], world.B["B7"])).ShouldBe(untouched);
        (await TaxYearAsync(tokens.AccessToken, customer.PublicId)).ShouldBe(taxYear);
        var restated = await LegAsync(world.B["B2"]);
        restated.Quantity.ShouldBe(-40m);
        restated.LastModified.ShouldBeGreaterThan(b2.LastModified);
        restated.LastModifiedBy.ShouldNotBeNull();
        restated.RowVersion.ShouldNotBe(b2.RowVersion);
    }

    [Test]
    public async Task Example1_WithAReversalFromBeforeTheGuard_RestatesS3()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example1Async(tokens.AccessToken, customer.PublicId);

        var result = await RepairAsync(tenant.PublicId);

        var rebuilt = Rebuilt(result).ShouldHaveSingleItem();
        rebuilt.GetProperty("quantity").GetDecimal().ShouldBe(10m);
        rebuilt.GetProperty("costBefore").GetDecimal().ShouldBe(600m);
        rebuilt.GetProperty("costAfter").GetDecimal().ShouldBe(100m);
        rebuilt.GetProperty("restatedLegs").GetInt32().ShouldBe(1);
        (await LegCostAsync(world.S["S3"])).ShouldBe(-2000m);
        (await LegCostAsync(world.S["S1"])).ShouldBe(1000m);
        (await LegCostAsync(world.S["S4"])).ShouldBe(-1000m);
        (await LegRowsAsync(world.S["S3"])).ShouldBe([(-1500m, -2000m)]);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((10m, 100m));
        (await ReadAsync(tenant.PublicId)).GetProperty("agrees").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task Example3_AFault_IsReported_AndNothingChanges()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example3Async(tokens.AccessToken, customer.PublicId);
        var before = await LedgerStateAsync(tenant.Id);

        var result = await RepairAsync(tenant.PublicId);

        result.GetProperty("checked").GetInt32().ShouldBe(1);
        result.GetProperty("unchanged").GetInt32().ShouldBe(0);
        Rebuilt(result).ShouldBeEmpty();
        var row = NotRebuilt(result).ShouldHaveSingleItem();
        AccountOf(row).ShouldBe(world.AccountId);
        row.GetProperty("account").GetProperty("name").GetString().ShouldBe("E3");
        InstrumentOf(row).ShouldBe(world.InstrumentId);
        row.GetProperty("instrument").GetProperty("symbol").GetString().ShouldBe("CCC");
        row.GetProperty("reason").GetString().ShouldBe("Fault");
        var fault = row.GetProperty("fault");
        fault.GetProperty("kind").GetString().ShouldBe("ReleaseFromNothing");
        fault.GetProperty("sequence").GetInt32().ShouldBe(1);
        fault.GetProperty("transactionId").GetGuid().ShouldBe(world.C2);
        fault.GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 6, 1, 1, 0, 0, TimeSpan.Zero));
        (await LedgerStateAsync(tenant.Id)).ShouldBe(before);
        (await RecordCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task Example4_ACostBelow0_IsRepaired_AndTheRefusedStockInIsThenAccepted()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var world = await Example4Async(token, customer.PublicId);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBeNull();
        var stockIn = Security(world.AccountId, "StockIn", world.InstrumentId, 10m, "2026-02-06T01:00:00Z", cost: 100m);
        var refused = await CustodialHttp.PostAsync(token, stockIn);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).ShouldContain("Holding cost cannot be negative.");

        var result = await RepairAsync(tenant.PublicId);

        var rebuilt = Rebuilt(result).ShouldHaveSingleItem();
        rebuilt.GetProperty("quantity").GetDecimal().ShouldBe(0m);
        rebuilt.GetProperty("costBefore").GetDecimal().ShouldBe(-450m);
        rebuilt.GetProperty("costAfter").GetDecimal().ShouldBe(0m);
        rebuilt.GetProperty("restatedLegs").GetInt32().ShouldBe(1);
        (await LegCostAsync(world.S["D3"])).ShouldBe(-100m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBeNull();

        await PostAsync(token, stockIn);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((10m, 100m));
    }

    [Test]
    public async Task Example5_ABackdatedBuyAfterTheRepair_IsRepairedAgain_AndB7HasAChainOfTwoRows()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        await RepairAsync(tenant.PublicId);
        // Written as before the entry check: through the route it would be placed by date and rebuild the holding.
        await InsertSecurityAsync(world.AccountId, "Buy", world.InstrumentId, 100m, "2026-03-22T01:00:00Z", price: 12.00m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((330m, 2695m));

        var result = await RepairAsync(tenant.PublicId);

        var rebuilt = Rebuilt(result).ShouldHaveSingleItem();
        rebuilt.GetProperty("costBefore").GetDecimal().ShouldBe(2695m);
        rebuilt.GetProperty("costAfter").GetDecimal().ShouldBe(2577.1429m);
        rebuilt.GetProperty("restatedLegs").GetInt32().ShouldBe(1);
        (await LegCostAsync(world.B["B7"])).ShouldBe(-702.8571m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((330m, 2577.1429m));
        (await LegRowsAsync(world.B["B7"])).ShouldBe([(-618.75m, -585m), (-585m, -702.8571m)]);
        (await LegRowsAsync(world.B["B2"])).ShouldBe([(-400m, -520m)]);
        (await RecordCountAsync(tenant.Id)).ShouldBe(2);
    }

    [Test]
    public async Task TheSameRequestAgain_ChangesNothing_AndWritesNoRecord()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        await Example3Async(tokens.AccessToken, customer.PublicId);
        await RepairAsync(tenant.PublicId);
        var b2 = await LegAsync(world.B["B2"]);
        var b7 = await LegAsync(world.B["B7"]);
        var state = await LedgerStateAsync(tenant.Id);

        var again = await RepairAsync(tenant.PublicId);

        again.GetProperty("checked").GetInt32().ShouldBe(2);
        again.GetProperty("unchanged").GetInt32().ShouldBe(1);
        Rebuilt(again).ShouldBeEmpty();
        NotRebuilt(again).ShouldHaveSingleItem().GetProperty("reason").GetString().ShouldBe("Fault");
        (await RecordCountAsync(tenant.Id)).ShouldBe(1);
        (await LedgerStateAsync(tenant.Id)).ShouldBe(state);
        (await LegAsync(world.B["B2"])).LastModified.ShouldBe(b2.LastModified);
        (await LegAsync(world.B["B7"])).LastModified.ShouldBe(b7.LastModified);
    }

    [Test]
    public async Task AccountId_RepairsThatAccountAndNoOther()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var first = await Example2Async(tokens.AccessToken, customer.PublicId, "First");
        var second = await Example1Async(tokens.AccessToken, customer.PublicId, "Second");

        var result = await RepairAsync(tenant.PublicId, first.AccountId);

        result.GetProperty("accountId").GetGuid().ShouldBe(first.AccountId);
        result.GetProperty("checked").GetInt32().ShouldBe(1);
        AccountOf(Rebuilt(result).ShouldHaveSingleItem()).ShouldBe(first.AccountId);
        (await LegCostAsync(first.B["B7"])).ShouldBe(-585m);
        (await LegCostAsync(second.S["S3"])).ShouldBe(-1500m);
        (await HoldingAsync(second.AccountId, second.InstrumentId)).ShouldBe((10m, 600m));
    }

    [Test]
    public async Task AccountIdAndInstrumentId_RepairOneHolding()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var bbb = await Example2Async(tokens.AccessToken, customer.PublicId, "Both");
        var aaa = await Example1Async(tokens.AccessToken, customer.PublicId, accountId: bbb.AccountId);

        var result = await RepairAsync(tenant.PublicId, bbb.AccountId, bbb.InstrumentId);

        result.GetProperty("accountId").GetGuid().ShouldBe(bbb.AccountId);
        result.GetProperty("instrumentId").GetGuid().ShouldBe(bbb.InstrumentId);
        result.GetProperty("checked").GetInt32().ShouldBe(1);
        InstrumentOf(Rebuilt(result).ShouldHaveSingleItem()).ShouldBe(bbb.InstrumentId);
        (await LegCostAsync(bbb.B["B7"])).ShouldBe(-585m);
        (await LegCostAsync(aaa.S["S3"])).ShouldBe(-1500m);
        InstrumentOf(HoldingRows(await ReadAsync(tenant.PublicId)).ShouldHaveSingleItem()).ShouldBe(aaa.InstrumentId);
    }

    [Test]
    public async Task AScopeWithNoSecurityLeg_ChecksNothing()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var empty = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Empty", "Brokerage", "USD");
        await Example2Async(tokens.AccessToken, customer.PublicId);

        var result = await RepairAsync(tenant.PublicId, empty);

        result.GetProperty("checked").GetInt32().ShouldBe(0);
        result.GetProperty("unchanged").GetInt32().ShouldBe(0);
        Rebuilt(result).ShouldBeEmpty();
        NotRebuilt(result).ShouldBeEmpty();
        (await RecordCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AFaultAndAHoldingThatDiffersOnOneAccount_OneIsRebuilt_TheOtherReported()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var ccc = await Example3Async(tokens.AccessToken, customer.PublicId);
        var aaa = await Example1Async(tokens.AccessToken, customer.PublicId, accountId: ccc.AccountId);

        var result = await RepairAsync(tenant.PublicId);

        result.GetProperty("checked").GetInt32().ShouldBe(2);
        InstrumentOf(Rebuilt(result).ShouldHaveSingleItem()).ShouldBe(aaa.InstrumentId);
        InstrumentOf(NotRebuilt(result).ShouldHaveSingleItem()).ShouldBe(ccc.InstrumentId);
        (await LegCostAsync(aaa.S["S3"])).ShouldBe(-2000m);
        (await LegCostAsync(ccc.C2)).ShouldBe(-200m);
    }

    [Test]
    public async Task TheListsAreInTheOrderOfTheAccountNamesThenTheSymbols()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var zulu = await Example2Async(tokens.AccessToken, customer.PublicId, "Zulu");
        var alpha = await Example1Async(tokens.AccessToken, customer.PublicId, "Alpha", "ZZZ");
        var alphaToo = await Example1Async(tokens.AccessToken, customer.PublicId, symbol: "AAA", accountId: alpha.AccountId);
        await Example3Async(tokens.AccessToken, customer.PublicId, "Mike", "MMM");
        await Example3Async(tokens.AccessToken, customer.PublicId, "Bravo", "BRV");

        var result = await RepairAsync(tenant.PublicId);

        Rebuilt(result).Select(row => (AccountOf(row), InstrumentOf(row)))
            .ShouldBe([(alpha.AccountId, alphaToo.InstrumentId), (alpha.AccountId, alpha.InstrumentId), (zulu.AccountId, zulu.InstrumentId)]);
        NotRebuilt(result).Select(row => row.GetProperty("account").GetProperty("name").GetString()).ShouldBe(["Bravo", "Mike"]);
    }

    [Test]
    public async Task TheRowAlone_SetWrong_IsRebuiltWithNoRestatedLeg()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Row", "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-01-02T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(account, "StockOut", aaa, 40m, "2026-01-03T01:00:00Z"));
        await SetHoldingAsync(account, aaa, 60m, 700m);

        var result = await RepairAsync(tenant.PublicId);

        var rebuilt = Rebuilt(result).ShouldHaveSingleItem();
        rebuilt.GetProperty("restatedLegs").GetInt32().ShouldBe(0);
        rebuilt.GetProperty("costBefore").GetDecimal().ShouldBe(600m);
        rebuilt.GetProperty("costAfter").GetDecimal().ShouldBe(600m);
        (await HoldingAsync(account, aaa)).ShouldBe((60m, 600m));
        (await RecordCountAsync(tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task AReversalLegChanged_IsUnbalanced_AndNothingChanges()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example1Async(tokens.AccessToken, customer.PublicId);
        await SetLegCostAsync(world.S["S4"], -900m);
        var before = await LedgerStateAsync(tenant.Id);

        var result = await RepairAsync(tenant.PublicId);

        Rebuilt(result).ShouldBeEmpty();
        var row = NotRebuilt(result).ShouldHaveSingleItem();
        row.GetProperty("reason").GetString().ShouldBe("Unbalanced");
        row.GetProperty("fault").ValueKind.ShouldBe(JsonValueKind.Null);
        (await LedgerStateAsync(tenant.Id)).ShouldBe(before);
        (await RecordCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AClosedAccount_IsRebuilt()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        await TaxYearHttp.CloseAccountAsync(world.AccountId);

        var result = await RepairAsync(tenant.PublicId);

        AccountOf(Rebuilt(result).ShouldHaveSingleItem()).ShouldBe(world.AccountId);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((230m, 1495m));
    }

    [Test]
    public async Task ACustodialHoldingMadeToDiffer_IsRebuilt()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await CustodialHttp.OpenCustodialAsync(token, customer.PublicId);
        var vti = await CustodialHttp.CreateInstrumentAsync(token, "VTI", "USD", price: null);
        await CustodialHttp.InsertManualTransferInAsync(account, 10_000m);
        await CustodialHttp.InsertManualTradeAsync(account, "Buy", vti, 100m, 10m);
        var sell = await CustodialHttp.InsertManualTradeAsync(account, "Sell", vti, 40m, 12m);
        await SetLegCostAsync(sell, -300m);
        await SetHoldingAsync(account, vti, 60m, 700m);

        var result = await RepairAsync(tenant.PublicId);

        var rebuilt = Rebuilt(result).ShouldHaveSingleItem();
        rebuilt.GetProperty("account").GetProperty("custodyMode").GetString().ShouldBe("Custodial");
        rebuilt.GetProperty("costBefore").GetDecimal().ShouldBe(700m);
        rebuilt.GetProperty("costAfter").GetDecimal().ShouldBe(600m);
        (await LegCostAsync(sell)).ShouldBe(-400m);
        (await HoldingAsync(account, vti)).ShouldBe((60m, 600m));
    }

    [Test]
    public async Task ADisabledTenant_IsRebuilt()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await db.Tenants.SingleAsync(row => row.Id == tenant.Id);
            stored.Disable();
            await db.SaveChangesAsync();
        }

        var result = await RepairAsync(tenant.PublicId);

        AccountOf(Rebuilt(result).ShouldHaveSingleItem()).ShouldBe(world.AccountId);
        (await LegCostAsync(world.B["B7"])).ShouldBe(-585m);
    }

    /// <summary>The tax year 2026 of the Customer, without the platform time of the read.</summary>
    private static async Task<string> TaxYearAsync(string accessToken, Guid customerId)
    {
        var year = JsonNode.Parse((await TaxYearHttp.ReadAsync(accessToken, customerId, 2026)).GetRawText())!.AsObject();
        year.Remove("ledgerReadAt").ShouldBeTrue();
        return year.ToJsonString();
    }

    [Test]
    public async Task TheRepair_TakesNoIdempotencyKey()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await Example2Async(tokens.AccessToken, customer.PublicId);
        var system = await Tenants.TenantHttp.SignInSystemAdmin();

        var response = await SendRepairAsync(system.AccessToken, Body(tenant.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }
}
