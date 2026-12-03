using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-demo-seed R14–R18: the External accounts and their history.
public class RichSeedExternalPlanTests
{
    private static readonly SeedWindow Window = new(new DateOnly(2026, 12, 2));
    private static readonly RichSeedSettings Full = new(RichSeedSettings.DefaultSeed, 1m);

    internal static readonly CatalogInstrument[] Catalog =
    [
        new("VTI", "USD", "US", 250m), new("AAPL", "USD", "US", 180m), new("MSFT", "USD", "US", 400m),
        new("AIA", "NZD", "NZ", 8.50m), new("FPH", "NZD", "NZ", 30m), new("MEL", "NZD", "NZ", 5.50m),
        new("BHP", "AUD", "AU", 45m), new("CBA", "AUD", "AU", 130m), new("WOW", "AUD", "AU", 35m),
        new("SAP", "EUR", "DE", 180m), new("AIR", "EUR", "NL", 150m), new("OR", "EUR", "FR", 400m),
        new("SHEL", "GBP", "GB", 28m), new("HSBA", "GBP", "GB", 7m), new("ULVR", "GBP", "GB", 45m),
        new("7203", "JPY", "JP", 3000m), new("6758", "JPY", "JP", 13000m), new("9984", "JPY", "JP", 8000m)
    ];

    private static ExternalPlan Plan(RichSeedSettings settings) =>
        RichSeedExternal.Plan(settings, Window, RichSeedPeople.Plan(settings), Catalog, WalkPrices(settings, Window));

    /// <summary>The prices the market step writes on a Development database: each catalog instrument's opening price
    /// times the walk, on every weekday of the window.</summary>
    internal static StoredPrices WalkPrices(RichSeedSettings settings, SeedWindow window) =>
        new(Catalog.ToDictionary(
            item => item.Symbol,
            item => (IReadOnlyDictionary<DateOnly, decimal>)RichSeedMarket.PlanSeries(
                settings.Seed, item.Symbol, window, new Dictionary<DateOnly, decimal>(), item.OpeningPrice, weekdaysOnly: true,
                decimals: 2).Rows));

    // rich-seed-outside-development R17: a trade is priced at the stored price on or before its day.
    [Test]
    public void ATrade_IsPricedAtTheStoredPriceOnOrBeforeItsDay()
    {
        // A price that differs from one weekday to the next, so a lookup of the wrong day shows.
        var prices = new StoredPrices(Catalog.ToDictionary(
            item => item.Symbol,
            item => (IReadOnlyDictionary<DateOnly, decimal>)Weekdays(Window)
                .ToDictionary(day => day, day => item.OpeningPrice + day.DayNumber % 11)));
        var plan = RichSeedExternal.Plan(Full, Window, RichSeedPeople.Plan(Full), Catalog, prices);

        var trades = plan.Entries.Where(entry => entry.Kind is PlannedEntryKind.Buy or PlannedEntryKind.Sell).ToList();
        trades.ShouldNotBeEmpty();
        foreach (var trade in trades)
        {
            var day = DateOnly.FromDateTime(trade.BookedAt.UtcDateTime);
            var stored = Weekdays(Window).Where(weekday => weekday <= day).DefaultIfEmpty(Weekdays(Window).First()).Max();
            var opening = Catalog.Single(item => item.Symbol == trade.Symbol).OpeningPrice;
            trade.Price.ShouldBe(opening + stored.DayNumber % 11, $"{trade.Symbol} on {day}");
        }
    }

    [Test]
    public void StoredPrices_TakeTheLatestRowOnOrBeforeTheDay_AndTheFirstRowBeforeIt()
    {
        var prices = new StoredPrices(new Dictionary<string, IReadOnlyDictionary<DateOnly, decimal>>
        {
            ["AAPL"] = new Dictionary<DateOnly, decimal>
            {
                [new DateOnly(2026, 1, 2)] = 180m,
                [new DateOnly(2026, 1, 5)] = 182m,
                [new DateOnly(2026, 1, 20)] = 190m
            }
        });

        prices.On("AAPL", new DateOnly(2026, 1, 1)).ShouldBe(180m);
        prices.On("AAPL", new DateOnly(2026, 1, 2)).ShouldBe(180m);
        prices.On("AAPL", new DateOnly(2026, 1, 4)).ShouldBe(180m);
        prices.On("AAPL", new DateOnly(2026, 1, 19)).ShouldBe(182m);
        prices.On("AAPL", new DateOnly(2026, 1, 20)).ShouldBe(190m);
        prices.On("AAPL", new DateOnly(2026, 12, 1)).ShouldBe(190m);
    }

