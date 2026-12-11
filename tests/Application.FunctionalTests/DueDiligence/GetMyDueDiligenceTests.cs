using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R24: the Customer reads their own particulars and what is missing.</summary>
[Parallelizable]
public class GetMyDueDiligenceTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        (await Send(HttpMethod.Get, MePath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ACustomerWithNoRecord_ReadsTheEmptyForm_WithoutTheStaffFields()
    {
        var world = await NominatedWorld.CreateAsync();

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        mine.GetProperty("holderKind").ValueKind.ShouldBe(JsonValueKind.Null);
        mine.GetProperty("parties").GetArrayLength().ShouldBe(0);
        Missing(mine).ShouldBe(AllMissing);
        mine.GetProperty("updatedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        ShouldHaveNoStaffFields(mine);
    }

    [Test]
    public async Task ACustomer_ReadsTheirOwnParticulars_AndWhatIsMissing_AndNothingTheFirmWroteAboutThem()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        PersonOf(body)["address"] = null;
        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body);
        var staff = await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var mine = await GetMineAsync(world.CustomerToken.AccessToken);

        mine.GetProperty("holderKind").GetString().ShouldBe("Individual");
        var party = mine.GetProperty("parties").EnumerateArray().ShouldHaveSingleItem();
        party.TryGetProperty("id", out _).ShouldBeFalse();
        party.GetProperty("kind").GetString().ShouldBe("Person");
        party.GetProperty("role").GetString().ShouldBe("Customer");
        var person = party.GetProperty("person");
        person.GetProperty("firstName").GetString().ShouldBe("Jordan");
        person.GetProperty("middleNames").GetString().ShouldBe("Mere");
        person.GetProperty("familyName").GetString().ShouldBe(FamilyName);
        person.GetProperty("dateOfBirth").GetString().ShouldBe(DateOfBirth);
        person.GetProperty("address").ValueKind.ShouldBe(JsonValueKind.Null);
        Missing(mine).ShouldBe(["Address"]);
        mine.GetProperty("updatedAt").GetDateTimeOffset().ShouldBe(staff.GetProperty("updatedAt").GetDateTimeOffset());
        ShouldHaveNoStaffFields(mine);
        var text = mine.GetRawText();
        foreach (var value in new[] { Purpose, SourceOfFunds, ExpectedActivity, "60000", "Ann" })
        {
            text.ShouldNotContain(value);
        }
    }

    [Test]
    public async Task TheAddress_CarriesTheCountryName()
    {
        var world = await NominatedWorld.CreateAsync();
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var address = (await GetMineAsync(world.CustomerToken.AccessToken))
            .GetProperty("parties")[0].GetProperty("person").GetProperty("address");

        address.GetProperty("lines")[0].GetString().ShouldBe(AddressLine);
        address.GetProperty("country").GetString().ShouldBe("NZ");
        address.GetProperty("countryName").GetString().ShouldBe("New Zealand");
    }

    [Test]
    public async Task ATenantAdmin_AnAdviser_AndASystemAdmin_Get404()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, system.AccessToken })
        {
            (await Send(HttpMethod.Get, MePath, token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task ACustomer_CannotReachAnotherCustomersRecord_ByAnyRoute()
    {
        var world = await NominatedWorld.CreateAsync();
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var other = world.OtherCustomerToken.AccessToken;

        var mine = await GetMineAsync(other);

        mine.GetProperty("parties").GetArrayLength().ShouldBe(0);
        Missing(mine).ShouldBe(AllMissing);
        (await Send(HttpMethod.Get, Path(world.Customer.PublicId), other)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PutAsync(other, world.Customer.PublicId, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static void ShouldHaveNoStaffFields(JsonElement mine)
    {
        foreach (var field in new[] { "relationship", "updatedBy", "rowVersion" })
        {
            mine.TryGetProperty(field, out _).ShouldBeFalse(field);
        }
    }
}
