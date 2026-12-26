using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The settlements of a fund and their payments as the database has them (docs/features/fund-dealing.md R23 to
/// R26), and the two bank accounts they are between.</summary>
internal static class DealingSettlementDb
{
    public static async Task<List<DealingSettlement>> OfAsync(Guid fundId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DealingSettlements.IgnoreQueryFilters().AsNoTracking()
            .Where(row => db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == row.ManagedFundId && fund.PublicId == fundId))
            .OrderBy(row => row.PricingDay).ThenBy(row => row.Direction).ToListAsync();
    }

    public static async Task<DealingSettlement> FindAsync(int id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DealingSettlements.IgnoreQueryFilters()
            .AsNoTracking().SingleAsync(row => row.Id == id);
    }

    public static async Task<List<OutgoingPayment>> PaymentsAsync(int settlementId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().OutgoingPayments.IgnoreQueryFilters()
            .AsNoTracking().Where(row => row.DealingSettlementId == settlementId).OrderBy(row => row.Id).ToListAsync();
    }

    /// <summary>The client money account of the firm and the bank account of the fund, in NZD.</summary>
    public static async Task<(ClientMoneyAccount ClientMoney, ClientMoneyAccount FundBank)> BanksAsync(FundWorld world) =>
        (await BankFeedHttp.ClientMoneyAccountAsync(world.Tenant.Id, "NZD"), await FundOutsideHttp.BankAccountAsync(world.Fund, "NZD"));

    /// <summary>Cash that leaves the fund today, after every day that a test values, so that no price changes.</summary>
    public static Task SpendAsync(DealingWorld world, decimal amount) =>
        PostedBeforeTheEntryCheck.InsertCashAsync(world.Units.CashAccountId, "TransferOut", -amount, DateTimeOffset.UtcNow.ToString("o"));

    /// <summary>Takes a bank account out of use, or puts it back, straight in the database.</summary>
    public static async Task SetActiveAsync(int bankAccountId, bool active)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().ClientMoneyAccounts.IgnoreQueryFilters()
            .Where(row => row.Id == bankAccountId).ExecuteUpdateAsync(row => row.SetProperty(bank => bank.IsActive, active));
    }
}
