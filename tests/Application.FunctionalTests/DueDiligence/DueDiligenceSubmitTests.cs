using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DecisionHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-decision R1, R6 to R10, R13: submit, return, and what a submitted record refuses.</summary>
[Parallelizable]
public class DueDiligenceSubmitTests : TestBase
{
    [Test]
    public async Task Submit_AReadyRecord_IsSubmitted_KeepsWhoAndWhatItRestsOn()
    {
        var (world, _, verification) = await ReadyWorldAsync();

        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var record = (await StoredRecordAsync(world.Customer.PublicId))!;
        record.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
        var submission = record.CurrentSubmission;
        submission.Status.ShouldBe(DueDiligenceSubmissionStatus.Submitted);
        submission.SubmittedByUserId.ShouldBe(world.Adviser.Id);
        submission.SubmittedByName.ShouldBe(world.Adviser.Name);
        submission.SubmittedAt.ShouldNotBeNull();
        submission.RestsOn.Select(row => row.VerificationId).ShouldBe([await VerificationIdAsync(verification)]);
    }

    [Test]
    public async Task Submit_WithAnItemMissing_IsNotReady_AndNothingChanges()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, EvidenceHttp.InPerson(passport));
        var body = DueDiligenceHttp.Body();
        DueDiligenceHttp.RelationshipOf(body)["purpose"] = null;
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId, body);

        var response = await PostAsync(token, world.Customer.PublicId, "submit");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await EvidenceHttp.CodeAsync(response)).ShouldBe("due_diligence_not_ready");
        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
    }

    [Test]
    public async Task Submit_WithAParticularUnverified_IsNotReady()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var token = world.AdviserToken.AccessToken;
        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party);
        var onlyTheDateOfBirth = EvidenceHttp.InPerson(passport);
        onlyTheDateOfBirth["verifies"] = new[] { "DateOfBirth" };
        await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, onlyTheDateOfBirth);

        var response = await PostAsync(token, world.Customer.PublicId, "submit");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await EvidenceHttp.CodeAsync(response)).ShouldBe("due_diligence_not_ready");
    }

    [Test]
    public async Task ACustomerWithNoRecord_IsNotReadyToSubmit_AndCannotBeReturned()
    {
        var world = await NominatedBankAccounts.NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;

        var submit = await PostAsync(token, world.Customer.PublicId, "submit", new() { ["rowVersion"] = "AAAAAAAAAAA=" });
        submit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await EvidenceHttp.CodeAsync(submit)).ShouldBe("due_diligence_not_ready");

        var returned = await PostAsync(
            token, world.Customer.PublicId, "return", new() { ["note"] = "Note.", ["rowVersion"] = "AAAAAAAAAAA=" });
        (await ErrorsAtAsync(returned, "Status")).ShouldBe([DueDiligenceRecord.NoRecordMessage]);
        (await StoredRecordAsync(world.Customer.PublicId)).ShouldBeNull();
    }

    [Test]
    public async Task WhileSubmitted_ThePutAndTheVerifications_AreRefused_ButADocumentAndACopyAreTaken()
    {
        var (world, party, verification) = await ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;
        await SubmitAsync(token, world.Customer.PublicId);

        var body = DueDiligenceHttp.Body(DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(token, world.Customer.PublicId)));
        (await ErrorsAtAsync(await DueDiligenceHttp.PutAsync(token, world.Customer.PublicId, body), "Status"))
            .ShouldBe([DueDiligenceRecord.SubmittedWriteMessage]);

        var passport = await EvidenceHttp.AddDocumentAsync(token, world.Customer.PublicId, party, EvidenceHttp.Passport("LM111111"));
        await EvidenceHttp.AddCopyAsync(token, world.Customer.PublicId, passport);
        (await ErrorsAtAsync(
                await EvidenceHttp.PostVerificationAsync(token, world.Customer.PublicId, party, EvidenceHttp.InPerson(passport)),
                "Status"))
            .ShouldBe([DueDiligenceRecord.SubmittedEvidenceMessage]);
        (await ErrorsAtAsync(await EvidenceHttp.WithdrawAsync(token, world.Customer.PublicId, verification), "Status"))
            .ShouldBe([DueDiligenceRecord.SubmittedEvidenceMessage]);
    }

    [Test]
    public async Task Submit_Twice_IsRefusedAtTheStatus()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var again = await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "submit");

        (await ErrorsAtAsync(again, "Status")).ShouldBe(["The record is submitted and cannot be submitted."]);
    }

    [Test]
    public async Task Return_BySubmitter_KeepsTheNote_ClearsTheSubmit_AndTheRecordCanBeWrittenAgain()
    {
        var (world, _, _) = await ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;
        await SubmitAsync(token, world.Customer.PublicId);

        await ReturnAsync(token, world.Customer.PublicId, "  Taking it back to fix the address. ");

        var submission = (await StoredRecordAsync(world.Customer.PublicId))!.CurrentSubmission;
        submission.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
        submission.ReturnNote.ShouldBe("Taking it back to fix the address.");
        submission.ReturnedByUserId.ShouldBe(world.Adviser.Id);
        submission.SubmittedByUserId.ShouldBeNull();
        submission.RestsOn.ShouldBeEmpty();
        await DueDiligenceHttp.SaveAsync(token, world.Customer.PublicId);
    }

    [Test]
    public async Task Return_ByATenantAdmin_IsAllowed()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await ReturnAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
    }

    [Test]
    public async Task Return_InPreparation_IsRefusedAtTheStatus()
    {
        var (world, _, _) = await ReadyWorldAsync();

        var response = await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "return", new() { ["note"] = "Note." });

        (await ErrorsAtAsync(response, "Status")).ShouldBe(["The record is in preparation and cannot be returned."]);
    }

    [TestCase(null)]
    [TestCase("   ")]
    public async Task Return_WithoutANote_IsRefusedAtNote(string? note)
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var response = await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "return", new() { ["note"] = note });

        (await ErrorsAtAsync(response, "Note")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Return_WithANoteOf1001_IsRefusedAtNote()
    {
        var (world, _, _) = await ReadyWorldAsync();
        await SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var response = await PostAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, "return", new() { ["note"] = new string('n', 1001) });

        (await ErrorsAtAsync(response, "Note")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task Submit_WithoutARowVersion_IsRefusedAtRowVersion_AndAStaleOneIs409()
    {
        var (world, _, _) = await ReadyWorldAsync();
        var token = world.AdviserToken.AccessToken;

        var missing = await DueDiligenceHttp.Send(HttpMethod.Post, ActionPath(world.Customer.PublicId, "submit"), token, new { });
        (await ErrorsAtAsync(missing, "RowVersion")).ShouldNotBeEmpty();

        var stale = await PostAsync(token, world.Customer.PublicId, "submit", new() { ["rowVersion"] = DueDiligenceHttp.StaleRowVersion });
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await EvidenceHttp.CodeAsync(stale)).ShouldBe("stale_row_version");
        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
    }

    [Test]
    public async Task Submit_WithAFieldItsRuleDoesNotName_Is400()
    {
        var (world, _, _) = await ReadyWorldAsync();

        var response = await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "submit", new() { ["note"] = "Extra." });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
    }

    [Test]
    public async Task AnotherAdvisersCustomer_Is404()
    {
        var (world, _, _) = await ReadyWorldAsync();

        var response = await DueDiligenceHttp.Send(
            HttpMethod.Post, ActionPath(world.OtherCustomer.PublicId, "submit"), world.AdviserToken.AccessToken,
            new { rowVersion = DueDiligenceHttp.StaleRowVersion });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ASystemAdmin_AndACustomer_Get403_AndNoBearerIs401()
    {
        var (world, _, _) = await ReadyWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        foreach (var action in new[] { "submit", "return" })
        {
            var path = ActionPath(world.Customer.PublicId, action);
            object body = action == "submit"
                ? new { rowVersion = DueDiligenceHttp.StaleRowVersion }
                : new { note = "Note.", rowVersion = DueDiligenceHttp.StaleRowVersion };
            (await DueDiligenceHttp.Send(HttpMethod.Post, path, system.AccessToken, body)).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden, action);
            (await DueDiligenceHttp.Send(HttpMethod.Post, path, world.CustomerToken.AccessToken, body)).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden, action);
            (await DueDiligenceHttp.Send(HttpMethod.Post, path, null, body)).StatusCode
                .ShouldBe(HttpStatusCode.Unauthorized, action);
        }
    }

    [Test]
    public async Task ACustomerOfAnotherTenant_Is404_AndNothingChanges()
    {
        var (world, _, _) = await ReadyWorldAsync();
        var south = await NominatedBankAccounts.NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var rowVersion = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId));

        foreach (var action in new[] { "submit", "return" })
        {
            (await DueDiligenceHttp.Send(
                    HttpMethod.Post, ActionPath(world.Customer.PublicId, action), south.TenantAdmin.AccessToken,
                    action == "submit" ? new { rowVersion } : new { note = "Note.", rowVersion }))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound, action);
        }

        (await StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.InPreparation);
    }
}
