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

    /// <summary>A Customer of Ann's whose record has nothing missing and nothing unverified.</summary>
    private static async Task<User> ReadyCustomerAsync(NominatedWorld world, string name, string email)
    {
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, name, email, "Password1!", world.Tenant.Id, world.Adviser.Id);
        var token = world.AdviserToken.AccessToken;
        var party = await EvidenceHttp.RecordAsync(token, customer.PublicId);
        var passport = await EvidenceHttp.AddDocumentAsync(token, customer.PublicId, party);
        await EvidenceHttp.AddVerificationAsync(token, customer.PublicId, party, EvidenceHttp.InPerson(passport));
        return customer;
    }

    /// <summary>Due-diligence-decision R48: a Customer in each state of the current submission. Olga (Bob's) has no
    /// record; Pia's is in preparation; Sam's is submitted; Dee's is declined; Ned's is approved with nothing waiting;
    /// Cal, Sid and Dex have an approval with a change in preparation, submitted and declined.</summary>
    private static async Task<NominatedWorld> EveryStateWorldAsync()
    {
        var (world, _) = await WorldAsync();
        var ann = world.AdviserToken.AccessToken;
        var tess = world.TenantAdmin.AccessToken;

        var sam = await ReadyCustomerAsync(world, "Sam Submitted", "sam@north-advisory.example");
        await DecisionHttp.SubmitAsync(ann, sam.PublicId);

        var dee = await ReadyCustomerAsync(world, "Dee Declined", "dee@north-advisory.example");
        await DecisionHttp.SubmitAsync(ann, dee.PublicId);
        await DecisionHttp.DeclineAsync(tess, dee.PublicId);

        foreach (var (name, email, steps) in new[]
                 {
                     ("Cal Changing", "cal@north-advisory.example", 0),
                     ("Sid Changed", "sid@north-advisory.example", 1),
                     ("Dex Denied", "dex@north-advisory.example", 2)
                 })
        {
            var customer = await ReadyCustomerAsync(world, name, email);
            await DecisionHttp.SubmitAsync(ann, customer.PublicId);
            await DecisionHttp.ApproveAsync(tess, customer.PublicId);
            await DecisionHttp.StartAsync(ann, customer.PublicId);
            if (steps >= 1)
            {
                await DecisionHttp.SubmitAsync(ann, customer.PublicId);
            }

            if (steps >= 2)
            {
                await DecisionHttp.DeclineAsync(tess, customer.PublicId);
            }
        }

        return world;
    }

    [Test]
    public async Task TheSubmissionFilter_ListsByTheCurrentSubmission_TheChangeBesideAnApprovalIncluded()
    {
        var world = await EveryStateWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var ned = world.Customer.Name;

        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=None")).ShouldBe(["Olga Other"], ignoreOrder: true);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=InPreparation"))
            .ShouldBe(["Pia Prepared", "Cal Changing"], ignoreOrder: true);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Submitted"))
            .ShouldBe(["Sam Submitted", "Sid Changed"], ignoreOrder: true);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Declined"))
            .ShouldBe(["Dee Declined", "Dex Denied"], ignoreOrder: true);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Approved")).ShouldBe([ned], ignoreOrder: true);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Submitted,None"))
            .ShouldBe(["Sam Submitted", "Sid Changed", "Olga Other"], ignoreOrder: true);
    }

    [Test]
    public async Task TheSubmissionFilter_CombinesWithTheOtherFilters_AndTheTotalCountCountsTheFilteredSet()
    {
        var world = await EveryStateWorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Submitted&dueDiligenceStatus=Approved"))
            .ShouldBe(["Sid Changed"]);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Submitted,Declined&search=Dex")).ShouldBe(["Dex Denied"]);
        (await NamesAsync(admin, $"dueDiligenceSubmissionStatus=None&adviserId={world.Adviser.PublicId}")).ShouldBeEmpty();

        var sam = (await GetAsync(admin, "/users/customers?search=Sam")).GetProperty("items")[0].GetProperty("id").GetGuid();
        await RestrictionHttp.RestrictAsync(admin, sam);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Submitted&restricted=true")).ShouldBe(["Sam Submitted"]);
        (await NamesAsync(admin, "dueDiligenceSubmissionStatus=Submitted&restricted=false")).ShouldBe(["Sid Changed"]);

        var page = await GetAsync(admin, "/users/customers?dueDiligenceSubmissionStatus=Submitted&pageSize=1");
        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
        page.GetProperty("items").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task WithoutTheSubmissionFilter_TheListIsAsBefore()
    {
        var world = await EveryStateWorldAsync();

        (await NamesAsync(world.TenantAdmin.AccessToken, "pageSize=100")).ShouldBe(
            [world.Customer.Name, "Olga Other", "Pia Prepared", "Sam Submitted", "Dee Declined", "Cal Changing", "Sid Changed", "Dex Denied"],
            ignoreOrder: true);
    }

    [Test]
    public async Task TheSubmissionFilter_OfAnAdviser_HoldsOnlyTheirCustomers_AndNeverAnotherTenants()
    {
        var world = await EveryStateWorldAsync();
        var (south, _, _) = await DecisionHttp.ReadyWorldAsync("South Advisory", "south-advisory");
        await DecisionHttp.SubmitAsync(south.AdviserToken.AccessToken, south.Customer.PublicId);

        (await NamesAsync(world.AdviserToken.AccessToken, "dueDiligenceSubmissionStatus=None,Submitted"))
            .ShouldBe(["Sam Submitted", "Sid Changed"], ignoreOrder: true);
        (await NamesAsync(world.TenantAdmin.AccessToken, "dueDiligenceSubmissionStatus=Submitted"))
            .ShouldBe(["Sam Submitted", "Sid Changed"], ignoreOrder: true);
        (await NamesAsync(south.TenantAdmin.AccessToken, "dueDiligenceSubmissionStatus=Submitted"))
            .ShouldBe([south.Customer.Name]);
    }

    [TestCase("Unknown")]
    [TestCase("Submitted,submitted2")]
    [TestCase("Discarded")]
    public async Task AnUnknownName_IsRefusedAtDueDiligenceSubmissionStatus(string value)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await CustomerHttp.Send(
            HttpMethod.Get, $"/users/customers?dueDiligenceSubmissionStatus={value}", world.TenantAdmin.AccessToken);

        (await DecisionHttp.ErrorsAtAsync(response, "DueDiligenceSubmissionStatus")).ShouldNotBeEmpty();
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
