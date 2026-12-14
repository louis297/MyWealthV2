using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-screening R33, R34, R39, R40: what holds an approval, and what a decision keeps of the
/// screening. The approvals here are posted without the helper that screens.</summary>
[Parallelizable]
public class ScreeningApprovalTests : TestBase
{
    private const string Title = "Due diligence is not screened";
    private const string Detail = "The record waits for its screening: an answer is missing or a hit is not decided.";

    /// <summary>Posts an approval at the level Standard with the record's current row version, and nothing else.</summary>
    private static async Task<HttpResponseMessage> ApproveAsync(string accessToken, Guid customerId)
    {
        var body = DecisionHttp.ApproveBody();
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(accessToken, customerId));
        return await DueDiligenceHttp.Send(HttpMethod.Post, DecisionHttp.ActionPath(customerId, "approve"), accessToken, body);
    }

    private static async Task ShouldBeNotScreened(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        json.RootElement.GetProperty("code").GetString().ShouldBe("due_diligence_not_screened");
        json.RootElement.GetProperty("title").GetString().ShouldBe(Title);
        json.RootElement.GetProperty("detail").GetString().ShouldBe(Detail);
    }

    /// <summary>The world of the decision tests with Ned's record submitted by Ann.</summary>
    private static async Task<(NominatedWorld World, Guid Party)> SubmittedWorldAsync(bool approvalWaits = true)
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await ScreeningHttp.SetTenantAsync(world.Tenant.Id, connection: null, approvalWaits: approvalWaits);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        return (world, party);
    }

    private static async Task<JsonElement> DecisionAsync(string accessToken, Guid customerId, int number = 1)
    {
        var submission = await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(
            HttpMethod.Get, $"{DecisionHttp.SubmissionsPath(customerId)}/{number}", accessToken));
        return submission.GetProperty("decision");
    }

    private static async Task<Guid> OpenHitAsync(NominatedWorld world, Guid party)
    {
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party, [ScreeningHttp.Entry()]);
        return ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .Single().GetProperty("id").GetGuid();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task AnOpenHit_HoldsTheApproval_WhateverTheTenantsSetting(bool approvalWaits)
    {
        var (world, party) = await SubmittedWorldAsync(approvalWaits);
        await OpenHitAsync(world, party);

        await ShouldBeNotScreened(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        (await DecisionHttp.StoredRecordAsync(world.Customer.PublicId))!.Status.ToString().ShouldBe("Submitted");
    }

    [Test]
    public async Task AHitProposedAsNotAMatch_HoldsTheApproval()
    {
        var (world, party) = await SubmittedWorldAsync();
        var hit = await OpenHitAsync(world, party);
        var item = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).Single();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
            ScreeningHttp.HitPath(world.Customer.PublicId, hit, "dismiss"), world.TenantAdmin.AccessToken,
            new { note = "Born 1961.", rowVersion = item.GetProperty("rowVersion").GetString() }));

        await ShouldBeNotScreened(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task NoAnswer_HoldsTheApproval_WhileTheTenantWaits_AlsoWithAScreeningThatWaits()
    {
        var (world, _) = await SubmittedWorldAsync();

        await ShouldBeNotScreened(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        await ScreeningHttp.AddPendingAsync(world.Customer.PublicId);
        await ShouldBeNotScreened(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task NoAnswer_LetsTheApprovalThrough_WhenTheTenantDoesNotWait_AndTheDecisionKeepsNotScreened()
    {
        var (world, _) = await SubmittedWorldAsync(approvalWaits: false);

        await DecisionHttp.ShouldBeNoContent(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        (await DecisionAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("screened").GetBoolean().ShouldBeFalse();
        (await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId))
            .GetProperty("approved").GetProperty("decision").GetProperty("screened").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AnOwnSearch_LetsTheApprovalThrough_AndTheDecisionKeepsScreened()
    {
        var (world, party) = await SubmittedWorldAsync();
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);

        await DecisionHttp.ShouldBeNoContent(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        (await DecisionAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("screened").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ADecidedHit_LetsTheApprovalThrough()
    {
        var (world, party) = await SubmittedWorldAsync();
        var hit = await OpenHitAsync(world, party);
        var item = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).Single();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
            ScreeningHttp.HitPath(world.Customer.PublicId, hit, "dismiss"), world.TenantAdmin.AccessToken,
            new { note = "Born 1961, our customer 1984.", rowVersion = item.GetProperty("rowVersion").GetString() }));
        item = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).Single();
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
            ScreeningHttp.HitPath(world.Customer.PublicId, hit, "confirm"), world.SecondTenantAdmin.AccessToken,
            new { rowVersion = item.GetProperty("rowVersion").GetString() }));

        await DecisionHttp.ShouldBeNoContent(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
    }

    [Test]
    public async Task ARecordInPreparation_IsRefusedAtStatus_BeforeTheHold()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();

        var response = await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe(["Status"]);
    }

    [Test]
    public async Task TheFourEyesRule_IsRefusedBeforeTheHold()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await DecisionHttp.SubmitAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await OpenHitAsync(world, party);

        (await EvidenceHttp.ErrorKeysAsync(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)))
            .ShouldBe(["Status"]);
    }

    [Test]
    public async Task ADeclineAndAReturn_AreNotHeld_AndTheDeclineKeepsNotScreened()
    {
        var (world, party) = await SubmittedWorldAsync();
        await OpenHitAsync(world, party);

        await DecisionHttp.ReturnAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.DeclineAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await DecisionAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("screened").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ALaterHit_LeavesWhatTheDecisionKept()
    {
        var (world, party) = await SubmittedWorldAsync();
        await ScreeningHttp.OwnSearchAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, party);
        await DecisionHttp.ShouldBeNoContent(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        await OpenHitAsync(world, party);

        (await DecisionAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("screened").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ADecisionFromBeforeTheSlice_ReadsScreenedNull()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);

        (await DecisionAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("screened").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    private const string LevelMessage =
        "A match as a politically exposed person needs the level Enhanced with the circumstance PoliticallyExposedPerson. Return the record so that it is prepared so.";

    /// <summary>An own search by Tess that found an entry of <paramref name="kind"/>, which Tess marks as a match.</summary>
    private static async Task MatchAsync(NominatedWorld world, Guid party, string kind = "PoliticallyExposedPerson")
    {
        var customer = world.Customer.PublicId;
        var token = world.TenantAdmin.AccessToken;
        await ScreeningHttp.OwnSearchAsync(token, customer, party, [ScreeningHttp.Entry(kind)]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer)).Single(item => item.GetProperty("status").GetString() == "Open");
        await DecisionHttp.ShouldBeNoContent(await DueDiligenceHttp.Send(HttpMethod.Post,
            ScreeningHttp.HitPath(customer, hit.GetProperty("id").GetGuid(), "match"), token,
            new { note = "The entry is our customer.", rowVersion = hit.GetProperty("rowVersion").GetString() }));
    }

    private static async Task<HttpResponseMessage> ApproveWithAsync(NominatedWorld world, Dictionary<string, object?> body)
    {
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));
        return await DueDiligenceHttp.Send(
            HttpMethod.Post, DecisionHttp.ActionPath(world.Customer.PublicId, "approve"), world.TenantAdmin.AccessToken, body);
    }

    [Test]
    public async Task AMatchAsAPoliticallyExposedPerson_RefusesAnApprovalAtTheStandardLevel()
    {
        var (world, party) = await SubmittedWorldAsync();
        await MatchAsync(world, party);

        (await DecisionHttp.ErrorsAtAsync(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId), "Level"))
            .ShouldBe([LevelMessage]);
    }

    [Test]
    public async Task AMatchAsAPoliticallyExposedPerson_RefusesAnEnhancedApprovalWithoutTheCircumstance()
    {
        var enhanced = await EnhancedHttp.SubmittedWorldAsync();
        await MatchAsync(enhanced.World, enhanced.Party);

        (await DecisionHttp.ErrorsAtAsync(await ApproveWithAsync(enhanced.World, EnhancedHttp.ApproveBody()), "Level"))
            .ShouldBe([LevelMessage]);
    }

    [Test]
    public async Task AMatchAsAPoliticallyExposedPerson_IsApprovedAtTheEnhancedLevelWithTheCircumstance_AndTheDecisionKeepsTheIndicator()
    {
        var enhanced = await EnhancedHttp.SubmittedWorldAsync(circumstances: ["PoliticallyExposedPerson"]);
        await MatchAsync(enhanced.World, enhanced.Party);

        await DecisionHttp.ShouldBeNoContent(await ApproveWithAsync(enhanced.World, EnhancedHttp.ApproveBody()));

        var decision = await DecisionAsync(enhanced.World.TenantAdmin.AccessToken, enhanced.World.Customer.PublicId);
        EnhancedHttp.Names(decision.GetProperty("indicators")).ShouldContain("PoliticallyExposedPersonMatch");
        decision.GetProperty("screened").GetBoolean().ShouldBeTrue();
        var seenByAnn = await DecisionAsync(enhanced.World.AdviserToken.AccessToken, enhanced.World.Customer.PublicId);
        EnhancedHttp.Names(seenByAnn.GetProperty("indicators")).ShouldNotContain("PoliticallyExposedPersonMatch");
    }

    [Test]
    public async Task TheLevelOfAMatch_IsRefusedBeforeTheStatus()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        await MatchAsync(world, party);

        (await DecisionHttp.ErrorsAtAsync(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId), "Level"))
            .ShouldBe([LevelMessage]);
    }

    [Test]
    public async Task AMatchOnASanctionsList_NeedsNoLevel_AndDoesNotRefuseTheApproval()
    {
        var (world, party) = await SubmittedWorldAsync();
        await MatchAsync(world, party, "Sanctions");

        await DecisionHttp.ShouldBeNoContent(await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId));

        var decision = await DecisionAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        EnhancedHttp.Names(decision.GetProperty("indicators")).ShouldBe(["SanctionsMatch"]);
    }

    [Test]
    public async Task TheTwoIndicators_AreReadByATenantAdmin_AndNotByAnAdviser()
    {
        var (world, party) = await SubmittedWorldAsync();
        await MatchAsync(world, party);
        await MatchAsync(world, party, "Sanctions");

        EnhancedHttp.Names((await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("indicators"))
            .ShouldBe(["PoliticallyExposedPersonMatch", "SanctionsMatch"]);
        EnhancedHttp.Names((await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).GetProperty("indicators"))
            .ShouldBeEmpty();
    }
}
