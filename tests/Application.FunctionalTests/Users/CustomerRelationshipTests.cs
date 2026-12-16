using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Users.Customers;

namespace MyWealthV2.Application.FunctionalTests.Users;

/// <summary>Due-diligence-file-and-register R9, R10: <c>relationship</c> on the Customer item and on every item of the
/// list, for every caller who reads the Customer, with no note.</summary>
[Parallelizable]
public class CustomerRelationshipTests : TestBase
{
    private static readonly DateOnly EndedOn = RelationshipHttp.Today;

    private static async Task<JsonElement> ItemAsync(string token, Guid customerId) =>
        await EvidenceHttp.ReadAsync(await CustomerHttp.Send(HttpMethod.Get, $"/users/customers/{customerId}", token));

    private static async Task<JsonElement> ListItemAsync(string token, Guid customerId) =>
        (await EvidenceHttp.ReadAsync(await CustomerHttp.Send(HttpMethod.Get, "/users/customers?pageSize=100", token)))
        .GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == customerId);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd");

    /// <summary><c>relationship</c> of an item, which must be an object.</summary>
    private static JsonElement Relationship(JsonElement item)
    {
        var relationship = item.GetProperty("relationship");
        relationship.ValueKind.ShouldBe(JsonValueKind.Object, item.GetRawText());
        return relationship;
    }

    [Test]
    public async Task ACustomerWithoutAnEnd_HasNoRelationship_OnTheItemAndOnTheList()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await ItemAsync(admin, world.Customer.PublicId)).GetProperty("relationship").ValueKind.ShouldBe(JsonValueKind.Null);
        (await ListItemAsync(admin, world.Customer.PublicId)).GetProperty("relationship").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ACustomerWithAnEndInForce_HasTheDayAndTheKeepUntilDay_OnTheItemAndOnTheList_AndNoNote()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        await RelationshipFixture.EndAsync(admin, world.Customer.PublicId, EndedOn);

        foreach (var item in new[] { await ItemAsync(admin, world.Customer.PublicId), await ListItemAsync(admin, world.Customer.PublicId) })
        {
            var relationship = Relationship(item);
            relationship.GetProperty("endedOn").GetString().ShouldBe(Day(EndedOn));
            relationship.GetProperty("keepUntil").GetString().ShouldBe(Day(EndedOn.AddYears(5)));
            item.GetRawText().ShouldNotContain(RelationshipHttp.Note);
        }

        (await ListItemAsync(admin, world.OtherCustomer.PublicId)).GetProperty("relationship").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AWithdrawnEnd_CountsForNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = await RelationshipFixture.EndAsync(admin, world.Customer.PublicId, EndedOn);

        (await RelationshipHttp.WithdrawAsync(admin, world.Customer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ItemAsync(admin, world.Customer.PublicId)).GetProperty("relationship").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheKeepUntilDay_FollowsAChangeOfRetentionYears()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        await RelationshipFixture.EndAsync(admin, world.Customer.PublicId, EndedOn);
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var tenant = await EvidenceHttp.ReadAsync(await TenantHttp.Send(HttpMethod.Get, $"/tenants/{world.Tenant.PublicId}", system));

        var update = await TenantHttp.Send(HttpMethod.Put, $"/tenants/{world.Tenant.PublicId}", system, new
        {
            name = world.Tenant.Name,
            recordKeeping = new { retentionYears = 7, reviewOverdueDays = 30 },
            rowVersion = tenant.GetProperty("rowVersion").GetString()
        });

        update.StatusCode.ShouldBe(HttpStatusCode.NoContent, await update.Content.ReadAsStringAsync());
        Relationship(await ItemAsync(admin, world.Customer.PublicId)).GetProperty("keepUntil").GetString()
            .ShouldBe(Day(EndedOn.AddYears(7)));
    }

    [Test]
    public async Task AnAdviser_ReadsTheRelationshipOfTheirOwnCustomer_OnTheItemAndOnTheList()
    {
        var world = await NominatedWorld.CreateAsync();
        await RelationshipFixture.EndAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, EndedOn);
        var adviser = world.AdviserToken.AccessToken;

        Relationship(await ItemAsync(adviser, world.Customer.PublicId)).GetProperty("endedOn").GetString()
            .ShouldBe(Day(EndedOn));
        Relationship(await ListItemAsync(adviser, world.Customer.PublicId)).GetProperty("keepUntil").GetString()
            .ShouldBe(Day(EndedOn.AddYears(5)));
    }
}
