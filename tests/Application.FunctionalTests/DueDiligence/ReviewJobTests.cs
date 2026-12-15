using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.DueDiligence;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R20, R33: the job <c>due-diligence-review</c>, run with the clock of the test.</summary>
[Parallelizable]
public class ReviewJobTests : TestBase
{
    /// <summary>A day 13 months from now, by when a record approved today with 12 months is due.</summary>
    private static readonly DateTimeOffset Later = DateTimeOffset.UtcNow.AddMonths(13);

    private static async Task<ReviewRunOutcome> RunAsync(DateTimeOffset at, int? failOnRecord = null)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var time = new FixedTime(at);
        ReviewChecks checks = failOnRecord is { } record
            ? new FailingChecks(services.GetRequiredService<IApplicationDbContext>(), record)
            : services.GetRequiredService<ReviewChecks>();
        return await ActivatorUtilities.CreateInstance<RunReviewChecks>(services, (TimeProvider)time, checks).RunAsync();
    }

    /// <summary>A world with Ned approved by the fixture, whose rating Low is due again after 12 months.</summary>
    private static async Task<NominatedWorld> ApprovedWorldAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        return world;
    }

    private static async Task<int> RecordIdAsync(Guid customerId) => (await DecisionHttp.StoredRecordAsync(customerId))!.Id;

    [Test]
    public async Task TheJob_ChecksEveryApprovedRecordOfEveryTenant()
    {
        var north = await ApprovedWorldAsync();
        await DueDiligenceFixture.ApproveAsync(north.OtherCustomer.PublicId);
        var south = await ApprovedWorldAsync("South Advisory", "south-advisory");

        var outcome = await RunAsync(Later);

        outcome.ShouldBe(new ReviewRunOutcome(3, 3, 0));
        foreach (var customer in new[] { north.Customer.PublicId, north.OtherCustomer.PublicId, south.Customer.PublicId })
        {
            (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.ScheduledReview);
            (await ReviewDb.CheckedAtAsync(customer)).ShouldBe(Later);
        }
    }

    [Test]
    public async Task ADisabledTenant_ADisabledCustomer_AndARecordNotApproved_AreLeftOut()
    {
        var north = await ApprovedWorldAsync();
        await ReviewHttp.DisableAsync(north.Customer.PublicId);
        var south = await ApprovedWorldAsync("South Advisory", "south-advisory");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.Tenants.SingleAsync(row => row.Id == south.Tenant.Id)).Disable();
            await db.SaveChangesAsync();
        }

        var (east, _, _) = await DecisionHttp.ReadyWorldAsync("East Advisory", "east-advisory");

        (await RunAsync(Later)).ShouldBe(new ReviewRunOutcome(0, 0, 0));

        foreach (var customer in new[] { north.Customer.PublicId, south.Customer.PublicId, east.Customer.PublicId })
        {
            (await ReviewDb.CheckedAtAsync(customer)).ShouldBeNull();
        }
    }

    [Test]
    public async Task AFailureForOneRecord_DoesNotStopTheNext_AndIsLoggedWithTheCustomer()
    {
        var world = await ApprovedWorldAsync();
        await DueDiligenceFixture.ApproveAsync(world.OtherCustomer.PublicId);
        var failing = await RecordIdAsync(world.Customer.PublicId);
        var logs = FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();
        logs.Clear();

        var outcome = await RunAsync(Later, failOnRecord: failing);

        outcome.ShouldBe(new ReviewRunOutcome(1, 1, 1));
        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
        (await ReviewHttp.StoredAsync(world.OtherCustomer.PublicId)).ShouldHaveSingleItem();
        logs.Lines.ShouldContain(line => line.Contains(world.Customer.PublicId.ToString()));
    }

    [Test]
    public async Task AJobRunWithAFailure_IsReportedToHangfireAsFailed_AfterEveryRecordWasTried()
    {
        var world = await ApprovedWorldAsync();
        await DueDiligenceFixture.ApproveAsync(world.OtherCustomer.PublicId);
        var failing = await RecordIdAsync(world.Customer.PublicId);
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var runner = ActivatorUtilities.CreateInstance<RunReviewChecks>(
            services, (TimeProvider)new FixedTime(Later), (ReviewChecks)new FailingChecks(services.GetRequiredService<IApplicationDbContext>(), failing));

        await Should.ThrowAsync<DueDiligenceReviewFailedException>(() => new DueDiligenceReviewJob(runner).Run(CancellationToken.None));

        (await ReviewHttp.StoredAsync(world.OtherCustomer.PublicId)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task ASecondRunOnTheSameDay_WritesNothing()
    {
        var world = await ApprovedWorldAsync();
        await RunAsync(Later);

        (await RunAsync(Later.AddHours(1))).ShouldBe(new ReviewRunOutcome(1, 0, 0));

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).Count.ShouldBe(1);
    }

    [Test]
    public async Task AShorterInterval_MakesARecordDueAtTheNextRun_AndALongerOneClosesNothing()
    {
        var world = await ApprovedWorldAsync();
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 24);
        (await RunAsync(Later)).ShouldBe(new ReviewRunOutcome(1, 0, 0));

        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        (await RunAsync(Later)).ShouldBe(new ReviewRunOutcome(1, 1, 0));

        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", null);
        (await RunAsync(Later)).ShouldBe(new ReviewRunOutcome(1, 0, 0));
        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldHaveSingleItem().Status.ShouldBe(ReviewReasonStatus.Open);
    }

    private sealed class FixedTime(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    /// <summary>The check, failing for one record.</summary>
    private sealed class FailingChecks(IApplicationDbContext db, int failOn) : ReviewChecks(db)
    {
        public override Task<IReadOnlyList<DueDiligenceReviewReason>> CheckAsync(
            int recordId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            recordId == failOn
                ? throw new InvalidOperationException("A check that fails.")
                : base.CheckAsync(recordId, now, cancellationToken);
    }
}
