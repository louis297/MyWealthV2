extern alias BackOfficeHost;

using System.Net;
using System.Text.Json;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The calls about the managed funds of a tenant and their bank accounts (docs/backoffice/back-office-managed-funds.md).</summary>
public partial class BackOfficeApiTests
{
    /// <summary>The members of <c>ManagedFundDto</c>: a fund with a unit whose price is held, and with none.</summary>
    private static string ManagedFundJson(bool unit) =>
        $$"""
        {"id":"{{ManagedFundId}}","tenantId":"{{TenantId}}","name":"North Balanced Fund","baseCurrency":"NZD","startDate":"2027-02-01",
         "supervisorName":"Harbour Supervisors Limited","custodianName":null,"status":"Open","isActive":true,"valuedThrough":"2027-05-17",
         "unit":{{(unit
             ? $$"""{"instrumentId":"33333333-ffff-3333-3333-333333333333","symbol":"NBF","launchPrice":1,"pricedThrough":"2027-05-16","heldDate":"2027-05-17","lastPrice":{"date":"2027-05-14","price":1.0342},"unitsOnIssue":1000.5,"dealtThrough":"2027-05-14","waitingInstructions":2}"""
             : "null")}},
         "managementFee":{"ratePercent":0.85,"effectiveFrom":"2027-02-01"},"openFundChargePayments":1,
         "accounts":[{"id":"{{LedgerAccountId}}","currency":"NZD","name":"North Balanced Fund NZD","status":"Open"}],
         "rowVersion":"rv1"}
        """;

