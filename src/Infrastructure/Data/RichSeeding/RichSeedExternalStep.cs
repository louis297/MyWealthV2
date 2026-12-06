using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Accounts.Commands.CloseAccount;
using MyWealthV2.Application.Accounts.Commands.CreateAccount;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.Transactions.Commands.CreateCashEntry;
using MyWealthV2.Application.Transactions.Commands.CreateDividend;
using MyWealthV2.Application.Transactions.Commands.CreateFxConversion;
using MyWealthV2.Application.Transactions.Commands.CreateInternalTransfer;
using MyWealthV2.Application.Transactions.Commands.CreateStockMovement;
using MyWealthV2.Application.Transactions.Commands.CreateTrade;
using MyWealthV2.Application.Transactions.Commands.CreateTransaction;
using MyWealthV2.Application.Transactions.Commands.ReverseTransaction;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R14–R18: opens the External accounts and enters their history through the commands, each as the
/// Customer's Adviser (R24): the entries in the order of the plan, then the reversals, then the closes.
/// </summary>
public static class RichSeedExternalStep
{
    private const string ExternalCustody = "External";

    public static async Task<ExternalPlan> RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        SeedWindow window,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var market = await MarketAsync(services, window, cancellationToken);
        var instruments = market.Ids;
        var plan = RichSeedExternal.Plan(settings, window, people, market.Catalog, market.Prices);
        var actor = services.GetRequiredService<IRichSeedActor>();
        var keys = new IdempotencyKeys(settings);

