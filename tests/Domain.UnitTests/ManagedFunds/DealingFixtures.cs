using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>The fund, the accounts and the prices of docs/features/fund-dealing.md §1.1, for the tests of dealing.</summary>
internal static class DealingFixtures
{
    public const int TenantId = 7;
    public const int FundId = 3;
    public const int Adviser = 31;

    public static readonly Currency Nzd = Currency.Create("NZD", "New Zealand Dollar", 2);
    public static readonly DateOnly Monday = new(2027, 2, 15);
    public static readonly DateOnly Tuesday = Monday.AddDays(1);

    /// <summary>Monday 01:30, before its cut-off at 02:00.</summary>
    public static readonly DateTimeOffset Entered = new(2027, 2, 15, 1, 30, 0, TimeSpan.Zero);

    /// <summary>Wednesday 13:00: the run that deals Monday.</summary>
    public static readonly DateTimeOffset Run = new(2027, 2, 17, 13, 0, 0, TimeSpan.Zero);

    public static ManagedFund Fund(bool withUnit = true, int id = FundId)
    {
        var fund = ManagedFund.Open(TenantId, "North Balanced Fund", Nzd, new DateOnly(2027, 2, 1), null, null, new DateOnly(2027, 1, 20));
        fund.Id = id;
        if (withUnit)
        {
            fund.SetUpUnit(1.0000m, 4);
        }

        return fund;
    }

    public static Account AccountOf(
        int id = 11, CustodyMode custody = CustodyMode.Custodial, int tenantId = TenantId, Currency? currency = null)
    {
        var account = Account.Create(
            tenantId, 90 + id, "Morgan custodial NZD", AccountType.Brokerage, custody, currency ?? Nzd,
            custody == CustodyMode.Custodial ? DepositReference.Generate(new FirstSymbol()) : null);
        account.Id = id;
        return account;
    }

    public static Account FundAccount()
    {
        var account = Account.CreateForFund(TenantId, FundId, "North Balanced Fund NZD", Nzd, DepositReference.Generate(new FirstSymbol()));
        account.Id = 12;
        return account;
    }

    public static UnitPricingSettings Settings(ManagedFund fund, decimal minimumHolding = 0m) =>
        UnitPricingSettings.First(fund, UnitPricingTerms.Starting with { MinimumHoldingUnits = minimumHolding });

    public static DealingDay DayOf(DateOnly pricingDay) =>
        new(pricingDay, DealingRules.CutOff(pricingDay, UnitPricingSettings.StartingCutOffTime));

    /// <summary>A price of <paramref name="day"/>, published at once: the net asset value of 1,000,000 units.</summary>
    public static UnitPrice Price(ManagedFund fund, DateOnly day, decimal price, bool held = false)
    {
        var stored = StoredValuation.From(
            TenantId, 12, new AccountValuation(day, "NZD", price * 1_000_000m, [], 0m, price * 1_000_000m, true, 0), 21, Run);
        var valuation = FundValuation.From(
            fund, day, [FundValuationLine.ForAccount(stored, new FundLineFold(FundValuationLineStatus.Counted, null, price * 1_000_000m))], 21, Run);
        return UnitPrice.WorkOut(fund, valuation, 1_000_000m, Settings(fund), null, registerDiffers: held, Run);
    }

    private sealed class FirstSymbol : IRandomSymbols
    {
        public int Next(int maxExclusive) => 0;
    }
}
