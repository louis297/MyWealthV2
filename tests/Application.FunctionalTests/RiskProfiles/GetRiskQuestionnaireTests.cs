using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R1, R7 and R14: who reads the questionnaire of a Tenant, and the starting one of a Tenant that has
/// written none.</summary>
[Parallelizable]
public class GetRiskQuestionnaireTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await Send(HttpMethod.Get, QuestionnairePath(Guid.NewGuid()), null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, VersionPath(Guid.NewGuid(), 1), "not-a-token").ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ATenantWithNothingWritten_ReadsTheStartingQuestionnaire_AndTheReadStoresNoRow()
    {
        var world = await NominatedWorld.CreateAsync();

        var item = await GetAsync(world.AdviserToken.AccessToken, QuestionnairePath(world.Tenant.PublicId));

        item.GetProperty("version").GetInt32().ShouldBe(1);
        item.GetProperty("starting").GetBoolean().ShouldBeTrue();
        item.GetProperty("name").GetString().ShouldBe("Starting example");
        item.GetProperty("createdAt").ValueKind.ShouldBe(JsonValueKind.Null);
        Names(item).ShouldBe(["Defensive", "Conservative", "Balanced", "Growth", "Aggressive"]);
        item.GetProperty("profiles")[3].GetRawText().ShouldBe(
            """{"name":"Growth","description":"Accepts large falls in value in some years for higher growth over a long time.","scoreFrom":18}""");
        var questions = item.GetProperty("questions").EnumerateArray().ToList();
        questions.Select(row => row.GetProperty("number").GetInt32()).ShouldBe(Enumerable.Range(1, 10));
        questions.Select(row => row.GetProperty("kind").GetString()).ShouldBe(
            [.. Enumerable.Repeat("Tolerance", 7), .. Enumerable.Repeat("Capacity", 3)]);
        questions[0].GetProperty("text").GetString().ShouldBe("What matters most to you for this money?");
        questions[0].GetProperty("answers")[1].GetRawText().ShouldBe(
            """{"number":2,"text":"That its value stays fairly steady, with a little growth","score":1,"ceiling":null}""");
        questions[7].GetProperty("answers")[0].GetRawText().ShouldBe(
            """{"number":1,"text":"Within 3 years","score":null,"ceiling":"Defensive"}""");
        questions[7].GetProperty("answers")[3].GetProperty("ceiling").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("lowestScore").GetInt32().ShouldBe(0);
        item.GetProperty("highestScore").GetInt32().ShouldBe(28);
        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task EachRoleOfTheFirm_AndASystemAdmin_ReadTheSame_ByTheTenantAndByTheNumber()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = await AccountHttp.SignInSystemAdmin();
        var expected = (await GetAsync(system.AccessToken, QuestionnairePath(world.Tenant.PublicId))).GetRawText();

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer, system.AccessToken })
        {
            (await GetAsync(token, QuestionnairePath(world.Tenant.PublicId))).GetRawText().ShouldBe(expected);
            (await GetAsync(token, VersionPath(world.Tenant.PublicId, 1))).GetRawText().ShouldBe(expected);
        }
    }

    [Test]
    public async Task ACustomer_Gets403()
    {
        var world = await NominatedWorld.CreateAsync();

        await Send(HttpMethod.Get, QuestionnairePath(world.Tenant.PublicId), world.CustomerToken.AccessToken)
            .ShouldBeAsync(HttpStatusCode.Forbidden);
        await Send(HttpMethod.Get, VersionPath(world.Tenant.PublicId, 1), world.CustomerToken.AccessToken)
            .ShouldBeAsync(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ANumberThatIsNotAVersion_AndAnUnknownTenant_Return404()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        await GetAsync(world.AdviserToken.AccessToken, VersionPath(world.Tenant.PublicId, 1));

        foreach (var number in new[] { 0, 2, -1 })
        {
            await Send(HttpMethod.Get, VersionPath(world.Tenant.PublicId, number), world.AdviserToken.AccessToken)
                .ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await Send(HttpMethod.Get, QuestionnairePath(Guid.NewGuid()), system.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsId_Is404_ForTheFirm_And200_ForASystemAdmin()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { north.TenantAdmin.AccessToken, north.AdviserToken.AccessToken, officer })
        {
            await GetAsync(token, QuestionnairePath(north.Tenant.PublicId));
            await Send(HttpMethod.Get, QuestionnairePath(south.Tenant.PublicId), token).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Get, VersionPath(south.Tenant.PublicId, 1), token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await GetAsync(system.AccessToken, QuestionnairePath(south.Tenant.PublicId));
    }

    [Test]
    public async Task ADisabledTenant_Is403ForItsOwnPeople_AndIsReadByASystemAdmin()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        await Send(HttpMethod.Get, QuestionnairePath(world.Tenant.PublicId), world.AdviserToken.AccessToken)
            .ShouldBeAsync(HttpStatusCode.Forbidden);
        await GetAsync(system.AccessToken, QuestionnairePath(world.Tenant.PublicId));
    }
}
