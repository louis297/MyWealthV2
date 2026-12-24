using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R26 and R27: an assessment that was wrong is withdrawn once, with a note, and is never current
/// again.</summary>
[Parallelizable]
public class WithdrawRiskProfileAssessmentTests : TestBase
{
    [Test]
    public async Task AWithdrawnAssessment_StaysOnTheFile_AndTheOneBeforeItIsCurrent()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var before = await RecordAsync(token, customer, AssessmentBody(Riley, statedOn: "2026-12-19"));
        var wrong = await RecordAsync(token, customer, AssessmentBody(Kiri, "Balanced", "Agreed.", "By phone."));
        var recorded = await GetAsync(token, AssessmentPath(customer, wrong));

        // The person who withdraws is not the one who recorded it.
        await WithdrawAsync(world.TenantAdmin.AccessToken, customer, wrong, "  Recorded for the wrong Customer. ")
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var item = await GetAsync(token, AssessmentPath(customer, wrong));
        item.GetProperty("current").GetBoolean().ShouldBeFalse();
        var withdrawn = item.GetProperty("withdrawn");
        withdrawn.GetProperty("by").GetProperty("name").GetString().ShouldBe("Tess Admin");
        withdrawn.GetProperty("at").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        withdrawn.GetProperty("note").GetString().ShouldBe("Recorded for the wrong Customer.");
        foreach (var field in recorded.EnumerateObject().Where(field => field.Name is not ("current" or "withdrawn")))
        {
            item.GetProperty(field.Name).GetRawText().ShouldBe(field.Value.GetRawText(), field.Name);
        }

        var profile = await GetAsync(token, Path(customer));
        profile.GetProperty("current").GetProperty("id").GetGuid().ShouldBe(before);
        profile.GetProperty("assessments").EnumerateArray()
            .Select(line => (line.GetProperty("id").GetGuid(), line.GetProperty("withdrawn").GetBoolean(), line.GetProperty("current").GetBoolean()))
            .ShouldBe([(wrong, true, false), (before, false, true)]);
    }

    [Test]
    public async Task AnAssessmentOfAnEarlierVersion_IsWithdrawn_AndRecordedAgainOnThatVersion()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var wrong = await RecordAsync(token, customer, AssessmentBody(Riley));
        await WriteVersionAsync(world.Tenant.PublicId);
        await WithdrawAsync(token, customer, wrong, "One answer was entered wrongly.").ShouldBeAsync(HttpStatusCode.NoContent);

        var again = await RecordAsync(token, customer, AssessmentBody(Kiri));

        var profile = await GetAsync(token, Path(customer));
        profile.GetProperty("currentQuestionnaireVersion").GetInt32().ShouldBe(2);
        var current = profile.GetProperty("current");
        current.GetProperty("id").GetGuid().ShouldBe(again);
        current.GetProperty("questionnaireVersion").GetInt32().ShouldBe(1);
        current.GetProperty("profile").GetString().ShouldBe("Conservative");
    }

    [Test]
    public async Task WithEveryAssessmentWithdrawn_ThereIsNoCurrentOne()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var id = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley));

        await WithdrawAsync(token, world.Customer.PublicId, id, "Twice.").ShouldBeAsync(HttpStatusCode.NoContent);

        var profile = await GetAsync(token, Path(world.Customer.PublicId));
        profile.GetProperty("current").ValueKind.ShouldBe(JsonValueKind.Null);
        profile.GetProperty("assessments").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task ASecondWithdrawal_AndTheLoserOfTwoAtOnce_Return400_AtStatus()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var id = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley));

        var responses = await Task.WhenAll(
            WithdrawAsync(token, world.Customer.PublicId, id, "One."),
            WithdrawAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, id, "Two."));

        responses.Select(response => (int)response.StatusCode).Order().ShouldBe([204, 400]);
        var note = (await StoredAsync(world.Customer.Id)).ShouldHaveSingleItem().WithdrawalNote;
        foreach (var refused in new[]
                 {
                     responses.Single(response => response.StatusCode == HttpStatusCode.BadRequest),
                     await WithdrawAsync(token, world.Customer.PublicId, id, "Three.")
                 })
        {
            var errors = await CustodialHttp.ErrorsAsync(refused);
            errors.Keys.ShouldBe(["Status"]);
            errors["Status"].ShouldBe(["The assessment is withdrawn already."]);
        }

        (await StoredAsync(world.Customer.Id)).ShouldHaveSingleItem().WithdrawalNote.ShouldBe(note);
    }

    [Test]
    public async Task ANote_IsRequired_AndAtMost1000Characters_AndNoOtherFieldIsTaken()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var id = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley));

        foreach (var note in new[] { null, "", "   ", new string('x', 1001) })
        {
            (await CustodialHttp.ErrorsAsync(await WithdrawAsync(token, world.Customer.PublicId, id, note)))
                ["Note"].ShouldBe(["Note is required and must be at most 1000 characters."]);
        }

        await Send(HttpMethod.Post, WithdrawPath(world.Customer.PublicId, id), token, new { note = "Twice.", assessmentId = id })
            .ShouldBeAsync(HttpStatusCode.BadRequest);
        (await StoredAsync(world.Customer.Id)).ShouldHaveSingleItem().IsWithdrawn.ShouldBeFalse();
        await WithdrawAsync(token, world.Customer.PublicId, id, new string('x', 1000)).ShouldBeAsync(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task WhoDoesNotRecord_DoesNotWithdraw_AndWhatTheCallerDoesNotSee_Is404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);
        var system = await AccountHttp.SignInSystemAdmin();
        var id = await RecordAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, AssessmentBody(Riley));
        var customer = north.OtherCustomer.PublicId;

        foreach (var token in new[] { officer, north.OtherCustomerToken.AccessToken, system.AccessToken })
        {
            await WithdrawAsync(token, customer, id, "No.").ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        await WithdrawAsync(null, customer, id, "No.").ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var (token, customerId, assessmentId) in new[]
                 {
                     (north.AdviserToken.AccessToken, customer, id),
                     (north.AdviserToken.AccessToken, north.Customer.PublicId, id),
                     (south.TenantAdmin.AccessToken, customer, id),
                     (south.TenantAdmin.AccessToken, south.Customer.PublicId, id),
                     (north.TenantAdmin.AccessToken, customer, Guid.NewGuid())
                 })
        {
            await WithdrawAsync(token, customerId, assessmentId, "No.").ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await StoredAsync(north.OtherCustomer.Id)).ShouldHaveSingleItem().IsWithdrawn.ShouldBeFalse();
    }

    private static Task<HttpResponseMessage> WithdrawAsync(string? token, Guid customerId, Guid assessmentId, string? note) =>
        Send(HttpMethod.Post, WithdrawPath(customerId, assessmentId), token, new { note });
}
