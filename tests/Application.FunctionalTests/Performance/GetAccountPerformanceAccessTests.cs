using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceWorld;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Account-performance R1: who reads the performance of which Account; any other Account is 404, and a
/// missing or dead Bearer is 401, never 302.</summary>
[Parallelizable]
public class GetAccountPerformanceAccessTests : TestBase
{
    private static readonly DateOnly Monday = new(2026, 3, 2);

    /// <summary>An account with 7.00 from Monday 2 March 2026, made Custodial and stored through Tuesday 3 March at 7.07.</summary>
    private static async Task<Guid> StoredAccountAsync(string accessToken, Guid customerId)
    {
        var accountId = await AccountHttp.OpenAccountAsync(accessToken, customerId, "Managed", "Brokerage", "NZD");
        await PostAsync(accessToken, Cash(accountId, "TransferIn", 7.00m, Iso(Monday, 9)));
        await ValuationRunDb.MakeCustodialAsync(accountId, At(Monday, 0));
        await StoreAsync(accountId, [new Day(Monday, 7.00m), new Day(Monday.AddDays(1), 7.07m)]);
        return accountId;
    }

    private static async Task<HttpStatusCode> StatusAsync(string? token, Guid accountId) =>
        (await PerformanceAsync(token, accountId)).StatusCode;

    [Test]
    public async Task TheCustomer_ReadsTheirOwnAccount_WithEveryFigure_NetAndGross()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var accountId = await StoredAccountAsync(tokens.AccessToken, customer.PublicId);
        var customerTokens = await TestApp.IssueAccessTokenAsync(customer);

        var item = await ReadPerformanceAsync(customerTokens.AccessToken, accountId);

        var timeWeighted = item.GetProperty("timeWeighted");
        var moneyWeighted = item.GetProperty("moneyWeighted");
        (item.GetProperty("status").GetString(), timeWeighted.GetProperty("net").GetProperty("returnPercent").GetDecimal(),
            timeWeighted.GetProperty("gross").GetProperty("returnPercent").GetDecimal(),
            moneyWeighted.GetProperty("net").GetProperty("returnPercent").GetDecimal(),
            moneyWeighted.GetProperty("gross").GetProperty("returnPercent").GetDecimal())
            .ShouldBe(("Ok", 1.0000m, 1.0000m, 1.0000m, 1.0000m));
        item.GetProperty("amounts").GetProperty("advisoryFees").ValueKind.ShouldBe(JsonValueKind.Number);
        item.GetProperty("days").GetArrayLength().ShouldBe(2);
        item.GetProperty("flows").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task TheTenantAdmin_TheAssignedAdviser_AndASystemAdmin_Read200()
    {
        var (_, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var accountId = await StoredAccountAsync(tokens.AccessToken, customer.PublicId);
        var adviserTokens = await TestApp.IssueAccessTokenAsync(adviser);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { tokens.AccessToken, adviserTokens.AccessToken, system.AccessToken })
        {
            (await StatusAsync(token, accountId)).ShouldBe(HttpStatusCode.OK);
        }
    }

    [Test]
    public async Task EveryRoleOfTenantA_WithAnAccountOfTenantB_Gets404_AndAnUnknownId404()
    {
        var (_, adviser, customer, adminTokens) = await AccountHttp.SignInTenantAdmin();
        var (_, _, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example",
            adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var southAccount = await StoredAccountAsync(southTokens.AccessToken, southCustomer.PublicId);
        var adviserTokens = await TestApp.IssueAccessTokenAsync(adviser);
        var customerTokens = await TestApp.IssueAccessTokenAsync(customer);

        foreach (var token in new[] { adminTokens.AccessToken, adviserTokens.AccessToken, customerTokens.AccessToken })
        {
            (await StatusAsync(token, southAccount)).ShouldBe(HttpStatusCode.NotFound);
        }

        (await StatusAsync(adminTokens.AccessToken, Guid.NewGuid())).ShouldBe(HttpStatusCode.NotFound);
        (await StatusAsync(southTokens.AccessToken, southAccount)).ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AnAdviser_WithAnUnassignedCustomersAccount_Gets404()
    {
        var (tenant, adviser, _, adminTokens) = await AccountHttp.SignInTenantAdmin();
        var otherAdviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Blair", "blair@north.example", "Password1!", tenant.Id);
        var otherCustomer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Pat", "pat@north.example", "Password1!", tenant.Id, otherAdviser.Id);
        var unassigned = await StoredAccountAsync(adminTokens.AccessToken, otherCustomer.PublicId);
        var adviserTokens = await TestApp.IssueAccessTokenAsync(adviser);

        (await StatusAsync(adviserTokens.AccessToken, unassigned)).ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ACustomer_WithAnotherCustomersAccount_Gets404()
    {
        var (tenant, adviser, customer, adminTokens) = await AccountHttp.SignInTenantAdmin();
        var otherCustomer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Pat", "pat@north.example", "Password1!", tenant.Id, adviser.Id);
        var theirs = await StoredAccountAsync(adminTokens.AccessToken, otherCustomer.PublicId);
        var customerTokens = await TestApp.IssueAccessTokenAsync(customer);

        (await StatusAsync(customerTokens.AccessToken, theirs)).ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        var response = await PerformanceAsync(null, Guid.NewGuid());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
        (await PerformanceAsync("not-a-token", Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
