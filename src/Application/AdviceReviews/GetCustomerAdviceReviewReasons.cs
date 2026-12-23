using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R38: <c>GET …/advice-review/reasons</c>, every reason of the Customer, the newest first.
/// <see cref="Status"/> is <c>Open</c>, <c>Closed</c> or null for both.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetCustomerAdviceReviewReasonsQuery(Guid CustomerId, string? Status = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<AdviceReviewReasonDto>>;

public class GetCustomerAdviceReviewReasonsQueryValidator : AbstractValidator<GetCustomerAdviceReviewReasonsQuery>
{
    public const string StatusMessage = "Status must be Open or Closed.";

    public GetCustomerAdviceReviewReasonsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => status is null || Enum.GetNames<AdviceReviewReasonStatus>().Contains(status, StringComparer.Ordinal))
            .WithMessage(StatusMessage);
    }
}

public class GetCustomerAdviceReviewReasonsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerAdviceReviewReasonsQuery, PagedList<AdviceReviewReasonDto>>
{
    public async Task<PagedList<AdviceReviewReasonDto>> Handle(
        GetCustomerAdviceReviewReasonsQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var query = db.AdviceReviewReasons.AsNoTracking().Where(reason => reason.CustomerId == customer.Id);
        if (request.Status is { } status)
        {
            var wanted = Enum.Parse<AdviceReviewReasonStatus>(status);
            query = query.Where(reason => reason.Status == wanted);
        }

        var total = await query.CountAsync(cancellationToken);
        var reasons = await query
            .OrderByDescending(reason => reason.RaisedAt).ThenByDescending(reason => reason.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var view = await AdviceReviewReasonView.CreateAsync(db, reasons, cancellationToken);
        return new PagedList<AdviceReviewReasonDto>
        {
            Items = reasons.Select(view.Item).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
