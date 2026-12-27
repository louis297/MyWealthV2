using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R41: the pricing errors of a fund, the latest last day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorsQuery(
    Guid FundId, int Page = 1, int PageSize = 20, string? Status = null, bool? Open = null, Guid? TenantId = null)
    : IRequest<PagedList<PricingErrorSummaryDto>>;

public class GetPricingErrorsQueryValidator : AbstractValidator<GetPricingErrorsQuery>
{
    public GetPricingErrorsQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetPricingErrorsQueryHandler
    : IRequestHandler<GetPricingErrorsQuery, PagedList<PricingErrorSummaryDto>>
{
    public Task<PagedList<PricingErrorSummaryDto>> Handle(GetPricingErrorsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-pricing-errors R42: one pricing error of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorByIdQuery(Guid FundId, Guid ErrorId, Guid? TenantId = null) : IRequest<PricingErrorDto>;

public class GetPricingErrorByIdQueryValidator : AbstractValidator<GetPricingErrorByIdQuery>
{
    public GetPricingErrorByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetPricingErrorByIdQueryHandler
    : IRequestHandler<GetPricingErrorByIdQuery, PricingErrorDto>
{
    public Task<PricingErrorDto> Handle(GetPricingErrorByIdQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-pricing-errors R43: the instructions dealt at a price of the error, by pricing day, then in the order they were
/// entered.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorDealsQuery(Guid FundId, Guid ErrorId, int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<PricingErrorDealDto>>;

public class GetPricingErrorDealsQueryValidator : AbstractValidator<GetPricingErrorDealsQuery>
{
    public GetPricingErrorDealsQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetPricingErrorDealsQueryHandler
    : IRequestHandler<GetPricingErrorDealsQuery, PagedList<PricingErrorDealDto>>
{
    public Task<PagedList<PricingErrorDealDto>> Handle(GetPricingErrorDealsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-pricing-errors R43: what each account is owed, or gained, by the Customer's name, then the account's.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetPricingErrorCompensationLinesQuery(
    Guid FundId, Guid ErrorId, int Page = 1, int PageSize = 20, string? Position = null, string? Remedy = null, bool? BelowMinimum = null,
    Guid? TenantId = null) : IRequest<PagedList<PricingErrorCompensationLineDto>>;

public class GetPricingErrorCompensationLinesQueryValidator : AbstractValidator<GetPricingErrorCompensationLinesQuery>
{
    public GetPricingErrorCompensationLinesQueryValidator(ICurrentUser currentUser)
    {
        this.RefuseTenant(query => query.TenantId, currentUser);
    }

    private static bool IsNameOf<TEnum>(string? value)
        where TEnum : struct, Enum =>
        string.IsNullOrWhiteSpace(value) || Enum.GetNames<TEnum>().Contains(value.Trim(), StringComparer.OrdinalIgnoreCase);
}

public class GetPricingErrorCompensationLinesQueryHandler
    : IRequestHandler<GetPricingErrorCompensationLinesQuery, PagedList<PricingErrorCompensationLineDto>>
{
    public Task<PagedList<PricingErrorCompensationLineDto>> Handle(GetPricingErrorCompensationLinesQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    private static TEnum? Parse<TEnum>(string? value)
        where TEnum : struct, Enum =>
        string.IsNullOrWhiteSpace(value) ? null : Enum.Parse<TEnum>(value.Trim(), ignoreCase: true);
}
