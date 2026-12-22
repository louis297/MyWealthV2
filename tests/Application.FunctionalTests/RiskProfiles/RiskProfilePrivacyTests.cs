using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.FactFinds;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R33 to R36: nothing of an assessment or of a preview in a log, a problem, an event or another item, and
/// nothing of the due diligence record in an assessment.</summary>
[Parallelizable]
public class RiskProfilePrivacyTests : TestBase
{
    private const string Reason = "REASON-SECRET over twenty years or more";
    private const string Note = "NOTE-SECRET answered by phone";
    private const string WithdrawalNote = "WITHDRAWAL-SECRET wrong person";

    /// <summary>What the person sent and what the platform made of it. The answers of <see cref="Kiri"/> are looked for by
    /// their texts and by the shape they are sent in, since a number alone is in many lines.</summary>
    private static readonly string[] Values =
    [
        Reason, Note, WithdrawalNote, "SECRET", "Growth", "Conservative", "Balanced", "In 3 to 5 years",
        "I would have to cut back", "\"answer\":", "Answer =", "Score =", "score\":", Day
    ];

    [Test]
    public async Task ARecordAWithdrawalAndAPreviewThatSucceed_LogTheRequest_AndNoValue_AndRaiseNoOutboxMessage()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var before = await OutboxCountAsync();
        Logs().Clear();

        await ReadAsync(await Send(HttpMethod.Post, PreviewPath(world.Tenant.PublicId), token, PreviewBody(Kiri)));
        var id = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Kiri, "Balanced", Reason, Note));
        await GetAsync(token, Path(world.Customer.PublicId));
        await GetAsync(world.CustomerToken.AccessToken, MePath);
        await Send(HttpMethod.Post, WithdrawPath(world.Customer.PublicId, id), token, new { note = WithdrawalNote })
            .ShouldBeAsync(System.Net.HttpStatusCode.NoContent);

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("PreviewRiskOutcomeQuery"));
        foreach (var command in new[] { "RecordRiskProfileAssessmentCommand", "WithdrawRiskProfileAssessmentCommand" })
        {
            lines.ShouldContain(line => line.Contains(command) && line.Contains(world.Customer.PublicId.ToString()));
        }

        ShouldHoldNoValue(lines);
        (await OutboxCountAsync()).ShouldBe(before);
    }

    [Test]
    public async Task RequestsThatFail_LogNoValue_AndTheirProblemsHoldNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var id = await RecordAsync(token, customer, AssessmentBody(Riley));
        var wrongProfile = AssessmentBody(Kiri, "PROFILE-SECRET", Reason, Note);
        var noDeparture = AssessmentBody(Kiri, "Conservative", Reason, Note);
        var wrongDay = AssessmentBody(Kiri, "Balanced", Reason, Note, "DAY-SECRET");
        var unknownField = AssessmentBody(Kiri, "Balanced", Reason, Note);
        unknownField["employer"] = "EMPLOYER-SECRET";
        var wrongType = AssessmentBody(Kiri, "Balanced", Reason, Note);
        wrongType["answers"]![0]!["answer"] = "ANSWER-SECRET";
        Logs().Clear();

        var responses = new List<HttpResponseMessage>();
        foreach (var body in new[] { wrongProfile, noDeparture, wrongDay, unknownField, wrongType })
        {
            responses.Add(await Send(HttpMethod.Post, AssessmentsPath(customer), token, body));
        }

        responses.Add(await Send(HttpMethod.Post, PreviewPath(world.Tenant.PublicId), token, PreviewBody(Kiri[..9])));
        responses.Add(await Send(
            HttpMethod.Post, WithdrawPath(customer, id), token, new { note = WithdrawalNote + new string('x', 1000) }));

        responses.ShouldAllBe(response => (int)response.StatusCode == 400);
        foreach (var response in responses)
        {
            ShouldHoldNoValue([await response.Content.ReadAsStringAsync()]);
        }

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoValue(lines);
    }

    [Test]
    public async Task TheCustomerItem_TheList_TheFactFind_AndTheDueDiligenceRecordAndItsFile_HoldNothingOfIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = world.Customer.PublicId;
        await DueDiligenceHttp.SaveAsync(admin, id);
        await DueDiligenceFixture.ApproveAsync(id);
        await RecordAsync(admin, id, AssessmentBody(Kiri, "Balanced", Reason, Note));

        foreach (var path in new[]
                 {
                     "/users/customers", $"/users/customers/{id}", DueDiligenceHttp.Path(id), FactFindHttp.Path(id)
                 })
        {
            var text = (await GetAsync(admin, path)).GetRawText();
            ShouldHoldNothingOfIt(text);
            text.ShouldNotContain("riskProfile", Case.Insensitive);
            text.ShouldNotContain("questionnaire", Case.Insensitive);
        }

        ShouldHoldNothingOfIt(await FileHttp.PdfTextAsync(admin, id));

        // R33: and the assessment holds nothing of the due diligence record, its risk rating among it.
        foreach (var item in new[] { await GetAsync(admin, Path(id)), await GetAsync(world.CustomerToken.AccessToken, MePath) })
        {
            var text = item.GetRawText();
            foreach (var value in new[]
                     {
                         DueDiligenceHttp.FamilyName, DueDiligenceHttp.DateOfBirth, DueDiligenceHttp.AddressLine,
                         DueDiligenceHttp.Purpose, DueDiligenceHttp.SourceOfFunds, "riskRating", "restriction"
                     })
            {
                text.ShouldNotContain(value, Case.Insensitive);
            }
        }
    }

    private static JsonObject PreviewBody(int[] answers) => new() { ["version"] = 1, ["answers"] = Answers(answers) };

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static void ShouldHoldNoValue(IReadOnlyList<string> lines)
    {
        foreach (var value in Values)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    /// <summary>For an item that is not an assessment and may name a day of its own.</summary>
    private static void ShouldHoldNothingOfIt(string text)
    {
        foreach (var value in new[] { "SECRET", "Growth", "Conservative", "Balanced", "Starting example" })
        {
            text.ShouldNotContain(value);
        }
    }

    private static async Task<int> OutboxCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.OutboxMessages.IgnoreQueryFilters().CountAsync();
    }
}
