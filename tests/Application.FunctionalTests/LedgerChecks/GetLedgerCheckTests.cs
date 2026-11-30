using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdjustmentRequests;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.MigrationBatches;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;

namespace MyWealthV2.Application.FunctionalTests.LedgerChecks;

/// <summary>Ledger-check R17–R27 through <c>GET /tenants/{tenantId}/ledger-check</c>, with the examples of §1.1.</summary>
[Parallelizable]
public class GetLedgerCheckTests : TestBase
{
    [Test]
    public async Task Example2_ListsTheHolding_WithTheFieldsOfTheSpec()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example2Async(tokens.AccessToken, customer.PublicId);
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var check = await ReadAsync(tenant.PublicId);

        check.GetProperty("tenantId").GetGuid().ShouldBe(tenant.PublicId);
        check.GetProperty("accountId").ValueKind.ShouldBe(JsonValueKind.Null);
        check.GetProperty("ledgerReadAt").GetDateTimeOffset().ShouldBeGreaterThan(before);
        Checked(check).ShouldBe((1, 1));
        check.GetProperty("agrees").GetBoolean().ShouldBeFalse();
        AccountRows(check).ShouldBeEmpty();
        var holding = HoldingRows(check).ShouldHaveSingleItem();

        var account = holding.GetProperty("account");
        account.GetProperty("id").GetGuid().ShouldBe(world.AccountId);
        account.GetProperty("name").GetString().ShouldBe("E2");
        account.GetProperty("customerId").GetGuid().ShouldBe(customer.PublicId);
        account.GetProperty("custodyMode").GetString().ShouldBe("External");
        account.GetProperty("currency").GetString().ShouldBe("USD");
        var instrument = holding.GetProperty("instrument");
        instrument.GetProperty("id").GetGuid().ShouldBe(world.InstrumentId);
        instrument.GetProperty("symbol").GetString().ShouldBe("BBB");
        instrument.GetProperty("name").GetString().ShouldBe("BBB fund");
        instrument.GetProperty("quoteCurrency").GetString().ShouldBe("USD");

        holding.GetProperty("status").GetString().ShouldBe("CostDiffers");
        Figure(holding.GetProperty("legs")).ShouldBe((230m, 1581.25m));
        Figure(holding.GetProperty("projection")).ShouldBe((230m, 1581.25m));
        holding.GetProperty("projectionAgrees").GetBoolean().ShouldBeTrue();
        Figure(holding.GetProperty("walk")).ShouldBe((230m, 1495.00m));
        holding.GetProperty("costDifference").GetDecimal().ShouldBe(86.25m);
        holding.GetProperty("differingLegs").GetInt32().ShouldBe(2);
        holding.GetProperty("leftOutLegs").GetInt32().ShouldBe(2);
        holding.GetProperty("fault").ValueKind.ShouldBe(JsonValueKind.Null);

