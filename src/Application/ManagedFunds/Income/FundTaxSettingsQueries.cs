using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R28, fund-tax R42: the tax settings of a fund. <c>State</c> is <c>InEffect</c> or <c>Pending</c>. The attribution period and
/// the calculation option are the same for every fund (R4) and are not stored. Fund-tax-statements R7, R48: the IRD number of the fund in
/// full: every document of a unit holder has it. Fund-limits R34: the last PIE day with who stated it, and <c>Ended</c> once it has
/// passed.</summary>
public sealed record FundTaxSettingsDto(
    Guid Id,
    DateOnly MultiRatePieFrom,
    string State,
    string AttributionPeriod,
    string CalculationOption,
    DateOnly? IncomeThrough,
    DateOnly? AttributedThrough,
    FundIncomeWaitDto? WaitingFor,
    IReadOnlyList<UncountedDividendDto> UncountedDividends,
    UnitPricePersonDto StatedBy,
    DateTimeOffset StatedAt,
    DateOnly? MultiRatePieTo,
    UnitPricePersonDto? LastDayStatedBy,
    DateTimeOffset? LastDayStatedAt,
    bool Ended,
    string? IrdNumber,
    string RowVersion);

/// <summary>Fund-income R21: the day that is not worked out, and the Instruments that nobody has classified for its tax year.</summary>
public sealed record FundIncomeWaitDto(DateOnly Date, IReadOnlyList<FundIncomeInstrumentDto> Instruments);

public sealed record FundIncomeInstrumentDto(Guid InstrumentId, string Symbol, string Name);

/// <summary>Fund-income R28: a dividend of a fund account that no day of income counts any more, because it became known after the income of
/// the last PIE day was stored. The figures are those of the entitlement, in the currency of the dividend.</summary>
public sealed record UncountedDividendDto(
    Guid CorporateActionId,
    Guid InstrumentId,
    string Symbol,
    string Name,
    Guid AccountId,
    string AccountName,
    DateOnly ExDay,
    string Currency,
    decimal GrossAmount,
    decimal ImputationCredit,
    decimal ForeignTax);

public sealed record CreatedFundTaxSettingsDto(Guid Id);

/// <summary>Fund-income R28: the tax settings of the fund; 404 when it has none.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxSettingsQuery(Guid FundId, Guid? TenantId = null) : IRequest<FundTaxSettingsDto>;

public class GetFundTaxSettingsQueryValidator : AbstractValidator<GetFundTaxSettingsQuery>
{
    public GetFundTaxSettingsQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundTaxSettingsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetFundTaxSettingsQuery, FundTaxSettingsDto>
{
    public async Task<FundTaxSettingsDto> Handle(GetFundTaxSettingsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var settings = await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException("Fund tax settings", request.FundId);
        var today = UnitPricingSettingsRules.Today(time);
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == fund.TenantId && (user.Id == settings.StatedByUserId || user.Id == settings.LastDayStatedByUserId))
            .ToDictionaryAsync(user => user.Id, user => new UnitPricePersonDto(user.PublicId, user.Name), cancellationToken);
        return new FundTaxSettingsDto(
            settings.PublicId, settings.MultiRatePieFrom, settings.IsInEffect(today) ? "InEffect" : "Pending",
            "Day", "Quarterly", fund.IncomeThrough, fund.AttributedThrough, await WaitingForAsync(fund, settings, cancellationToken),
            await UncountedDividendsAsync(fund, settings, cancellationToken),
            people[settings.StatedByUserId], settings.StatedAt, settings.MultiRatePieTo,
            settings.LastDayStatedByUserId is { } lastDayBy ? new UnitPricePersonDto(people[lastDayBy].Id, settings.LastDayStatedByName!) : null,
            settings.LastDayStatedAt, settings.HasEnded(today),
            settings.IrdNumber?.Digits,
            Convert.ToBase64String(settings.RowVersion ?? []));
    }

