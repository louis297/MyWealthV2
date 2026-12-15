using System.Net;
using System.Text.Json;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EntityHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-entities R32, R33: a screening of each person under due diligence, and a hit of any party in
/// the submission.</summary>
[Parallelizable]
public class EntityScreeningTests : TestBase
{
    [Test]
    public async Task ASubmit_WritesAScreeningForEachPersonUnderDueDiligence_AndForNoOther()
    {
        var (world, ids, _) = await VerifiedTrustAsync(Pat());
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);

        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var internalIds = await InternalIdsAsync(world.Customer.PublicId);
        (await ScreeningHttp.StoredScreeningsAsync(world.Customer.PublicId)).Select(screening => screening.PartyId)
            .ShouldBe([internalIds[ids["Robin Harper"]], internalIds[ids["Jamie Harper"]]], ignoreOrder: true);
    }

    [Test]
    public async Task TheRecordIsScreened_WithoutAnAnswerForASettlorWhoIsNoBeneficialOwner_AndTheReadSaysWhoIsUnderDueDiligence()
    {
        var (world, ids, _) = await VerifiedTrustAsync(Pat());
        var token = world.TenantAdmin.AccessToken;
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);

        await ScreeningHttp.OwnSearchAsync(token, world.Customer.PublicId, ids["Robin Harper"]);
        await ScreeningHttp.OwnSearchAsync(token, world.Customer.PublicId, ids["Jamie Harper"]);

        var screening = (await GetAsync(token, world.Customer.PublicId)).GetProperty("screening");
        screening.GetProperty("state").GetString().ShouldBe("Answered");
        screening.GetProperty("screened").GetBoolean().ShouldBeTrue();
        var read = await ScreeningHttp.GetScreeningAsync(token, world.Customer.PublicId);
        read.GetProperty("parties").EnumerateArray()
            .Select(party => (party.GetProperty("id").GetGuid(), party.GetProperty("underDueDiligence").GetBoolean()))
            .ShouldBe(
                [(ids["Robin Harper"], true), (ids["Jamie Harper"], true), (ids["Pat Harper"], false)], ignoreOrder: true);
    }

    [Test]
    public async Task ARequestForASettlorWhoIsNoBeneficialOwner_IsTaken()
    {
        var (world, ids, _) = await VerifiedTrustAsync(Pat());
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id);
        var token = world.TenantAdmin.AccessToken;

        var response = await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.RequestPath(world.Customer.PublicId, ids["Pat Harper"]), token,
            new { rowVersion = RowVersionOf(await GetAsync(token, world.Customer.PublicId)) });

        await ScreeningHttp.ShouldBeCreated(response);
    }

    [Test]
    public async Task AnUndecidedHitOfAnyPartyInTheSubmission_HoldsTheApproval_AndOneOfAFormerPartyHoldsNothing()
    {
        var (world, ids, _) = await VerifiedTrustAsync(Pat());
        var admin = world.TenantAdmin.AccessToken;
        await ScreeningHttp.OwnSearchAsync(admin, world.Customer.PublicId, ids["Pat Harper"], [ScreeningHttp.Entry(name: "Pat Harper")]);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var held = await DecisionHttp.PostAsync(admin, world.Customer.PublicId, "approve", EnhancedHttp.ApproveBody(rating: "Medium"));

        held.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await EvidenceHttp.CodeAsync(held)).ShouldBe("due_diligence_not_screened");

        await DecisionHttp.ReturnAsync(admin, world.Customer.PublicId);
        var body = TrustBody(Robin(ids["Robin Harper"]), JamieWhole(ids["Jamie Harper"]), TrusteeCompany(ids["Example Trustees (2015) Limited"]));
        CustomerEntryOf(body)["id"] = ids[TrustName];
        body["enhanced"] = TrustEnhanced(riskMitigated: "A family trust of two New Zealand residents.");
        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(
            admin, world.Customer.PublicId, "approve", EnhancedHttp.ApproveBody(rating: "Medium")));
    }

    [Test]
    public async Task AScreeningOfAFormerParty_IsRefusedAtParty()
    {
        var (world, ids, _) = await VerifiedTrustAsync(Pat());
        var admin = world.TenantAdmin.AccessToken;
        await ScreeningHttp.OwnSearchAsync(admin, world.Customer.PublicId, ids["Pat Harper"]);
        var body = TrustBody(Robin(ids["Robin Harper"]), JamieWhole(ids["Jamie Harper"]), TrusteeCompany(ids["Example Trustees (2015) Limited"]));
        CustomerEntryOf(body)["id"] = ids[TrustName];
        body["enhanced"] = TrustEnhanced(riskMitigated: "A family trust of two New Zealand residents.");
        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body);

        var response = await ScreeningHttp.PostOwnSearchAsync(admin, world.Customer.PublicId, ids["Pat Harper"]);

        (await DecisionHttp.ErrorsAtAsync(response, "Party")).ShouldBe(["The party is not in the current submission."]);
    }

    [Test]
    public async Task ASanctionsMatchOnATrustee_RestrictsTheCustomer()
    {
        var (world, ids, _) = await VerifiedTrustAsync();
        var admin = world.TenantAdmin.AccessToken;
        await ScreeningHttp.OwnSearchAsync(
            admin, world.Customer.PublicId, ids["Jamie Harper"], [ScreeningHttp.Entry("Sanctions", "Jamie Harper")]);
        var hit = (await ScreeningHttp.GetScreeningAsync(admin, world.Customer.PublicId)).GetProperty("parties").EnumerateArray()
            .Single(party => party.GetProperty("id").GetGuid() == ids["Jamie Harper"])
            .GetProperty("hits").EnumerateArray().Single();

        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(
            HttpMethod.Post, ScreeningHttp.HitPath(world.Customer.PublicId, hit.GetProperty("id").GetGuid(), "match"), admin,
            new { note = "The entry is our trustee.", rowVersion = hit.GetProperty("rowVersion").GetString() }));

        var restrictions = await EvidenceHttp.ReadAsync(
            await DueDiligenceHttp.Send(HttpMethod.Get, RestrictionHttp.Path(world.Customer.PublicId), admin));
        restrictions.GetProperty("items").GetArrayLength().ShouldBe(1);
    }

    /// <summary>Pat Harper, a settlor with a date of birth who is no beneficial owner and does not act.</summary>
    private static Dictionary<string, object?> Pat() => new()
    {
        ["role"] = "Related",
        ["person"] = new Dictionary<string, object?>
        {
            ["firstName"] = "Pat",
            ["familyName"] = "Harper",
            ["dateOfBirth"] = "1945-03-30"
        },
        ["positions"] = new List<object?> { "Settlor" }
    };

    private static async Task<Dictionary<Guid, int>> InternalIdsAsync(Guid customerId) =>
        (await DecisionHttp.StoredRecordAsync(customerId))!.Parties.ToDictionary(party => party.PublicId, party => party.Id);
}
