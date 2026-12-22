using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R1, R7 to R10, R12: a SystemAdmin writes the questionnaire of a Tenant, each write a new
/// version.</summary>
[Parallelizable]
public class WriteRiskQuestionnaireTests : TestBase
{
    [Test]
    public async Task TheFirstWrite_StoresVersion1_AndMakesVersion2_TheCurrentOne()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var starting = await GetAsync(system, QuestionnairePath(world.Tenant.PublicId));

        await PutAsync(system, world.Tenant.PublicId, QuestionnaireBody()).ShouldBeAsync(HttpStatusCode.NoContent);

        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(2);
        var item = await GetAsync(world.AdviserToken.AccessToken, QuestionnairePath(world.Tenant.PublicId));
        item.GetProperty("version").GetInt32().ShouldBe(2);
        item.GetProperty("starting").GetBoolean().ShouldBeFalse();
        item.GetProperty("name").GetString().ShouldBe("Risk questionnaire 2027");
        item.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        Names(item).ShouldBe(["Defensive", "Balanced", "Growth", "Aggressive"]);
        item.GetProperty("profiles")[3].GetRawText().ShouldBe("""{"name":"Aggressive","description":null,"scoreFrom":null}""");
        item.GetProperty("questions")[1].GetRawText().ShouldBe(
            """{"number":2,"kind":"Capacity","text":"When do you expect to start spending most of this money?","answers":[{"number":1,"text":"Within 5 years","score":null,"ceiling":"Defensive"},{"number":2,"text":"Later","score":null,"ceiling":null}]}""");
        (item.GetProperty("lowestScore").GetInt32(), item.GetProperty("highestScore").GetInt32()).ShouldBe((0, 6));

        // R6: the stored version 1 reads as it did from the constant.
        (await GetAsync(system, VersionPath(world.Tenant.PublicId, 1))).GetRawText().ShouldBe(starting.GetRawText());
        (await GetAsync(system, VersionPath(world.Tenant.PublicId, 2))).GetRawText().ShouldBe(item.GetRawText());
    }

    [Test]
    public async Task AWriteEqualToTheCurrentOne_IsANewVersion_AndAStaleReplaces_Returns409()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await PutAsync(system, world.Tenant.PublicId, QuestionnaireBody(1)).ShouldBeAsync(HttpStatusCode.NoContent);
        await PutAsync(system, world.Tenant.PublicId, QuestionnaireBody(2)).ShouldBeAsync(HttpStatusCode.NoContent);

        foreach (var replaces in new[] { 0, 1, 2, 4 })
        {
            var response = await PutAsync(system, world.Tenant.PublicId, QuestionnaireBody(replaces));
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            problem.RootElement.GetProperty("code").GetString().ShouldBe("stale_row_version");
        }

        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(3);
    }

    [Test]
    public async Task TwoFirstWritesAtOnce_StoreOne_AndTheOtherGets409()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => PutAsync(system, world.Tenant.PublicId, QuestionnaireBody())));

        responses.Select(response => (int)response.StatusCode).Order().ShouldBe([204, 409]);
        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(2);
    }

    [Test]
    public async Task AWrongShape_Returns400_AtItsKey_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var cases = new (string[] Keys, Action<JsonObject> Change)[]
        {
            (["Name"], body => body.Remove("name")),
            // R10: with no profiles, the ceiling of the capacity question is no profile of the document either.
            (["Profiles", "Questions"], body => body.Remove("profiles")),
            (["Profiles"], body => body["profiles"]!.AsArray().Add(null)),
            (["Profiles"], body => body["profiles"]![1]!["scoreFrom"] = 0),
            // The database finds these two names equal; the comparison in the code does not.
            (["Profiles"], body => body["profiles"]![3]!["name"] = "\uFF27rowth"),
            (["Questions"], body => body.Remove("questions")),
            (["Questions"], body => body["questions"]!.AsArray().Add(null)),
            (["Questions"], body => body["questions"]![0]!["kind"] = "tolerance"),
            (["Questions"], body => body["questions"]![0]!["kind"] = "0"),
            (["Questions"], body => body["questions"]![0]!["answers"]![0]!["score"] = null),
            (["Questions"], body => body["questions"]![1]!["answers"]![0]!["ceiling"] = "Conservative"),
            (["Replaces"], body => body.Remove("replaces")),
            (["Name", "Profiles", "Questions", "Replaces"], body => body.Clear())
        };

        foreach (var (keys, change) in cases)
        {
            var body = QuestionnaireBody();
            change(body);
            (await CustodialHttp.ErrorsAsync(await PutAsync(system, world.Tenant.PublicId, body))).Keys
                .ShouldBe(keys, ignoreOrder: true);
        }

        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AFieldTheWriteDoesNotName_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        foreach (var field in new[] { "version", "starting", "tenantId", "createdAt", "lowestScore" })
        {
            var body = QuestionnaireBody();
            body[field] = null;
            await PutAsync(system, world.Tenant.PublicId, body).ShouldBeAsync(HttpStatusCode.BadRequest);
        }

        var numbered = QuestionnaireBody();
        numbered["questions"]![0]!["number"] = 1;
        await PutAsync(system, world.Tenant.PublicId, numbered).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task EveryoneButASystemAdmin_Gets403_AndNoBearer401()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        foreach (var token in new[]
                 {
                     world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer, world.CustomerToken.AccessToken
                 })
        {
            await PutAsync(token, world.Tenant.PublicId, QuestionnaireBody()).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        await PutAsync(null, world.Tenant.PublicId, QuestionnaireBody()).ShouldBeAsync(HttpStatusCode.Unauthorized);
        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AnUnknownTenant_Is404_ADisabledOneIsWritten_AndAnotherTenantKeepsItsOwn()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await TenantDisabler.DisableAsync(north.Tenant.Id);

        await PutAsync(system, Guid.NewGuid(), QuestionnaireBody()).ShouldBeAsync(HttpStatusCode.NotFound);
        await PutAsync(system, north.Tenant.PublicId, QuestionnaireBody()).ShouldBeAsync(HttpStatusCode.NoContent);

        (await GetAsync(south.AdviserToken.AccessToken, QuestionnairePath(south.Tenant.PublicId)))
            .GetProperty("version").GetInt32().ShouldBe(1);
        (await StoredVersionsAsync(south.Tenant.Id)).ShouldBe(0);
    }

    private static Task<HttpResponseMessage> PutAsync(string? token, Guid tenantId, JsonObject body) =>
        Send(HttpMethod.Put, QuestionnairePath(tenantId), token, body);
}
