using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.Users.Customers;

/// <summary>Due-diligence-decision R42: the state of a Customer's due diligence record on the Customer item and list,
/// and the filter by it.</summary>
[Parallelizable]
public class CustomerDueDiligenceStateTests : TestBase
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

    /// <summary>Ned approved, Olga (Bob's) with no record, and Pia (Ann's) in preparation.</summary>
    private static async Task<(NominatedWorld World, User Pia)> WorldAsync()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var pia = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Pia Prepared", "pia@north-advisory.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        await DueDiligenceHttp.SaveAsync(world.AdviserToken.AccessToken, pia.PublicId);
        return (world, pia);
    }

    [Test]
    public async Task TheItem_CarriesTheStateOfTheRecord_AndNoRatingOrPerson()
    {
        var (world, pia) = await WorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        var none = (await GetAsync(admin, $"/users/customers/{world.OtherCustomer.PublicId}")).GetProperty("dueDiligence");
        none.GetProperty("status").GetString().ShouldBe("None");
        none.GetProperty("change").ValueKind.ShouldBe(JsonValueKind.Null);
        none.GetProperty("since").ValueKind.ShouldBe(JsonValueKind.Null);
        (await GetAsync(admin, $"/users/customers/{pia.PublicId}")).GetProperty("dueDiligence").GetProperty("status")
            .GetString().ShouldBe("InPreparation");

        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var item = await GetAsync(admin, $"/users/customers/{world.Customer.PublicId}");
        var state = item.GetProperty("dueDiligence");
        state.GetProperty("status").GetString().ShouldBe("Approved");
        state.GetProperty("change").GetString().ShouldBe("Submitted");
        state.GetProperty("since").GetString()!.ShouldEndWith("Z");
        foreach (var field in new[] { "riskRating", "level", "submittedBy", "decision" })
        {
            state.TryGetProperty(field, out _).ShouldBeFalse(field);
        }

        var listed = (await GetAsync(admin, "/users/customers?search=Ned")).GetProperty("items")[0].GetProperty("dueDiligence");
        listed.GetProperty("change").GetString().ShouldBe("Submitted");
    }

    [Test]
    public async Task TheFilter_TakesOneOrMoreStatuses_AndCombinesWithSearch()
    {
        var (world, _) = await WorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await NamesAsync(admin, "dueDiligenceStatus=None")).ShouldBe(["Olga Other"]);
        (await NamesAsync(admin, "dueDiligenceStatus=Approved")).ShouldBe([world.Customer.Name]);
        (await NamesAsync(admin, "dueDiligenceStatus=None,InPreparation")).ShouldBe(["Olga Other", "Pia Prepared"]);
        (await NamesAsync(admin, "dueDiligenceStatus=Submitted,Declined")).ShouldBeEmpty();
        (await NamesAsync(admin, "dueDiligenceStatus=None,InPreparation&search=Pia")).ShouldBe(["Pia Prepared"]);
    }

    [Test]
    public async Task AnAdvisersList_HoldsOnlyTheirCustomers()
    {
        var (world, _) = await WorldAsync();

        (await NamesAsync(world.AdviserToken.AccessToken, "dueDiligenceStatus=None")).ShouldBeEmpty();
        (await NamesAsync(world.AdviserToken.AccessToken, "dueDiligenceStatus=None,InPreparation,Approved"))
            .ShouldBe([world.Customer.Name, "Pia Prepared"]);
    }

    [TestCase("Unknown")]
    [TestCase("Approved,approved2")]
    [TestCase("Discarded")]
    public async Task AnUnknownStatus_IsRefusedAtDueDiligenceStatus(string value)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await CustomerHttp.Send(
            HttpMethod.Get, $"/users/customers?dueDiligenceStatus={value}", world.TenantAdmin.AccessToken);

        (await DecisionHttp.ErrorsAtAsync(response, "DueDiligenceStatus")).ShouldNotBeEmpty();
    }
}
