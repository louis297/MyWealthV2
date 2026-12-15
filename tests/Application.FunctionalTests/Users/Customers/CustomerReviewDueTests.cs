using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.Users.Customers;

/// <summary>Due-diligence-review R40: <c>reviewDue</c> on the Customer item and list, and the filter by it.</summary>
[Parallelizable]
public class CustomerReviewDueTests : TestBase
{
    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await CustomerHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<string[]> NamesAsync(string accessToken, string query) =>
        (await GetAsync(accessToken, $"/users/customers?{query}")).GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()!)
            .ToArray();

    /// <summary>Ned approved and due, Pia (Ann's) approved and not due, Olga (Bob's) with no record.</summary>
    private static async Task<(NominatedWorld World, User Pia)> WorldAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        var pia = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Pia Prepared", "pia@north-advisory.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await DueDiligenceFixture.ApproveAsync(pia.PublicId);
        await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        return (world, pia);
    }

    [Test]
    public async Task TheItemAndTheList_CarryReviewDue_AndACustomerWithNoRecordIsNotDue()
    {
        var (world, pia) = await WorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await GetAsync(admin, $"/users/customers/{world.Customer.PublicId}")).GetProperty("dueDiligence")
            .GetProperty("reviewDue").GetBoolean().ShouldBeTrue();
        (await GetAsync(admin, $"/users/customers/{pia.PublicId}")).GetProperty("dueDiligence")
            .GetProperty("reviewDue").GetBoolean().ShouldBeFalse();
        (await GetAsync(admin, $"/users/customers/{world.OtherCustomer.PublicId}")).GetProperty("dueDiligence")
            .GetProperty("reviewDue").GetBoolean().ShouldBeFalse();
        var listed = (await GetAsync(admin, "/users/customers")).GetProperty("items").EnumerateArray()
            .ToDictionary(item => item.GetProperty("name").GetString()!, item => item.GetProperty("dueDiligence").GetProperty("reviewDue").GetBoolean());
        listed[world.Customer.Name].ShouldBeTrue();
        listed["Pia Prepared"].ShouldBeFalse();
        listed["Olga Other"].ShouldBeFalse();
    }

    [Test]
    public async Task TheFilter_AloneAndWithSearchAndStatus_InsideTheCallersScope()
    {
        var (world, _) = await WorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await NamesAsync(admin, "reviewDue=true")).ShouldBe([world.Customer.Name]);
        (await NamesAsync(admin, "reviewDue=false")).ShouldBe(["Olga Other", "Pia Prepared"]);
        (await NamesAsync(admin, "reviewDue=false&search=Pia")).ShouldBe(["Pia Prepared"]);
        (await NamesAsync(admin, "reviewDue=false&dueDiligenceStatus=Approved")).ShouldBe(["Pia Prepared"]);
        (await NamesAsync(admin, "reviewDue=true&dueDiligenceStatus=None")).ShouldBeEmpty();
        (await NamesAsync(world.AdviserToken.AccessToken, "reviewDue=false")).ShouldBe(["Pia Prepared"]);
    }

    [Test]
    public async Task AClosedReason_LeavesTheCustomerNotDue()
    {
        var (world, _) = await WorldAsync();
        var reason = (await ReviewHttp.StoredAsync(world.Customer.PublicId)).Single().PublicId;
        await ReviewDb.CloseAsync(reason);

        (await NamesAsync(world.TenantAdmin.AccessToken, "reviewDue=true")).ShouldBeEmpty();
    }

    [TestCase("yes")]
    [TestCase("True")]
    [TestCase("1")]
    public async Task AWrongValue_IsRefusedAtReviewDue(string value)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await CustomerHttp.Send(HttpMethod.Get, $"/users/customers?reviewDue={value}", world.TenantAdmin.AccessToken);

        (await DecisionHttp.ErrorsAtAsync(response, "ReviewDue")).ShouldBe(["ReviewDue must be true or false."]);
    }
}
