using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R18, R22, R34, R35, R38: <c>review</c> on the staff read and
/// <c>GET …/due-diligence/review</c>.</summary>
[Parallelizable]
public class ReviewReadsTests : TestBase
{
    private static async Task<NominatedWorld> ApprovedWorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        return world;
    }

    private static async Task<JsonElement> StaffReviewAsync(string accessToken, Guid customerId) =>
        (await DueDiligenceHttp.GetAsync(accessToken, customerId)).GetProperty("review");

    private static Task<JsonElement> ReviewAsync(string accessToken, Guid customerId) =>
        ReviewHttp.GetJsonAsync(accessToken, ReviewHttp.Path(customerId));

    private static string[] Strings(JsonElement array) => array.EnumerateArray().Select(item => item.GetString()!).ToArray();

    [Test]
    public async Task BeforeAnApproval_TheStaffReadHasNoReview_AndTheReviewReadIsEmpty()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.Customer.PublicId;

        (await StaffReviewAsync(world.TenantAdmin.AccessToken, customer)).ValueKind.ShouldBe(JsonValueKind.Null);
        var review = await ReviewAsync(world.TenantAdmin.AccessToken, customer);
        review.GetProperty("approved").ValueKind.ShouldBe(JsonValueKind.Null);
        review.GetProperty("due").GetBoolean().ShouldBeFalse();
        foreach (var field in new[] { "dueSince", "lastReviewedAt", "nextReviewOn", "checkedAt" })
        {
            review.GetProperty(field).ValueKind.ShouldBe(JsonValueKind.Null, field);
        }

        review.GetProperty("reasons").GetArrayLength().ShouldBe(0);
        review.GetProperty("expiredDocuments").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task ACustomerWithNoRecord_HasNoReview()
    {
        var world = await NominatedWorld.CreateAsync();

        (await StaffReviewAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).ValueKind.ShouldBe(JsonValueKind.Null);
        (await ReviewAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).GetProperty("approved").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AnApprovedRecordWithNoReason_IsNotDue_AndWasLastReviewedAtItsApproval()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var approvedAt = await ReviewDb.ApprovedAtAsync(customer);

        var staff = await StaffReviewAsync(world.TenantAdmin.AccessToken, customer);
        staff.GetProperty("due").GetBoolean().ShouldBeFalse();
        staff.GetProperty("dueSince").ValueKind.ShouldBe(JsonValueKind.Null);
        staff.GetProperty("lastReviewedAt").GetDateTimeOffset().ShouldBe(approvedAt, TimeSpan.FromMilliseconds(1));
        staff.GetProperty("reasons").GetArrayLength().ShouldBe(0);
        staff.GetProperty("nextReviewOn").ValueKind.ShouldBe(JsonValueKind.Null);
        var review = await ReviewAsync(world.TenantAdmin.AccessToken, customer);
        review.GetProperty("approved").GetInt32().ShouldBe(1);
        review.GetProperty("checkedAt").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task NextReviewOn_IsReadByATenantAdmin_AndLeftOutForAnAdviser()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        var next = DateOnly.FromDateTime((await ReviewDb.ApprovedAtAsync(customer)).UtcDateTime).AddMonths(12).ToString("yyyy-MM-dd");

        (await StaffReviewAsync(world.TenantAdmin.AccessToken, customer)).GetProperty("nextReviewOn").GetString().ShouldBe(next);
        (await ReviewAsync(world.TenantAdmin.AccessToken, customer)).GetProperty("nextReviewOn").GetString().ShouldBe(next);
        (await StaffReviewAsync(world.AdviserToken.AccessToken, customer)).TryGetProperty("nextReviewOn", out _).ShouldBeFalse();
        (await ReviewAsync(world.AdviserToken.AccessToken, customer)).TryGetProperty("nextReviewOn", out _).ShouldBeFalse();
    }

    [Test]
    public async Task ATenantAdmin_ReadsEveryOpenReason_AndTheKindsOnceInTheirOrder()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var first = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "First.");
        await ReviewHttp.AddAsync(customer, ReviewHttp.RatingNotOnList());
        await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "Second.");
        var firstRaisedAt = (await ReviewHttp.StoredAsync(customer)).Single(reason => reason.PublicId == first).RaisedAt;

        var staff = await StaffReviewAsync(world.TenantAdmin.AccessToken, customer);
        staff.GetProperty("due").GetBoolean().ShouldBeTrue();
        staff.GetProperty("dueSince").GetDateTimeOffset().ShouldBe(firstRaisedAt, TimeSpan.FromMilliseconds(1));
        Strings(staff.GetProperty("reasons")).ShouldBe(["RiskRatingNotOnList", "RaisedByPerson"]);
        var review = await ReviewAsync(world.TenantAdmin.AccessToken, customer);
        review.GetProperty("reasons").EnumerateArray().Select(item => item.GetProperty("kind").GetString())
            .ShouldBe(["RaisedByPerson", "RiskRatingNotOnList", "RaisedByPerson"]);
        review.GetProperty("reasons")[0].GetProperty("id").GetGuid().ShouldBe(first);
    }

    [Test]
    public async Task AnAdviser_ReadsDue_WithNoReason_ForARecordWhoseOnlyReasonTheyMayNotRead()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewHttp.AddAsync(customer, ReviewHttp.RatingNotOnList());

        var staff = await StaffReviewAsync(world.AdviserToken.AccessToken, customer);
        staff.GetProperty("due").GetBoolean().ShouldBeTrue();
        staff.GetProperty("reasons").GetArrayLength().ShouldBe(0);
        var review = await ReviewAsync(world.AdviserToken.AccessToken, customer);
        review.GetProperty("due").GetBoolean().ShouldBeTrue();
        review.GetProperty("reasons").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task AClosedReason_IsNotOnTheReview_AndTheRecordIsNotDue()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.CloseAsync(await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer));

        (await StaffReviewAsync(world.AdviserToken.AccessToken, customer)).GetProperty("due").GetBoolean().ShouldBeFalse();
        (await ReviewAsync(world.AdviserToken.AccessToken, customer)).GetProperty("reasons").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task CheckedAt_IsTheTimeOfTheLastCheck()
    {
        var world = await ApprovedWorldAsync();
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).GetProperty("checkedAt").GetDateTimeOffset()
            .ShouldBe((await ReviewDb.CheckedAtAsync(world.Customer.PublicId))!.Value, TimeSpan.FromMilliseconds(1));
    }

    [Test]
    public async Task AnExpiredDocumentTheApprovalRestsOn_IsListed_AndOneNoVerificationRestsOnIsNot()
    {
        var (world, party, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var other = await EvidenceHttp.AddDocumentAsync(world.AdviserToken.AccessToken, customer, party, EvidenceHttp.Passport("ZZ123456"));
        var passport = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(world.AdviserToken.AccessToken, customer))
            .Single(document => document.GetProperty("id").GetGuid() != other).GetProperty("id").GetGuid();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        await ExpireAsync(passport, yesterday);
        await ExpireAsync(other, yesterday);

        var entry = (await ReviewAsync(world.AdviserToken.AccessToken, customer)).GetProperty("expiredDocuments").EnumerateArray()
            .ShouldHaveSingleItem();
        entry.GetProperty("id").GetGuid().ShouldBe(passport);
        entry.GetProperty("party").GetGuid().ShouldBe(party);
        entry.GetProperty("type").GetString().ShouldBe("Passport");
        entry.GetProperty("expiryDate").GetString().ShouldBe(yesterday.ToString("yyyy-MM-dd"));
        (await ReviewHttp.StoredAsync(customer)).ShouldBeEmpty();
        (await StaffReviewAsync(world.AdviserToken.AccessToken, customer)).GetProperty("due").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task ADocumentThatExpiresToday_IsNotListed()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var passport = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(world.AdviserToken.AccessToken, customer))
            .Single().GetProperty("id").GetGuid();
        await ExpireAsync(passport, DateOnly.FromDateTime(DateTime.UtcNow));

        (await ReviewAsync(world.AdviserToken.AccessToken, customer)).GetProperty("expiredDocuments").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task TheReviewRead_OfACustomerOfAnotherTenant_Is404_AndForASystemAdmin403()
    {
        var north = await ApprovedWorldAsync();
        var south = await ApprovedWorldAsync("South Advisory", "south-advisory");
        var system = await Accounts.AccountHttp.SignInSystemAdmin();

        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.Path(north.Customer.PublicId), south.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.Path(north.OtherCustomer.PublicId), north.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.Path(north.Customer.PublicId), system.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task ExpireAsync(Guid documentId, DateOnly expiryDate)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [DueDiligenceDocuments] SET [ExpiryDate] = {expiryDate} WHERE [PublicId] = {documentId}");
    }
}
