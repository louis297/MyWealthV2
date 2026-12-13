using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FunctionalTests.Users.Customers;

/// <summary>Due-diligence-decision R1, R3, R30 to R32, R38, R42: the restriction of a Customer, set and lifted by a
/// TenantAdmin, its reasons read with <c>customers.restrict</c> only, and the mark on the Customer item and list.</summary>
[Parallelizable]
public class CustomerRestrictionTests : TestBase
{
    private const string Reason = "The firm is looking at the source of a large deposit.";

    private static string Path(Guid customerId) => $"/users/customers/{customerId}/restrictions";

    private static string LiftPath(Guid customerId, Guid id) => $"{Path(customerId)}/{id}/lift";

    private static Task<HttpResponseMessage> SetAsync(string token, Guid customerId, string? reason = Reason) =>
        CustomerHttp.Send(HttpMethod.Post, Path(customerId), token, new Dictionary<string, object?> { ["reason"] = reason });

    private static Task<HttpResponseMessage> LiftAsync(string token, Guid customerId, Guid id, string? note = "Source confirmed.") =>
        CustomerHttp.Send(HttpMethod.Post, LiftPath(customerId, id), token, new Dictionary<string, object?> { ["note"] = note });

    private static async Task<Guid> RestrictAsync(string token, Guid customerId) =>
        await EvidenceHttp.CreatedIdAsync(await SetAsync(token, customerId));

    private static async Task<JsonElement[]> ListAsync(string token, Guid customerId) =>
        (await EvidenceHttp.ReadAsync(await CustomerHttp.Send(HttpMethod.Get, Path(customerId), token)))
        .GetProperty("items").EnumerateArray().ToArray();

    private static async Task<JsonElement> ItemAsync(string token, Guid customerId) =>
        await EvidenceHttp.ReadAsync(await CustomerHttp.Send(HttpMethod.Get, $"/users/customers/{customerId}", token));

    private static async Task<string[]> NamesAsync(string token, string query) =>
        (await EvidenceHttp.ReadAsync(await CustomerHttp.Send(HttpMethod.Get, $"/users/customers?{query}", token)))
        .GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray();

    [Test]
    public async Task ATenantAdmin_Restricts_WithAReasonTrimmed_AndTheCustomerReadsAsRestricted()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;

        var response = await SetAsync(admin, world.Customer.PublicId, $"  {Reason} ");