        var steps = holding.GetProperty("steps").EnumerateArray().ToList();
        steps.Select(step => step.GetProperty("sequence").GetInt32()).ShouldBe([1, 2, 3, 4, 5]);
        steps.Select(step => step.GetProperty("transactionId").GetGuid())
            .ShouldBe([world.B["B1"], world.B["B3"], world.B["B2"], world.B["B4"], world.B["B7"]]);
        steps.Select(step => step.GetProperty("type").GetString()).ShouldBe(["Buy", "Buy", "Sell", "Split", "Sell"]);
        steps.Select(step => step.GetProperty("releases").GetBoolean()).ShouldBe([false, false, true, false, true]);
        steps.Select(step => step.GetProperty("quantity").GetDecimal()).ShouldBe([100m, 100m, -40m, 160m, -90m]);
        steps.Select(step => step.GetProperty("cost").GetDecimal()).ShouldBe([1000m, 1600m, -400m, 0m, -618.75m]);
        steps.Select(step => NullableDecimal(step.GetProperty("expectedCost"))).ShouldBe([1000m, 1600m, -520m, 0m, -585m]);
        steps.Select(step => step.GetProperty("differs").GetBoolean()).ShouldBe([false, false, true, false, true]);
        steps.Select(step => step.GetProperty("quantityAfter").GetDecimal()).ShouldBe([100m, 200m, 160m, 320m, 230m]);
        steps.Select(step => NullableDecimal(step.GetProperty("costAfter"))).ShouldBe([1000m, 2600m, 2080m, 2080m, 1495m]);
        steps[2].GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 3, 10, 1, 0, 0, TimeSpan.Zero));
    }

    [Test]
    public async Task Example3_ListsTheFault_AndTheAccountWithItsFirstStepBelow0()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example3Async(tokens.AccessToken, customer.PublicId);

        var check = await ReadAsync(tenant.PublicId);

        Checked(check).ShouldBe((1, 1));
        check.GetProperty("agrees").GetBoolean().ShouldBeFalse();
        var holding = HoldingRows(check).ShouldHaveSingleItem();
        holding.GetProperty("status").GetString().ShouldBe("Fault");
        Figure(holding.GetProperty("legs")).ShouldBe((30m, 300m));
        Figure(holding.GetProperty("projection")).ShouldBe((30m, 300m));
        holding.GetProperty("projectionAgrees").GetBoolean().ShouldBeTrue();
        Figure(holding.GetProperty("walk")).ShouldBe((30m, null));
        holding.GetProperty("costDifference").ValueKind.ShouldBe(JsonValueKind.Null);
        holding.GetProperty("differingLegs").GetInt32().ShouldBe(0);
        holding.GetProperty("leftOutLegs").GetInt32().ShouldBe(0);
        var fault = holding.GetProperty("fault");
        fault.GetProperty("kind").GetString().ShouldBe("ReleaseFromNothing");
        fault.GetProperty("sequence").GetInt32().ShouldBe(1);
        fault.GetProperty("transactionId").GetGuid().ShouldBe(world.C2);
        fault.GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 6, 1, 1, 0, 0, TimeSpan.Zero));
        var steps = holding.GetProperty("steps").EnumerateArray().ToList();
        steps.Select(step => step.GetProperty("transactionId").GetGuid()).ShouldBe([world.C2, world.C1]);
        steps.Select(step => step.GetProperty("quantityAfter").GetDecimal()).ShouldBe([-20m, 30m]);
        steps.ShouldAllBe(step => step.GetProperty("expectedCost").ValueKind == JsonValueKind.Null
                                  && step.GetProperty("costAfter").ValueKind == JsonValueKind.Null
                                  && !step.GetProperty("differs").GetBoolean());

        var account = AccountRows(check).ShouldHaveSingleItem();
        account.GetProperty("account").GetProperty("id").GetGuid().ShouldBe(world.AccountId);
        account.GetProperty("account").GetProperty("name").GetString().ShouldBe("E3");
        account.GetProperty("balance").GetDecimal().ShouldBe(600.00m);
        var below = account.GetProperty("firstBelowZero");
        below.GetProperty("transactionId").GetGuid().ShouldBe(world.K2);
        below.GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 6, 1, 2, 0, 0, TimeSpan.Zero));
        below.GetProperty("type").GetString().ShouldBe("TransferOut");
        below.GetProperty("amount").GetDecimal().ShouldBe(-400.00m);
        below.GetProperty("balanceAfter").GetDecimal().ShouldBe(-400.00m);
    }

    [Test]
    public async Task Example1_WithAReversalFromBeforeTheGuard_ListsTheHoldingWith500TooMuchCost()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E1", "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        var s1 = await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-02-02T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-02-03T01:00:00Z", cost: 2000m));
        var s3 = await PostAsync(token, Security(account, "StockOut", aaa, 100m, "2026-02-04T01:00:00Z"));
        await InsertReversalBeforeTheGuardAsync(s1, new DateTimeOffset(2026, 2, 5, 1, 0, 0, TimeSpan.Zero));
        await InsertSecurityAsync(account, "StockIn", aaa, 10m, "2026-02-06T01:00:00Z", cost: 100m);

        var check = await ReadAsync(tenant.PublicId);

        Checked(check).ShouldBe((1, 0));
        var holding = HoldingRows(check).ShouldHaveSingleItem();
        holding.GetProperty("status").GetString().ShouldBe("CostDiffers");
        Figure(holding.GetProperty("legs")).ShouldBe((10m, 600m));
        Figure(holding.GetProperty("projection")).ShouldBe((10m, 600m));
        holding.GetProperty("projectionAgrees").GetBoolean().ShouldBeTrue();
        Figure(holding.GetProperty("walk")).ShouldBe((10m, 100m));
        holding.GetProperty("costDifference").GetDecimal().ShouldBe(500m);
        holding.GetProperty("differingLegs").GetInt32().ShouldBe(1);
        holding.GetProperty("leftOutLegs").GetInt32().ShouldBe(2);
        var differing = holding.GetProperty("steps").EnumerateArray().Single(step => step.GetProperty("differs").GetBoolean());
        differing.GetProperty("transactionId").GetGuid().ShouldBe(s3);
        differing.GetProperty("cost").GetDecimal().ShouldBe(-1500m);
        differing.GetProperty("expectedCost").GetDecimal().ShouldBe(-2000m);
        AccountRows(check).ShouldBeEmpty();
    }

    [Test]
    public async Task AHoldingWithNoHoldingsRow_IsWalked_AndListedWithNoProjection()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E1", "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        var s1 = await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-02-02T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(account, "StockIn", aaa, 100m, "2026-02-03T01:00:00Z", cost: 2000m));
        await PostAsync(token, Security(account, "StockOut", aaa, 100m, "2026-02-04T01:00:00Z"));
        await InsertReversalBeforeTheGuardAsync(s1, new DateTimeOffset(2026, 2, 5, 1, 0, 0, TimeSpan.Zero));

        var check = await ReadAsync(tenant.PublicId);

        Checked(check).ShouldBe((1, 0));
        var holding = HoldingRows(check).ShouldHaveSingleItem();
        holding.GetProperty("projection").ValueKind.ShouldBe(JsonValueKind.Null);
        holding.GetProperty("projectionAgrees").GetBoolean().ShouldBeTrue();
        Figure(holding.GetProperty("legs")).ShouldBe((0m, 500m));
        Figure(holding.GetProperty("walk")).ShouldBe((0m, 0m));
        holding.GetProperty("status").GetString().ShouldBe("CostDiffers");
        holding.GetProperty("costDifference").GetDecimal().ShouldBe(500m);
    }

    [Test]
    public async Task ATenantWrittenInOrder_Agrees_WithTheCounts()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "In order", "Brokerage", "USD");
        var cash = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Cash only", "Bank", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);
        await PostAsync(token, Cash(account, "TransferIn", 10_000m, "2026-01-01T01:00:00Z"));
        await PostAsync(token, Cash(cash, "TransferIn", 500m, "2026-01-01T01:00:00Z"));
        await PostAsync(token, Trade(account, "Buy", aaa, 3m, 333.33m, "2026-01-02T01:00:00Z", fee: 1.00m));
        await PostAsync(token, Trade(account, "Sell", aaa, 1m, 340m, "2026-01-03T01:00:00Z"));
        await PostAsync(token, Split(account, aaa, 6m, "2026-01-04T01:00:00Z"));
        await PostAsync(token, Security(account, "StockIn", bbb, 7m, "2026-01-05T01:00:00Z", cost: 70.07m));
        await PostAsync(token, Security(account, "StockOut", bbb, 3m, "2026-01-06T01:00:00Z"));
        await PostAsync(token, Trade(account, "Sell", aaa, 4m, 170m, "2026-01-07T01:00:00Z"));
        await PostAsync(token, Cash(cash, "TransferOut", -500m, "2026-01-08T01:00:00Z"));

        var check = await ReadAsync(tenant.PublicId);

        check.GetProperty("agrees").GetBoolean().ShouldBeTrue();
        Checked(check).ShouldBe((2, 2));
        HoldingRows(check).ShouldBeEmpty();
        AccountRows(check).ShouldBeEmpty();
    }

    [Test]
    public async Task ACustodialAccount_BuiltByAMigrationBatchAnOrderFillAndAnAdjustmentRequest_IsNotListed()
    {
        var world = await MigrationWorld.CreateAsync();
        await MigrationBatchHttp.PostedAsync(world);
        var order = await OrderHttp.PlaceAsync(world.AdviserToken.AccessToken, world.AccountId, world.InstrumentId, "Sell", 300m);
        await BrokerHttp.SendAsync();
        BrokerHttp.Feed.AddFill(order, 100m, 221.00m, "CN-1");
        BrokerHttp.Feed.AddFill(order, 200m, 222.00m, "CN-2");
        await BrokerHttp.RunReportsAsync();
        (await OrderHttp.OrderAsync(order)).Status.ShouldBe(OrderStatus.Filled);
        await AdjustmentRequestHttp.PostApprovedAsync(
            world.TenantAdmin,
            AdjustmentWorld.Body(world.AccountId, security: AdjustmentWorld.Holding(world.InstrumentId, -7m, -1234.5678m)));

        var check = await ReadAsync(world.Tenant.PublicId);

        check.GetProperty("agrees").GetBoolean().ShouldBeTrue();
        Checked(check).ShouldBe((2, 2));
        HoldingRows(check).ShouldBeEmpty();
        AccountRows(check).ShouldBeEmpty();
    }

    [Test]
    public async Task AccountId_NarrowsCheckedAndBothLists_AndTheListsAreInTheOrderOfTheNames()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var zulu = await Example3Async(tokens.AccessToken, customer.PublicId, "Zulu", "ZZZ");
        var alpha = await Example3Async(tokens.AccessToken, customer.PublicId, "Alpha", "AAA");
        var bravo = await Example2Async(tokens.AccessToken, customer.PublicId, "Bravo");

        var whole = await ReadAsync(tenant.PublicId);
        var narrowed = await ReadAsync(tenant.PublicId, zulu.AccountId);

        Checked(whole).ShouldBe((3, 3));
        HoldingRows(whole).Select(row => row.GetProperty("account").GetProperty("id").GetGuid())
            .ShouldBe([alpha.AccountId, bravo.AccountId, zulu.AccountId]);
        AccountRows(whole).Select(row => row.GetProperty("account").GetProperty("id").GetGuid())
            .ShouldBe([alpha.AccountId, zulu.AccountId]);

        narrowed.GetProperty("accountId").GetGuid().ShouldBe(zulu.AccountId);
        Checked(narrowed).ShouldBe((1, 1));
        HoldingRows(narrowed).ShouldHaveSingleItem().GetProperty("instrument").GetProperty("id").GetGuid().ShouldBe(zulu.InstrumentId);
        AccountRows(narrowed).ShouldHaveSingleItem().GetProperty("account").GetProperty("id").GetGuid().ShouldBe(zulu.AccountId);
        Checked(await ReadAsync(tenant.PublicId, bravo.AccountId)).ShouldBe((1, 1));
        AccountRows(await ReadAsync(tenant.PublicId, bravo.AccountId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AClosedAccount_IsWalked()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var world = await Example3Async(tokens.AccessToken, customer.PublicId);
        await TaxYears.TaxYearHttp.CloseAccountAsync(world.AccountId);

        var check = await ReadAsync(tenant.PublicId);

        HoldingRows(check).ShouldHaveSingleItem().GetProperty("status").GetString().ShouldBe("Fault");
        AccountRows(check).ShouldHaveSingleItem().GetProperty("account").GetProperty("id").GetGuid().ShouldBe(world.AccountId);
    }

    [Test]
    public async Task TheRead_WritesNothing()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "E1", "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        var s1 = await PostAsync(token, Security(e1, "StockIn", aaa, 100m, "2026-02-02T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(e1, "StockIn", aaa, 100m, "2026-02-03T01:00:00Z", cost: 2000m));
        await PostAsync(token, Security(e1, "StockOut", aaa, 100m, "2026-02-04T01:00:00Z"));
        await InsertReversalBeforeTheGuardAsync(s1, new DateTimeOffset(2026, 2, 5, 1, 0, 0, TimeSpan.Zero));
        await Example2Async(token, customer.PublicId);
        await Example3Async(token, customer.PublicId);
        var before = await LedgerStateAsync(tenant.Id);

        var first = await ReadAsync(tenant.PublicId);
        var second = await ReadAsync(tenant.PublicId);

        (await LedgerStateAsync(tenant.Id)).ShouldBe(before);
        HoldingRows(first).Count.ShouldBe(3);
        HoldingRows(second).Select(row => row.GetRawText()).ShouldBe(HoldingRows(first).Select(row => row.GetRawText()));
    }

    [Test]
    public async Task ATenantAdmin_GetsTheBodyASystemAdminGets_ForEveryAccountOfTheTenant_AndTheReadWritesNothing()
    {
        // tenant-admin-ledger-reads R4, R8: the whole Tenant, both custody modes, two Customers, a Closed Account.
        var world = await MigrationWorld.CreateAsync();
        await MigrationBatchHttp.PostedAsync(world);
        var tenant = world.Tenant;
        var pat = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Pat", "pat@north-advisory.example", "Password1!", tenant.Id, world.Bank.Adviser.Id);
        var e1 = await AccountHttp.OpenAccountAsync(world.TenantAdmin, world.Bank.Customer.PublicId, "E1", "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(world.TenantAdmin, "AAA", "USD", price: null);
        var s1 = await PostAsync(world.TenantAdmin, Security(e1, "StockIn", aaa, 100m, "2026-02-02T01:00:00Z", cost: 1000m));
        await PostAsync(world.TenantAdmin, Security(e1, "StockIn", aaa, 100m, "2026-02-03T01:00:00Z", cost: 2000m));
        await PostAsync(world.TenantAdmin, Security(e1, "StockOut", aaa, 100m, "2026-02-04T01:00:00Z"));
        await InsertReversalBeforeTheGuardAsync(s1, new DateTimeOffset(2026, 2, 5, 1, 0, 0, TimeSpan.Zero));
        await Example2Async(world.TenantAdmin, world.Bank.Customer.PublicId);
        var e3 = await Example3Async(world.TenantAdmin, pat.PublicId);
        await TaxYears.TaxYearHttp.CloseAccountAsync(e3.AccountId);
        var before = await LedgerStateAsync(tenant.Id);

        var response = await GetAsync(world.TenantAdmin, tenant.PublicId);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        var asTenantAdmin = json.RootElement.Clone();
        var asSystemAdmin = await ReadAsync(tenant.PublicId);

        (await LedgerStateAsync(tenant.Id)).ShouldBe(before);
        WithoutReadAt(asTenantAdmin).ShouldBe(WithoutReadAt(asSystemAdmin));
        asTenantAdmin.GetProperty("tenantId").GetGuid().ShouldBe(tenant.PublicId);
        Checked(asTenantAdmin).ShouldBe((5, 4));
        HoldingRows(asTenantAdmin).Count.ShouldBe(3);
        AccountRows(asTenantAdmin).ShouldHaveSingleItem().GetProperty("account").GetProperty("id").GetGuid().ShouldBe(e3.AccountId);
    }

    [Test]
    public async Task Example2OfTheTenantAdminReads_ALookBeforeAClose()
    {
        // tenant-admin-ledger-reads example 2: Tara reads the check, corrects the fault and the cash step with the writes
        // she has, and the cost that differs agrees after a SystemAdmin's repair.
        var (acme, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var tara = tokens.AccessToken;
        var e3 = await Example3Async(tara, customer.PublicId);
        var e2 = await Example2Async(tara, customer.PublicId);

        var first = await ReadAsTenantAdminAsync(tara, acme.PublicId);
        HoldingRows(first).Select(row => (row.GetProperty("account").GetProperty("id").GetGuid(), row.GetProperty("status").GetString()))
            .ShouldBe([(e2.AccountId, "CostDiffers"), (e3.AccountId, "Fault")]);
        AccountRows(first).ShouldHaveSingleItem().GetProperty("account").GetProperty("id").GetGuid().ShouldBe(e3.AccountId);

        (await CustodialHttp.ReverseAsync(tara, e3.C2)).StatusCode.ShouldBe(System.Net.HttpStatusCode.Created);
        await PostAsync(tara, Security(e3.AccountId, "StockOut", e3.InstrumentId, 20m, "2026-06-11T01:00:00Z"));
        (await CustodialHttp.ReverseAsync(tara, e3.K2)).StatusCode.ShouldBe(System.Net.HttpStatusCode.Created);
        await PostAsync(tara, Cash(e3.AccountId, "TransferOut", -400m, "2026-06-11T02:00:00Z"));

        var second = await ReadAsTenantAdminAsync(tara, acme.PublicId);
        HoldingRows(second).ShouldHaveSingleItem().GetProperty("account").GetProperty("id").GetGuid().ShouldBe(e2.AccountId);
        AccountRows(second).ShouldBeEmpty();

        await LedgerReplays.LedgerReplayHttp.RepairAsync(acme.PublicId, e2.AccountId);

        var third = await ReadAsTenantAdminAsync(tara, acme.PublicId);
        third.GetProperty("agrees").GetBoolean().ShouldBeTrue();
    }

    private static async Task<JsonElement> ReadAsTenantAdminAsync(string token, Guid tenantId)
    {
        var response = await GetAsync(token, tenantId);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static string WithoutReadAt(JsonElement check) =>
        string.Join("\n", check.EnumerateObject().Where(property => property.Name != "ledgerReadAt").Select(property => property.ToString()));

    [Test]
    public async Task AnExternalAccountWithAReversedMistakeAndItsCorrection_IsNotListed()
    {
        // Backdated entries example 7 and R33: on an External account the cash walk leaves a reversed pair out.
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f5 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F5", "Brokerage", "USD");
        await PostAsync(token, Cash(f5, "TransferIn", 3000m, "2026-07-01T01:00:00Z"));
        var mistake = await PostAsync(token, Cash(f5, "TransferOut", -2000m, "2026-07-05T01:00:00Z"));
        await CustodialHttp.ReadIdAsync(await CustodialHttp.ReverseAsync(token, mistake));
        await PostAsync(token, Cash(f5, "TransferOut", -1500m, "2026-07-05T01:00:00Z"));

        var check = await ReadAsync(tenant.PublicId);

        AccountRows(check).ShouldBeEmpty();
        check.GetProperty("agrees").GetBoolean().ShouldBeTrue();
    }

    [TestCase("External", true)]
    [TestCase("Custodial", false)]
    public async Task ARecalledDepositThatWasSpentAndEarnedBack_IsListedOnlyOnAnExternalAccount(string custodyMode, bool listed)
    {
        // Ledger-check R15 and backdated-entries R33: as booked the balance runs 1,000, 0, 1,100, 100; with the pair
        // left out the withdrawal stands at −1,000.
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var account = await AccountHttp.OpenAccountAsync(tokens.AccessToken, customer.PublicId, "Recalled", "Brokerage", "USD", custodyMode);
        var deposit = await InsertCashAsync(account, "TransferIn", 1000m, "2026-08-01T01:00:00Z");
        await InsertCashAsync(account, "TransferOut", -1000m, "2026-08-02T01:00:00Z");
        await InsertCashAsync(account, "TransferIn", 1100m, "2026-08-03T01:00:00Z");
        await InsertReversalBeforeTheGuardAsync(deposit, new DateTimeOffset(2026, 8, 4, 1, 0, 0, TimeSpan.Zero));

        var rows = AccountRows(await ReadAsync(tenant.PublicId));

        if (listed)
        {
            var row = rows.ShouldHaveSingleItem();
            row.GetProperty("firstBelowZero").GetProperty("balanceAfter").GetDecimal().ShouldBe(-1000m);
        }
        else
        {
            rows.ShouldBeEmpty();
        }
    }
}
