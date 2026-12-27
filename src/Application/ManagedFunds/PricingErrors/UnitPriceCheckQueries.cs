using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R7: the price checks of the days from <see cref="From"/> to <see cref="To"/>.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPriceChecksQuery(Guid FundId, string? From = null, string? To = null, Guid? TenantId = null) : IRequest<UnitPriceChecksDto>;

public class GetUnitPriceChecksQueryValidator : AbstractValidator<GetUnitPriceChecksQuery>
{
    public const int MaxDays = 31;

    public GetUnitPriceChecksQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.From).Must(from => MarketDataDates.Parse(from) is not null).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(to => MarketDataDates.Parse(to) is not null).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage("From must not be after To.");
        RuleFor(query => query.To)
            .Must((query, to) => MarketDataDates.Parse(query.From) is not { } first || MarketDataDates.Parse(to) is not { } last
                                 || last.DayNumber - first.DayNumber < MaxDays)
            .WithMessage($"A check covers at most {MaxDays} days.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitPriceChecksQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, ICheckFundDay check)
    : IRequestHandler<GetUnitPriceChecksQuery, UnitPriceChecksDto>
{
    public async Task<UnitPriceChecksDto> Handle(GetUnitPriceChecksQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var (from, to) = (MarketDataDates.Parse(request.From)!.Value, MarketDataDates.Parse(request.To)!.Value);
        var items = new List<UnitPriceCheckDto>();
        foreach (var day in await UnitPriceChecks.ReadAsync(db, check, fund, from, to, cancellationToken))
        {
            items.Add(new UnitPriceCheckDto(
                day.Price.Date, day.Price.Basis.ToString(), day.Checked.BaseCurrency, day.Price.Price!.Value, day.Price.PricedNetAssetValue,
                day.Checked.NetAssetValue, day.CheckedPrice, day.DifferencePercent, day.ThresholdPercent, day.ReachesThreshold,
                day.Checked.Complete, day.PricingErrorId));
        }

        return new UnitPriceChecksDto(items);
    }
}

/// <summary>Fund-pricing-errors R7: the price check of one day, with its lines.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetUnitPriceCheckByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<UnitPriceCheckDetailDto>;

public class GetUnitPriceCheckByDateQueryValidator : AbstractValidator<GetUnitPriceCheckByDateQuery>
{
    public GetUnitPriceCheckByDateQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Date).Must(date => MarketDataDates.Parse(date) is not null).WithMessage($"Date {MarketDataDates.FormatMessage}");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetUnitPriceCheckByDateQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, ICheckFundDay check)
    : IRequestHandler<GetUnitPriceCheckByDateQuery, UnitPriceCheckDetailDto>
{
    public async Task<UnitPriceCheckDetailDto> Handle(GetUnitPriceCheckByDateQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var date = MarketDataDates.Parse(request.Date)!.Value;
        var day = (await UnitPriceChecks.ReadAsync(db, check, fund, date, date, cancellationToken)).SingleOrDefault()
                  ?? throw new NotFoundException("Unit price check", $"{request.FundId}/{request.Date}");
        return new UnitPriceCheckDetailDto(
            fund.PublicId, date, day.Price.Basis.ToString(), day.Checked.BaseCurrency, day.Price.UnitsOnIssue, day.Price.PriceDecimals,
            day.Price.Price!.Value, day.Price.PricedNetAssetValue, day.Stored.NetAssetValue, day.Checked.NetAssetValue, day.CheckedPrice,
            day.DifferencePercent, day.ThresholdPercent, day.ReachesThreshold, day.Checked.Complete, day.PricingErrorId, day.Checked.ValuedAt,
            await UnitPriceChecks.LinesAsync(db, fund, day, cancellationToken));
    }
}

/// <summary>A published pricing day with its stored fund valuation and what that would be now.</summary>
internal sealed record UnitPriceCheck(UnitPrice Price, FundValuation Stored, FundValuation Checked, decimal ThresholdPercent, Guid? PricingErrorId)
{
    /// <summary>R6: with the units and the decimals of the record; none when the checked valuation is not complete.</summary>
    public decimal? CheckedPrice { get; } =
        Checked.Complete ? PricingErrorRules.CorrectPrice(Checked.NetAssetValue, Price.UnitsOnIssue, Price.PriceDecimals) : null;

