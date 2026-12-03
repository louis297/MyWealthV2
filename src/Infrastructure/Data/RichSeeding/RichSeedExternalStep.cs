using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Accounts.Commands.CloseAccount;
using MyWealthV2.Application.Accounts.Commands.CreateAccount;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.Transactions.Commands.CreateDividend;
using MyWealthV2.Application.Transactions.Commands.CreateFxConversion;
using MyWealthV2.Application.Transactions.Commands.CreateInternalTransfer;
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
        var (catalog, instruments) = await CatalogAsync(services, cancellationToken);
        var plan = RichSeedExternal.Plan(settings, window, people, catalog, new StoredPrices(new Dictionary<string, IReadOnlyDictionary<DateOnly, decimal>>()));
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
        PlannedEntry entry, Dictionary<string, Guid> accounts, Dictionary<string, Guid> instruments, string key, decimal? bought)
    {
        var account = accounts[entry.AccountKey];
        return entry.Kind switch
        {
            PlannedEntryKind.TransferIn or PlannedEntryKind.TransferOut => new CreateTransactionCommand
            {
                AccountId = account,
                Type = entry.Kind.ToString(),
                // The amount is signed: a transfer out takes cash.
                Amount = entry.Kind == PlannedEntryKind.TransferOut ? -entry.Amount : entry.Amount,
                BookedAt = entry.BookedAt,
                Memo = entry.Memo,
                IdempotencyKey = key
            },
            PlannedEntryKind.OpeningHoldings or PlannedEntryKind.StockIn => new CreateTransactionCommand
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
            PlannedEntryKind.Buy or PlannedEntryKind.Sell => new CreateTransactionCommand
            {
                AccountId = account,
                Type = entry.Kind.ToString(),
                Security =
                [
                    new CreateTransactionCommand.OpeningHoldingSecurity
                    {
                        InstrumentId = instruments[entry.Symbol!],
                        Quantity = entry.Quantity,
                        Price = entry.Price
                    }
                ],
                Fee = entry.Fee,
                BookedAt = entry.BookedAt,
                Memo = entry.Memo,
                IdempotencyKey = key
            },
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

    /// <summary>The demo catalog instruments that are active and have TestSeed's opening price, and their PublicIds.</summary>
    private static async Task<(List<CatalogInstrument> Catalog, Dictionary<string, Guid> Ids)> CatalogAsync(
        IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var symbols = DemoCatalog.Instruments.Select(instrument => instrument.Symbol).ToList();
        var rows = await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.IsActive && symbols.Contains(instrument.Symbol)
                && db.Tenants.Any(tenant => tenant.Id == instrument.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(instrument => new
            {
                instrument.PublicId,
                instrument.Symbol,
                instrument.QuoteCurrency,
                instrument.IssuerCountry,
                Opening = db.InstrumentPrices
                    .Where(price => price.InstrumentId == instrument.Id && price.AsOfDate == RichSeedMarket.OpeningDay)
                    .Select(price => (decimal?)price.Price)
                    .FirstOrDefault()
            })
            .Where(instrument => instrument.Opening != null)
            .OrderBy(instrument => instrument.Symbol)
            .ToListAsync(cancellationToken);
        return (
            rows.Select(row => new CatalogInstrument(row.Symbol, row.QuoteCurrency, row.IssuerCountry ?? "", row.Opening!.Value)).ToList(),
            rows.ToDictionary(row => row.Symbol, row => row.PublicId, StringComparer.Ordinal));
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
