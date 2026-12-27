using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R41, R43: a unit price record with what it names, and the unit of a fund as the fund item has it.</summary>
internal static class UnitPriceReader
{
    public static IReadOnlyList<string> Names(UnitPriceHoldReasons reasons) =>
        Enum.GetValues<UnitPriceHoldReasons>()
            .Where(reason => reason != UnitPriceHoldReasons.None && reasons.HasFlag(reason))
            .Select(reason => reason.ToString())
            .ToList();

    public static async Task<UnitPriceDto> ItemAsync(
        IApplicationDbContext db, ManagedFund fund, UnitPrice row, CancellationToken cancellationToken)
    {
        var complete = await db.FundValuations.IgnoreQueryFilters()
            .Where(valuation => valuation.TenantId == row.TenantId && valuation.Id == row.FundValuationId)
            .Select(valuation => valuation.Complete).SingleAsync(cancellationToken);
        var limit = await db.UnitPricingSettings.IgnoreQueryFilters()
            .Where(settings => settings.TenantId == row.TenantId && settings.Id == row.UnitPricingSettingsId)
            .Select(settings => settings.PriceMoveLimitPercent).SingleAsync(cancellationToken);
        var runId = await db.ValuationRuns.IgnoreQueryFilters()
            .Where(run => run.TenantId == row.TenantId && run.Id == row.ValuationRunId)
            .Select(run => run.PublicId).SingleAsync(cancellationToken);
        var personIds = new[] { row.StatedByUserId, row.DecidedByUserId }.OfType<int>().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == row.TenantId && personIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new UnitPricePersonDto(user.PublicId, user.Name), cancellationToken);
        var errors = await PricingErrorsAsync(db, [row.Id], cancellationToken);
        return new UnitPriceDto(
            fund.PublicId,
            row.Date,
            row.Status.ToString(),
            row.Basis.ToString(),
            fund.BaseCurrency.Trim(),
            row.PriceDecimals,
            row.UnitsOnIssue,
            row.NetAssetValue,
            complete,
            row.WorkedOutPrice,
            row.PreviousPrice is { } previous ? new UnitPriceOfDayDto(row.PreviousPriceDate!.Value, previous) : null,
            row.MovePercent,
            limit,
            Names(row.HoldReasons),
            row.Allowed.Select(way => way.ToString()).ToList(),
            row.StatedNetAssetValue is { } stated
                ? new UnitPriceStatedValueDto(
                    stated, row.StatedPrice!.Value, row.StatedMovePercent, row.StatedReason!, people[row.StatedByUserId!.Value], row.StatedAt!.Value)
                : null,
            row.Price,
            row.PublishedAt,
            row.DecisionKind is { } kind
                ? new UnitPriceDecisionDto(kind.ToString(), row.DecisionReason!, people[row.DecidedByUserId!.Value], row.DecidedAt!.Value)
                : null,
            errors.GetValueOrDefault(row.Id),
            runId,
            row.WorkedOutAt,
            Convert.ToBase64String(row.RowVersion ?? []));
    }

    /// <summary>Fund-pricing-errors R44: the pricing error of each unit price that is a day of one (R10), by the id of the
    /// price.</summary>
    public static Task<Dictionary<int, UnitPricePricingErrorDto>> PricingErrorsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> unitPriceIds, CancellationToken cancellationToken) =>
        (from day in db.PricingErrorDays.IgnoreQueryFilters().AsNoTracking()
            join error in db.PricingErrors.IgnoreQueryFilters() on day.PricingErrorId equals error.Id
            where day.Live && unitPriceIds.Contains(day.UnitPriceId)
            select new { day.UnitPriceId, error.PublicId, error.Status, day.CorrectPrice, day.ErrorPercent })
        .ToDictionaryAsync(
            row => row.UnitPriceId, row => new UnitPricePricingErrorDto(row.PublicId, row.Status.ToString(), row.CorrectPrice, row.ErrorPercent),
            cancellationToken);

    /// <summary>R41, fund-dealing R45: the unit of each fund that has one, by the id of the fund.</summary>
    public static async Task<IReadOnlyDictionary<int, ManagedFundUnitDto>> UnitsAsync(
        IApplicationDbContext db, IReadOnlyCollection<ManagedFund> funds, CancellationToken cancellationToken)
    {
        var ids = funds.Where(fund => fund.HasUnit).Select(fund => fund.Id).ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<int, ManagedFundUnitDto>();
        }

        var instruments = await db.Instruments.AsNoTracking()
            .Where(row => row.ManagedFundId != null && ids.Contains(row.ManagedFundId.Value))
            .Select(row => new { ManagedFundId = row.ManagedFundId!.Value, row.PublicId, row.Symbol })
            .ToDictionaryAsync(row => row.ManagedFundId, cancellationToken);

        // A fund has at most one held record. Its latest published one is on or before the day it is priced through.
        var held = await db.UnitPrices.AsNoTracking()
            .Where(row => ids.Contains(row.ManagedFundId) && row.Status == UnitPriceStatus.Held)
            .ToDictionaryAsync(row => row.ManagedFundId, row => row.Date, cancellationToken);
        var latest = db.UnitPrices.Where(row => ids.Contains(row.ManagedFundId) && row.Status == UnitPriceStatus.Published)
            .GroupBy(row => row.ManagedFundId)
            .Select(group => new { ManagedFundId = group.Key, Date = group.Max(row => row.Date) });
        var prices = await (
                from last in latest
                join row in db.UnitPrices.AsNoTracking() on new { last.ManagedFundId, last.Date } equals new { row.ManagedFundId, row.Date }
                select new { row.ManagedFundId, row.Date, row.Price })
            .ToDictionaryAsync(row => row.ManagedFundId, row => new UnitPriceOfDayDto(row.Date, row.Price!.Value), cancellationToken);
        var units = await db.UnitRegisterLines.AsNoTracking()
            .Where(row => ids.Contains(row.ManagedFundId))
            .GroupBy(row => row.ManagedFundId)
            .Select(group => new
            {
                ManagedFundId = group.Key,
                OnIssue = group.Sum(row => row.Kind == UnitRegisterLineKind.Issue ? row.Units : -row.Units)
            })
            .ToDictionaryAsync(row => row.ManagedFundId, row => row.OnIssue, cancellationToken);
        var waiting = await db.DealingInstructions.AsNoTracking()
            .Where(row => ids.Contains(row.ManagedFundId) && row.Status == DealingInstructionStatus.Waiting)
            .GroupBy(row => row.ManagedFundId)
            .Select(group => new { ManagedFundId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.ManagedFundId, row => row.Count, cancellationToken);
        var errors = await db.PricingErrors.AsNoTracking()
            .Where(row => ids.Contains(row.ManagedFundId)).Where(PricingErrorReader.IsOpen(db))
            .GroupBy(row => row.ManagedFundId)
            .Select(group => new { ManagedFundId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.ManagedFundId, row => row.Count, cancellationToken);
        return funds.Where(fund => fund.HasUnit).ToDictionary(fund => fund.Id, fund => new ManagedFundUnitDto(
            instruments[fund.Id].PublicId,
            instruments[fund.Id].Symbol,
            fund.LaunchPrice!.Value,
            fund.PricedThrough,
            held.TryGetValue(fund.Id, out var day) ? day : null,
            prices.GetValueOrDefault(fund.Id),
            units.GetValueOrDefault(fund.Id),
            fund.DealtThrough,
            waiting.GetValueOrDefault(fund.Id),
            errors.GetValueOrDefault(fund.Id)));
    }
}