        var id = await EvidenceHttp.CreatedIdAsync(response);
        var restriction = (await ListAsync(admin, world.Customer.PublicId)).ShouldHaveSingleItem();
        restriction.GetProperty("id").GetGuid().ShouldBe(id);
        restriction.GetProperty("reason").GetString().ShouldBe(Reason);
        restriction.GetProperty("setBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        restriction.GetProperty("setAt").GetString()!.ShouldEndWith("Z");
        restriction.GetProperty("lifted").ValueKind.ShouldBe(JsonValueKind.Null);
        (await ItemAsync(admin, world.Customer.PublicId)).GetProperty("restricted").GetBoolean().ShouldBeTrue();
        (await ItemAsync(admin, world.OtherCustomer.PublicId)).GetProperty("restricted").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ASecondRestrictionInForce_IsRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        await RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await DecisionHttp.ErrorsAtAsync(await SetAsync(world.SecondTenantAdmin.AccessToken, world.Customer.PublicId), "Customer"))
            .ShouldBe([CustomerRestriction.AlreadyRestrictedMessage]);
    }

    [Test]
    public async Task ALift_KeepsWhoWhenAndTheNote_AndASecondLiftIsRefused_AndANewRestrictionIsNewestFirst()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var first = await RestrictAsync(admin, world.Customer.PublicId);

        (await LiftAsync(admin, world.Customer.PublicId, first, " Source confirmed. ")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var lifted = (await ListAsync(admin, world.Customer.PublicId)).ShouldHaveSingleItem().GetProperty("lifted");
        lifted.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        lifted.GetProperty("note").GetString().ShouldBe("Source confirmed.");
        lifted.GetProperty("at").GetString()!.ShouldEndWith("Z");
        (await ItemAsync(admin, world.Customer.PublicId)).GetProperty("restricted").GetBoolean().ShouldBeFalse();
        (await DecisionHttp.ErrorsAtAsync(await LiftAsync(admin, world.Customer.PublicId, first), "Restriction"))
            .ShouldBe([CustomerRestriction.LiftedMessage]);

        var second = await RestrictAsync(admin, world.Customer.PublicId);
        (await ListAsync(admin, world.Customer.PublicId)).Select(row => row.GetProperty("id").GetGuid()).ShouldBe([second, first]);
    }

    [TestCase(null)]
    [TestCase("  ")]
    public async Task ARestrictionWithoutAReason_IsRefusedAtReason(string? reason)
    {
        var world = await NominatedWorld.CreateAsync();

        (await DecisionHttp.ErrorsAtAsync(await SetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, reason), "Reason"))
            .ShouldBe([CustomerRestriction.ReasonMessage]);
    }

    [Test]
    public async Task AReasonOf1001_AndALiftWithoutANote_AreRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await DecisionHttp.ErrorsAtAsync(await SetAsync(admin, world.Customer.PublicId, new string('r', 1001)), "Reason"))
            .ShouldNotBeEmpty();
        var id = await RestrictAsync(admin, world.Customer.PublicId);
        (await DecisionHttp.ErrorsAtAsync(await LiftAsync(admin, world.Customer.PublicId, id, null), "Note"))
            .ShouldBe([CustomerRestriction.NoteMessage]);
    }

    [Test]
    public async Task ADisabledCustomer_IsRestricted_AsAnActiveOne()
    {
        var world = await NominatedWorld.CreateAsync();
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, disabled: true);

        await RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
    }

    [Test]
    public async Task AnAdviser_Gets403OnTheThreeRoutes_AndReadsTheMarkWithoutTheReason()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var adviser = world.AdviserToken.AccessToken;

        (await SetAsync(adviser, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await LiftAsync(adviser, world.Customer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CustomerHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), adviser)).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);

        var item = await ItemAsync(adviser, world.Customer.PublicId);
        item.GetProperty("restricted").GetBoolean().ShouldBeTrue();
        item.GetRawText().ShouldNotContain(Reason);
    }

    [Test]
    public async Task ACustomer_AndASystemAdmin_Get403_AndNoBearerIs401()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.CustomerToken.AccessToken, system.AccessToken })
        {
            (await SetAsync(token, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await LiftAsync(token, world.Customer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await CustomerHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), token)).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden);
        }

        (await CustomerHttp.Send(HttpMethod.Post, Path(world.Customer.PublicId), null, new { reason = Reason })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AnotherTenant_ARestrictionOfAnotherCustomer_AndAnUnknownId_Are404_AndNothingChanges()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = await RestrictAsync(admin, world.Customer.PublicId);
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var other = south.TenantAdmin.AccessToken;

        (await SetAsync(other, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LiftAsync(other, world.Customer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CustomerHttp.Send(HttpMethod.Get, Path(world.Customer.PublicId), other)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LiftAsync(admin, world.OtherCustomer.PublicId, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LiftAsync(admin, world.Customer.PublicId, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await SetAsync(admin, world.Adviser.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await ListAsync(admin, world.Customer.PublicId)).ShouldHaveSingleItem().GetProperty("lifted").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheListFilter_Restricted_AloneAndWithSearch_InTheCallersScope()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        await RestrictAsync(admin, world.Customer.PublicId);
        await RestrictAsync(admin, world.OtherCustomer.PublicId);

        (await NamesAsync(admin, "restricted=true")).ShouldBe([world.Customer.Name, "Olga Other"]);
        (await NamesAsync(admin, "restricted=true&search=Olga")).ShouldBe(["Olga Other"]);
        (await NamesAsync(admin, "restricted=false")).ShouldBeEmpty();
        (await NamesAsync(world.AdviserToken.AccessToken, "restricted=true")).ShouldBe([world.Customer.Name]);
        (await NamesAsync(admin, "restricted=true&dueDiligenceStatus=None")).ShouldBe([world.Customer.Name, "Olga Other"]);
    }

    [TestCase("yes")]
    [TestCase("1")]
    public async Task ARestrictedFilterThatIsNotTrueOrFalse_IsRefused(string value)
    {
        var world = await NominatedWorld.CreateAsync();

        (await DecisionHttp.ErrorsAtAsync(
                await CustomerHttp.Send(HttpMethod.Get, $"/users/customers?restricted={value}", world.TenantAdmin.AccessToken),
                "Restricted"))
            .ShouldNotBeEmpty();
    }
}