    private static IEnumerable<DateOnly> Weekdays(SeedWindow window)
    {
        for (var day = window.From; day <= window.To; day = day.AddDays(1))
        {
            if (RichSeedMarket.IsWeekday(day))
            {
                yield return day;
            }
        }
    }

    [Test]
    public void Accounts_BelongToActiveCustomers_EachWithANzdBank()
    {
        var people = RichSeedPeople.Plan(Full);
        var plan = Plan(Full);

        var active = people.Customers.Where(customer => !customer.Disabled).ToList();
        plan.Accounts.Select(account => account.CustomerEmail).Distinct().Order()
            .ShouldBe(active.Select(customer => customer.Email).Order());
        foreach (var customer in active)
        {
            plan.Accounts.ShouldContain(account => account.CustomerEmail == customer.Email
                && account.Type == AccountType.Bank && account.Currency == "NZD");
            plan.Accounts.Where(account => account.CustomerEmail == customer.Email)
                .ShouldAllBe(account => account.AdviserEmail == customer.AdviserEmail);
        }

        plan.Accounts.Select(account => account.Key).ShouldBeUnique();
    }

    [Test]
    public void AtScaleOne_EveryTypeAndCurrencyAppears_WithOneClosedAccountPerFiveCustomers()
    {
        var plan = Plan(Full);
        var active = RichSeedPeople.Plan(Full).Customers.Count(customer => !customer.Disabled);

        plan.Accounts.Select(account => account.Type).Distinct().Order()
            .ShouldBe([AccountType.Bank, AccountType.Cash, AccountType.Brokerage, AccountType.Other]);
        plan.Accounts.Select(account => account.Currency).Distinct().Order()
            .ShouldBe(["AUD", "EUR", "GBP", "JPY", "NZD", "USD"]);
        plan.Accounts.Count(account => account.Closed).ShouldBe(Math.Max(1, active / 5));
        plan.Accounts.Count.ShouldBeInRange(40, 70);
    }

    [Test]
    public void AtScaleOne_AboutFifteenHundredEntries()
    {
        Plan(Full).Entries.Count.ShouldBeInRange(1200, 2000);
    }

    [TestCase(1)]
    [TestCase(0.125)]
    public void EveryEntry_IsInTheWindow(decimal scale)
    {
        Plan(new RichSeedSettings(RichSeedSettings.DefaultSeed, scale)).Entries.ShouldAllBe(entry =>
            DateOnly.FromDateTime(entry.BookedAt.UtcDateTime) >= Window.From
            && DateOnly.FromDateTime(entry.BookedAt.UtcDateTime) <= Window.To);
    }

    // The entry check refuses an entry that leaves a balance below 0 from its own step on.
    [TestCase(1)]
    [TestCase(0.125)]
    public void NoCashOrHolding_GoesBelowZero_InTheOrderOfTheDates_WithOrWithoutTheLateEntries(decimal scale)
    {
        var plan = Plan(new RichSeedSettings(RichSeedSettings.DefaultSeed, scale));

        ExternalPlanReplay.Walk(plan, plan.Entries).ShouldBeEmpty();
        ExternalPlanReplay.Walk(plan, plan.Entries.Where(entry => !entry.Late).ToList()).ShouldBeEmpty();
    }

    [Test]
    public void JpyAmounts_AreWholeYen()
    {
        var plan = Plan(Full);
        var jpy = plan.Accounts.Where(account => account.Currency == "JPY").Select(account => account.Key).ToHashSet();

        plan.Entries.Where(entry => jpy.Contains(entry.AccountKey)).ShouldAllBe(entry =>
            entry.Amount == decimal.Truncate(entry.Amount) && entry.Fee == decimal.Truncate(entry.Fee)
            && entry.Price == decimal.Truncate(entry.Price));
    }

