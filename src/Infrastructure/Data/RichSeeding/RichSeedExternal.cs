using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>An instrument of the demo catalog with its quote currency and issuer country.</summary>
public sealed record CatalogInstrument(string Symbol, string QuoteCurrency, string IssuerCountry);

/// <summary>
/// Rich-seed-outside-development R17: the stored prices of the demo catalog in the seed window, read after the seed has
/// written its own. A trade is priced at the price stored on or before its day.
/// </summary>
public sealed class StoredPrices
{
    private readonly Dictionary<string, (DateOnly[] Days, decimal[] Prices)> _bySymbol;

    public StoredPrices(IReadOnlyDictionary<string, IReadOnlyDictionary<DateOnly, decimal>> bySymbol)
    {
        _bySymbol = bySymbol
            .Where(series => series.Value.Count > 0)
            .ToDictionary(
                series => series.Key,
                series =>
                {
                    var rows = series.Value.OrderBy(row => row.Key).ToList();
                    return (rows.Select(row => row.Key).ToArray(), rows.Select(row => row.Value).ToArray());
                },
                StringComparer.Ordinal);
    }

    public bool Has(string symbol) => _bySymbol.ContainsKey(symbol);

    /// <summary>
    /// The price stored on or before <paramref name="day"/>, as every read takes the latest earlier row
    /// (instrument-prices R6). Before the first row, which only a window that starts on a weekend has, the first row's.
    /// </summary>
    public decimal On(string symbol, DateOnly day)
    {
        var (days, prices) = _bySymbol.TryGetValue(symbol, out var series)
            ? series
            : throw new InvalidOperationException($"No price is stored for {symbol} in the seed window.");
        var index = Array.BinarySearch(days, day);
        if (index < 0)
        {
            index = ~index - 1;
        }

        return prices[Math.Max(index, 0)];
    }
}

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

/// <summary>
/// Rich-demo-seed R14–R18: the External accounts and their history. Each Customer's year is built in the order of the
/// dates against a running balance of each Account, so no entry takes cash or a holding below 0, as the entry check
/// requires. The late StockIns only add, so the history is valid with or without them.
/// </summary>
public static class RichSeedExternal
{
    private const int LateEntries = 3;
    private const int Reversals = 3;

    private static readonly (AccountType Type, string Currency, string Name)[] Extras =
    [
        (AccountType.Brokerage, "USD", "US shares"),
        (AccountType.Brokerage, "NZD", "NZX portfolio"),
        (AccountType.Other, "NZD", "Term deposit"),
        (AccountType.Brokerage, "AUD", "ASX shares"),
        (AccountType.Cash, "NZD", "Cash at home"),
        (AccountType.Brokerage, "GBP", "UK shares"),
        (AccountType.Brokerage, "EUR", "European shares"),
        (AccountType.Bank, "AUD", "Sydney account"),
        (AccountType.Bank, "USD", "USD savings"),
        (AccountType.Brokerage, "JPY", "Japan shares")
    ];

    public static ExternalPlan Plan(
        RichSeedSettings settings, SeedWindow window, PeoplePlan people, IReadOnlyList<CatalogInstrument> catalog, StoredPrices prices)
    {
        var market = new Market(catalog.Where(item => prices.Has(item.Symbol)).ToList(), prices);
        var active = people.Customers.Where(customer => !customer.Disabled).ToList();
        var accounts = new List<PlannedAccount>();
        var drafts = new List<Draft>();
        var extra = 0;
        for (var index = 0; index < active.Count; index++)
        {
            var random = RichSeedRandom.For(settings.Seed, "external-customer", index);
            var owned = AccountsOf(index, active.Count, active[index], random, ref extra);
            accounts.AddRange(owned.Select(item => item.Account));
            drafts.AddRange(new CustomerYear(index, owned, market, window, random).Build());
        }

        // Created in the order of the dates; numbered in that order.
        var entries = drafts.OrderBy(draft => draft.BookedAt).ThenBy(draft => draft.Sequence)
            .Select((draft, position) => draft.Entry with { Number = position + 1 })
            .ToList();
        entries.AddRange(Late(settings, entries, market, entries.Count));
        return new ExternalPlan(accounts, entries, Reversed(settings, entries, accounts));
    }

