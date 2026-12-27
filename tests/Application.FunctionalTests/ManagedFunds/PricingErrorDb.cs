using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The pricing errors as the database has them (docs/features/fund-pricing-errors.md R25 to R36), and what they
/// posted.</summary>
internal static class PricingErrorDb
{
    /// <summary>The error with its lines.</summary>
    public static Task<PricingError> FindAsync(Guid errorId) =>
        ReadAsync(db => db.PricingErrors.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
            .SingleAsync(row => row.PublicId == errorId));

    /// <summary>The line of an Account in an error.</summary>
    public static Task<PricingErrorCompensationLine> LineAsync(Guid errorId, Guid accountId) =>
        ReadAsync(db => db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => db.PricingErrors.IgnoreQueryFilters().Any(error => error.Id == row.PricingErrorId && error.PublicId == errorId)
                                && db.Accounts.IgnoreQueryFilters().Any(account => account.Id == row.AccountId && account.PublicId == accountId)));

    /// <summary>What an error posted: for its lines and for the firm's payment, oldest first.</summary>
    public static Task<List<Transaction>> PostedAsync(Guid errorId) =>
        ReadAsync(async db =>
        {
            var lines = await db.PricingErrorCompensationLines.IgnoreQueryFilters()
                .Where(row => db.PricingErrors.IgnoreQueryFilters().Any(error => error.Id == row.PricingErrorId && error.PublicId == errorId))
                .Select(row => row.PublicId).ToListAsync();
            return await db.Transactions.IgnoreQueryFilters().AsNoTracking()
                .Include(row => row.CashLegs).Include(row => row.SecurityLegs).Include(row => row.UnitDealingDetail).Include(row => row.BankReceiptDetail)
                .Where(row => (row.SourceKind == TransactionSourceKind.PricingErrorCompensation && lines.Contains(row.SourcePublicId!.Value))
                              || (row.SourceKind == TransactionSourceKind.PricingErrorPayment && row.SourcePublicId == errorId))
                .OrderBy(row => row.Id).ToListAsync();
        });

    /// <summary>What was posted for one source, oldest first.</summary>
    public static Task<List<Transaction>> OfSourceAsync(TransactionSourceKind kind, Guid sourceId) =>
        ReadAsync(db => db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.CashLegs).Include(row => row.BankReceiptDetail).Include(row => row.PaymentDetail)
            .Where(row => row.SourceKind == kind && row.SourcePublicId == sourceId)
            .OrderBy(row => row.Id).ToListAsync());

    public static async Task CloseAsync(Guid accountId, AccountStatus status = AccountStatus.Closed)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Accounts.IgnoreQueryFilters()
            .Where(row => row.PublicId == accountId)
            .ExecuteUpdateAsync(row => row.SetProperty(account => account.Status, status))).ShouldBe(1);
    }

    /// <summary>Puts the firm's payment on the account of the fund on a day of the past, as if its line had come then.</summary>
    public static async Task BookPaymentOnAsync(Guid errorId, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Transactions.IgnoreQueryFilters()
                .Where(row => row.SourceKind == TransactionSourceKind.PricingErrorPayment && row.SourcePublicId == errorId)
                .ExecuteUpdateAsync(row => row.SetProperty(transaction => transaction.BookedAt, FundValuationDb.At(day, 13))))
            .ShouldBe(1);
    }

    /// <summary>A run in which the entry of the compensation line <paramref name="linePublicId"/> fails (R31).</summary>
    public static async Task<ValuationRun> RunFailingAsync(int tenantId, DateOnly throughDate, Guid linePublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.SavingChanges += (_, _) =>
        {
            if (db.ChangeTracker.Entries<Transaction>().Any(entry => entry.State == EntityState.Added && entry.Entity.SourcePublicId == linePublicId))
            {
                throw new InvalidOperationException("The compensation failed on purpose.");
            }
        };
        return await scope.ServiceProvider.GetRequiredService<IRunValuations>()
            .RunAsync(tenantId, throughDate, ValuationRunTrigger.Scheduled, null, CancellationToken.None);
    }

    private static async Task<T> ReadAsync<T>(Func<ApplicationDbContext, Task<T>> read)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}

/// <summary>
/// The dealing test world with an error whose compensation is money. For the Tuesday, priced at 1.0000 where 0.9900 is right, Ned
/// paid 1,000.00 from one account and redeemed 2,000 units on the other. The first one redeemed everything for the Wednesday. Every
/// payment arrived. So the fund owes the first account 10.00, and the firm owes the fund the 20.00 that the second got too much.
/// </summary>
internal static class FormerHolderWorld
{
    /// <summary>The world after the Thursday, with the error approved. The run of the Friday applies it.</summary>
    public static async Task<(DealingWorld World, Guid ErrorId)> CreateAsync()
    {
        var world = await DealingWorld.CreateAsync(cash: 1_000m);
        await DealingDb.ApplyAsync(world.FundId, world.CashId, 1_000m, FundUnitWorld.Day(1));
        await DealingDb.RedeemAsync(world.FundId, world.HolderId, RedemptionForm.Units, 2_000m, FundUnitWorld.Day(1));
        await DealingDb.RedeemAsync(world.FundId, world.CashId, RedemptionForm.All, null, FundUnitWorld.Day(2));
        await world.Units.RunAsync(3);
        foreach (var settlement in await DealingSettlementDb.OfAsync(world.FundId))
        {
            await DealingSettlementDb.PayAsync(world, settlement);
        }

        var id = await PricingErrorHttp.RecordAsync(
            world.Admin, world.FundId, PricingErrorHttp.Body(null, (FundUnitWorld.Day(1), 990_000m)));
        await PricingErrorHttp.DecideAsync(world.Fund, id);
        return (world, id);
    }
}
