using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary>Funds-under-management-report R1, R3, R19: who reads the movement, of which accounts, for which period, and
/// that one firm's movement holds nothing of another's.</summary>
[Parallelizable]
public class FundsUnderManagementMovementAccessTests : TestBase
{
    private static readonly DateOnly Mar2 = new(2026, 3, 2);
    private static readonly DateOnly Mar3 = new(2026, 3, 3);
    private static readonly string Range = FundsHttp.Range(Mar2, Mar3);

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await MovementHttp.Send(null, Range);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task EachPeriodThatCannotBeRead_Is400AtItsField()
    {
        var (_, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var lastFinal = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);
        async Task<Dictionary<string, string[]>> ErrorsAsync(string query) => await CustodialHttp.ErrorsAsync(await MovementHttp.Send(token, query));

        (await ErrorsAsync("?to=2026-03-03")).ShouldBeError("From", "From is required.");
        (await ErrorsAsync("?from=2026-03-02")).ShouldBeError("To", "To is required.");
        (await ErrorsAsync("?from=2 March&to=2026-03-03")).ShouldBeError("From", "From must be a date as yyyy-MM-dd.");
        (await ErrorsAsync("?from=2026-03-02&to=3 March")).ShouldBeError("To", "To must be a date as yyyy-MM-dd.");
        (await ErrorsAsync(FundsHttp.Range(Mar2, lastFinal.AddDays(1)))).ShouldBeError(
            "To", "The movement of funds under management can be read only up to the day before yesterday.");
        (await ErrorsAsync(FundsHttp.Range(Mar3, Mar2))).ShouldBeError("From", "From must not be after To.");
        (await ErrorsAsync(FundsHttp.Range(new DateOnly(2025, 3, 1), new DateOnly(2026, 3, 2)))).ShouldBeError(
            "From", "A period covers at most 366 days.");

        var year = await MovementHttp.GetAsync(token, new DateOnly(2025, 3, 2), new DateOnly(2026, 3, 2));
        year.GetProperty("dayCount").GetInt32().ShouldBe(366);
        (await MovementHttp.GetAsync(token, lastFinal, lastFinal)).GetProperty("dayCount").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task ASystemAdmin_MustNameTheTenant_AndAnUnknownOneIs404_AndEveryOtherRoleNamingOneIs400()
    {
        var (tenant, adviser, customer, adminTokens) = await AccountHttp.SignInTenantAdmin();
        var admin = await AccountHttp.SignInSystemAdmin();

        (await CustodialHttp.ErrorsAsync(await MovementHttp.Send(admin.AccessToken, Range))).Keys.ShouldBe(["TenantId"]);
        (await MovementHttp.Send(admin.AccessToken, $"{Range}&tenantId={Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var item = await MovementHttp.GetAsync(admin.AccessToken, $"{Range}&tenantId={tenant.PublicId}");
        item.GetProperty("reportingCurrency").GetString().ShouldBe("NZD");

        var tokens = new[]
        {
            adminTokens.AccessToken,
            (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken
        };
        foreach (var token in tokens)
        {
            (await CustodialHttp.ErrorsAsync(await MovementHttp.Send(token, $"{Range}&tenantId={tenant.PublicId}"))).Keys.ShouldBe(["TenantId"]);
        }
    }

    [Test]
    public async Task ATenantAdminReadsTheFirmByAdviser_AnAdviserTheirOwnCustomers_AndACustomerTheirOwnAccounts()
    {
        var (tenant, adviser, customer, adminTokens) = await AccountHttp.SignInTenantAdmin();
        var otherAdviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Blair", "blair@north.example", "Password1!", tenant.Id);
        var otherCustomer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Pat", "pat@north.example", "Password1!", tenant.Id, otherAdviser.Id);
        await StoredAccountAsync(tenant.Id, adminTokens.AccessToken, customer.PublicId, 7.00m);
        await StoredAccountAsync(tenant.Id, adminTokens.AccessToken, otherCustomer.PublicId, 9.00m);
        var admin = await AccountHttp.SignInSystemAdmin();

        var firm = await MovementHttp.GetAsync(adminTokens.AccessToken, Range);
        Shape(firm).ShouldBe((2, 2, 16.00m));
        firm.GetProperty("byAdviser").EnumerateArray().Select(entry => entry.GetProperty("adviserId").GetGuid())
            .ShouldBe([adviser.PublicId, otherAdviser.PublicId]);
        firm.GetProperty("largestFlows").GetProperty("in").GetArrayLength().ShouldBe(2);
        Shape(await MovementHttp.GetAsync(admin.AccessToken, $"{Range}&tenantId={tenant.PublicId}")).ShouldBe((2, 2, 16.00m));

        var mine = await MovementHttp.GetAsync((await TestApp.IssueAccessTokenAsync(adviser)).AccessToken, Range);
        Shape(mine).ShouldBe((1, 0, 7.00m));
        var own = await MovementHttp.GetAsync((await TestApp.IssueAccessTokenAsync(otherCustomer)).AccessToken, Range);
        Shape(own).ShouldBe((1, 0, 9.00m));
        own.GetProperty("largestFlows").GetProperty("in").EnumerateArray().Single().GetProperty("customerId").GetGuid()
            .ShouldBe(otherCustomer.PublicId);
    }

    [Test]
    public async Task OneFirmsMovement_HoldsNothingOfAnotherFirm()
    {
        var (north, northAdviser, northCustomer, northTokens) = await AccountHttp.SignInTenantAdmin();
        var (south, southAdviser, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example",
            adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var northAccount = await StoredAccountAsync(north.Id, northTokens.AccessToken, northCustomer.PublicId, 7.00m);
        var southAccount = await StoredAccountAsync(south.Id, southTokens.AccessToken, southCustomer.PublicId, 9.00m);

        var item = await MovementHttp.GetAsync(northTokens.AccessToken, Range);

        Shape(item).ShouldBe((1, 1, 7.00m));
        var text = item.GetRawText();
        text.ShouldContain(northAccount.ToString());
        text.ShouldContain(northAdviser.PublicId.ToString());
        foreach (var id in new[] { southAccount, southCustomer.PublicId, southAdviser.PublicId })
        {
            text.ShouldNotContain(id.ToString());
        }

        (await CustodialHttp.ErrorsAsync(await MovementHttp.Send(northTokens.AccessToken, $"{Range}&tenantId={south.PublicId}")))
            .Keys.ShouldBe(["TenantId"]);
    }

    /// <summary>The accounts at the end, the entries per Adviser and what was paid in.</summary>
    private static (int Accounts, int Advisers, decimal? MoneyIn) Shape(JsonElement item) =>
        (item.GetProperty("end").GetProperty("accounts").GetInt32(),
            item.GetProperty("byAdviser").GetArrayLength(),
            MovementHttp.Amount(item.GetProperty("amounts"), "moneyIn"));

    /// <summary>An account with <paramref name="amount"/> NZD paid in on Monday 2 March 2026, made Custodial and stored
    /// through Tuesday 3 March.</summary>
    private static async Task<Guid> StoredAccountAsync(int tenantId, string accessToken, Guid customerId, decimal amount)
    {
        var accountId = await AccountHttp.OpenAccountAsync(accessToken, customerId, "Managed", "Brokerage", "NZD");
        await PostAsync(accessToken, Cash(accountId, "TransferIn", amount, "2026-03-02T09:00:00Z"));
        await ValuationRunDb.MakeCustodialAsync(accountId, new DateTimeOffset(2026, 3, 2, 0, 0, 0, TimeSpan.Zero));
        await ValuationRunDb.RunAsync(tenantId, Mar3);
        return accountId;
    }
}