    private static List<Owned> AccountsOf(int index, int count, PlannedCustomer customer, Random random, ref int extra)
    {
        var templates = new List<(AccountType Type, string Currency, string Name, Role Role)>
        {
            (AccountType.Bank, "NZD", "Everyday account", Role.Plain)
        };

        // R17: the edge amounts.
        switch (index)
        {
            case 0:
                templates.Add((AccountType.Brokerage, "JPY", "Tokyo equities", Role.HugeYen));
                break;
            case 1:
                templates.Add((AccountType.Brokerage, "USD", "US growth portfolio", Role.BigDollar));
                break;
            case 2:
                templates.Add((AccountType.Cash, "NZD", "Petty cash", Role.EndsAtZero));
                break;
        }

        var extras = 1 + random.Next(2);
        for (var i = 0; i < extras; i++)
        {
            var template = Extras[extra++ % Extras.Length];
            templates.Add((template.Type, template.Currency, template.Name, Role.Plain));
        }

        // R14: one closed Account per five Customers.
        if (index % 5 == 4 || (count < 5 && index == count - 1))
        {
            templates.Add((AccountType.Other, "NZD", "Old savings", Role.Closed));
        }

        return templates
            .Select((template, position) => new Owned(
                new PlannedAccount(
                    $"{customer.Email}#{position + 1}",
                    customer.Email,
                    customer.AdviserEmail,
                    template.Name,
                    template.Type,
                    template.Currency,
                    template.Role == Role.Closed),
                template.Role))
            .ToList();
    }

