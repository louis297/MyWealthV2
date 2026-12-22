using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.FactFinds.FactFindHttp;

namespace MyWealthV2.Application.FunctionalTests.FactFinds;

/// <summary>Fact-finds R27: the Customer reads their own fact find in full, without who wrote it and the row version.</summary>
[Parallelizable]
public class GetMyFactFindTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        (await Send(HttpMethod.Get, MePath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ACustomerWithNoFactFind_ReadsTheEmptyForm_WithoutTheStaffFields()
    {
        var world = await NominatedWorld.CreateAsync();

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        ShouldHoldNothing(mine);
        ShouldHaveNoStaffFields(mine);
    }

    [Test]
    public async Task ACustomer_ReadsTheirOwnFactFind_AsTheStaffRead()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = FullBody();
        body.Remove("needs");
        var staff = await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body);

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        foreach (var field in new[] { "version", "situation", "needs", "experience", "goals", "missing", "totals", "updatedAt", "kept", "versions" })
        {
            mine.GetProperty(field).GetRawText().ShouldBe(staff.GetProperty(field).GetRawText(), field);
        }

        Missing(mine).ShouldBe(["Needs"]);
        GoalsOf(mine).Length.ShouldBe(2);
        ShouldHaveNoStaffFields(mine);
        mine.GetRawText().ShouldNotContain(world.Adviser.Name);
    }

    [Test]
    public async Task AnotherCustomer_ReadsTheirOwnOnly()
    {
        var world = await NominatedWorld.CreateAsync();
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, FullBody());

        ShouldHoldNothing(await GetMineAsync(world.OtherCustomerToken.AccessToken));
        (await Send(HttpMethod.Get, Path(world.Customer.PublicId), world.OtherCustomerToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ACallerWhoIsNotACustomer_Gets404()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer, system.AccessToken })
        {
            var response = await Send(HttpMethod.Get, MePath, token);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await response.Content.ReadAsStringAsync()).ShouldContain("Fact find");
        }
    }

    private static void ShouldHaveNoStaffFields(JsonElement mine)
    {
        mine.TryGetProperty("updatedBy", out _).ShouldBeFalse();
        mine.TryGetProperty("rowVersion", out _).ShouldBeFalse();
    }
}