    /// <summary>BO-F1.</summary>
    [Test]
    public async Task ManagedFunds_AreListedForTheTenant()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""{"items":[{{ManagedFundJson(unit: true)}},{{ManagedFundJson(unit: false)}}],"page":1,"pageSize":100,"totalCount":2}""");

        var funds = await Create(api).ListManagedFundsAsync(TenantId);

        Calls(api).ShouldBe([$"GET /managed-funds?tenantId={TenantId}&pageSize=100"]);
        funds.Count.ShouldBe(2);
        var fund = funds[0];
        (fund.Id, fund.TenantId, fund.Name, fund.BaseCurrency, fund.Status).ShouldBe((ManagedFundId, TenantId, "North Balanced Fund", "NZD", "Open"));
        (fund.StartDate, fund.ValuedThrough).ShouldBe((new DateOnly(2027, 2, 1), new DateOnly(2027, 5, 17)));
        fund.SupervisorName.ShouldBe("Harbour Supervisors Limited");
        fund.CustodianName.ShouldBeNull();
        fund.Unit.ShouldBe(new ManagedFundUnitItem("NBF", new DateOnly(2027, 5, 16), new DateOnly(2027, 5, 17), new DateOnly(2027, 5, 14)));
        fund.Accounts.ShouldHaveSingleItem().ShouldBe(new ManagedFundAccountItem(LedgerAccountId, "NZD", "North Balanced Fund NZD", "Open"));
        funds[1].Unit.ShouldBeNull();
    }

    /// <summary>BO-F2: the item has two lists more than a list item, which the page reads from their own routes.</summary>
    [Test]
    public async Task ManagedFund_IsReadByItsId()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, ManagedFundJson(unit: true).Replace(
            "\"rowVersion\"",
            """ "bankAccounts":[{"id":"88888888-8888-8888-8888-888888888888","currency":"NZD","bankName":"Simulator Bank","accountName":"Harbour","accountNumber":"SIM-NBF-NZD","isActive":true}],"safekeepingAccounts":[],"rowVersion" """));

        var fund = await Create(api).GetManagedFundAsync(ManagedFundId);

        Calls(api).ShouldBe([$"GET /managed-funds/{ManagedFundId}"]);
        (fund.Id, fund.TenantId, fund.Name).ShouldBe((ManagedFundId, TenantId, "North Balanced Fund"));
        fund.Unit.ShouldNotBeNull().Symbol.ShouldBe("NBF");
    }

    /// <summary>BO-F3: the routes of the fund, and the <c>rowVersion</c> of a row.</summary>
    [Test]
    public async Task FundBankAccountCalls_UseTheRoutesOfTheFund_AndSendTheRowVersion()
    {
        var rowId = Guid.Parse("88888888-8888-8888-8888-8888888888b1");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{rowId}}","tenantId":"{{TenantId}}","managedFundId":"{{ManagedFundId}}","currency":"NZD","bankName":"Simulator Bank","accountName":"Harbour Custody Nominees Ltd - North Balanced Fund","accountNumber":"SIM-NBF-NZD","bankConnection":"simulator","isActive":true,"bankFeed":{"lastSucceededAt":null,"lastFailedAt":"2027-05-20T02:01:07Z","lastFailure":"UnknownAccount"},"rowVersion":"rv1","created":"2027-05-01T00:00:00+00:00"}],"page":1,"pageSize":100,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var listed = await platform.ListFundBankAccountsAsync(TenantId, ManagedFundId);
        await platform.DisableFundBankAccountAsync(TenantId, ManagedFundId, rowId, "rv1");
        await platform.EnableFundBankAccountAsync(TenantId, ManagedFundId, rowId, "rv2");

        Calls(api).ShouldBe([
            $"GET /tenants/{TenantId}/managed-funds/{ManagedFundId}/bank-accounts?pageSize=100",
            $"POST /tenants/{TenantId}/managed-funds/{ManagedFundId}/bank-accounts/{rowId}/disable",
            $"POST /tenants/{TenantId}/managed-funds/{ManagedFundId}/bank-accounts/{rowId}/enable"
        ]);
        var row = listed.ShouldHaveSingleItem();
        (row.Id, row.Currency, row.AccountNumber, row.BankConnection, row.IsActive, row.RowVersion)
            .ShouldBe((rowId, "NZD", "SIM-NBF-NZD", "simulator", true, "rv1"));
        row.BankFeed.ShouldNotBeNull().LastFailure.ShouldBe("UnknownAccount");
        Members(api.Requests[1]).ShouldBe([("rowVersion", "rv1")]);
        Members(api.Requests[2]).ShouldBe([("rowVersion", "rv2")]);
    }

    /// <summary>BO-F4: the five fields of a new account.</summary>
    [Test]
    public async Task CreateFundBankAccount_SendsTheFiveFields_ToTheRouteOfTheFund()
    {
        var rowId = Guid.Parse("88888888-8888-8888-8888-8888888888b1");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{rowId}}"}""");

        var created = await Create(api).CreateFundBankAccountAsync(
            TenantId, ManagedFundId, "NZD", "Simulator Bank", "Harbour Custody - NBF", "SIM-NBF-NZD", "simulator");

        Calls(api).ShouldBe([$"POST /tenants/{TenantId}/managed-funds/{ManagedFundId}/bank-accounts"]);
        created.ShouldBe(rowId);
        Members(api.Requests[0]).ShouldBe([
            ("currency", "NZD"), ("bankName", "Simulator Bank"), ("accountName", "Harbour Custody - NBF"), ("accountNumber", "SIM-NBF-NZD"),
            ("bankConnection", "simulator")
        ]);
    }

    /// <summary>BO-F5: the calls of BO30 under the routes of the fund.</summary>
    [Test]
    public async Task FundSafekeepingAccountCalls_UseTheRoutesOfTheFund_AndSendTheRowVersion()
    {
        var rowId = Guid.Parse("88888888-8888-8888-8888-8888888888c1");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{rowId}}","managedFundId":"{{ManagedFundId}}","currency":"USD","custodianName":"Harbour Custody","accountName":"North Balanced Fund","accountNumber":"SIM-NBF-CUST-USD","custodianConnection":"simulator","isActive":true,"custodianFeed":{"lastSucceededAt":"2027-05-20T02:01:07Z","lastFailedAt":null,"lastFailure":null,"positionsAt":"2027-05-20T02:00:00Z"},"rowVersion":"rv1"}],"page":1,"pageSize":100,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{rowId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var listed = await platform.ListFundSafekeepingAccountsAsync(TenantId, ManagedFundId);
        var created = await platform.CreateFundSafekeepingAccountAsync(
            TenantId, ManagedFundId, "USD", "Harbour Custody", "North Balanced Fund", "SIM-NBF-CUST-USD", "simulator");
        await platform.DisableFundSafekeepingAccountAsync(TenantId, ManagedFundId, rowId, "rv1");
        await platform.EnableFundSafekeepingAccountAsync(TenantId, ManagedFundId, rowId, "rv2");

        Calls(api).ShouldBe([
            $"GET /tenants/{TenantId}/managed-funds/{ManagedFundId}/safekeeping-accounts?pageSize=100",
            $"POST /tenants/{TenantId}/managed-funds/{ManagedFundId}/safekeeping-accounts",
            $"POST /tenants/{TenantId}/managed-funds/{ManagedFundId}/safekeeping-accounts/{rowId}/disable",
            $"POST /tenants/{TenantId}/managed-funds/{ManagedFundId}/safekeeping-accounts/{rowId}/enable"
        ]);
        var row = listed.ShouldHaveSingleItem();
        (row.Id, row.Currency, row.CustodianName, row.CustodianConnection, row.RowVersion).ShouldBe((rowId, "USD", "Harbour Custody", "simulator", "rv1"));
        row.CustodianFeed.ShouldNotBeNull().PositionsAt.ShouldBe(new DateTimeOffset(2027, 5, 20, 2, 0, 0, TimeSpan.Zero));
        created.ShouldBe(rowId);
        Members(api.Requests[1]).ShouldBe([
            ("currency", "USD"), ("custodianName", "Harbour Custody"), ("accountName", "North Balanced Fund"),
            ("accountNumber", "SIM-NBF-CUST-USD"), ("custodianConnection", "simulator")
        ]);
        Members(api.Requests[2]).ShouldBe([("rowVersion", "rv1")]);
        Members(api.Requests[3]).ShouldBe([("rowVersion", "rv2")]);
    }

    /// <summary>BO-F6: the four fields of a new account, and the <c>rowVersion</c> of a row.</summary>
    [Test]
    public async Task FirmBankAccountCalls_UseTheTenantRoutes_AndSendTheRowVersion()
    {
        var rowId = Guid.Parse("88888888-8888-8888-8888-8888888888f1");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{rowId}}","tenantId":"{{TenantId}}","currency":"NZD","bankName":"Simulator Bank","accountName":"North Advisory Ltd","accountNumber":"02-0100-0000009-00","isActive":true,"rowVersion":"rv1","created":"2027-05-01T00:00:00+00:00"}],"page":1,"pageSize":100,"totalCount":1}
            """);
        api.Enqueue(HttpStatusCode.Created, $$"""{"id":"{{rowId}}"}""");
        api.Enqueue(HttpStatusCode.NoContent, "");
        api.Enqueue(HttpStatusCode.NoContent, "");
        var platform = Create(api);

        var listed = await platform.ListFirmBankAccountsAsync(TenantId);
        var created = await platform.CreateFirmBankAccountAsync(TenantId, "NZD", "Simulator Bank", "North Advisory Ltd", "02-0100-0000009-00");
        await platform.DisableFirmBankAccountAsync(TenantId, rowId, "rv1");
        await platform.EnableFirmBankAccountAsync(TenantId, rowId, "rv2");

        Calls(api).ShouldBe([
            $"GET /tenants/{TenantId}/firm-bank-accounts?pageSize=100",
            $"POST /tenants/{TenantId}/firm-bank-accounts",
            $"POST /tenants/{TenantId}/firm-bank-accounts/{rowId}/disable",
            $"POST /tenants/{TenantId}/firm-bank-accounts/{rowId}/enable"
        ]);
        listed.ShouldHaveSingleItem().ShouldBe(
            new FirmBankAccountItem(rowId, "NZD", "Simulator Bank", "North Advisory Ltd", "02-0100-0000009-00", true, "rv1"));
        created.ShouldBe(rowId);
        Members(api.Requests[1]).ShouldBe([
            ("currency", "NZD"), ("bankName", "Simulator Bank"), ("accountName", "North Advisory Ltd"), ("accountNumber", "02-0100-0000009-00")
        ]);
        Members(api.Requests[2]).ShouldBe([("rowVersion", "rv1")]);
        Members(api.Requests[3]).ShouldBe([("rowVersion", "rv2")]);
    }

    /// <summary>BO-F8.</summary>
    [Test]
    public async Task ValuationRuns_ReadTheCountsOfTheFunds()
    {
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{"id":"{{ManagedFundId}}","throughDate":"2027-05-18","trigger":"Scheduled","ranBy":null,"startedAt":"2027-05-20T03:00:00Z",
              "completedAt":"2027-05-20T03:00:09Z","accountsProcessed":11,"accountsFailed":12,"daysValued":13,"daysIncomplete":14,
              "fundsProcessed":15,"fundsFailed":16,"fundsWaiting":17,"fundDaysValued":18,"fundDaysIncomplete":19,"accountsWaiting":20,
              "unitPricesPublished":21,"unitPricesHeld":22,"instructionsDealt":23,"instructionsRejected":24,"fundChargePayments":25}],
              "page":1,"pageSize":10,"totalCount":1}
            """);

        var run = (await Create(api).ListValuationRunsAsync(TenantId)).ShouldHaveSingleItem();

        run.ShouldBe(new ValuationRunItem(
            ManagedFundId, new DateOnly(2027, 5, 18), "Scheduled", 11, 12, 13, 14, AccountsWaiting: 20, FundsProcessed: 15, FundsFailed: 16,
            FundsWaiting: 17, FundDaysValued: 18, FundDaysIncomplete: 19, UnitPricesPublished: 21, UnitPricesHeld: 22, InstructionsDealt: 23,
            InstructionsRejected: 24, FundChargePayments: 25));
    }

    /// <summary>Every member of a body whose values are texts, in its order.</summary>
    private static List<(string Name, string? Value)> Members(CapturedRequest request) =>
        Body(request).EnumerateObject().Select(member => (member.Name, member.Value.GetString())).ToList();

    private static List<string> Calls(ScriptedHandler api) =>
        api.Requests.Select(request => $"{request.Method} {request.Path}").ToList();
}
