using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>What the tests of the advice review check set and read straight in the database.</summary>
internal static class AdviceReviewDb
{
    public static Task SetAsync(Tenant tenant, int? reviewMonths, int? riskProfileMonths, params AdviceReviewReasonKind[] kinds) =>
        AdviceHttp.InDatabaseAsync(async db =>
        {
            var stored = await db.Tenants.SingleAsync(row => row.Id == tenant.Id);
            stored.SetAdviceReview(AdviceReviewSettings.Create(reviewMonths, riskProfileMonths, kinds));
            await db.SaveChangesAsync();
        });

    /// <summary>Runs the check of the Customer at <paramref name="now"/>, as the job and the check on demand run it.</summary>
    public static async Task<IReadOnlyList<AdviceReviewReason>> CheckAtAsync(User customer, DateTimeOffset now)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AdviceReviewChecks>().CheckAsync(customer.Id, now);
    }

    public static Task<DateTimeOffset?> CheckedAtAsync(User customer) => AdviceHttp.InDatabaseAsync(db =>
        db.AdviceReviewChecks.IgnoreQueryFilters()
            .Where(row => row.CustomerId == customer.Id)
            .Select(row => (DateTimeOffset?)row.CheckedAt)
            .SingleOrDefaultAsync());

    /// <summary>The row versions of what a check reads and may not change.</summary>
    public static Task<string[]> RowVersionsAsync() => AdviceHttp.InDatabaseAsync(async db =>
        (await db.AdviceRecords.IgnoreQueryFilters().AsNoTracking().OrderBy(row => row.Id).Select(row => row.RowVersion).ToListAsync())
        .Concat(await db.FactFinds.IgnoreQueryFilters().AsNoTracking().OrderBy(row => row.Id).Select(row => row.RowVersion).ToListAsync())
        .Concat(await db.RiskProfileAssessments.IgnoreQueryFilters().AsNoTracking().OrderBy(row => row.Id)
            .Select(row => row.RowVersion).ToListAsync())
        .Concat(await db.Portfolios.IgnoreQueryFilters().AsNoTracking().OrderBy(row => row.Id).Select(row => row.RowVersion!).ToListAsync())
        .Concat(await db.AccountPortfolioAssignments.IgnoreQueryFilters().AsNoTracking().OrderBy(row => row.Id)
            .Select(row => row.RowVersion).ToListAsync())
        .Select(Convert.ToBase64String)
        .ToArray());
}
