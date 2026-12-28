using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Interest.TaxProfiles;

/// <summary>Fund-tax R37: one investor rate notice of a Customer.</summary>
public sealed record InvestorRateNoticeDto(
    Guid Id, decimal RatePercent, DateOnly NotifiedOn, TaxProfileUpdatedByDto RecordedBy, DateTimeOffset RecordedAt);

public sealed record CreatedInvestorRateNoticeDto(Guid Id);

/// <summary>Fund-tax R37: <c>GET /users/customers/{customerId}/tax-profile/investor-rate-notices</c>: every notice of the Customer, the
/// latest day first, and among those of one day the one that was recorded last.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetInvestorRateNoticesQuery(Guid CustomerId, int Page = 1, int PageSize = 20) : IRequest<PagedList<InvestorRateNoticeDto>>;

public class GetInvestorRateNoticesQueryValidator : AbstractValidator<GetInvestorRateNoticesQuery>
{
    public GetInvestorRateNoticesQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetInvestorRateNoticesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetInvestorRateNoticesQuery, PagedList<InvestorRateNoticeDto>>
{
    public async Task<PagedList<InvestorRateNoticeDto>> Handle(GetInvestorRateNoticesQuery request, CancellationToken cancellationToken)
    {
        var customer = await TaxProfileReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var notices = db.InvestorRateNotices.AsNoTracking().Where(row => row.UserId == customer.Id);
        var items = await (
                from notice in notices
                join person in db.Users.IgnoreQueryFilters() on notice.RecordedByUserId equals person.Id
                orderby notice.NotifiedOn descending, notice.RecordedAt descending, notice.Id descending
                select new InvestorRateNoticeDto(
                    notice.PublicId, notice.RatePercent, notice.NotifiedOn, new TaxProfileUpdatedByDto(person.PublicId, person.Name), notice.RecordedAt))
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<InvestorRateNoticeDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await notices.CountAsync(cancellationToken)
        };
    }
}
