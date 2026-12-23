using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.RiskProfiles;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.GoalProjections.GoalProjectionHttp;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.GoalProjections;

/// <summary>Goal-projections R1, R4 to R10: who reads and who writes the projection assumptions of a Tenant, the starting ones of
/// a Tenant that has written none, and each write as a new version.</summary>
[Parallelizable]
public class ProjectionAssumptionsTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await Send(HttpMethod.Get, AssumptionsPath(Guid.NewGuid()), null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, AssumptionsVersionPath(Guid.NewGuid(), 1), "not-a-token").ShouldBeAsync(HttpStatusCode.Unauthorized);
        await PutAsync(null, Guid.NewGuid(), AssumptionsBody()).ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ATenantWithNothingWritten_ReadsTheStartingAssumptions_AndTheReadStoresNoRow()
    {
        var world = await NominatedWorld.CreateAsync();

        var item = await GetAsync(world.AdviserToken.AccessToken, AssumptionsPath(world.Tenant.PublicId));

        item.GetRawText().ShouldBe(
            """{"version":1,"starting":true,"createdAt":null,"basis":"The rates that Schedule 7A of the Financial Markets Conduct Regulations 2014 sets for the yearly projection of a KiwiSaver member.","inflationPercent":2,"contributionGrowthPercent":3.5,"spendingReturnPercent":2.5,"returns":[{"profile":"Defensive","percent":1.5,"onList":true},{"profile":"Conservative","percent":2.5,"onList":true},{"profile":"Balanced","percent":3.5,"onList":true},{"profile":"Growth","percent":4.5,"onList":true},{"profile":"Aggressive","percent":5.5,"onList":true}],"profilesWithoutReturn":[]}""");
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task EachRoleOfTheFirm_AndASystemAdmin_ReadTheSame_ByTheTenantAndByTheNumber_AndACustomerGets403()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var expected = (await GetAsync(system, AssumptionsPath(world.Tenant.PublicId))).GetRawText();

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer, system })
        {
            (await GetAsync(token, AssumptionsPath(world.Tenant.PublicId))).GetRawText().ShouldBe(expected);
            (await GetAsync(token, AssumptionsVersionPath(world.Tenant.PublicId, 1))).GetRawText().ShouldBe(expected);
        }

        var customer = world.CustomerToken.AccessToken;
        await Send(HttpMethod.Get, AssumptionsPath(world.Tenant.PublicId), customer).ShouldBeAsync(HttpStatusCode.Forbidden);
        await Send(HttpMethod.Get, AssumptionsVersionPath(world.Tenant.PublicId, 1), customer).ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task EveryoneButASystemAdmin_Gets403_OnTheWrite()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        foreach (var token in new[]
                 {
                     world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer, world.CustomerToken.AccessToken
                 })
        {
            await PutAsync(token, world.Tenant.PublicId, AssumptionsBody()).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsId_Is404_ForTheFirm_And200_ForASystemAdmin()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await PutAsync(system, south.Tenant.PublicId, AssumptionsBody()).ShouldBeAsync(HttpStatusCode.NoContent);

        foreach (var token in new[] { north.TenantAdmin.AccessToken, north.AdviserToken.AccessToken, officer })
        {
            (await GetAsync(token, AssumptionsPath(north.Tenant.PublicId))).GetProperty("version").GetInt32().ShouldBe(1);
            await Send(HttpMethod.Get, AssumptionsPath(south.Tenant.PublicId), token).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Get, AssumptionsVersionPath(south.Tenant.PublicId, 2), token).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Get, AssumptionsVersionPath(north.Tenant.PublicId, 2), token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await GetAsync(system, AssumptionsPath(south.Tenant.PublicId))).GetProperty("version").GetInt32().ShouldBe(2);
        (await StoredAssumptionsAsync(north.Tenant.Id)).ShouldBe(0);
        await Send(HttpMethod.Get, AssumptionsPath(Guid.NewGuid()), system).ShouldBeAsync(HttpStatusCode.NotFound);
        await PutAsync(system, Guid.NewGuid(), AssumptionsBody()).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ADisabledTenant_Is403ForItsOwnPeople_AndIsReadAndWrittenByASystemAdmin()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        await Send(HttpMethod.Get, AssumptionsPath(world.Tenant.PublicId), world.AdviserToken.AccessToken)
            .ShouldBeAsync(HttpStatusCode.Forbidden);
        await PutAsync(system, world.Tenant.PublicId, AssumptionsBody()).ShouldBeAsync(HttpStatusCode.NoContent);
        (await GetAsync(system, AssumptionsPath(world.Tenant.PublicId))).GetProperty("version").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task ANumberThatIsNotAVersion_Returns404()
    {
        var world = await NominatedWorld.CreateAsync();
        var adviser = world.AdviserToken.AccessToken;
        await GetAsync(adviser, AssumptionsVersionPath(world.Tenant.PublicId, 1));

        foreach (var number in new[] { 0, 2, -1 })
        {
            await Send(HttpMethod.Get, AssumptionsVersionPath(world.Tenant.PublicId, number), adviser)
                .ShouldBeAsync(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task TheFirstWrite_StoresVersion1_AndMakesVersion2_TheCurrentOne()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var starting = await GetAsync(system, AssumptionsPath(world.Tenant.PublicId));

        await PutAsync(system, world.Tenant.PublicId, AssumptionsBody()).ShouldBeAsync(HttpStatusCode.NoContent);

        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(2);
        var item = await GetAsync(world.AdviserToken.AccessToken, AssumptionsPath(world.Tenant.PublicId));
        (item.GetProperty("version").GetInt32(), item.GetProperty("starting").GetBoolean()).ShouldBe((2, false));
        item.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        item.GetProperty("basis").GetString().ShouldBe("Our investment committee's long-term view of March 2027.");
        Percents(item).ShouldBe((2m, 3m, 2.5m));
        Returns(item).ShouldBe(
            [("Defensive", 1.5m, true), ("Conservative", 2.5m, true), ("Balanced", 3.25m, true), ("Growth", 4m, true), ("Aggressive", 5m, true)]);

        // R4, R5: the stored version 1 reads as it did from the constant.
        var stored = await GetAsync(system, AssumptionsVersionPath(world.Tenant.PublicId, 1));
        (stored.GetProperty("version").GetInt32(), stored.GetProperty("starting").GetBoolean()).ShouldBe((1, true));
        stored.GetProperty("createdAt").ValueKind.ShouldBe(JsonValueKind.Null);
        stored.GetProperty("basis").GetString().ShouldBe(starting.GetProperty("basis").GetString());
        Percents(stored).ShouldBe(Percents(starting));
        Returns(stored).ShouldBe(Returns(starting));
        (await GetAsync(system, AssumptionsVersionPath(world.Tenant.PublicId, 2))).GetRawText().ShouldBe(item.GetRawText());
    }

    [Test]
    public async Task AWriteEqualToTheCurrentOne_IsANewVersion_AndAStaleReplaces_Returns409()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await PutAsync(system, world.Tenant.PublicId, AssumptionsBody(1)).ShouldBeAsync(HttpStatusCode.NoContent);
        await PutAsync(system, world.Tenant.PublicId, AssumptionsBody(2)).ShouldBeAsync(HttpStatusCode.NoContent);

        foreach (var replaces in new[] { 0, 1, 2, 4 })
        {
            var response = await PutAsync(system, world.Tenant.PublicId, AssumptionsBody(replaces));
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            problem.RootElement.GetProperty("code").GetString().ShouldBe("stale_row_version");
        }

        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(3);
    }

    [Test]
    public async Task TwoFirstWritesAtOnce_StoreOne_AndTheOtherGets409()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => PutAsync(system, world.Tenant.PublicId, AssumptionsBody())));

        responses.Select(response => (int)response.StatusCode).Order().ShouldBe([204, 409]);
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(2);
    }

    [Test]
    public async Task AWrongDocument_Returns400_AtItsKey_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var cases = new (string[] Keys, Action<JsonObject> Change)[]
        {
            (["Replaces"], body => body.Remove("replaces")),
            (["Basis"], body => body["basis"] = new string('b', 501)),
            (["InflationPercent"], body => body.Remove("inflationPercent")),
            (["ContributionGrowthPercent"], body => body["contributionGrowthPercent"] = 20.01),
            (["SpendingReturnPercent"], body => body["spendingReturnPercent"] = -1),
            (["Returns"], body => body.Remove("returns")),
            (["Returns"], body => body["returns"]!.AsArray().Add(null)),
            (["Returns"], body => body["returns"]!.AsArray().Add(Return("growth", 4m))),
            (["Returns"], body => body["returns"]!.AsArray().Add(Return("Speculative", 4m))),
            (["Replaces", "InflationPercent", "ContributionGrowthPercent", "SpendingReturnPercent", "Returns"], body => body.Clear())
        };

        foreach (var (keys, change) in cases)
        {
            var body = AssumptionsBody();
            change(body);
            (await CustodialHttp.ErrorsAsync(await PutAsync(system, world.Tenant.PublicId, body))).Keys
                .ShouldBe(keys, ignoreOrder: true);
        }

        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AFieldTheWriteDoesNotName_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        foreach (var field in new[] { "version", "starting", "tenantId", "createdAt", "profilesWithoutReturn" })
        {
            var body = AssumptionsBody();
            body[field] = null;
            await PutAsync(system, world.Tenant.PublicId, body).ShouldBeAsync(HttpStatusCode.BadRequest);
        }

        var onList = AssumptionsBody();
        onList["returns"]![0]!["onList"] = true;
        await PutAsync(system, world.Tenant.PublicId, onList).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await StoredAssumptionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    /// <summary>R7, R10: a new list of risk profiles changes no version of the assumptions. The reads say which names left it and
    /// which of its names have no return.</summary>
    [Test]
    public async Task AfterANewListOfProfiles_TheReadsMarkTheNames_AndTheNextWriteTakesThatList()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var questionnaire = QuestionnaireBody();
        questionnaire["profiles"]!.AsArray().Add(Profile("Speculative", null));
        await Send(HttpMethod.Put, QuestionnairePath(world.Tenant.PublicId), system, questionnaire)
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var starting = await GetAsync(system, AssumptionsPath(world.Tenant.PublicId));

        Returns(starting).ShouldBe(
            [("Defensive", 1.5m, true), ("Conservative", 2.5m, false), ("Balanced", 3.5m, true), ("Growth", 4.5m, true), ("Aggressive", 5.5m, true)]);
        starting.GetProperty("profilesWithoutReturn").GetRawText().ShouldBe("""["Speculative"]""");

        (await CustodialHttp.ErrorsAsync(await PutAsync(system, world.Tenant.PublicId, AssumptionsBody()))).Keys.ShouldBe(["Returns"]);
        var body = AssumptionsBody();
        body["returns"] = new JsonArray(Return(" speculative ", 6m), Return("Growth", 4m));
        await PutAsync(system, world.Tenant.PublicId, body).ShouldBeAsync(HttpStatusCode.NoContent);
        var written = await GetAsync(system, AssumptionsPath(world.Tenant.PublicId));
        Returns(written).ShouldBe([("Speculative", 6m, true), ("Growth", 4m, true)]);
        written.GetProperty("profilesWithoutReturn").GetRawText().ShouldBe("""["Defensive","Balanced","Aggressive"]""");
    }

    private static (decimal, decimal, decimal) Percents(JsonElement item) => (
        item.GetProperty("inflationPercent").GetDecimal(),
        item.GetProperty("contributionGrowthPercent").GetDecimal(),
        item.GetProperty("spendingReturnPercent").GetDecimal());

    private static List<(string?, decimal, bool)> Returns(JsonElement item) => item.GetProperty("returns").EnumerateArray()
        .Select(row => (
            row.GetProperty("profile").GetString(), row.GetProperty("percent").GetDecimal(), row.GetProperty("onList").GetBoolean()))
        .ToList();

    private static Task<HttpResponseMessage> PutAsync(string? token, Guid tenantId, JsonObject body) =>
        Send(HttpMethod.Put, AssumptionsPath(tenantId), token, body);
}