    /// <summary>R18: StockIns dated two days before the first Sell of a holding that has no split or bonus.</summary>
    private static IEnumerable<PlannedEntry> Late(
        RichSeedSettings settings, List<PlannedEntry> entries, Market market, int numbered)
    {
        var split = entries.Where(entry => entry.Kind is PlannedEntryKind.Split or PlannedEntryKind.Bonus)
            .Select(entry => (entry.AccountKey, entry.Symbol))
            .ToHashSet();
        var candidates = entries.Where(entry => entry.Kind == PlannedEntryKind.Sell && !split.Contains((entry.AccountKey, entry.Symbol)))
            .GroupBy(entry => (entry.AccountKey, entry.Symbol))
            .Select(group => group.First())
            .ToList();
        var random = RichSeedRandom.For(settings.Seed, "external-late", 0);
        random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(candidates));
        var number = numbered;
        foreach (var sell in candidates.Take(LateEntries))
        {
            var bookedAt = sell.BookedAt.AddDays(-2);
            var day = DateOnly.FromDateTime(bookedAt.UtcDateTime);
            var currency = market.CurrencyOf(sell.Symbol!);
            var quantity = currency == "JPY" ? 100m : 5m;
            yield return new PlannedEntry(
                ++number,
                PlannedEntryKind.StockIn,
                sell.AccountKey,
                bookedAt,
                "Shares moved in from another broker",
                Symbol: sell.Symbol,
                Quantity: quantity,
                Holdings: [new PlannedHolding(sell.Symbol!, quantity, Money.Round(quantity * market.PriceOn(sell.Symbol!, day), currency))],
                Late: true);
        }
    }

    /// <summary>Three transfers out of different bank accounts that stay open, from the middle of the year.</summary>
    private static List<int> Reversed(RichSeedSettings settings, List<PlannedEntry> entries, List<PlannedAccount> accounts)
    {
        var banks = accounts.Where(account => account.Type == AccountType.Bank && !account.Closed)
            .Select(account => account.Key)
            .ToHashSet();
        var candidates = entries.Where(entry => entry.Kind == PlannedEntryKind.TransferOut && !entry.Late && banks.Contains(entry.AccountKey))
            .GroupBy(entry => entry.AccountKey)
            .Select(group => group.ElementAt(group.Count() / 2))
            .ToList();
        var random = RichSeedRandom.For(settings.Seed, "external-reversed", 0);
        random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(candidates));
        return candidates.Take(Reversals).Select(entry => entry.Number).ToList();
    }

    private enum Role
    {
        Plain,
        HugeYen,
        BigDollar,
        EndsAtZero,
        Closed
    }

    private sealed record Owned(PlannedAccount Account, Role Role);

    private sealed record Draft(DateTimeOffset BookedAt, long Sequence, PlannedEntry Entry);

    private static class Money
    {
        public static int Places(string currency) => currency == "JPY" ? 0 : 2;

        public static decimal Round(decimal amount, string currency) =>
            decimal.Round(amount, Places(currency), MidpointRounding.AwayFromZero);

        /// <summary>A rough size of one New Zealand dollar in each currency, so amounts look alike across accounts.</summary>
        public static decimal Scale(string currency) => currency switch
        {
            "AUD" => 0.9m,
            "USD" => 0.6m,
            "EUR" => 0.55m,
            "GBP" => 0.47m,
            "JPY" => 90m,
            _ => 1m
        };

        /// <summary>An amount between <paramref name="low"/> and <paramref name="high"/> New Zealand dollars, with cents.</summary>
        public static decimal Between(Random random, decimal low, decimal high, string currency) =>
            Round((low + (high - low) * (decimal)random.NextDouble()) * Scale(currency), currency);
    }

    private sealed class Market(IReadOnlyList<CatalogInstrument> catalog, StoredPrices prices)
    {
        private readonly Dictionary<string, CatalogInstrument> _bySymbol = catalog.ToDictionary(item => item.Symbol, StringComparer.Ordinal);

        public IReadOnlyList<CatalogInstrument> In(string currency) =>
            catalog.Where(item => item.QuoteCurrency == currency).ToList();

        public string CurrencyOf(string symbol) => _bySymbol[symbol].QuoteCurrency;

        public bool IsNewZealand(string symbol) => _bySymbol[symbol].IssuerCountry == "NZ";

        /// <summary>
        /// Rich-seed-outside-development R17: the price a trade is entered at, the stored price on or before its day, in
        /// whole yen for a yen instrument. On a live series that is the real price of its day.
        /// </summary>
        public decimal PriceOn(string symbol, DateOnly day) =>
            Money.Round(prices.On(symbol, day), _bySymbol[symbol].QuoteCurrency);
    }

    /// <summary>One Customer's accounts over the window, built in the order of the dates.</summary>
    private sealed class CustomerYear(int index, List<Owned> owned, Market market, SeedWindow window, Random random)
    {
        private readonly List<(DateOnly Day, int Priority, Action<DateTimeOffset> Act)> _events = [];
        private readonly Dictionary<string, decimal> _cash = owned.ToDictionary(item => item.Account.Key, _ => 0m);
        private readonly Dictionary<string, Dictionary<string, decimal>> _held =
            owned.ToDictionary(item => item.Account.Key, _ => new Dictionary<string, decimal>(StringComparer.Ordinal));
        private readonly List<Draft> _drafts = [];
        private long _sequence;

        public List<Draft> Build()
        {
            foreach (var item in owned)
            {
                Plan(item);
            }

            PlanMovesBetweenAccounts();

            var minutes = new Dictionary<DateOnly, int>();
            foreach (var (day, _, act) in _events.OrderBy(item => item.Day).ThenBy(item => item.Priority))
            {
                var minute = minutes.GetValueOrDefault(day);
                minutes[day] = minute + 1;
                act(new DateTimeOffset(day.ToDateTime(new TimeOnly(8 + index % 8, 0)), TimeSpan.Zero).AddMinutes(minute * 3));
            }

            return _drafts;
        }

        private void Plan(Owned item)
        {
            var account = item.Account;
            var key = account.Key;
            var currency = account.Currency;
            var opened = window.From.AddDays(random.Next(21));

            switch (item.Role)
            {
                case Role.EndsAtZero:
                    var amount = Money.Round(750m, currency);
                    At(opened, 0, at => In(key, at, amount, "Float"));
                    At(window.From.AddMonths(6), 1, at => Out(key, at, amount, "Float returned"));
                    return;
                case Role.Closed:
                    At(opened, 0, at => In(key, at, Money.Between(random, 5_000m, 20_000m, currency), "Initial deposit"));
                    At(window.From.AddMonths(5), 1, at => Out(key, at, _cash[key], "Account emptied before closing"));
                    return;
            }

            switch (account.Type)
            {
                case AccountType.Bank:
                    At(opened, 0, at => In(key, at, Money.Between(random, 3_000m, 12_000m, currency), "Opening balance"));
                    foreach (var month in Months())
                    {
                        At(month.AddDays(14), 2, at => In(key, at, Money.Between(random, 4_000m, 9_000m, currency), "Salary"));
                        At(month.AddDays(4), 3, at => Spend(key, at, "Rent"));
                        At(month.AddDays(21), 3, at => Spend(key, at, "Card payment"));
                    }

                    break;
                case AccountType.Cash:
                    At(opened, 0, at => In(key, at, Money.Between(random, 300m, 1_500m, currency), "Cash withdrawn"));
                    foreach (var (month, number) in Months().Select((month, number) => (month, number)))
                    {
                        if (number % 4 == 2)
                        {
                            At(month.AddDays(9), 2, at => In(key, at, Money.Between(random, 100m, 500m, currency), "Cash withdrawn"));
                        }
                        else if (number % 4 == 0 && number > 0)
                        {
                            At(month.AddDays(11), 3, at => Out(key, at, Money.Round(_cash[key] / 2, currency), "Spent"));
                        }
                    }

                    break;
                case AccountType.Other:
                    At(opened, 0, at => In(key, at, Money.Between(random, 10_000m, 60_000m, currency), "Initial deposit"));
                    foreach (var (month, number) in Months().Select((month, number) => (month, number)))
                    {
                        if (number % 3 == 2)
                        {
                            At(month.AddDays(1), 2, at => In(key, at, Money.Between(random, 1_000m, 5_000m, currency), "Interest credited"));
                        }
                    }

                    break;
                case AccountType.Brokerage:
                    PlanBrokerage(item, opened);
                    break;
            }
        }

        private void PlanBrokerage(Owned item, DateOnly opened)
        {
            var key = item.Account.Key;
            var currency = item.Account.Currency;
            var funding = item.Role switch
            {
                Role.HugeYen => 1_250_000_000m,
                Role.BigDollar => 12_345_678.90m,
                _ => Money.Between(random, 20_000m, 80_000m, currency)
            };
            var instruments = market.In(currency);
            At(opened, 0, at => In(key, at, funding, "Initial funding"));
            At(Weekday(opened.AddDays(1)), 1, at => Opening(key, at, instruments, item.Role));

            var splitMonth = 3 + random.Next(7);
            var splitKind = index % 2 == 0 ? PlannedEntryKind.Split : PlannedEntryKind.Bonus;
            foreach (var (month, number) in Months().Select((month, number) => (month, number)))
            {
                At(Weekday(month.AddDays(8)), 2, at => Buy(key, at, instruments));
                if (number % 4 == 3)
                {
                    At(Weekday(month.AddDays(18)), 3, at => Sell(key, at));
                }

                if (number % 3 == 2)
                {
                    At(Weekday(month.AddDays(25)), 4, at => Dividend(key, at));
                }

                if (number == splitMonth)
                {
                    At(Weekday(month.AddDays(12)), 5, at => SplitOrBonus(key, at, splitKind));
                }
            }
        }

        /// <summary>A transfer from the NZD bank into an NZD brokerage, and a conversion into a USD account.</summary>
        private void PlanMovesBetweenAccounts()
        {
            var bank = owned.First(item => item.Account.Type == AccountType.Bank && item.Account.Currency == "NZD").Account.Key;
            var nzdBrokerage = owned.FirstOrDefault(item => item.Account.Type == AccountType.Brokerage && item.Account.Currency == "NZD" && item.Role == Role.Plain);
            var usd = owned.FirstOrDefault(item => item.Account.Currency == "USD" && item.Role is Role.Plain or Role.BigDollar);
            foreach (var (month, number) in Months().Select((month, number) => (month, number)))
            {
                if (nzdBrokerage is not null)
                {
                    var to = nzdBrokerage.Account.Key;
                    At(month.AddDays(15), 6, at => Move(PlannedEntryKind.InternalTransfer, bank, to, at, "Monthly investment"));
                }

                if (usd is not null && number % 3 == 1)
                {
                    var to = usd.Account.Key;
                    At(month.AddDays(16), 6, at => Move(PlannedEntryKind.FxConversion, bank, to, at, "Converted to USD"));
                }
            }
        }

        private IEnumerable<DateOnly> Months()
        {
            for (var month = 0; month < 12; month++)
            {
                yield return window.From.AddMonths(month);
            }
        }

        private DateOnly Weekday(DateOnly day) => day.DayOfWeek switch
        {
            DayOfWeek.Saturday => day.AddDays(2),
            DayOfWeek.Sunday => day.AddDays(1),
            _ => day
        };

        private void At(DateOnly day, int priority, Action<DateTimeOffset> act)
        {
            if (day >= window.From && day <= window.To)
            {
                _events.Add((day, priority, act));
            }
        }

        private void Add(PlannedEntry entry) => _drafts.Add(new Draft(entry.BookedAt, _sequence++, entry));

        private string CurrencyOf(string key) => owned.Single(item => item.Account.Key == key).Account.Currency;

        private void In(string key, DateTimeOffset at, decimal amount, string memo)
        {
            if (amount <= 0m)
            {
                return;
            }

            _cash[key] += amount;
            Add(new PlannedEntry(0, PlannedEntryKind.TransferIn, key, at, memo, Amount: amount));
        }

        private void Out(string key, DateTimeOffset at, decimal amount, string memo)
        {
            amount = Math.Min(amount, _cash[key]);
            if (amount <= 0m)
            {
                return;
            }

            _cash[key] -= amount;
            Add(new PlannedEntry(0, PlannedEntryKind.TransferOut, key, at, memo, Amount: amount));
        }

        private void Spend(string key, DateTimeOffset at, string memo)
        {
            var currency = CurrencyOf(key);
            var wanted = Money.Between(random, 500m, 3_000m, currency);
            Out(key, at, Math.Min(wanted, Money.Round(_cash[key] * 0.4m, currency)), memo);
        }

        private void Opening(string key, DateTimeOffset at, IReadOnlyList<CatalogInstrument> instruments, Role role)
        {
            var currency = CurrencyOf(key);
            var day = DateOnly.FromDateTime(at.UtcDateTime);
            var count = 1 + random.Next(Math.Min(3, instruments.Count));
            var holdings = new List<PlannedHolding>();
            foreach (var instrument in instruments.OrderBy(_ => random.Next()).Take(count))
            {
                var value = role == Role.HugeYen ? 150_000_000m : Money.Between(random, 5_000m, 30_000m, currency);
                var price = market.PriceOn(instrument.Symbol, day);
                var quantity = Math.Max(1m, decimal.Floor(value / price));
                holdings.Add(new PlannedHolding(instrument.Symbol, quantity, Money.Round(quantity * price, currency)));
                _held[key][instrument.Symbol] = quantity;
            }

            Add(new PlannedEntry(0, PlannedEntryKind.OpeningHoldings, key, at, "Holdings brought from the previous adviser", Holdings: holdings));
        }

        private decimal Fee(decimal value, string currency) =>
            Money.Round(Math.Max(10m * Money.Scale(currency), value * 0.003m), currency);

        private void Buy(string key, DateTimeOffset at, IReadOnlyList<CatalogInstrument> instruments)
        {
            var currency = CurrencyOf(key);
            var instrument = instruments[random.Next(instruments.Count)];
            var price = market.PriceOn(instrument.Symbol, DateOnly.FromDateTime(at.UtcDateTime));
            var budget = _cash[key] * 0.3m;
            var quantity = decimal.Floor(budget / price);
            if (quantity < 1m)
            {
                return;
            }

            var fee = Fee(quantity * price, currency);
            if (quantity * price + fee > _cash[key])
            {
                return;
            }

            _cash[key] -= quantity * price + fee;
            _held[key][instrument.Symbol] = _held[key].GetValueOrDefault(instrument.Symbol) + quantity;
            Add(new PlannedEntry(0, PlannedEntryKind.Buy, key, at, "Monthly purchase",
                Symbol: instrument.Symbol, Quantity: quantity, Price: price, Fee: fee));
        }

        private void Sell(string key, DateTimeOffset at)
        {
            var currency = CurrencyOf(key);
            var largest = _held[key].Where(pair => pair.Value >= 3m).OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).FirstOrDefault();
            if (largest.Key is null)
            {
                return;
            }

            var quantity = decimal.Floor(largest.Value / 3m);
            var price = market.PriceOn(largest.Key, DateOnly.FromDateTime(at.UtcDateTime));
            var fee = Fee(quantity * price, currency);
            if (quantity * price <= fee)
            {
                return;
            }

            _cash[key] += quantity * price - fee;
            _held[key][largest.Key] -= quantity;
            Add(new PlannedEntry(0, PlannedEntryKind.Sell, key, at, "Rebalancing sale",
                Symbol: largest.Key, Quantity: quantity, Price: price, Fee: fee));
        }

        private void Dividend(string key, DateTimeOffset at)
        {
            var currency = CurrencyOf(key);
            var holding = _held[key].Where(pair => pair.Value > 0m).OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList();
            if (holding.Count == 0)
            {
                return;
            }

            var (symbol, quantity) = holding[random.Next(holding.Count)];
            var price = market.PriceOn(symbol, DateOnly.FromDateTime(at.UtcDateTime));
            var gross = Money.Round(quantity * price * 0.008m, currency);
            var tax = market.IsNewZealand(symbol)
                ? new PlannedTax("Rwt", 33m, Money.Round(gross * 0.33m, currency))
                : new PlannedTax("ForeignWithholding", 15m, Money.Round(gross * 0.15m, currency));
            if (gross <= 0m || tax.Amount <= 0m)
            {
                return;
            }

            _cash[key] += gross - tax.Amount;
            Add(new PlannedEntry(0, PlannedEntryKind.Dividend, key, at, "Dividend",
                Amount: gross, Symbol: symbol, Quantity: quantity,
                TaxSource: market.IsNewZealand(symbol) ? "NewZealand" : "Foreign", Tax: tax));
        }

        private void SplitOrBonus(string key, DateTimeOffset at, PlannedEntryKind kind)
        {
            var largest = _held[key].Where(pair => pair.Value > 0m).OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).FirstOrDefault();
            if (largest.Key is null)
            {
                return;
            }

            var total = kind == PlannedEntryKind.Split
                ? largest.Value * 2m
                : largest.Value + Math.Max(1m, decimal.Floor(largest.Value / 10m));
            _held[key][largest.Key] = total;
            Add(new PlannedEntry(0, kind, key, at, kind == PlannedEntryKind.Split ? "Two-for-one split" : "One-for-ten bonus issue",
                Symbol: largest.Key, Quantity: total));
        }

        private void Move(PlannedEntryKind kind, string from, string to, DateTimeOffset at, string memo)
        {
            var amount = Money.Round(_cash[from] * (kind == PlannedEntryKind.FxConversion ? 0.2m : 0.15m), "NZD");
            if (amount <= 0m)
            {
                return;
            }

            _cash[from] -= amount;
            if (kind == PlannedEntryKind.InternalTransfer)
            {
                _cash[to] += amount;
            }

            Add(new PlannedEntry(0, kind, from, at, memo, Amount: amount, ToAccountKey: to));
        }
    }
}
