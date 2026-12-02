using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>An instrument of the demo catalog with its quote currency, issuer country and opening price.</summary>
public sealed record CatalogInstrument(string Symbol, string QuoteCurrency, string IssuerCountry, decimal OpeningPrice);

public sealed record PlannedAccount(
    string Key, string CustomerEmail, string AdviserEmail, string Name, AccountType Type, string Currency, bool Closed);

public enum PlannedEntryKind
{
    TransferIn,
    TransferOut,
    OpeningHoldings,
    Buy,
    Sell,
    StockIn,
    Split,
    Bonus,
    Dividend,
    InternalTransfer,
    FxConversion
}

public sealed record PlannedHolding(string Symbol, decimal Quantity, decimal Cost);

public sealed record PlannedTax(string Kind, decimal RatePercent, decimal Amount);

/// <summary>
/// One entry. <see cref="Amount"/> is the cash amount of a transfer or a conversion's sell amount, or a dividend's gross;
/// <see cref="Quantity"/> is a trade's quantity or a split's new total. A late entry is created after every other one.
/// </summary>
public sealed record PlannedEntry(
    int Number,
    PlannedEntryKind Kind,
    string AccountKey,
    DateTimeOffset BookedAt,
    string Memo,
    decimal Amount = 0m,
    string? Symbol = null,
    decimal Quantity = 0m,
    decimal Price = 0m,
    decimal Fee = 0m,
    string? ToAccountKey = null,
    IReadOnlyList<PlannedHolding>? Holdings = null,
    string? TaxSource = null,
    PlannedTax? Tax = null,
    bool Late = false);

/// <summary><see cref="Entries"/> are in the order they are created; <see cref="Reversed"/> names entries by number.</summary>
public sealed record ExternalPlan(IReadOnlyList<PlannedAccount> Accounts, IReadOnlyList<PlannedEntry> Entries, IReadOnlyList<int> Reversed);

/// <summary>Rich-demo-seed R14–R18: the External accounts and their history.</summary>
public static class RichSeedExternal
{
    public static ExternalPlan Plan(
        RichSeedSettings settings, SeedWindow window, PeoplePlan people, IReadOnlyList<CatalogInstrument> catalog) =>
        new([], [], []);
}
