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

    private static List<string> Calls(ScriptedHandler api) =>
        api.Requests.Select(request => $"{request.Method} {request.Path}").ToList();
}
