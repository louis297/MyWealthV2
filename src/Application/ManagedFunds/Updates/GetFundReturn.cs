using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R44, §8.1: the return of a fund over a period of days. With <c>Status</c> <c>NoPrice</c> it has no figure.</summary>
public sealed record FundReturnDto(
    Guid ManagedFundId,
    string Currency,
    string Status,
    DateOnly? From,
    DateOnly? To,
    int? DayCount,
    DateOnly? FirstPriceDay,
    DateOnly? DealtThrough,
    FundReturnPriceDto? Opening,
    FundReturnPriceDto? Closing,
    FundReturnBeforeTaxDto? BeforeTax,
    FundReturnAfterTaxDto? AfterTax,
    IReadOnlyList<FundReturnPricingErrorDto> PricingErrors);

/// <summary>R9: a price that a return reads, with the day it is of.</summary>
public sealed record FundReturnPriceDto(DateOnly Date, decimal Price);

public sealed record FundReturnBeforeTaxDto(decimal ReturnPercent, decimal? AnnualisedPercent);

/// <summary>R12, R13. Without a figure, only <c>Status</c> and <c>IncompleteDays</c> are set.</summary>
public sealed record FundReturnAfterTaxDto(
    string Status,
    decimal? ReturnPercent,
    decimal? AnnualisedPercent,
    DateOnly? TaxFrom,
    int IncompleteDays,
    decimal? UnitsAtEnd,
    decimal? AccruedTax);

/// <summary>R14.</summary>
public sealed record FundReturnPricingErrorDto(DateOnly Date, decimal PublishedPrice, decimal CorrectPrice, decimal ErrorPercent, string Status)
{
    public static FundReturnPricingErrorDto Of(DecidedPricingError error) =>
        new(error.Date, error.PublishedPrice, error.CorrectPrice, error.ErrorPercent, error.Status.ToString());
}

/// <summary>Fund-update R44: the return of a managed fund, before and after tax. With no period, since the fund started.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundReturnQuery(Guid FundId, string? From = null, string? To = null, Guid? TenantId = null) : IRequest<FundReturnDto>;

public class GetFundReturnQueryValidator : AbstractValidator<GetFundReturnQuery>
{
    public GetFundReturnQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From)
            .Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To))
            .WithMessage(AccountPerformance.FromAfterToMessage);
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundReturnQueryHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetFundReturnQuery, FundReturnDto>
{
    public const string NotDealtMessage = "A return can be read only up to the last day the fund is dealt for.";
    public const string NoDayMessage = "A return can be read only to a day after the first price day of the fund.";

    public async Task<FundReturnDto> Handle(GetFundReturnQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var firstPriceDay = await FundReturnReader.FirstPriceDayAsync(db, fund, cancellationToken);
        var (from, asked) = (MarketDataDates.Parse(request.From), MarketDataDates.Parse(request.To));
        if (firstPriceDay is not { } first || (asked is null && !(fund.DealtThrough > first)))
        {
            return new FundReturnDto(
                fund.PublicId, fund.BaseCurrency, "NoPrice", null, null, null, firstPriceDay, fund.DealtThrough, null, null, null, null, []);
        }

        var to = PeriodEnd(fund, first, from, asked);
        var result = FundReturn.Of(await FundReturnReader.ReadAsync(db, fund, to, cancellationToken), from, to);
        return new FundReturnDto(
            fund.PublicId, fund.BaseCurrency, "Ok", result.From, result.To, result.DayCount, first, fund.DealtThrough,
            new FundReturnPriceDto(result.Opening.Date, result.Opening.Price),
            new FundReturnPriceDto(result.Closing.Date, result.Closing.Price),
            new FundReturnBeforeTaxDto(result.BeforeTax.ReturnPercent, result.BeforeTax.AnnualisedPercent),
            new FundReturnAfterTaxDto(
                result.AfterTax.Status.ToString(), result.AfterTax.Figure?.ReturnPercent, result.AfterTax.Figure?.AnnualisedPercent,
                result.AfterTax.TaxFrom, result.AfterTax.IncompleteDays, result.AfterTax.UnitsAtEnd, result.AfterTax.AccruedTax),
            [.. result.PricingErrors.Select(FundReturnPricingErrorDto.Of)]);
    }

    /// <summary>R9, R44: the last day of the period, or the 400 of a period that cannot be read.</summary>
    private static DateOnly PeriodEnd(ManagedFund fund, DateOnly firstPriceDay, DateOnly? from, DateOnly? asked)
    {
        if (asked is { } day && !(fund.DealtThrough >= day))
        {
            throw ManagedFundRules.Error("To", NotDealtMessage);
        }

        var to = asked ?? fund.DealtThrough!.Value;
        if (to <= firstPriceDay)
        {
            throw ManagedFundRules.Error("To", NoDayMessage);
        }

        var start = from > firstPriceDay ? from.Value : firstPriceDay.AddDays(1);
        if (start > to)
        {
            throw ManagedFundRules.Error("From", AccountPerformance.FromAfterToMessage);
        }

        return to.DayNumber - start.DayNumber + 1 > AccountPerformance.MaxDays
            ? throw ManagedFundRules.Error("From", AccountPerformance.TooLongMessage)
            : to;
    }
}
