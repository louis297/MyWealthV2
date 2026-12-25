using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Valuations.Queries.GetFundValuationByDate;

/// <summary>Fund valuation R1, R26, R28: the fund valuation of one managed fund and one day, with its lines.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundValuationByDateQuery(Guid FundId, string? Date, Guid? TenantId = null) : IRequest<FundValuationDto>;

public class GetFundValuationByDateQueryValidator : AbstractValidator<GetFundValuationByDateQuery>
{
    public GetFundValuationByDateQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Date)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Date is required.")
            .Must(MarketDataDates.IsEmptyOrDate).WithMessage($"Date {MarketDataDates.FormatMessage}");
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
        });
    }
}

public class GetFundValuationByDateQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundValuationByDateQuery, FundValuationDto>
{
    public async Task<FundValuationDto> Handle(GetFundValuationByDateQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var day = MarketDataDates.Parse(request.Date)!.Value;
        var stored = await db.FundValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
                         .SingleOrDefaultAsync(
                             row => row.ManagedFundId == fund.Id && row.TenantId == fund.TenantId && row.Date == day, cancellationToken)
                     ?? throw new NotFoundException("FundValuation", $"{request.FundId}/{request.Date}");
        return await FundValuationReader.ItemAsync(db, fund, stored, cancellationToken);
    }
}
