using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.AdviceReviews;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R23, R36: the job <c>advice-review</c>, run with the clock of the test.</summary>
[Parallelizable]
public class AdviceReviewJobTests : TestBase
{
    /// <summary>A day 13 months from now, by when advice given today is due with 12 months.</summary>
    private static readonly DateTimeOffset Later = DateTimeOffset.UtcNow.AddMonths(13);

    private static async Task<AdviceReviewRunOutcome> RunAsync(DateTimeOffset at, User? failOn = null)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        return await Runner(scope.ServiceProvider, at, failOn).RunAsync();
    }

    private static RunAdviceReviewChecks Runner(IServiceProvider services, DateTimeOffset at, User? failOn)
    {
        var checks = failOn is null
            ? services.GetRequiredService<AdviceReviewChecks>()
            : new FailingChecks(services.GetRequiredService<IApplicationDbContext>(), failOn.Id);
        return ActivatorUtilities.CreateInstance<RunAdviceReviewChecks>(services, (TimeProvider)new FixedTime(at), checks);
    }

    /// <summary>A firm whose Customer Ned was given advice today, and whose Customer of the other Adviser has an account that
    /// follows a portfolio and no advice.</summary>
    private static async Task<NominatedWorld> AdvisedAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await AdviceReviewDb.SetAsync(world.Tenant, 12, null, AdviceReviewReasonKind.AssignedWithoutAdvice);
        var portfolio = await AdviceHttp.PortfolioAsync(world.TenantAdmin.AccessToken, "Growth 80/20");
        await AssignmentAdviceHttp.GivenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "Assign", null, portfolio);
        await AdviceHttp.FollowAsync(await AdviceHttp.AccountAsync(world, world.OtherCustomer), portfolio);
        return world;
    }

    private static async Task<AdviceReviewReasonKind[]> KindsAsync(User customer) =>
        (await StoredAsync(customer.PublicId)).Select(reason => reason.Kind).ToArray();

    [Test]
    public async Task TheJob_ChecksEveryCustomerWithAdviceOrAnAssignment_OfEveryTenant()
    {
        var north = await AdvisedAsync();
        var south = await AdvisedAsync("South Advisory", "south-advisory");

        (await RunAsync(Later)).ShouldBe(new AdviceReviewRunOutcome(4, 4, 0));

        foreach (var world in new[] { north, south })
        {
            (await KindsAsync(world.Customer)).ShouldBe([AdviceReviewReasonKind.ScheduledReview]);
            (await KindsAsync(world.OtherCustomer)).ShouldBe([AdviceReviewReasonKind.AssignedWithoutAdvice]);
            (await AdviceReviewDb.CheckedAtAsync(world.Customer)).ShouldBe(Later);
        }
    }

    [Test]
    public async Task ADisabledTenant_ADisabledCustomer_AndACustomerWithNeither_AreLeftOut()
    {
        var north = await AdvisedAsync();
        await ReviewHttp.DisableAsync(north.Customer.PublicId);
        var south = await AdvisedAsync("South Advisory", "south-advisory");
        await AdviceHttp.InDatabaseAsync(async db =>
        {
            (await db.Tenants.SingleAsync(row => row.Id == south.Tenant.Id)).Disable();
            await db.SaveChangesAsync();
        });
        var east = await NominatedWorld.CreateAsync("East Advisory", "east-advisory");

        (await RunAsync(Later)).ShouldBe(new AdviceReviewRunOutcome(1, 1, 0));

        (await AdviceReviewDb.CheckedAtAsync(north.OtherCustomer)).ShouldBe(Later);
        foreach (var customer in new[] { north.Customer, south.Customer, south.OtherCustomer, east.Customer })
        {
            (await AdviceReviewDb.CheckedAtAsync(customer)).ShouldBeNull();
        }
    }

    [Test]
    public async Task AFailureForOneCustomer_DoesNotStopTheNext_IsLoggedWithTheirId_AndFailsTheRunAtTheEnd()
    {
        var world = await AdvisedAsync();
        var logs = FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();
        logs.Clear();

        (await RunAsync(Later, failOn: world.Customer)).ShouldBe(new AdviceReviewRunOutcome(1, 1, 1));

        (await StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
        (await StoredAsync(world.OtherCustomer.PublicId)).ShouldHaveSingleItem();
        logs.Lines.ShouldContain(line => line.Contains(world.Customer.PublicId.ToString()));
        logs.Lines.ShouldAllBe(line => !line.Contains(FailingChecks.Message));

        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        var job = new AdviceReviewJob(Runner(scope.ServiceProvider, Later.AddDays(1), world.Customer));
        await Should.ThrowAsync<AdviceReviewFailedException>(() => job.Run(CancellationToken.None));
        (await AdviceReviewDb.CheckedAtAsync(world.OtherCustomer)).ShouldBe(Later.AddDays(1));
    }

    [Test]
    public async Task ASecondRunOnTheSameDay_WritesNothing()
    {
        await AdvisedAsync();
        (await RunAsync(Later)).ShouldBe(new AdviceReviewRunOutcome(2, 2, 0));

        (await RunAsync(Later.AddMinutes(1))).ShouldBe(new AdviceReviewRunOutcome(2, 0, 0));

        (await RowsAsync()).ShouldBe(2);
    }

    [Test]
    public async Task AChangeOfTheSettings_IsReadByTheNextRun_AndClosesNothing()
    {
        var world = await AdvisedAsync();
        await AdviceReviewDb.SetAsync(world.Tenant, 24, null);
        (await RunAsync(Later)).ShouldBe(new AdviceReviewRunOutcome(2, 0, 0));

        await AdviceReviewDb.SetAsync(world.Tenant, 12, null);
        (await RunAsync(Later)).ShouldBe(new AdviceReviewRunOutcome(2, 1, 0));

        await AdviceReviewDb.SetAsync(world.Tenant, null, null, AdviceReviewReasonKind.AssignedWithoutAdvice);
        (await RunAsync(Later)).ShouldBe(new AdviceReviewRunOutcome(2, 1, 0));

        await AdviceReviewDb.SetAsync(world.Tenant, null, null);
        (await RunAsync(Later)).ShouldBe(new AdviceReviewRunOutcome(2, 0, 0));
        foreach (var customer in new[] { world.Customer, world.OtherCustomer })
        {
            (await StoredAsync(customer.PublicId)).ShouldHaveSingleItem().Status.ShouldBe(AdviceReviewReasonStatus.Open);
        }
    }

    private sealed class FixedTime(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    /// <summary>The check, failing for one Customer.</summary>
    private sealed class FailingChecks(IApplicationDbContext db, int failOn) : AdviceReviewChecks(db)
    {
        public const string Message = "A check that fails.";

        public override Task<IReadOnlyList<AdviceReviewReason>> CheckAsync(
            int customerId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            customerId == failOn ? throw new InvalidOperationException(Message) : base.CheckAsync(customerId, now, cancellationToken);
    }
}
