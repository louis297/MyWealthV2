using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R1 and R19: what a set of answers gives, with nothing stored.</summary>
[Parallelizable]
public class PreviewRiskOutcomeTests : TestBase
{
    private const string RileyOutcome =
        """{"version":1,"score":19,"scoreProfile":"Growth","ceiling":null,"ceilingFrom":[],"workedOutProfile":"Growth"}""";

    private const string KiriOutcome =
        """{"version":1,"score":21,"scoreProfile":"Growth","ceiling":"Conservative","ceilingFrom":[8],"workedOutProfile":"Conservative"}""";

    [Test]
    public async Task TheAnswersOfTheWorkedExample_GiveItsOutcomes_ForEachRoleThatMay_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.TenantAdmin.AccessToken, system.AccessToken })
        {
            (await ReadAsync(await PostAsync(token, world.Tenant.PublicId, Body(1, Riley)))).GetRawText().ShouldBe(RileyOutcome);
            (await ReadAsync(await PostAsync(token, world.Tenant.PublicId, Body(1, Kiri)))).GetRawText().ShouldBe(KiriOutcome);
        }

        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AfterAWrite_ThePreviewTakesEachVersionOfTheFirm_AndNoOtherNumber()
    {
        var world = await NominatedWorld.CreateAsync();
        await WriteVersionAsync(world.Tenant.PublicId);
        var token = world.AdviserToken.AccessToken;

        (await ReadAsync(await PostAsync(token, world.Tenant.PublicId, Body(2, 3, 1)))).GetRawText().ShouldBe(
            """{"version":2,"score":6,"scoreProfile":"Growth","ceiling":"Defensive","ceilingFrom":[2],"workedOutProfile":"Defensive"}""");

        // An earlier version is worked out with its own questions, for an assessment of it that is recorded again (R21).
        (await ReadAsync(await PostAsync(token, world.Tenant.PublicId, Body(1, Riley)))).GetRawText().ShouldBe(RileyOutcome);

        foreach (var body in new[] { Body(3, 3, 1), Body(0, 3, 1), Body(null, 3, 1) })
        {
            var errors = await CustodialHttp.ErrorsAsync(await PostAsync(token, world.Tenant.PublicId, body));
            errors.Keys.ShouldBe(["Version"]);
            errors["Version"].ShouldBe(["Version must be a version of the firm's risk questionnaire."]);
        }
    }

    [Test]
    public async Task AnswersThatAreNotOneToEachQuestion_Return400_AtAnswers()
    {
        var world = await NominatedWorld.CreateAsync();
        var without = Body(1, Riley);
        without.Remove("answers");
        var withNull = Body(1, Riley);
        withNull["answers"]![0] = null;

        foreach (var body in new[] { Body(1, Riley[..9]), Body(1, [.. Riley, 1]), Body(1, [9, .. Riley[1..]]), without, withNull })
        {
            var errors = await CustodialHttp.ErrorsAsync(
                await PostAsync(world.AdviserToken.AccessToken, world.Tenant.PublicId, body));
            errors.Keys.ShouldBe(["Answers"]);
            errors["Answers"].ShouldBe(["Answers must give one answer of the version to each of its questions."]);
        }

        var extra = Body(1, Riley);
        extra["customerId"] = world.Customer.PublicId;
        await PostAsync(world.AdviserToken.AccessToken, world.Tenant.PublicId, extra).ShouldBeAsync(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AComplianceOfficer_AndACustomer_Get403_NoBearer401_AndAnotherTenantsId404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);

        await PostAsync(officer, north.Tenant.PublicId, Body(1, Riley)).ShouldBeAsync(HttpStatusCode.Forbidden);
        await PostAsync(north.CustomerToken.AccessToken, north.Tenant.PublicId, Body(1, Riley)).ShouldBeAsync(HttpStatusCode.Forbidden);
        await PostAsync(null, north.Tenant.PublicId, Body(1, Riley)).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await PostAsync(north.AdviserToken.AccessToken, south.Tenant.PublicId, Body(1, Riley)).ShouldBeAsync(HttpStatusCode.NotFound);
        await PostAsync(north.TenantAdmin.AccessToken, Guid.NewGuid(), Body(1, Riley)).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    private static JsonObject Body(int? version, params int[] answers) =>
        new() { ["version"] = version, ["answers"] = Answers(answers) };

    private static Task<HttpResponseMessage> PostAsync(string? token, Guid tenantId, JsonObject body) =>
        Send(HttpMethod.Post, PreviewPath(tenantId), token, body);
}
