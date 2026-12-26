using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Instructions of a pricing day of the past, which no route enters (docs/features/fund-dealing.md §10), and what
/// dealing them wrote.</summary>
internal static class DealingDb
{
    public static Task<Guid> ApplyAsync(Guid fundId, Guid accountId, decimal amount, DateOnly pricingDay) =>
        EnterAsync(fundId, accountId, pricingDay, (fund, account, day, user, at) =>
            DealingInstruction.EnterApplication(fund, account, amount, day, null, user, at));

    /// <summary><paramref name="requested"/> is units or an amount by the <paramref name="form"/>, and nothing for all.</summary>
    public static Task<Guid> RedeemAsync(Guid fundId, Guid accountId, RedemptionForm form, decimal? requested, DateOnly pricingDay) =>
        EnterAsync(fundId, accountId, pricingDay, (fund, account, day, user, at) =>
            DealingInstruction.EnterRedemption(fund, account, form, requested, day, null, user, at));

    /// <summary>The cut-off is 02:00 UTC of the pricing day, and the instruction was entered an hour before it.</summary>
    private static async Task<Guid> EnterAsync(
        Guid fundId, Guid accountId, DateOnly pricingDay,
        Func<ManagedFund, Account, DealingDay, int, DateTimeOffset, DealingInstruction> enter)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await db.ManagedFunds.IgnoreQueryFilters().SingleAsync(row => row.PublicId == fundId);
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var user = await db.DomainUsers.IgnoreQueryFilters().Where(row => row.TenantId == fund.TenantId).Select(row => row.Id).FirstAsync();
        var instruction = enter(
            fund, account, new DealingDay(pricingDay, FundValuationDb.At(pricingDay)), user, FundValuationDb.At(pricingDay, 1));
        instruction.CreatedBy = "test";
        db.DealingInstructions.Add(instruction);
        await db.SaveChangesAsync();
        return instruction.PublicId;
    }

    /// <summary>The Transaction of a dealt instruction with its legs and its detail.</summary>
    public static async Task<Transaction> TransactionAsync(DealingInstruction instruction)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.CashLegs).Include(row => row.SecurityLegs).Include(row => row.UnitDealingDetail)
            .SingleAsync(row => row.Id == instruction.TransactionId);
    }

    public static async Task<Guid> TransactionIdAsync(int id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters()
            .Where(row => row.Id == id).Select(row => row.PublicId).SingleAsync();
    }

    /// <summary>The register lines of the fund, oldest first.</summary>
    public static async Task<List<UnitRegisterLine>> LinesAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == fundId))
            .OrderBy(row => row.Id).ToListAsync();
    }

    public static async Task<Holding?> HoldingAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Holdings.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => db.Accounts.IgnoreQueryFilters().Any(account => account.Id == row.AccountId && account.PublicId == accountId));
    }

    public static async Task<(DateOnly? Valued, DateOnly? Priced, DateOnly? Dealt)> ThroughAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var fund = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.PublicId == fundId);
        return (fund.ValuedThrough, fund.PricedThrough, fund.DealtThrough);
    }

    /// <summary>A run in which the write of the register line of the instruction <paramref name="id"/> fails (R22).</summary>
    public static async Task<ValuationRun> RunFailingAsync(int tenantId, DateOnly throughDate, Guid id)
    {
        var failing = (await DealingHttp.FindAsync(id)).Id;
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.SavingChanges += (_, _) =>
        {
            if (db.ChangeTracker.Entries<UnitRegisterLine>()
                .Any(entry => entry.State == EntityState.Added && entry.Entity.DealingInstructionId == failing))
            {
                throw new InvalidOperationException("The deal failed on purpose.");
            }
        };
        return await scope.ServiceProvider.GetRequiredService<IRunValuations>()
            .RunAsync(tenantId, throughDate, ValuationRunTrigger.Scheduled, null, CancellationToken.None);
    }
}
