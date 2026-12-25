using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.FunctionalTests.Withdrawals;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.AccountClosures;

/// <summary>
/// The world of advisory-fee-at-closure §1.1 on the withdrawals test world: Ned's Custodial USD account, funded with
/// <c>funding</c> through the fake bank feed, opened on 25 March, with a Verified USD nominated bank account, and the
/// Tenant's USD schedule 1.00 % from 0 and 0.75 % from 500,000 in effect from Thursday 1 April. The days of §1.1 are
/// moved to 2021 (<see cref="AdvisoryFees.CollectionWorld.On"/>), so every day is long final; stored valuations are
/// written as rows and <c>ValuedThrough</c> is moved by the test. §1.1 is in NZD; the figures are the same in USD.
/// </summary>
internal static class ClosureFeeWorld
{
    public static async Task<WithdrawalWorld> CreateAsync(decimal funding, bool schedule = true)
    {
        var world = await WithdrawalWorld.CreateAsync(funding: funding);
        if (schedule)
        {
            await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), S1);
        }

        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        return world;
    }

    /// <summary>Requests the closure as the Adviser with the world's payee, and answers the closure's id.</summary>
    public static Task<Guid> CloseAsync(WithdrawalWorld world) =>
        AccountClosureHttp.RequestAsync(world.Adviser, world.AccountId, world.NominatedBankAccountId);

    /// <summary>The advisory fee runs of the Tenant with the trigger <c>AccountClosure</c>.</summary>
    public static async Task<List<AdvisoryFeeRun>> ClosureRunsAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.AdvisoryFeeRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Trigger == AdvisoryFeeRunTrigger.AccountClosure)
            .OrderBy(row => row.Id)
            .ToListAsync();
    }

    public static async Task<int> AccountInternalIdAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Accounts.IgnoreQueryFilters().Where(row => row.PublicId == accountId).Select(row => row.Id).SingleAsync();
    }

    /// <summary>
    /// A completed account closure of the account on <paramref name="completedOn"/> 10:00 UTC that collected no advisory
    /// fee, written straight to the database as a closure before advisory-fee-at-closure would have left it. The Account
    /// stays Open, as if it had been reopened since.
    /// </summary>
    public static async Task InsertCompletedClosureAsync(Guid accountId, DateOnly completedOn)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var at = new DateTimeOffset(completedOn.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero);
        var closure = AccountClosure.CompleteAtOnce(
            account.TenantId, account.Id, account.Currency, account.CustomerId!.Value, at, "Closed before the fee step", 0m, null, null);
        closure.CreatedBy = "test";
        db.AccountClosures.Add(closure);
        await db.SaveChangesAsync();
    }
}