        var accounts = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var advisers = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var account in plan.Accounts)
        {
            var adviser = directory[account.AdviserEmail];
            advisers[account.Key] = adviser;
            accounts[account.Key] = await actor.SendAsync(adviser, new CreateAccountCommand
            {
                CustomerId = directory[account.CustomerEmail],
                Name = account.Name,
                Type = account.Type.ToString(),
                CustodyMode = ExternalCustody,
                Currency = account.Currency
            }, cancellationToken);
        }

        var currencies = plan.Accounts.ToDictionary(account => account.Key, account => account.Currency, StringComparer.Ordinal);
        var transactions = new Dictionary<int, Guid>();
        foreach (var entry in plan.Entries)
        {
            // An External conversion carries both amounts; the bought one is the sold one at the stored rate of the day.
            var bought = entry.Kind == PlannedEntryKind.FxConversion
                ? await BoughtAsync(services, entry, currencies[entry.AccountKey], currencies[entry.ToAccountKey!], cancellationToken)
                : (decimal?)null;
            var result = await actor.SendAsync(
                advisers[entry.AccountKey], Command(entry, accounts, instruments, keys.For("entry", entry.Number), bought), cancellationToken);
            transactions[entry.Number] = CreatedId(result);
        }

        foreach (var number in plan.Reversed)
        {
            var entry = plan.Entries.Single(item => item.Number == number);
            await actor.SendAsync(advisers[entry.AccountKey], new ReverseTransactionCommand
            {
                Id = transactions[number],
                IdempotencyKey = keys.For("reverse", number)
            }, cancellationToken);
        }

        foreach (var account in plan.Accounts.Where(account => account.Closed))
        {
            await actor.SendAsync(advisers[account.Key], new CloseAccountCommand
            {
                Id = accounts[account.Key],
                RowVersion = await RowVersionAsync(services, accounts[account.Key], cancellationToken)
            }, cancellationToken);
        }

        return plan;
    }

    private static MediatR.IRequest<IdempotentResult> Command(
        PlannedEntry entry, Dictionary<string, Guid> accounts, IReadOnlyDictionary<string, Guid> instruments, string key, decimal? bought)
    {
        var account = accounts[entry.AccountKey];
        return entry.Kind switch
        {
            // Transaction-create-routes R25: the amount is above 0; the route gives the direction.
            PlannedEntryKind.TransferIn or PlannedEntryKind.TransferOut => Routed(new CreateCashEntryCommand
            {
                AccountId = account,
                Amount = entry.Amount,
                BookedAt = entry.BookedAt,
                Memo = entry.Memo
            }, entry.Kind == PlannedEntryKind.TransferIn ? TransactionType.TransferIn : TransactionType.TransferOut, key),
            PlannedEntryKind.StockIn => Routed(new CreateStockInCommand
            {
                AccountId = account,
                InstrumentId = instruments[entry.Holdings!.Single().Symbol],
                Quantity = entry.Holdings!.Single().Quantity,
                Cost = entry.Holdings!.Single().Cost,
                BookedAt = entry.BookedAt,
                Memo = entry.Memo
            }, TransactionType.StockIn, key),
            PlannedEntryKind.OpeningHoldings => new CreateTransactionCommand
            {
                AccountId = account,
                Type = entry.Kind.ToString(),
                Security = entry.Holdings!.Select(holding => new CreateTransactionCommand.OpeningHoldingSecurity
                {
                    InstrumentId = instruments[holding.Symbol],
                    Quantity = holding.Quantity,
                    Cost = holding.Cost
                }).ToList(),
                BookedAt = entry.BookedAt,
                Memo = entry.Memo,
                IdempotencyKey = key
            },
            PlannedEntryKind.Buy or PlannedEntryKind.Sell => Routed(new CreateTradeCommand
            {
                AccountId = account,
                InstrumentId = instruments[entry.Symbol!],
                Quantity = entry.Quantity,
                Price = entry.Price,
                Fee = entry.Fee,
                BookedAt = entry.BookedAt,
                Memo = entry.Memo
            }, entry.Kind == PlannedEntryKind.Buy ? TransactionType.Buy : TransactionType.Sell, key),
            PlannedEntryKind.Split or PlannedEntryKind.Bonus => new CreateTransactionCommand
            {
                AccountId = account,
                Type = entry.Kind.ToString(),
                Security =
                [
                    new CreateTransactionCommand.OpeningHoldingSecurity
                    {
                        InstrumentId = instruments[entry.Symbol!],
                        Quantity = entry.Quantity
                    }
                ],
                BookedAt = entry.BookedAt,
                Memo = entry.Memo,
                IdempotencyKey = key
            },
            PlannedEntryKind.Dividend => new CreateDividendCommand
            {
                AccountId = account,
                InstrumentId = instruments[entry.Symbol!],
                Quantity = entry.Quantity,
                GrossAmount = entry.Amount,
                TaxSource = entry.TaxSource,
                Taxes = [new EnteredTaxBody { Kind = entry.Tax!.Kind, RatePercent = entry.Tax.RatePercent, Amount = entry.Tax.Amount }],
                BookedAt = entry.BookedAt,
                Memo = entry.Memo,
                IdempotencyKey = key,
                RequestPath = "/transactions/dividend"
            },
            PlannedEntryKind.InternalTransfer => new CreateInternalTransferCommand
            {
                FromAccountId = account,
                ToAccountId = accounts[entry.ToAccountKey!],
                Amount = entry.Amount,
                BookedAt = entry.BookedAt,
                Memo = entry.Memo,
                IdempotencyKey = key
            },
            PlannedEntryKind.FxConversion => new CreateFxConversionCommand
            {
                FromAccountId = account,
                ToAccountId = accounts[entry.ToAccountKey!],
                SellAmount = entry.Amount,
                BuyAmount = bought,
                BookedAt = entry.BookedAt,
                Memo = entry.Memo,
                IdempotencyKey = key
            },
            _ => throw new InvalidOperationException($"Entry {entry.Number} has no command: {entry.Kind}.")
        };
    }

    /// <summary>The command of a create route, with the route a request to it would have (transaction-create-routes R2).</summary>
    private static T Routed<T>(T command, TransactionType type, string key)
        where T : HandEntryCommand
    {
        command.SetRoute(new HandEntryRoute(type, key, "POST", HandEntryRules.PathOf(type)));
        return command;
    }

    private static async Task<decimal> BoughtAsync(
        IServiceProvider services, PlannedEntry entry, string sold, string boughtCurrency, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var day = DateOnly.FromDateTime(entry.BookedAt.UtcDateTime);
        var rate = await db.FxRates.AsNoTracking()
            .Where(row => row.BaseCurrency == sold && row.QuoteCurrency == boughtCurrency && row.AsOfDate <= day)
            .OrderByDescending(row => row.AsOfDate)
            .Select(row => row.Rate)
            .FirstAsync(cancellationToken);
        return decimal.Round(entry.Amount * rate, boughtCurrency == "JPY" ? 0 : 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>The id a create returns in its stored response, <c>{"id": "..."}</c>.</summary>
    private static Guid CreatedId(IdempotentResult result)
    {
        using var document = JsonDocument.Parse(result.Body);
        return document.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>
    /// Rich-seed-outside-development R17: the instruments the plan chooses from, the active instruments of the demo
    /// catalog, with their PublicIds and their prices stored in the seed window. Read after the market step has written
    /// its prices.
    /// </summary>
    public static async Task<ExternalMarket> MarketAsync(IServiceProvider services, SeedWindow window, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var symbols = DemoCatalog.Instruments.Select(instrument => instrument.Symbol).ToList();
        var rows = await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.IsActive && symbols.Contains(instrument.Symbol)
                && db.Tenants.Any(tenant => tenant.Id == instrument.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .OrderBy(instrument => instrument.Symbol)
            .Select(instrument => new { instrument.Id, instrument.PublicId, instrument.Symbol, instrument.QuoteCurrency, instrument.IssuerCountry })
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var prices = (await db.InstrumentPrices.AsNoTracking()
                .Where(price => ids.Contains(price.InstrumentId) && price.AsOfDate >= window.From && price.AsOfDate <= window.To)
                .Select(price => new { price.InstrumentId, price.AsOfDate, price.Price })
                .ToListAsync(cancellationToken))
            .GroupBy(price => price.InstrumentId)
            .ToDictionary(group => group.Key, group => group.ToDictionary(price => price.AsOfDate, price => price.Price));
        return new ExternalMarket(
            rows.Select(row => new CatalogInstrument(row.Symbol, row.QuoteCurrency.Trim(), row.IssuerCountry ?? "")).ToList(),
            rows.ToDictionary(row => row.Symbol, row => row.PublicId, StringComparer.Ordinal),
            new StoredPrices(rows.ToDictionary(
                row => row.Symbol,
                row => (IReadOnlyDictionary<DateOnly, decimal>)(prices.GetValueOrDefault(row.Id) ?? []),
                StringComparer.Ordinal)));
    }

    private static async Task<string> RowVersionAsync(IServiceProvider services, Guid accountId, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rowVersion = await db.Accounts.AsNoTracking()
            .Where(account => account.PublicId == accountId)
            .Select(account => account.RowVersion)
            .SingleAsync(cancellationToken);
        return Convert.ToBase64String(rowVersion ?? []);
    }
}

/// <summary>The demo catalog instruments the External plan chooses from, their PublicIds and their stored prices.</summary>
public sealed record ExternalMarket(
    IReadOnlyList<CatalogInstrument> Catalog, IReadOnlyDictionary<string, Guid> Ids, StoredPrices Prices);

/// <summary>R6: idempotency keys drawn from the generator, so a run's keys are the same every time.</summary>
public sealed class IdempotencyKeys(RichSeedSettings settings)
{
    public string For(string purpose, long sequence)
    {
        var bytes = new byte[16];
        RichSeedRandom.For(settings.Seed, $"idempotency:{purpose}", sequence).NextBytes(bytes);
        return new Guid(bytes).ToString();
    }
}