    [Test]
    public void EdgeAmounts_AreThere()
    {
        var plan = Plan(Full);
        var currency = plan.Accounts.ToDictionary(account => account.Key, account => account.Currency);
        var cashIn = plan.Entries.Where(entry => entry.Kind == PlannedEntryKind.TransferIn).ToList();

        cashIn.ShouldContain(entry => currency[entry.AccountKey] == "JPY" && entry.Amount > 1_000_000_000m);
        cashIn.ShouldContain(entry => currency[entry.AccountKey] == "USD" && entry.Amount > 10_000_000m);
        plan.Entries.ShouldContain(entry => entry.Amount != decimal.Round(entry.Amount, 0));

        var ends = ExternalPlanReplay.Ends(plan, plan.Entries);
        plan.Accounts.ShouldContain(account => !account.Closed && ends[account.Key].Cash == 0m
            && ends[account.Key].Holdings.Count == 0 && plan.Entries.Any(entry => entry.AccountKey == account.Key));
    }

    [Test]
    public void ClosedAccounts_EndWithNoCashAndNoHolding()
    {
        var plan = Plan(Full);
        var ends = ExternalPlanReplay.Ends(plan, plan.Entries);

        plan.Accounts.Where(account => account.Closed).ShouldAllBe(account =>
            ends[account.Key].Cash == 0m && ends[account.Key].Holdings.Count == 0);
    }

    [Test]
    public void Brokerage_HasOpeningHoldings_BuysSellsDividendsAndASplitOrBonus()
    {
        var plan = Plan(Full);
        var kinds = plan.Entries.Select(entry => entry.Kind).ToHashSet();

        foreach (var kind in new[]
                 {
                     PlannedEntryKind.TransferIn, PlannedEntryKind.TransferOut, PlannedEntryKind.OpeningHoldings,
                     PlannedEntryKind.Buy, PlannedEntryKind.Sell, PlannedEntryKind.Dividend, PlannedEntryKind.InternalTransfer,
                     PlannedEntryKind.FxConversion, PlannedEntryKind.StockIn
                 })
        {
            kinds.ShouldContain(kind);
        }

        kinds.ShouldContain(kind => kind == PlannedEntryKind.Split || kind == PlannedEntryKind.Bonus);
        plan.Entries.Where(entry => entry.Kind is PlannedEntryKind.Buy or PlannedEntryKind.Sell)
            .ShouldAllBe(entry => entry.Price > 0m && entry.Quantity > 0m && entry.Symbol != null);
    }

    // R18: entries created after a later one on the same holding, each causing a ledger replay.
    [TestCase(1)]
    [TestCase(0.125)]
    public void LateEntries_AreStockInsDatedBeforeASellOfTheSameHolding(decimal scale)
    {
        var plan = Plan(new RichSeedSettings(RichSeedSettings.DefaultSeed, scale));
        var late = plan.Entries.Where(entry => entry.Late).ToList();

        late.Count.ShouldBeInRange(1, 5);
        late.ShouldAllBe(entry => entry.Kind == PlannedEntryKind.StockIn);
        foreach (var entry in late)
        {
            plan.Entries.ShouldContain(sell => sell.Kind == PlannedEntryKind.Sell && !sell.Late
                && sell.AccountKey == entry.AccountKey && sell.Symbol == entry.Symbol && sell.BookedAt > entry.BookedAt);
        }

        // Executed last: after every entry that is not late.
        plan.Entries.SkipWhile(entry => !entry.Late).ShouldAllBe(entry => entry.Late);
    }

    [Test]
    public void ThreeTransfersOut_AreReversed_NoneOnAClosedAccount()
    {
        var plan = Plan(Full);
        var closed = plan.Accounts.Where(account => account.Closed).Select(account => account.Key).ToHashSet();

        plan.Reversed.Count.ShouldBe(3);
        plan.Reversed.ShouldBeUnique();
        foreach (var number in plan.Reversed)
        {
            var entry = plan.Entries.Single(entry => entry.Number == number);
            entry.Kind.ShouldBe(PlannedEntryKind.TransferOut);
            closed.ShouldNotContain(entry.AccountKey);
        }
    }

    // Compared as JSON: a record compares its Holdings list by reference.
    [Test]
    public void SameSettings_GiveTheSamePlan()
    {
        System.Text.Json.JsonSerializer.Serialize(Plan(Full))
            .ShouldBe(System.Text.Json.JsonSerializer.Serialize(Plan(Full)));
    }
}