    /// <summary>R7. A checked price of 0 or less has nothing to compare with.</summary>
    public decimal? DifferencePercent => CheckedPrice is > 0m and var price ? PricingErrorRules.ErrorPercent(Price.Price!.Value, price) : null;

    public bool? ReachesThreshold =>
        CheckedPrice is { } price ? PricingErrorRules.ReachesThreshold(Price.Price!.Value, price, ThresholdPercent) : null;
}

/// <summary>Fund-pricing-errors R5 to R7: the price checks of a fund.</summary>
internal static class UnitPriceChecks
{
    /// <summary>R5: a day whose price is published and was divided; a launch price was not.</summary>
    public static async Task<List<UnitPriceCheck>> ReadAsync(
        IApplicationDbContext db, ICheckFundDay check, ManagedFund fund, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var prices = await db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date >= from && row.Date <= to
                          && row.Status == UnitPriceStatus.Published && row.Basis != UnitPriceBasis.Launch)
            .OrderBy(row => row.Date)
            .ToListAsync(cancellationToken);
        var valuationIds = prices.Select(row => row.FundValuationId).ToList();
        var valuations = await db.FundValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
            .Where(row => row.TenantId == fund.TenantId && valuationIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var settings = await db.UnitPricingSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .ToListAsync(cancellationToken);
        var priceIds = prices.Select(row => row.Id).ToList();
        var errors = await (
                from day in db.PricingErrorDays.IgnoreQueryFilters()
                join error in db.PricingErrors.IgnoreQueryFilters() on day.PricingErrorId equals error.Id
                where day.TenantId == fund.TenantId && day.Live && priceIds.Contains(day.UnitPriceId)
                select new { day.UnitPriceId, error.PublicId })
            .ToDictionaryAsync(row => row.UnitPriceId, row => (Guid?)row.PublicId, cancellationToken);

        var checks = new List<UnitPriceCheck>();
        foreach (var price in prices)
        {
            var stored = valuations[price.FundValuationId];
            checks.Add(new UnitPriceCheck(
                price, stored, await check.CheckAsync(fund, stored, cancellationToken),
                UnitPricingSettings.On(settings, price.Date).PricingErrorThresholdPercent, errors.GetValueOrDefault(price.Id)));
        }

        return checks;
    }

    /// <summary>R7: each line of the stored and of the checked valuation once, sorted as the lines of a fund valuation.</summary>
    public static async Task<IReadOnlyList<UnitPriceCheckLineDto>> LinesAsync(
        IApplicationDbContext db, ManagedFund fund, UnitPriceCheck day, CancellationToken cancellationToken)
    {
        var stored = day.Stored.Lines.ToDictionary(KeyOf);
        var now = day.Checked.Lines.ToDictionary(KeyOf);
        var either = stored.Values.Concat(now.Where(line => !stored.ContainsKey(line.Key)).Select(line => line.Value)).ToList();
        return (await FundValuationReader.LinesAsync(db, fund, day.Price.Date, either, cancellationToken))
            .Select(row =>
            {
                var (before, after) = (stored.GetValueOrDefault(KeyOf(row.Line)), now.GetValueOrDefault(KeyOf(row.Line)));
                var (storedValue, checkedValue) = (before is null ? 0m : before.Value, after is null ? 0m : after.Value);
                return new UnitPriceCheckLineDto(
                    row.Item.Kind, row.Item.Side, row.Item.AccountId, row.Item.AccountName, row.Item.Currency, before?.Amount ?? 0m,
                    after?.Amount ?? 0m, storedValue, checkedValue, (checkedValue ?? 0m) - (storedValue ?? 0m));
            })
            .ToList();
    }

    /// <summary>What a line is about. A line that is not worked out again is the same row on both sides.</summary>
    private static (FundValuationLineKind, long?) KeyOf(FundValuationLine line) => line.Kind switch
    {
        FundValuationLineKind.Account => (line.Kind, line.AccountId),
        FundValuationLineKind.DividendReceivable => (line.Kind, line.CorporateActionEntitlementId),
        _ => (line.Kind, line.Id)
    };
}
