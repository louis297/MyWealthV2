using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R2, R3, R22, R23, R26, R30: the write of a due diligence record over HTTP.</summary>
[Parallelizable]
public class SaveCustomerDueDiligenceTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        (await Send(HttpMethod.Put, Path(Guid.NewGuid()), null, Body())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task SystemAdmin_AndCustomer_Return403_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await PutAsync(token, world.Customer.PublicId, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task TheFirstWrite_CreatesTheRecord_AndTheReadReturnsIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var item = await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        item.GetProperty("holderKind").GetString().ShouldBe("Individual");
        var party = item.GetProperty("parties").EnumerateArray().ShouldHaveSingleItem();
        party.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        party.GetProperty("kind").GetString().ShouldBe("Person");
        party.GetProperty("role").GetString().ShouldBe("Customer");
        var person = party.GetProperty("person");
        person.GetProperty("firstName").GetString().ShouldBe("Jordan");
        person.GetProperty("middleNames").GetString().ShouldBe("Mere");
        person.GetProperty("familyName").GetString().ShouldBe(FamilyName);
        person.GetProperty("dateOfBirth").GetString().ShouldBe(DateOfBirth);
        var address = person.GetProperty("address");
        address.GetProperty("lines").EnumerateArray().Select(line => line.GetString()).ShouldBe(
            [AddressLine, "Kelburn", "Wellington 6012"]);
        address.GetProperty("country").GetString().ShouldBe("NZ");
        address.GetProperty("countryName").GetString().ShouldBe("New Zealand");
        var relationship = item.GetProperty("relationship");
        relationship.GetProperty("purpose").GetString().ShouldBe(Purpose);
        relationship.GetProperty("sourceOfFunds").GetString().ShouldBe(SourceOfFunds);
        relationship.GetProperty("expectedDeposits").GetProperty("amount").GetDecimal().ShouldBe(60000m);
        relationship.GetProperty("expectedDeposits").GetProperty("currency").GetString().ShouldBe("NZD");
        relationship.GetProperty("expectedActivity").GetString().ShouldBe(ExpectedActivity);
        Missing(item).ShouldBeEmpty();
        item.GetProperty("updatedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        item.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
        item.GetProperty("updatedAt").GetDateTimeOffset().ShouldBeGreaterThan(before);
        RowVersionOf(item).ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task APartialWrite_ThenAFullOne_ByTheAssignedAdviser_FillTheRecordOverDays()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var partial = Body();
        PersonOf(partial)["dateOfBirth"] = null;
        PersonOf(partial)["address"] = null;
        RelationshipOf(partial)["sourceOfFunds"] = null;
        RelationshipOf(partial)["expectedDeposits"] = null;
        RelationshipOf(partial)["expectedActivity"] = null;

        await SaveAsync(token, world.Customer.PublicId, partial);
        var item = await GetAsync(token, world.Customer.PublicId);
        Missing(item).ShouldBe(["DateOfBirth", "Address"]);
        item.GetProperty("updatedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);

        await SaveAsync(token, world.Customer.PublicId);
        Missing(await GetAsync(token, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AFieldLeftOut_IsCleared()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);
        var less = Body();
        PersonOf(less).Remove("address");
        PersonOf(less).Remove("middleNames");
        RelationshipOf(less).Remove("sourceOfFunds");
        RelationshipOf(less).Remove("expectedDeposits");

        await SaveAsync(token, world.Customer.PublicId, less);

        var item = await GetAsync(token, world.Customer.PublicId);
        var person = item.GetProperty("parties")[0].GetProperty("person");
        person.GetProperty("address").ValueKind.ShouldBe(JsonValueKind.Null);
        person.GetProperty("middleNames").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("relationship").GetProperty("sourceOfFunds").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("relationship").GetProperty("expectedDeposits").ValueKind.ShouldBe(JsonValueKind.Null);
        Missing(item).ShouldBe(["Address"]);
    }

    [Test]
    public async Task ThePartyId_StaysAcrossWrites_MayBeSent_AndAnotherIdIsRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);
        var id = (await GetAsync(token, world.Customer.PublicId)).GetProperty("parties")[0].GetProperty("id").GetGuid();

        var withId = Body();
        PartyOf(withId)["id"] = id;
        await SaveAsync(token, world.Customer.PublicId, withId);
        await SaveAsync(token, world.Customer.PublicId);

        var item = await GetAsync(token, world.Customer.PublicId);
        item.GetProperty("parties")[0].GetProperty("id").GetGuid().ShouldBe(id);
        var wrong = Body(RowVersionOf(item));
        PartyOf(wrong)["id"] = Guid.NewGuid();
        var errors = await CustodialHttp.ErrorsAsync(await PutAsync(token, world.Customer.PublicId, wrong));
        errors.Keys.ShouldBe(["Parties"]);
        RowVersionOf(await GetAsync(token, world.Customer.PublicId)).ShouldBe(RowVersionOf(item));
    }

    [Test]
    public async Task APartyIdOnTheFirstWrite_IsRefused_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        PartyOf(body)["id"] = Guid.NewGuid();

        var errors = await CustodialHttp.ErrorsAsync(await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body));

        errors.Keys.ShouldBe(["Parties"]);
        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task ADisabledCustomersRecord_IsWritten()
    {
        var world = await NominatedWorld.CreateAsync();
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, disabled: true);

        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        Missing(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheNameOfTheCustomer_AndTheCustomerItem_DoNotChange()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var before = await CustomerItemAsync(token, world.Customer.PublicId);

        await SaveAsync(token, world.Customer.PublicId);

        var after = await CustomerItemAsync(token, world.Customer.PublicId);
        after.ShouldBe(before);
        after.ShouldContain($"\"name\":\"{world.Customer.Name}\"");
    }

    [Test]
    public async Task AStaleRowVersion_NullWhenARecordExists_AndAValueWhenNoneExists_Return409()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;

        var valueWhenNone = await PutAsync(token, world.Customer.PublicId, Body(StaleRowVersion));
        await ShouldBeStaleAsync(valueWhenNone);
        ShouldBeEmptyItem(await GetAsync(token, world.Customer.PublicId));

        await SaveAsync(token, world.Customer.PublicId);
        var stored = RowVersionOf(await GetAsync(token, world.Customer.PublicId));
        var stale = await PutAsync(token, world.Customer.PublicId, Body(StaleRowVersion));
        var nullWhenSome = await PutAsync(token, world.Customer.PublicId, Body());

        await ShouldBeStaleAsync(stale);
        await ShouldBeStaleAsync(nullWhenSome);
        RowVersionOf(await GetAsync(token, world.Customer.PublicId)).ShouldBe(stored);
    }

    [Test]
    public async Task EveryWrite_ChangesTheRowVersion_AndTheOldOneIsThenStale()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);
        var first = RowVersionOf(await GetAsync(token, world.Customer.PublicId));
        var onlyTheRelationship = Body(first);
        RelationshipOf(onlyTheRelationship)["purpose"] = "Another purpose.";

        (await PutAsync(token, world.Customer.PublicId, onlyTheRelationship)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        RowVersionOf(await GetAsync(token, world.Customer.PublicId)).ShouldNotBe(first);
        await ShouldBeStaleAsync(await PutAsync(token, world.Customer.PublicId, Body(first)));
    }

    [Test]
    public async Task OneRefusalPerField_Returns400_AtItsField_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var cases = new (string Field, Action<Dictionary<string, object?>> Change)[]
        {
            ("HolderKind", body => body["holderKind"] = "Partnership"),
            ("Parties", body => ((List<object?>)body["parties"]!).Add(PartyOf(Body()))),
            ("FirstName", body => PersonOf(body)["firstName"] = new string('f', 101)),
            ("MiddleNames", body => PersonOf(body)["firstName"] = null),
            ("FamilyName", body => PersonOf(body)["familyName"] = new string('f', 101)),
            ("DateOfBirth", body => PersonOf(body)["dateOfBirth"] = "1984-02-30"),
            ("Lines", body => AddressOf(body)["lines"] = new List<object?> { "1", "2", "3", "4", "5" }),
            ("Country", body => AddressOf(body)["country"] = "XX"),
            ("Purpose", body => RelationshipOf(body)["purpose"] = new string('p', 1001)),
            ("SourceOfFunds", body => RelationshipOf(body)["sourceOfFunds"] = new string('p', 1001)),
            ("ExpectedActivity", body => RelationshipOf(body)["expectedActivity"] = new string('p', 1001)),
            ("Amount", body => DepositsOf(body)["amount"] = 60000.12345m),
            ("Currency", body => DepositsOf(body)["currency"] = "XYZ"),
            ("RowVersion", body => body.Remove("rowVersion"))
        };

        foreach (var (field, change) in cases)
        {
            var body = Body();
            change(body);

            var errors = await CustodialHttp.ErrorsAsync(await PutAsync(token, world.Customer.PublicId, body));

            string.Join(",", errors.Keys).ShouldBe(field);
        }

        ShouldBeEmptyItem(await GetAsync(token, world.Customer.PublicId));
    }

    [TestCase("tenantId")]
    [TestCase("customerId")]
    [TestCase("kind")]
    [TestCase("missing")]
    [TestCase("updatedBy")]
    public async Task ABodyWithAFieldTheRuleDoesNotName_Returns400_AndStoresNothing(string field)
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        body[field] = field == "missing" ? new List<object?>() : Guid.NewGuid();

        var response = await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task AKindOnTheParty_OrAnUnknownFieldOfThePerson_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var withKind = Body();
        PartyOf(withKind)["kind"] = "Person";
        var withOccupation = Body();
        PersonOf(withOccupation)["occupation"] = "Teacher";

        foreach (var body in new[] { withKind, withOccupation })
        {
            (await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body)).StatusCode
                .ShouldBe(HttpStatusCode.BadRequest);
        }

        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AnIdThatIsNotACustomer_AndAnUnknownId_Return404_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();

        foreach (var id in new[] { world.OtherCustomer.PublicId, world.Adviser.PublicId, Guid.NewGuid() })
        {
            (await PutAsync(world.AdviserToken.AccessToken, id, Body())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        ShouldBeEmptyItem(await GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId));
    }

    [Test]
    public async Task TwoTenants_AWriteToTheOtherTenantsCustomer_Returns404_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        (await PutAsync(world.TenantAdmin.AccessToken, south.Customer.PublicId, Body())).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);

        ShouldBeEmptyItem(await GetAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId));
    }

    [Test]
    public async Task ACurrencyThatIsNotEnabled_Returns400_AtCurrency()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        DepositsOf(body)["currency"] = "XYZ";

        var errors = await CustodialHttp.ErrorsAsync(await PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body));

        errors["Currency"].ShouldBe(["Currency must be an enabled currency of the catalog."]);
    }

    private static async Task ShouldBeStaleAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync());
        (await ProblemResponse.ReadAsync(response)).Code.ShouldBe("stale_row_version");
    }

    /// <summary>The Customer item without <c>dueDiligence</c>, the state of the record that a write changes
    /// (due-diligence-decision R42).</summary>
    private static async Task<string> CustomerItemAsync(string token, Guid customerId)
    {
        var response = await Send(HttpMethod.Get, $"/users/customers/{customerId}", token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        var item = System.Text.Json.Nodes.JsonNode.Parse(content)!.AsObject();
        item.Remove("dueDiligence");
        return item.ToJsonString();
    }
}
