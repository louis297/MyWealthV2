using MyWealthV2.Infrastructure.Data.RichSeeding;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

/// <summary>
/// An independent walk of a planned history in the order of the dates, as the entry check sees it: the cash and the
/// quantity of each holding after each entry. A conversion's bought amount is not known before the rate is read, so it
/// counts as nothing.
/// </summary>
internal static class ExternalPlanReplay
{
    internal sealed record End(decimal Cash, IReadOnlyDictionary<string, decimal> Holdings);

    public static List<string> Walk(ExternalPlan plan, IReadOnlyList<PlannedEntry> entries) => Run(plan, entries).Problems;

    public static Dictionary<string, End> Ends(ExternalPlan plan, IReadOnlyList<PlannedEntry> entries) => Run(plan, entries).Ends;

    private static (List<string> Problems, Dictionary<string, End> Ends) Run(ExternalPlan plan, IReadOnlyList<PlannedEntry> entries)
    {
        var cash = plan.Accounts.ToDictionary(account => account.Key, _ => 0m);
        var holdings = plan.Accounts.ToDictionary(account => account.Key, _ => new Dictionary<string, decimal>(StringComparer.Ordinal));
        var problems = new List<string>();

        foreach (var entry in entries.OrderBy(entry => entry.BookedAt).ThenBy(entry => entry.Number))
        {
            var held = holdings[entry.AccountKey];
            switch (entry.Kind)
            {
                case PlannedEntryKind.TransferIn:
                    cash[entry.AccountKey] += entry.Amount;
                    break;
                case PlannedEntryKind.TransferOut:
                    cash[entry.AccountKey] -= entry.Amount;
                    break;
                case PlannedEntryKind.OpeningHoldings:
                    foreach (var holding in entry.Holdings!)
                    {
                        held[holding.Symbol] = held.GetValueOrDefault(holding.Symbol) + holding.Quantity;
                    }

                    break;
                case PlannedEntryKind.Buy:
                    cash[entry.AccountKey] -= entry.Quantity * entry.Price + entry.Fee;
                    held[entry.Symbol!] = held.GetValueOrDefault(entry.Symbol!) + entry.Quantity;
                    break;
                case PlannedEntryKind.Sell:
                    cash[entry.AccountKey] += entry.Quantity * entry.Price - entry.Fee;
                    held[entry.Symbol!] = held.GetValueOrDefault(entry.Symbol!) - entry.Quantity;
                    break;
                case PlannedEntryKind.StockIn:
                    held[entry.Symbol!] = held.GetValueOrDefault(entry.Symbol!) + entry.Quantity;
                    break;
                case PlannedEntryKind.Split or PlannedEntryKind.Bonus:
                    if (held.GetValueOrDefault(entry.Symbol!) <= 0m)
                    {
                        problems.Add($"{entry.Number}: {entry.Kind} of {entry.Symbol} with no holding");
                    }

                    held[entry.Symbol!] = entry.Quantity;
                    break;
                case PlannedEntryKind.Dividend:
                    cash[entry.AccountKey] += entry.Amount - (entry.Tax?.Amount ?? 0m);
                    break;
                case PlannedEntryKind.InternalTransfer:
                    cash[entry.AccountKey] -= entry.Amount;
                    cash[entry.ToAccountKey!] += entry.Amount;
                    break;
                case PlannedEntryKind.FxConversion:
                    cash[entry.AccountKey] -= entry.Amount;
                    break;
            }

            if (cash[entry.AccountKey] < 0m)
            {
                problems.Add($"{entry.Number}: cash of {entry.AccountKey} is {cash[entry.AccountKey]}");
            }

            if (held.Values.Any(quantity => quantity < 0m))
            {
                problems.Add($"{entry.Number}: a holding of {entry.AccountKey} is below 0");
            }
        }

        var ends = plan.Accounts.ToDictionary(
            account => account.Key,
            account => new End(
                cash[account.Key],
                holdings[account.Key].Where(pair => pair.Value != 0m).ToDictionary(pair => pair.Key, pair => pair.Value)));
        return (problems, ends);
    }
}
