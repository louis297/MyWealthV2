using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R5, R6, R10, R19, R21, R22: the review check of one record, on demand and as the job
/// runs it with the clock of the test.</summary>
[Parallelizable]
public class ReviewCheckTests : TestBase
{
    private static async Task<NominatedWorld> ApprovedWorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        return world;
    }

    private static DateTimeOffset Midnight(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static Task<HttpResponseMessage> CheckResponseAsync(string? accessToken, Guid customerId) =>
        DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.CheckPath(customerId), accessToken, new { });

    [Test]
    public async Task TheCheckOnDemand_OfARecordWithNoInterval_WritesOnlyItsTime()
    {
        var world = await ApprovedWorldAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
        (await ReviewDb.CheckedAtAsync(world.Customer.PublicId)).ShouldNotBeNull().ShouldBeGreaterThan(before);
    }

    [Test]
    public async Task ATenantAdmin_ChecksOnDemand_AndASecondCheckMovesTheTime()
    {
        var world = await ApprovedWorldAsync();

        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var first = await ReviewDb.CheckedAtAsync(world.Customer.PublicId);
        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ReviewDb.CheckedAtAsync(world.Customer.PublicId)).ShouldNotBeNull().ShouldBeGreaterThanOrEqualTo(first!.Value);
    }

    [Test]
    public async Task AScheduledReview_IsRaisedOnItsDay_NotTheDayBefore_AndOnce()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        var approvedOn = DateOnly.FromDateTime((await ReviewDb.ApprovedAtAsync(customer)).UtcDateTime);
        var dueOn = approvedOn.AddMonths(12);

        (await ReviewDb.CheckAtAsync(customer, Midnight(dueOn).AddTicks(-1))).ShouldBeEmpty();
        var written = await ReviewDb.CheckAtAsync(customer, Midnight(dueOn).AddHours(16));
        (await ReviewDb.CheckAtAsync(customer, Midnight(dueOn).AddHours(17))).ShouldBeEmpty();

        written.ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.ScheduledReview);
        var stored = (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem();
        stored.DueOn.ShouldBe(dueOn);
        stored.RaisedAt.ShouldBe(Midnight(dueOn).AddHours(16));
        stored.RaisedByUserId.ShouldBeNull();
        var item = (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldHaveSingleItem();
        item.GetProperty("kind").GetString().ShouldBe("ScheduledReview");
        item.GetProperty("detail").GetProperty("dueOn").GetString().ShouldBe(dueOn.ToString("yyyy-MM-dd"));
        item.GetProperty("submission").GetInt32().ShouldBe(1);
        (await ReviewDb.CheckedAtAsync(customer)).ShouldBe(Midnight(dueOn).AddHours(17));
    }

    [Test]
    public async Task AScheduledReview_IsRaisedLate_WithTheDayItWasDue()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 6);
        var approvedOn = DateOnly.FromDateTime((await ReviewDb.ApprovedAtAsync(customer)).UtcDateTime);

        await ReviewDb.CheckAtAsync(customer, Midnight(approvedOn.AddMonths(9)));

        (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem().DueOn.ShouldBe(approvedOn.AddMonths(6));
    }

    [Test]
    public async Task AScheduledReviewThatWasClosed_IsNotRaisedAgain()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        var dueOn = DateOnly.FromDateTime((await ReviewDb.ApprovedAtAsync(customer)).UtcDateTime).AddMonths(12);
        await ReviewDb.CheckAtAsync(customer, Midnight(dueOn));
        await ReviewDb.CloseAsync((await ReviewHttp.StoredAsync(customer)).Single().PublicId);

        (await ReviewDb.CheckAtAsync(customer, Midnight(dueOn).AddDays(1))).ShouldBeEmpty();

        (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem().Status.ShouldBe(ReviewReasonStatus.Closed);
    }

    [Test]
    public async Task AShorterIntervalAfterTheCheck_RaisesAnotherDay()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 24);
        var approvedOn = DateOnly.FromDateTime((await ReviewDb.ApprovedAtAsync(customer)).UtcDateTime);
        var now = Midnight(approvedOn.AddMonths(30));
        await ReviewDb.CheckAtAsync(customer, now);

        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        await ReviewDb.CheckAtAsync(customer, now);

        (await ReviewHttp.StoredAsync(customer)).Select(reason => reason.DueOn)
            .ShouldBe([approvedOn.AddMonths(24), approvedOn.AddMonths(12)]);
    }

    [Test]
    public async Task TheCheck_LeavesTheRowVersionOfTheRecord()
    {
        var world = await ApprovedWorldAsync();
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        var before = (await DecisionHttp.StoredRecordAsync(world.Customer.PublicId))!.RowVersion;

        await ReviewDb.CheckAtAsync(world.Customer.PublicId, DateTimeOffset.UtcNow.AddYears(2));
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await DecisionHttp.StoredRecordAsync(world.Customer.PublicId))!.RowVersion.ShouldBe(before);
    }

    [Test]
    public async Task ACustomerWithNoRecord_AndARecordInPreparation_AreRefusedAtStatus()
    {
        var world = await NominatedWorld.CreateAsync();
        (await DecisionHttp.ErrorsAtAsync(await CheckResponseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId), "Status"))
            .ShouldBe([ReviewHttp.NotApprovedMessage]);

        var (ready, _, _) = await DecisionHttp.ReadyWorldAsync("Ready Advisory", "ready-advisory");
        (await DecisionHttp.ErrorsAtAsync(await CheckResponseAsync(ready.AdviserToken.AccessToken, ready.Customer.PublicId), "Status"))
            .ShouldBe([ReviewHttp.NotApprovedMessage]);
        (await ReviewDb.CheckedAtAsync(ready.Customer.PublicId)).ShouldBeNull();
    }

    [Test]
    public async Task ASubmittedAndADeclinedRecord_AreRefusedAtStatus()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.Customer.PublicId;
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        (await DecisionHttp.ErrorsAtAsync(await CheckResponseAsync(world.AdviserToken.AccessToken, customer), "Status"))
            .ShouldBe([ReviewHttp.NotApprovedMessage]);

        await DecisionHttp.DeclineAsync(world.TenantAdmin.AccessToken, customer);
        (await DecisionHttp.ErrorsAtAsync(await CheckResponseAsync(world.AdviserToken.AccessToken, customer), "Status"))
            .ShouldBe([ReviewHttp.NotApprovedMessage]);
    }

    [Test]
    public async Task ADisabledCustomersRecord_IsChecked()
    {
        var world = await ApprovedWorldAsync();
        await ReviewHttp.DisableAsync(world.Customer.PublicId);

        await ReviewHttp.CheckAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await ReviewDb.CheckedAtAsync(world.Customer.PublicId)).ShouldNotBeNull();
    }

    [Test]
    public async Task ASystemAdminAndACustomer_Get403_AndNoBearerIs401WithoutRedirect()
    {
        var world = await ApprovedWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        (await CheckResponseAsync(system.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CheckResponseAsync(world.CustomerToken.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var anonymous = await CheckResponseAsync(null, world.Customer.PublicId);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await ReviewDb.CheckedAtAsync(world.Customer.PublicId)).ShouldBeNull();
    }

    [Test]
    public async Task AnotherAdvisersCustomer_AndACustomerOfAnotherTenant_Are404_AndNothingIsWritten()
    {
        var north = await ApprovedWorldAsync();
        await DueDiligenceFixture.ApproveAsync(north.OtherCustomer.PublicId);
        var south = await ApprovedWorldAsync("South Advisory", "south-advisory");

        (await CheckResponseAsync(north.AdviserToken.AccessToken, north.OtherCustomer.PublicId)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await CheckResponseAsync(south.TenantAdmin.AccessToken, north.Customer.PublicId)).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);

        (await ReviewDb.CheckedAtAsync(north.OtherCustomer.PublicId)).ShouldBeNull();
        (await ReviewDb.CheckedAtAsync(north.Customer.PublicId)).ShouldBeNull();
    }
}
