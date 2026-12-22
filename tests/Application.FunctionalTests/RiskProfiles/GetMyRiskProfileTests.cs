using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.RiskProfiles.RiskProfileHttp;

namespace MyWealthV2.Application.FunctionalTests.RiskProfiles;

/// <summary>Risk-profiles R31: the Customer reads their own assessments in full, without who recorded them and without the
/// withdrawn ones.</summary>
[Parallelizable]
public class GetMyRiskProfileTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await Send(HttpMethod.Get, MePath, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, MyAssessmentPath(Guid.NewGuid()), null).ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ACustomerWithNoAssessment_ReadsNone()
    {
        var world = await NominatedWorld.CreateAsync();

        (await GetAsync(world.CustomerToken.AccessToken, MePath)).GetRawText().ShouldBe("""{"current":null,"assessments":[]}""");
    }

    [Test]
    public async Task ACustomer_ReadsWhatTheFirmReads_ButWhoRecordedIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await RecordAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Kiri, "Balanced", "Agreed.", "By phone."));
        var staff = await GetAsync(world.AdviserToken.AccessToken, Path(world.Customer.PublicId));

        var mine = await GetAsync(world.CustomerToken.AccessToken, MePath);

        Fields(mine).ShouldBe(["current", "assessments"]);
        mine.GetProperty("assessments").GetRawText().ShouldBe(staff.GetProperty("assessments").GetRawText());
        var current = mine.GetProperty("current");
        Fields(current).ShouldBe(Fields(staff.GetProperty("current")).Where(field => field != "recordedBy"));
        foreach (var field in current.EnumerateObject())
        {
            field.Value.GetRawText().ShouldBe(staff.GetProperty("current").GetProperty(field.Name).GetRawText(), field.Name);
        }

        mine.GetRawText().ShouldNotContain(world.Adviser.Name);
        (await GetAsync(world.CustomerToken.AccessToken, MyAssessmentPath(id))).GetRawText().ShouldBe(current.GetRawText());
    }

    [Test]
    public async Task AWithdrawnAssessment_IsInNoList_AndIs404ByItsId()
    {
        var world = await NominatedWorld.CreateAsync();
        var kept = await RecordAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Riley, statedOn: "2026-12-19"));
        var wrong = await RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Kiri));
        await GetAsync(world.CustomerToken.AccessToken, MyAssessmentPath(wrong));
        await Send(HttpMethod.Post, WithdrawPath(world.Customer.PublicId, wrong), world.AdviserToken.AccessToken, new { note = "Twice." })
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var mine = await GetAsync(world.CustomerToken.AccessToken, MePath);

        mine.GetProperty("current").GetProperty("id").GetGuid().ShouldBe(kept);
        mine.GetProperty("assessments").EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(kept);
        await Send(HttpMethod.Get, MyAssessmentPath(wrong), world.CustomerToken.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AnotherCustomersAssessment_AndAnUnknownId_Return404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var id = await RecordAsync(north.AdviserToken.AccessToken, north.Customer.PublicId, AssessmentBody(Riley));

        foreach (var token in new[] { north.OtherCustomerToken.AccessToken, south.CustomerToken.AccessToken })
        {
            await Send(HttpMethod.Get, MyAssessmentPath(id), token).ShouldBeAsync(HttpStatusCode.NotFound);
            (await GetAsync(token, MePath)).GetProperty("assessments").GetArrayLength().ShouldBe(0);
        }

        await Send(HttpMethod.Get, MyAssessmentPath(Guid.NewGuid()), north.CustomerToken.AccessToken)
            .ShouldBeAsync(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ACallerWhoIsNotACustomer_Gets404_OnBoth()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = await AccountHttp.SignInSystemAdmin();
        var id = await RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, AssessmentBody(Riley));

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer, system.AccessToken })
        {
            foreach (var path in new[] { MePath, MyAssessmentPath(id) })
            {
                var response = await Send(HttpMethod.Get, path, token);
                response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
                (await response.Content.ReadAsStringAsync()).ShouldContain("Risk profile");
            }
        }
    }

    private static string MyAssessmentPath(Guid assessmentId) => $"{MePath}/assessments/{assessmentId}";

    private static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();
}
