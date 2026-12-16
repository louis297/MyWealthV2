using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R36, R38: <c>GET …/due-diligence/review/reasons</c>, every reason of the record that the
/// caller may read, newest first. <see cref="Status"/> is <c>Open</c>, <c>Closed</c> or null for both.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public sealed record GetCustomerReviewReasonsQuery(Guid CustomerId, string? Status = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<ReviewReasonDto>>;

public class GetCustomerReviewReasonsQueryValidator : AbstractValidator<GetCustomerReviewReasonsQuery>
{
    public const string StatusMessage = "Status must be Open or Closed.";

    public GetCustomerReviewReasonsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => status is null || Enum.GetNames<ReviewReasonStatus>().Contains(status, StringComparer.Ordinal))
            .WithMessage(StatusMessage);
    }
}

public class GetCustomerReviewReasonsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerReviewReasonsQuery, PagedList<ReviewReasonDto>>
{
    public async Task<PagedList<ReviewReasonDto>> Handle(GetCustomerReviewReasonsQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var recordId = await ReviewReader.RecordIdAsync(db, customer.Id, cancellationToken);
        var kinds = ReviewReasonAccess.Readable(currentUser);
        var query = db.DueDiligenceReviewReasons.AsNoTracking()
            .Where(reason => reason.RecordId == recordId && kinds.Contains(reason.Kind));
        if (request.Status is { } status)
        {
            var wanted = Enum.Parse<ReviewReasonStatus>(status);
            query = query.Where(reason => reason.Status == wanted);
        }

        var total = await query.CountAsync(cancellationToken);
        var reasons = await query
            .OrderByDescending(reason => reason.RaisedAt)
            .ThenByDescending(reason => reason.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var view = await ReviewReasonView.CreateAsync(db, reasons, cancellationToken);
        return new PagedList<ReviewReasonDto>
        {
            Items = reasons.Select(view.Item).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