    /// <summary>R21, R28: what the next day of income waits for, by the rule of the valuation run; none while that day is not valued yet, and
    /// after the last PIE day (fund-limits R25).</summary>
    private async Task<FundIncomeWaitDto?> WaitingForAsync(ManagedFund fund, FundTaxSettings settings, CancellationToken cancellationToken)
    {
        var day = fund.NextDayOfIncome(settings);
        if (fund.ValuedThrough is not { } valued || day > valued || !settings.IsTaxedOn(day))
        {
            return null;
        }

        var sources = await FundIncomeSources.ReadAsync(db, fund, settings, day, cancellationToken);
        return sources.Unclassified is { Count: > 0 } instruments
            ? new FundIncomeWaitDto(day, [.. instruments.Select(row => new FundIncomeInstrumentDto(row.PublicId, row.Symbol, row.Name))])
            : null;
    }

    /// <summary>R28: what no day of income can count any more; none before the income of the last PIE day is stored.</summary>
    private async Task<IReadOnlyList<UncountedDividendDto>> UncountedDividendsAsync(
        ManagedFund fund, FundTaxSettings settings, CancellationToken cancellationToken)
    {
        if (settings.MultiRatePieTo is not { } last || !(fund.IncomeThrough >= last))
        {
            return [];
        }

        var dividends = await FundIncomeSources.UncountedAsync(db, fund, settings, last, cancellationToken);
        if (dividends.Count == 0)
        {
            return [];
        }

        var accountIds = dividends.Select(row => row.Entitlement.AccountId).ToList();
        var accounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking().Where(row => accountIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => (Id: row.PublicId, row.Name), cancellationToken);
        var instrumentIds = dividends.Select(row => row.Dividend.InstrumentId).ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking().Where(row => instrumentIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => (Id: row.PublicId, row.Symbol, row.Name), cancellationToken);
        return
        [
            .. dividends.Select(row =>
                {
                    var (account, instrument) = (accounts[row.Entitlement.AccountId], instruments[row.Dividend.InstrumentId]);
                    return new UncountedDividendDto(
                        row.Dividend.PublicId, instrument.Id, instrument.Symbol, instrument.Name, account.Id, account.Name,
                        FundValuationRules.ExDay(row.Dividend), row.Currency.Trim(), row.Entitlement.GrossAmount ?? 0m,
                        row.Entitlement.ImputationCredit ?? 0m, row.Entitlement.ForeignTax ?? 0m);
                })
                .OrderBy(row => row.ExDay).ThenBy(row => row.Symbol, StringComparer.Ordinal)
        ];
    }
}

internal static class FundTaxSettingsReader
{
    public static IQueryable<FundTaxSettings> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.FundTaxSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    /// <summary>R28: the day from which the fund is a multi-rate PIE; none for a fund with no tax settings.</summary>
    public static async Task<DateOnly?> PieDayAsync(IApplicationDbContext db, int fundId, CancellationToken cancellationToken) =>
        await db.FundTaxSettings.AsNoTracking().Where(row => row.ManagedFundId == fundId)
            .Select(row => (DateOnly?)row.MultiRatePieFrom).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Fund-limits R25: the last PIE day of each fund that has one, and <c>null</c> for any other.</summary>
    public static async Task<LastPieDays> LastPieDaysAsync(
        IApplicationDbContext db, int tenantId, IReadOnlyCollection<int> fundIds, CancellationToken cancellationToken) =>
        new(await db.FundTaxSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && fundIds.Contains(row.ManagedFundId) && row.MultiRatePieTo != null)
            .ToDictionaryAsync(row => row.ManagedFundId, row => row.MultiRatePieTo!.Value, cancellationToken));

    /// <summary>R28, fund-limits R34: the first and the last PIE day of each fund that has tax settings.</summary>
    public static async Task<IReadOnlyDictionary<int, FundPieDays>> PieDaysAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, CancellationToken cancellationToken) =>
        await db.FundTaxSettings.AsNoTracking()
            .Where(row => fundIds.Contains(row.ManagedFundId))
            .ToDictionaryAsync(row => row.ManagedFundId, row => new FundPieDays(row.MultiRatePieFrom, row.MultiRatePieTo), cancellationToken);
}

/// <summary>From which day a fund is a multi-rate PIE, and through which day when the firm states one.</summary>
internal sealed record FundPieDays(DateOnly From, DateOnly? To);

/// <summary>The last PIE days of some funds, by the id of the fund (fund-limits R25).</summary>
internal sealed class LastPieDays(IReadOnlyDictionary<int, DateOnly> days)
{
    public DateOnly? this[int fundId] => days.TryGetValue(fundId, out var day) ? day : null;
}
