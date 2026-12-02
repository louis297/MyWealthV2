using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R24, R25, §9: portfolios with Custodial accounts, rebalances and orders in each status a person sets.
internal static class RichSeedTradingChecks
{
    // The first Custodial account holds the requests, and an open transfer of securities keeps a portfolio off it.
    internal static async Task Run_AssignsTheCustodialAccountsToTwoPortfolios()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var assigned = await db.AccountPortfolioAssignments.AsNoTracking()
            .Where(row => RichCustodial(db).Contains(row.AccountId))
            .Select(row => new { row.AccountId, Portfolio = db.Portfolios.Where(portfolio => portfolio.Id == row.PortfolioId).Select(portfolio => portfolio.Name).Single() })
            .ToListAsync();
        assigned.Select(row => row.AccountId).Order().ShouldBe((await RichCustodial(db).Order().ToListAsync()).Skip(1));
        assigned.Select(row => row.Portfolio).Distinct().Order().ShouldBe(RichSeedTrading.PortfolioNames.Order());
    }

    internal static async Task Run_LeavesARebalanceProposed_OneCancelled_AndOneConfirmed()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var statuses = await db.Rebalances.AsNoTracking()
            .Where(row => RichCustodial(db).Contains(row.AccountId))
            .Select(row => row.Status)
            .ToListAsync();
        statuses.ShouldContain(RebalanceStatus.Proposed);
        statuses.ShouldContain(RebalanceStatus.Cancelled);
        statuses.ShouldContain(status => status != RebalanceStatus.Proposed && status != RebalanceStatus.Cancelled);
        (await db.Orders.AsNoTracking().AnyAsync(order => order.RebalanceId != null && RichCustodial(db).Contains(order.AccountId)))
            .ShouldBeTrue("the confirmed rebalance placed its orders");
    }

    internal static async Task Run_PlacesAnOrderByHand_AndCancelsAnother()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var manual = await db.Orders.AsNoTracking()
            .Where(order => order.RebalanceId == null && RichCustodial(db).Contains(order.AccountId))
            .Select(order => order.Status)
            .ToListAsync();
        manual.ShouldContain(OrderStatus.Cancelled);
        manual.ShouldContain(status => status != OrderStatus.Cancelled);
    }

    private static IQueryable<int> RichCustodial(ApplicationDbContext db) =>
        db.Accounts.Where(account => account.CustodyMode == CustodyMode.Custodial && account.Name.StartsWith("Managed ")
                && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))
            .Select(account => account.Id);
}
