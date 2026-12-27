using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>What the writes of the pricing settings share (docs/features/fund-units.md R9 to R11).</summary>
internal static class UnitPricingSettingsRules
{
    public const string DateTakenMessage = "The fund already has pricing settings from this date.";

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    /// <summary>The fund of the caller's Tenant (else 404) that takes a write of its settings: it has a unit and is
    /// Open (R11).</summary>
    public static async Task<ManagedFund> FindFundAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid fundId, CancellationToken cancellationToken)
    {
        var fund = await ManagedFundRules.FindOwnAsync(db, currentUser, fundId, cancellationToken);
        ManagedFundRules.Apply(fund.EnsureHasUnit);
        ManagedFundRules.Apply(fund.EnsureOpen);
        return fund;
    }

    /// <summary>The tracked row <paramref name="settingsId"/> of the fund, else 404.</summary>
    public static async Task<UnitPricingSettings> FindAsync(
        IApplicationDbContext db, ManagedFund fund, Guid settingsId, CancellationToken cancellationToken) =>
        await db.UnitPricingSettings.SingleOrDefaultAsync(
            row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == settingsId, cancellationToken)
        ?? throw new NotFoundException("Unit pricing settings", settingsId);

    /// <summary>Fund-dealing R4: the least application has at most the decimal places of the base currency.</summary>
    public static void EnsureAmountFits(ICurrencyCatalog currencies, ManagedFund fund, UnitPricingTerms terms)
    {
        var places = currencies.TryGet(fund.BaseCurrency.Trim())?.DecimalPlaces ?? 2;
        foreach (var (field, amount) in new[]
                 {
                     (nameof(UnitPricingSettings.MinimumApplicationAmount), terms.MinimumApplicationAmount),
                     (nameof(UnitPricingSettings.MinimumCompensationAmount), terms.MinimumCompensationAmount)
                 })
        {
            if (decimal.Round(amount, places) != amount)
            {
                throw ManagedFundRules.Error(field, $"{field} must be 0 or more, with at most {places} decimal places.");
            }
        }
    }

    /// <summary>R9, R11: the first day is after today and free, the least application is an amount of the fund's money, and the
    /// launch price is still a price at the decimals.</summary>
    public static async Task EnsureFitsAsync(
        IApplicationDbContext db,
        ICurrencyCatalog currencies,
        ManagedFund fund,
        DateOnly effectiveFrom,
        UnitPricingTerms terms,
        DateOnly today,
        int? exceptId,
        CancellationToken cancellationToken)
    {
        if (effectiveFrom <= today)
        {
            throw ManagedFundRules.Error(nameof(UnitPricingSettings.EffectiveFrom), UnitPricingSettings.EffectiveFromMessage);
        }

        if (await db.UnitPricingSettings.AsNoTracking().AnyAsync(
                row => row.ManagedFundId == fund.Id && row.EffectiveFrom == effectiveFrom && row.Id != (exceptId ?? 0), cancellationToken))
        {
            throw ManagedFundRules.Error(nameof(UnitPricingSettings.EffectiveFrom), DateTakenMessage);
        }

        EnsureAmountFits(currencies, fund, terms);
        if (!fund.HasLaunchPriceAt(terms.PriceDecimals))
        {
            throw ManagedFundRules.Error(nameof(UnitPricingSettings.PriceDecimals), UnitPricingSettings.LaunchPriceLostMessage);
        }
    }
}
