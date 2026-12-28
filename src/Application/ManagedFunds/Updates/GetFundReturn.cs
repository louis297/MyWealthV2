using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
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
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundReturnQueryHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<GetFundReturnQuery, FundReturnDto>
{
    public async Task<FundReturnDto> Handle(GetFundReturnQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        return new FundReturnDto(fund.PublicId, fund.BaseCurrency, string.Empty, null, null, null, null, null, null, null, null, null, []);
    }
}
