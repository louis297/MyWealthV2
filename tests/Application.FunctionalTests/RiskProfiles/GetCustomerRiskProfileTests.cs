using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R2, R13 and R27 to R30: the current assessment, the list, one assessment with its marks, and who
/// reads them.</summary>
[Parallelizable]
public class GetCustomerRiskProfileTests : TestBase
{
    private const string Reason = "Kiri will spend this money over twenty years or more.";

    [Test]
    public async Task ACustomerWithNoAssessment_ReadsAsAnEmptyList_ForEachRoleThatReads()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.TenantAdmin.AccessToken, officer })
        {
            (await GetAsync(token, Path(world.Customer.PublicId))).GetRawText()
                .ShouldBe("""{"current":null,"assessments":[],"currentQuestionnaireVersion":1}""");
        }
    }

    [Test]
    public async Task AnAssessment_ReadsInFull_ForEachRoleThatReads()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var id = await RecordAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Kiri, "Balanced", Reason, "By phone."));

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.TenantAdmin.AccessToken, officer })
        {
            var item = await GetAsync(token, AssessmentPath(world.Customer.PublicId, id));

            Read(item, "id", "statedOn", "questionnaireVersion", "questionnaireName").ShouldBe(
                $"\"{id}\" \"{Day}\" 1 \"Starting example\"");
            var answers = item.GetProperty("answers").EnumerateArray().ToList();
            answers.Select(row => row.GetProperty("question").GetInt32()).ShouldBe(Enumerable.Range(1, 10));
            answers.Select(row => row.GetProperty("answer").GetInt32()).ShouldBe(Kiri);
            answers[0].GetRawText().ShouldBe(
                """{"question":1,"kind":"Tolerance","text":"What matters most to you for this money?","answer":4,"answerText":"Growth, even with large ups and downs in some years","score":3,"ceiling":null}""");
            answers[7].GetRawText().ShouldBe(
                """{"question":8,"kind":"Capacity","text":"When do you expect to start spending most of this money?","answer":2,"answerText":"In 3 to 5 years","score":null,"ceiling":"Conservative"}""");
            Read(item, "score", "scoreProfile", "ceiling", "ceilingFrom", "workedOutProfile", "profile").ShouldBe(
                "21 \"Growth\" \"Conservative\" [8] \"Conservative\" \"Balanced\"");
            Read(item, "profileDescription", "reason", "note").ShouldBe(
                $"\"Accepts some falls in value for moderate growth over time.\" \"{Reason}\" \"By phone.\"");
            Read(item, "departure", "aboveCeiling", "profileOnList", "current", "withdrawn").ShouldBe("\"Higher\" true true true null");
            item.GetProperty("recordedBy").GetRawText().ShouldBe(
                $$"""{"id":"{{world.Adviser.PublicId}}","name":"{{world.Adviser.Name}}"}""");
            item.GetProperty("recordedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));

            var profile = await GetAsync(token, Path(world.Customer.PublicId));
            profile.GetProperty("current").GetRawText().ShouldBe(item.GetRawText());
            profile.GetProperty("currentQuestionnaireVersion").GetInt32().ShouldBe(1);
            Read(profile.GetProperty("assessments").EnumerateArray().ShouldHaveSingleItem(),
                    "id", "statedOn", "questionnaireVersion", "profile", "departure", "withdrawn", "current")
                .ShouldBe($"\"{id}\" \"{Day}\" 1 \"Balanced\" \"Higher\" false true");
        }
    }

    [Test]
    public async Task ALowerProfile_AndTheWorkedOutOne_AreMarkedSo()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var lower = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley, "Balanced", "Riley asked for less."));
        var same = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley));

        Read(await GetAsync(token, AssessmentPath(world.Customer.PublicId, lower)), "ceiling", "ceilingFrom", "departure", "aboveCeiling")
            .ShouldBe("null [] \"Lower\" false");
        Read(await GetAsync(token, AssessmentPath(world.Customer.PublicId, same)), "profile", "reason", "note", "departure", "aboveCeiling")
            .ShouldBe("\"Growth\" null null \"None\" false");
    }

    [Test]
    public async Task TheCurrentAssessment_IsTheOneWithTheLatestStatedDay_ThenTheOneRecordedLast()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var first = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley, statedOn: "2026-12-19"));
        var second = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Kiri, statedOn: "2026-12-19"));
        (await CurrentAsync(token, world.Customer.PublicId)).ShouldBe(second);

        var latest = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley, statedOn: "2026-12-20"));
        var late = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Kiri, statedOn: "2020-01-31"));

        (await CurrentAsync(token, world.Customer.PublicId)).ShouldBe(latest);
        var lines = (await GetAsync(token, Path(world.Customer.PublicId))).GetProperty("assessments").EnumerateArray().ToList();
        lines.Select(line => line.GetProperty("id").GetGuid()).ShouldBe([latest, second, first, late]);
        lines.Select(line => line.GetProperty("current").GetBoolean()).ShouldBe([true, false, false, false]);
        (await GetAsync(token, AssessmentPath(world.Customer.PublicId, late))).GetProperty("current").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ANewVersion_ChangesNoAssessment_ButWhetherItsProfileIsStillOnTheList()
    {
        // R13, R28: Conservative leaves the list, Growth stays on it.
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var gone = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Kiri));
        var stays = await RecordAsync(token, world.Customer.PublicId, AssessmentBody(Riley));
        var before = (await GetAsync(token, AssessmentPath(world.Customer.PublicId, gone))).GetRawText();
        var staysBefore = (await GetAsync(token, AssessmentPath(world.Customer.PublicId, stays))).GetRawText();
        before.ShouldContain("\"profileOnList\":true");

        await Send(HttpMethod.Put, QuestionnairePath(world.Tenant.PublicId),
            (await AccountHttp.SignInSystemAdmin()).AccessToken, QuestionnaireBody()).ShouldBeAsync(HttpStatusCode.NoContent);

        (await GetAsync(token, AssessmentPath(world.Customer.PublicId, gone))).GetRawText()
            .ShouldBe(before.Replace("\"profileOnList\":true", "\"profileOnList\":false", StringComparison.Ordinal));
        (await GetAsync(token, AssessmentPath(world.Customer.PublicId, stays))).GetRawText().ShouldBe(staysBefore);
        var profile = await GetAsync(token, Path(world.Customer.PublicId));
        profile.GetProperty("current").GetRawText().ShouldBe(staysBefore);
        profile.GetProperty("currentQuestionnaireVersion").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task ASystemAdmin_AndACustomer_Get403_AndNoBearer401()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Riley));
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var path in new[] { Path(world.Customer.PublicId), AssessmentPath(world.Customer.PublicId, id) })
        {
            await Send(HttpMethod.Get, path, system.AccessToken).ShouldBeAsync(HttpStatusCode.Forbidden);
            await Send(HttpMethod.Get, path, world.CustomerToken.AccessToken).ShouldBeAsync(HttpStatusCode.Forbidden);
            await Send(HttpMethod.Get, path, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        }
    }

    [Test]
    public async Task ACustomerTheCallerDoesNotSee_AndAnAssessmentOfAnotherCustomer_Return404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);
        var own = await RecordAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId, AssessmentBody(Riley));
        var other = await RecordAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, AssessmentBody(Riley));
        var foreign = await RecordAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, AssessmentBody(Riley));

        foreach (var (token, path) in new[]
                 {
                     (north.AdviserToken.AccessToken, Path(north.OtherCustomer.PublicId)),
                     (north.AdviserToken.AccessToken, AssessmentPath(north.OtherCustomer.PublicId, other)),
                     (north.AdviserToken.AccessToken, AssessmentPath(north.Customer.PublicId, other)),
                     (north.TenantAdmin.AccessToken, Path(south.Customer.PublicId)),
                     (officer, Path(south.Customer.PublicId)),
                     (north.TenantAdmin.AccessToken, AssessmentPath(south.Customer.PublicId, foreign)),
                     (north.TenantAdmin.AccessToken, AssessmentPath(north.Customer.PublicId, foreign)),
                     (north.TenantAdmin.AccessToken, AssessmentPath(north.Customer.PublicId, Guid.NewGuid())),
                     (north.TenantAdmin.AccessToken, Path(north.Adviser.PublicId)),
                     (north.TenantAdmin.AccessToken, Path(Guid.NewGuid()))
                 })
        {
            await Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await GetAsync(officer, AssessmentPath(north.Customer.PublicId, own));
    }

    /// <summary>The raw values of some fields, with a space between them.</summary>
    private static string Read(JsonElement item, params string[] fields) =>
        string.Join(" ", fields.Select(field => item.GetProperty(field).GetRawText()));

    private static async Task<Guid> CurrentAsync(string token, Guid customerId) =>
        (await GetAsync(token, Path(customerId))).GetProperty("current").GetProperty("id").GetGuid();
}
