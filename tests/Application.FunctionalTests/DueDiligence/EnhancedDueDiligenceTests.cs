using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EnhancedHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-enhanced R4 to R12, R34, R35: the enhanced part and the source of wealth on the write and the
/// reads of the record, and the level of a submission.</summary>
[Parallelizable]
public class EnhancedDueDiligenceTests : TestBase
{
    [Test]
    public async Task TheFirstWrite_WithAnEnhancedPart_IsPreparedAtTheEnhancedLevel_AndBothStaffReadThemBack()
    {
        var world = await NominatedWorld.CreateAsync();

        await DueDiligenceHttp.SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, Body());

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken })
        {
            var item = await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId);
            Level(item).ShouldBe("Enhanced");
            var enhanced = item.GetProperty("enhanced");
            Names(enhanced.GetProperty("circumstances")).ShouldBe(["AssessedRisk"]);
            enhanced.GetProperty("reason").GetString().ShouldBe(Reason);
            Names(enhanced.GetProperty("examines")).ShouldBe(["SourceOfWealth", "SourceOfFunds"]);
            item.GetProperty("relationship").GetProperty("sourceOfWealth").GetString().ShouldBe(SourceOfWealth);
        }
    }

    [Test]
    public async Task AWriteWithoutTheEnhancedPart_ReturnsToTheStandardLevel_AndASourceOfWealthMayBeWrittenThere()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, Body());

        var standard = Body(enhanced: false);
        standard.Remove("enhanced");
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, standard);

        var item = await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId);
        Level(item).ShouldBe("Standard");
        item.GetProperty("enhanced").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("relationship").GetProperty("sourceOfWealth").GetString().ShouldBe(SourceOfWealth);
    }

    [Test]
    public async Task ACustomerWithNoRecord_IsAtTheStandardLevel_WithNoEnhancedPart()
    {
        var world = await NominatedWorld.CreateAsync();

        var item = await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        Level(item).ShouldBe("Standard");
        item.GetProperty("enhanced").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("relationship").GetProperty("sourceOfWealth").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task EachRefusal_Returns400_AtItsField_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var cases = new (string Field, Action<Dictionary<string, object?>> Change)[]
        {
            ("Circumstances", body => ((Dictionary<string, object?>)body["enhanced"]!)["circumstances"] = new List<object?> { "Trust" }),
            ("Circumstances", body => ((Dictionary<string, object?>)body["enhanced"]!).Remove("circumstances")),
            ("Reason", body => ((Dictionary<string, object?>)body["enhanced"]!)["reason"] = new string('r', 1001)),
            ("Examines", body => ((Dictionary<string, object?>)body["enhanced"]!)["examines"] = new List<object?>()),
            ("SourceOfWealth", body => DueDiligenceHttp.RelationshipOf(body)["sourceOfWealth"] = new string('w', 1001))
        };

        foreach (var (field, change) in cases)
        {
            var body = Body();
            change(body);

            var errors = await CustodialHttp.ErrorsAsync(await DueDiligenceHttp.PutAsync(token, world.Customer.PublicId, body));

            string.Join(",", errors.Keys).ShouldBe(field);
        }

        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId));
    }

    [Test]
    public async Task AFieldOfTheEnhancedPartTheRuleDoesNotName_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        ((Dictionary<string, object?>)body["enhanced"]!)["level"] = "Enhanced";

        (await DueDiligenceHttp.PutAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, body)).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AStaleRowVersion_Returns409_AndKeepsTheLevel()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, Body(enhanced: false));

        var body = Body();
        body["rowVersion"] = DueDiligenceHttp.StaleRowVersion;
        (await DueDiligenceHttp.PutAsync(token, world.Customer.PublicId, body)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        Level(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId)).ShouldBe("Standard");
    }

    [Test]
    public async Task WithoutBearer_Returns401_AndASystemAdminAndTheCustomer_Return403()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        (await DueDiligenceHttp.PutAsync(null!, world.Customer.PublicId, Body())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { system.AccessToken, world.CustomerToken.AccessToken })
        {
            (await DueDiligenceHttp.PutAsync(token, world.Customer.PublicId, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task AnotherAdvisersCustomer_Returns404_AndTheOtherTenantsCustomer_Returns404_AndNothingChanges()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        (await DueDiligenceHttp.PutAsync(world.AdviserToken.AccessToken, world.OtherCustomer.PublicId, Body())).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.PutAsync(world.TenantAdmin.AccessToken, south.Customer.PublicId, Body())).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);

        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId));
        DueDiligenceHttp.ShouldBeEmptyItem(await DueDiligenceHttp.GetAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId));
    }

    [Test]
    public async Task TheSubmissions_CarryTheirLevel_AndTheirContent_AndADiscardedOneHasNeither()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var adviser = world.AdviserToken.AccessToken;
        (await DecisionHttp.StartAsync(adviser, customer)).ShouldBe(2);
        await DueDiligenceHttp.SaveAsync(adviser, customer, Body());

        var lines = await SubmissionsAsync(world.TenantAdmin.AccessToken, customer);
        lines.Select(line => (line.GetProperty("number").GetInt32(), Level(line))).ShouldBe([(2, "Enhanced"), (1, "Standard")]);
        var second = await SubmissionAsync(adviser, customer, 2);
        Names(second.GetProperty("enhanced").GetProperty("circumstances")).ShouldBe(["AssessedRisk"]);
        second.GetProperty("relationship").GetProperty("sourceOfWealth").GetString().ShouldBe(SourceOfWealth);
        (await SubmissionAsync(adviser, customer, 1)).GetProperty("enhanced").ValueKind.ShouldBe(JsonValueKind.Null);

        await DecisionHttp.DiscardAsync(adviser, customer);

        var discarded = await SubmissionAsync(adviser, customer, 2);
        discarded.GetProperty("enhanced").ValueKind.ShouldBe(JsonValueKind.Null);
        discarded.GetProperty("relationship").GetProperty("sourceOfWealth").ValueKind.ShouldBe(JsonValueKind.Null);
        Level(await DueDiligenceHttp.GetAsync(adviser, customer)).ShouldBe("Standard");
    }

    private static async Task<JsonElement[]> SubmissionsAsync(string token, Guid customerId)
    {
        var page = await EvidenceHttp.ReadAsync(
            await DueDiligenceHttp.Send(HttpMethod.Get, DecisionHttp.SubmissionsPath(customerId), token));
        return page.GetProperty("items").EnumerateArray().ToArray();
    }

    private static async Task<JsonElement> SubmissionAsync(string token, Guid customerId, int number) =>
        await EvidenceHttp.ReadAsync(
            await DueDiligenceHttp.Send(HttpMethod.Get, $"{DecisionHttp.SubmissionsPath(customerId)}/{number}", token));
}
