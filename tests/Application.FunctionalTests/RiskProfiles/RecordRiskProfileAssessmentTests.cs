using System.Net;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R2 to R4, R7 and R21 to R25: who records an assessment, what is stored and what is refused.</summary>
[Parallelizable]
public class RecordRiskProfileAssessmentTests : TestBase
{
    private const string Reason = "Kiri will spend this money over twenty years or more.";

    [Test]
    public async Task TheFirstAssessment_OnTheStartingQuestionnaire_StoresVersion1_AndTheAssessmentWhole()
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Riley));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var stored = (await StoredAsync(world.Customer.Id)).ShouldHaveSingleItem();
        response.Headers.Location!.ToString().ShouldEndWith(AssessmentPath(world.Customer.PublicId, stored.PublicId));
        (await response.Content.ReadAsStringAsync()).ShouldBe($$"""{"id":"{{stored.PublicId}}"}""");
        (stored.TenantId, stored.RecordedByUserId, stored.StatedOn).ShouldBe(
            (world.Tenant.Id, world.Adviser.Id, DateOnly.Parse(Day)));
        stored.RecordedAt.ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        (stored.Version.Number, stored.Version.Name, stored.Version.Questions.Count).ShouldBe((1, "Starting example", 10));
        (stored.Score, stored.ScoreProfile.Name, stored.Ceiling?.Name, stored.WorkedOutProfile.Name, stored.Profile.Name)
            .ShouldBe((19, "Growth", null, "Growth", "Growth"));
        (stored.Reason, stored.Note, stored.IsWithdrawn).ShouldBe((null, null, false));
        stored.AnswersInOrder().Select(row => row.Answer.Number).ShouldBe(Riley);

        // A second equal request records a second assessment, on the same row of version 1.
        await RecordAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, AssessmentBody(Riley));
        (await StoredAsync(world.Customer.Id)).Select(row => row.VersionId).Distinct().ShouldHaveSingleItem();
        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task AnotherProfile_IsSetWithAReason_AboveTheCeilingToo()
    {
        var world = await NominatedWorld.CreateAsync();

        await RecordAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Kiri, " bALANCED ", $" {Reason} ", " By phone. "));

        var stored = (await StoredAsync(world.Customer.Id)).ShouldHaveSingleItem();
        (stored.Ceiling?.Name, stored.WorkedOutProfile.Name, stored.Profile.Name).ShouldBe(("Conservative", "Conservative", "Balanced"));
        (stored.Reason, stored.Note).ShouldBe((Reason, "By phone."));
    }

    [Test]
    public async Task TwoFirstAssessmentsAtOnce_AreBothStored_OnOneVersion1()
    {
        var world = await NominatedWorld.CreateAsync();

        var responses = await Task.WhenAll(
            PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, AssessmentBody(Riley)),
            PostAsync(world.SecondTenantAdmin.AccessToken, world.OtherCustomer.PublicId, AssessmentBody(Kiri)));

        responses.ShouldAllBe(response => response.StatusCode == HttpStatusCode.Created);
        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task ARefusedValue_Returns400_AtItsKey_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var cases = new (string[] Keys, Action<JsonObject> Change)[]
        {
            (["QuestionnaireVersion"], body => body.Remove("questionnaireVersion")),
            (["QuestionnaireVersion"], body => body["questionnaireVersion"] = 2),
            (["StatedOn"], body => body.Remove("statedOn")),
            (["StatedOn"], body => body["statedOn"] = "20/12/2026"),
            (["Answers"], body => body.Remove("answers")),
            (["Answers"], body => body["answers"]!.AsArray().RemoveAt(9)),
            (["Answers"], body => body["answers"]![1]!["question"] = 1),
            (["Answers"], body => body["answers"]![9]!["answer"] = 4),
            (["Profile"], body => body["profile"] = "Cautious"),
            (["Reason"], body => body["profile"] = "Balanced"),
            (["Reason"], body => body["reason"] = Reason),
            (["Note"], body => body["note"] = new string('x', 1001)),
            (["QuestionnaireVersion", "StatedOn"], body => body.Clear())
        };

        foreach (var (keys, change) in cases)
        {
            var body = AssessmentBody(Kiri);
            change(body);
            (await CustodialHttp.ErrorsAsync(await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body))).Keys
                .ShouldBe(keys, ignoreOrder: true);
        }

        foreach (var field in new[] { "tenantId", "customerId", "score", "workedOutProfile" })
        {
            var body = AssessmentBody(Kiri);
            body[field] = null;
            await PostAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body).ShouldBeAsync(HttpStatusCode.BadRequest);
        }

        (await StoredAsync(world.Customer.Id)).ShouldBeEmpty();
        (await StoredVersionsAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AnEarlierVersion_TakesAnswersGivenUpToTheDayTheNextOneWasWritten_AndNoneAfter()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await WriteVersionAsync(world.Tenant.PublicId);

        // Version 2 was written at 09:00 on 10 December in New Zealand, which is 20:00 on the 9th in UTC.
        await WrittenAtAsync(world.Tenant.Id, 2, new DateTimeOffset(2026, 12, 9, 20, 0, 0, TimeSpan.Zero));

        foreach (var day in new[] { "2026-12-11", Day })
        {
            (await CustodialHttp.ErrorsAsync(await PostAsync(token, customer, AssessmentBody(Riley, statedOn: day))))
                ["QuestionnaireVersion"].ShouldBe([QuestionnaireVersionMessage]);
        }

        (await StoredAsync(world.Customer.Id)).ShouldBeEmpty();

        // The day of the write and every day before it: the answers were given while version 1 was the firm's questionnaire.
        await RecordAsync(token, customer, AssessmentBody(Riley, statedOn: "2026-12-10"));
        await RecordAsync(token, customer, AssessmentBody(Kiri, statedOn: "2025-03-01"));
        var stored = await StoredAsync(world.Customer.Id);
        stored.Select(row => (row.Version.Number, row.Score, row.WorkedOutProfile.Name))
            .ShouldBe([(1, 19, "Growth"), (1, 21, "Conservative")]);

        // The current version takes any day. Aggressive has no ScoreFrom: a person may set it with a reason.
        var body = AssessmentBody([3, 2], "Aggressive", Reason);
        body["questionnaireVersion"] = 2;
        await RecordAsync(token, customer, body);
        (await StoredAsync(world.Customer.Id))[2].Version.Number.ShouldBe(2);

        foreach (var number in new[] { 0, 3 })
        {
            body["questionnaireVersion"] = number;
            (await CustodialHttp.ErrorsAsync(await PostAsync(token, customer, body)))
                ["QuestionnaireVersion"].ShouldBe([QuestionnaireVersionMessage]);
        }
    }

    [Test]
    public async Task TheDayAVersionTakes_IsThatOfTheVersionAfterIt_NotOfTheCurrentOne()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await WriteVersionAsync(world.Tenant.PublicId);
        await WriteVersionAsync(world.Tenant.PublicId, replaces: 2);
        await WrittenAtAsync(world.Tenant.Id, 2, new DateTimeOffset(2026, 11, 1, 3, 0, 0, TimeSpan.Zero));
        await WrittenAtAsync(world.Tenant.Id, 3, new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));

        // Answers of 15 November were given while version 2 was the firm's questionnaire.
        (await CustodialHttp.ErrorsAsync(await PostAsync(token, customer, AssessmentBody(Riley, statedOn: "2026-11-15"))))
            ["QuestionnaireVersion"].ShouldBe([QuestionnaireVersionMessage]);
        var body = AssessmentBody([3, 2], statedOn: "2026-11-15");
        body["questionnaireVersion"] = 2;
        await RecordAsync(token, customer, body);

        (await StoredAsync(world.Customer.Id)).ShouldHaveSingleItem().Version.Number.ShouldBe(2);
    }

    [Test]
    public async Task ADisabledCustomer_AndARestrictedOne_AreRecordedAsAnyOther()
    {
        var world = await NominatedWorld.CreateAsync();
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, true);
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);

        await RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Riley));
        await RecordAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, AssessmentBody(Riley));
    }

    [Test]
    public async Task WhoDoesNotRecord_Gets403Or401_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { officer, world.CustomerToken.AccessToken, system.AccessToken })
        {
            await PostAsync(token, world.Customer.PublicId, AssessmentBody(Riley)).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        await PostAsync(null, world.Customer.PublicId, AssessmentBody(Riley)).ShouldBeAsync(HttpStatusCode.Unauthorized);
        (await StoredAsync(world.Customer.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AnotherTenants_AndAnIdThatIsNotACustomer_Return404_AndNothingIsStored()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        foreach (var (token, id) in new[]
                 {
                     (north.AdviserToken.AccessToken, north.OtherCustomer.PublicId),
                     (north.AdviserToken.AccessToken, south.Customer.PublicId),
                     (north.TenantAdmin.AccessToken, south.Customer.PublicId),
                     (north.TenantAdmin.AccessToken, north.Adviser.PublicId),
                     (north.TenantAdmin.AccessToken, Guid.NewGuid())
                 })
        {
            var response = await PostAsync(token, id, AssessmentBody(Riley));
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await response.Content.ReadAsStringAsync()).ShouldContain("Customer");
        }

        (await StoredAsync(north.OtherCustomer.Id)).ShouldBeEmpty();
        (await StoredAsync(south.Customer.Id)).ShouldBeEmpty();
    }

    private static Task<HttpResponseMessage> PostAsync(string? token, Guid customerId, JsonObject body) =>
        Send(HttpMethod.Post, AssessmentsPath(customerId), token, body);
}
