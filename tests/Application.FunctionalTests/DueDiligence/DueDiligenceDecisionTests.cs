using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DecisionHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-decision R1, R8, R15 to R22, R25: approve and decline, the four-eyes rule, the level and the
/// rating, and what a decided submission keeps.</summary>
[Parallelizable]
public class DueDiligenceDecisionTests : TestBase
{
    [Test]
    public async Task Approve_ByATenantAdmin_KeepsTheDecision_TheRating_AndTheAdviserOfThatDay()
    {
        var (world, _, verification) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, note: " Seen in person. ");

        var record = (await StoredRecordAsync(world.Customer.PublicId))!;
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved);
        record.ChangeStatus.ShouldBeNull();
        var approved = record.ApprovedSubmission!;
        approved.Number.ShouldBe(1);
        approved.DecidedByName.ShouldBe("Tess Admin");
        approved.DecidedAt.ShouldNotBeNull();
        approved.DecisionNote.ShouldBe("Seen in person.");
        approved.Level.ShouldBe(DueDiligenceLevel.Standard);
        approved.RiskRating.ShouldBe(new RiskRating("Low", RiskBand.Low));
        approved.RiskRatingReason.ShouldBe(RatingReason);
        approved.AdviserUserId.ShouldBe(world.Adviser.Id);
        approved.AdviserName.ShouldBe(world.Adviser.Name);
        approved.SubmittedByName.ShouldBe(world.Adviser.Name);
        approved.RestsOn.Select(row => row.VerificationId).ShouldBe([await VerificationIdAsync(verification)]);
    }

    [Test]
    public async Task Approve_AndDecline_ByAnAdviser_Are403()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "approve", ApproveBody()))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "decline", new() { ["note"] = "No." }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
    }

    [Test]
    public async Task Approve_AndDecline_ByTheSubmitter_AreRefused_AndASecondTenantAdminApproves()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ErrorsAtAsync(await PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", ApproveBody()), "Status"))
            .ShouldBe([DueDiligenceRecord.FourEyesMessage]);
        (await ErrorsAtAsync(
                await PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "decline", new() { ["note"] = "No." }), "Status"))
            .ShouldBe([DueDiligenceRecord.FourEyesMessage]);

        await ApproveAsync(world.SecondTenantAdmin.AccessToken, world.Customer.PublicId);

        (await StoredRecordAsync(world.Customer.PublicId))!.ApprovedSubmission!.DecidedByName.ShouldBe("Tia Admin");
    }

    [Test]
    public async Task ARatingNotOnTheList_IsRefused_AndOneInAnotherCase_IsKeptAsTheListHasIt()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ErrorsAtAsync(
                await PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", ApproveBody("Extreme")),
                "RiskRating"))
            .ShouldBe(["RiskRating must be a risk rating of the firm."]);

        await ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "  mEDIUM ");

        (await StoredRecordAsync(world.Customer.PublicId))!.ApprovedSubmission!.RiskRating
            .ShouldBe(new RiskRating("Medium", RiskBand.Medium));
    }

    [TestCase(null, "Level must be Standard or Enhanced.")]
    [TestCase("Simplified", "Level must be Standard or Enhanced.")]
    [TestCase("standard", "Level must be Standard or Enhanced.")]
    [TestCase("Enhanced", "Level must be Standard, the level the record was prepared at.")]
    public async Task ALevelThatIsNotTheLevelOfTheSubmission_IsRefusedAtLevel(string? level, string message)
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var body = ApproveBody();
        body["level"] = level;

        (await ErrorsAtAsync(await PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", body), "Level"))
            .ShouldBe([message]);
    }

    [Test]
    public async Task Approve_WithoutAReason_IsRefusedAtRiskRatingReason()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var body = ApproveBody();
        body["riskRatingReason"] = " ";

        (await ErrorsAtAsync(await PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", body), "RiskRatingReason"))
            .ShouldNotBeEmpty();
    }

    [Test]
    public async Task Approve_InPreparation_IsRefusedAtTheStatus_AndForACustomerWithNoRecord_Too()
    {
        var (world, _, _) = await ReadyWorldAsync();

        (await ErrorsAtAsync(await PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", ApproveBody()), "Status"))
            .ShouldBe(["The record is in preparation and cannot be approved."]);

        var body = ApproveBody();
        body["rowVersion"] = "AAAAAAAAAAA=";
        (await ErrorsAtAsync(await PostAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, "approve", body), "Status"))
            .ShouldBe([DueDiligenceRecord.NoRecordMessage]);
    }

    [Test]
    public async Task Decline_KeepsTheNote_AndNoRating()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await DeclineAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, " The source of funds is not shown. ");

        var record = (await StoredRecordAsync(world.Customer.PublicId))!;
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Declined);
        record.ApprovedSubmission.ShouldBeNull();
        var declined = record.CurrentSubmission;
        declined.DecisionNote.ShouldBe("The source of funds is not shown.");
        declined.RiskRating.ShouldBeNull();
        declined.Level.ShouldBeNull();
        declined.AdviserName.ShouldBe(world.Adviser.Name);
    }

    [TestCase(null)]
    [TestCase("")]
    public async Task Decline_WithoutANote_IsRefusedAtNote(string? note)
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ErrorsAtAsync(
                await PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "decline", new() { ["note"] = note }), "Note"))
            .ShouldNotBeEmpty();
        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
    }

    [Test]
    public async Task AfterAnApproval_ThePutIsRefused_AndAVerificationIsRecorded_AndNamesTheApprovedSubmission()
    {
        var (world, party, _) = await ApprovedWorldAsync();
        var token = world.AdviserToken.AccessToken;

        var body = DueDiligenceHttp.Body(DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId)));
        (await ErrorsAtAsync(await DueDiligenceHttp.PutAsync(token, world.Customer.PublicId, body), "Status"))
            .ShouldBe(["The record is approved. Start a new submission to change it."]);

        var licence = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, EvidenceHttp.CertifiedLicence());
        await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, EvidenceHttp.InPerson(licence));
    }

    [Test]
    public async Task AChangeOfTheTenantsList_LeavesTheApproval()
    {
        var (world, _, _) = await ApprovedWorldAsync();
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var tenant = await TenantHttp.Send(HttpMethod.Get, $"/tenants/{world.Tenant.PublicId}", system);
        var rowVersion = (await EvidenceHttp.ReadAsync(tenant)).GetProperty("rowVersion").GetString();

        var update = await TenantHttp.Send(HttpMethod.Put, $"/tenants/{world.Tenant.PublicId}", system, new
        {
            name = world.Tenant.Name,
            riskRatings = new[] { new { name = "Standard", band = "Medium" } },
            rowVersion
        });

        update.StatusCode.ShouldBe(HttpStatusCode.NoContent, await update.Content.ReadAsStringAsync());
        (await StoredRecordAsync(world.Customer.PublicId))!.ApprovedSubmission!.RiskRating
            .ShouldBe(new RiskRating("Low", RiskBand.Low));
    }

    [Test]
    public async Task ASystemAdmin_AndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, _, _) = await ReadyWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        foreach (var action in new[] { "approve", "decline" })
        {
            var path = ActionPath(world.Customer.PublicId, action);
            (await DueDiligenceHttp.Send(HttpMethod.Post, path, system.AccessToken, new { })).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden, action);
            (await DueDiligenceHttp.Send(HttpMethod.Post, path, world.CustomerToken.AccessToken, new { })).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden, action);
            (await DueDiligenceHttp.Send(HttpMethod.Post, path, null, new { })).StatusCode
                .ShouldBe(HttpStatusCode.Unauthorized, action);
        }
    }

    [Test]
    public async Task ATenantAdminOfAnotherTenant_Gets404_AndNothingChanges()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var south = await NominatedBankAccounts.NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var rowVersion = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId));
        var approve = ApproveBody();
        approve["rowVersion"] = rowVersion;

        (await DueDiligenceHttp.Send(HttpMethod.Post, ActionPath(world.Customer.PublicId, "approve"), south.TenantAdmin.AccessToken, approve))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(
                HttpMethod.Post, ActionPath(world.Customer.PublicId, "decline"), south.TenantAdmin.AccessToken,
                new { note = "No.", rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
    }
}
