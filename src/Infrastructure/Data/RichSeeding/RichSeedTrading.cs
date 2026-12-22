using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Orders.Commands;
using MyWealthV2.Application.Portfolios.Commands.AssignPortfolio;
using MyWealthV2.Application.Portfolios.Commands.CreatePortfolio;
using MyWealthV2.Application.Portfolios.Commands.RebalanceAccount;
using MyWealthV2.Application.Rebalances.Commands;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R24, R25, §9: two portfolios that hold the Custodial accounts, rebalances left proposed, cancelled and
/// confirmed, and orders placed by hand. The broker fills the orders when the worker sends them.
/// </summary>
public static class RichSeedTrading
{
    public static readonly string[] PortfolioNames = ["Global equities", "NZ income"];

    public static async Task RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        IReadOnlyList<RichSeedCustodial.OpenedAccount> accounts,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var keys = new IdempotencyKeys(settings);
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];

        // The first account holds the requests, and an open transfer of securities keeps a portfolio off it; the
        // others are given one. An open order keeps a portfolio off an account too, so the orders by hand go on the
        // first account: one stays placed, one is cancelled.
        var trading = accounts.Skip(1).ToList();
        var traded = accounts[0];
        var tradedAdviser = directory[traded.AdviserEmail];
        var symbol = traded.Currency == "USD" ? "AAPL" : "FPH";
        var orders = new List<Guid>();
        foreach (var (quantity, index) in new[] { 5m, 8m }.Select((quantity, index) => (quantity, index)))
        {
            orders.Add(CreatedId(await actor.SendAsync(tradedAdviser, new PlaceOrderCommand
            {
                AccountId = traded.Id,
                InstrumentId = await InstrumentAsync(services, symbol, cancellationToken),
                Side = "Buy",
                Quantity = quantity,
                Memo = index == 0 ? "Customer asked to add to the position" : "Placed in error",
                IdempotencyKey = keys.For("order", index)
            }, cancellationToken)));
        }

        await actor.SendAsync(tradedAdviser, new CancelOrderCommand
        {
            Id = orders[1],
            Note = "Placed in error.",
            RowVersion = await RowVersionAsync(services, db => db.Orders.Where(row => row.PublicId == orders[1]).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);

        // Two portfolios, one per client money currency.
        var portfolios = new Dictionary<string, Guid>(StringComparer.Ordinal)
        {
            ["USD"] = await CreatePortfolioAsync(actor, services, tenantAdmin, PortfolioNames[0], "USD", DemoPortfolioPurpose.GlobalEquities,
                [("VTI", 50m), ("AAPL", 25m), ("MSFT", 25m)], cancellationToken),
            ["NZD"] = await CreatePortfolioAsync(actor, services, tenantAdmin, PortfolioNames[1], "NZD", DemoPortfolioPurpose.NzIncome,
                [("AIA", 40m), ("FPH", 30m), ("MEL", 30m)], cancellationToken)
        };

        // Each assignment proposes a rebalance; they stay proposed but the first trading account's.
        var proposals = new List<Guid>();
        foreach (var account in trading)
        {
            var proposal = await actor.SendAsync(directory[account.AdviserEmail], new AssignPortfolioCommand
            {
                AccountId = account.Id,
                PortfolioId = portfolios[account.Currency]
            }, cancellationToken);
            proposals.Add(proposal.RebalanceId);
        }

        // The first trading account's proposal is cancelled, proposed again and confirmed: its orders go to the broker.
        var first = trading[0];
        var firstAdviser = directory[first.AdviserEmail];
        await actor.SendAsync(firstAdviser, new CancelRebalanceCommand
        {
            Id = proposals[0],
            Note = "Waiting for the customer's transfer in to arrive.",
            RowVersion = await RebalanceVersionAsync(services, proposals[0], cancellationToken)
        }, cancellationToken);
        var again = await actor.SendAsync(firstAdviser, new RebalanceAccountCommand { AccountId = first.Id }, cancellationToken);
        await actor.SendAsync(firstAdviser, new ConfirmRebalanceCommand
        {
            Id = again.RebalanceId,
            RowVersion = await RebalanceVersionAsync(services, again.RebalanceId, cancellationToken)
        }, cancellationToken);
    }

    private static async Task<Guid> CreatePortfolioAsync(
        IRichSeedActor actor,
        IServiceProvider services,
        Guid tenantAdmin,
        string name,
        string currency,
        DemoPortfolioPurpose purpose,
        (string Symbol, decimal Weight)[] lines,
        CancellationToken cancellationToken)
    {
        var inputs = new List<CreatePortfolioCommand.PortfolioLineInput>();
        foreach (var (symbol, weight) in lines)
        {
            inputs.Add(new CreatePortfolioCommand.PortfolioLineInput
            {
                InstrumentId = await InstrumentAsync(services, symbol, cancellationToken),
                TargetWeight = weight
            });
        }

        return await actor.SendAsync(tenantAdmin, new CreatePortfolioCommand
        {
            Name = name,
            BaseCurrency = currency,
            Lines = inputs,
            Description = purpose.Description,
            Objective = purpose.Objective,
            SuitedProfiles = [.. await SuitedProfilesAsync(services, purpose, cancellationToken)]
        }, cancellationToken);
    }

    /// <summary>Portfolio-purpose R32: a name that is not on the firm's current list is left out.</summary>
    private static async Task<IReadOnlyList<string>> SuitedProfilesAsync(
        IServiceProvider services, DemoPortfolioPurpose purpose, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantId = await db.Tenants.Where(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode)
            .Select(row => row.Id)
            .SingleAsync(cancellationToken);
        return await purpose.SuitedProfilesOfAsync(db, tenantId, cancellationToken);
    }

    private static Task<string> RebalanceVersionAsync(IServiceProvider services, Guid id, CancellationToken cancellationToken) =>
        RowVersionAsync(services, db => db.Rebalances.Where(row => row.PublicId == id).Select(row => row.RowVersion), cancellationToken);

    private static Guid CreatedId(Application.Transactions.IdempotentResult result)
    {
        using var document = JsonDocument.Parse(result.Body);
        return document.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<string> RowVersionAsync(
        IServiceProvider services, Func<ApplicationDbContext, IQueryable<byte[]>> query, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return Convert.ToBase64String(await query(db).AsNoTracking().SingleAsync(cancellationToken));
    }

    private static async Task<Guid> InstrumentAsync(IServiceProvider services, string symbol, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Instruments.AsNoTracking()
            .Where(row => row.Symbol == symbol
                && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(row => row.PublicId)
            .SingleAsync(cancellationToken);
    }
}
