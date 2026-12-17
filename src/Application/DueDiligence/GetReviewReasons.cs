using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R39: <c>GET /review-reasons</c>, the reasons of the Customers in the caller's scope that
/// the caller may read, the one raised first at the top. <see cref="Status"/> and <see cref="Kind"/> are comma-separated
/// names, or null for all.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public sealed record GetReviewReasonsQuery(string? Status = null, string? Kind = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<ReviewReasonOfFirmDto>>;

public class GetReviewReasonsQueryValidator : AbstractValidator<GetReviewReasonsQuery>
{
    public const string StatusMessage = "Status must name one or more of Open and Closed, comma-separated.";

    public const string KindMessage =
        "Kind must name one or more of ScheduledReview, TaxResidencyChanged, BankAccountName, ScreeningMatch, EvidenceWithdrawn, RiskRatingNotOnList, RaisedByPerson, MonitoringAlert and RelianceEnded, comma-separated.";

    public GetReviewReasonsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => ScreeningHitFilters.Names<ReviewReasonStatus>(status) is not null)
            .WithMessage(StatusMessage);
        RuleFor(query => query.Kind)
            .Must(kind => ScreeningHitFilters.Names<ReviewReasonKind>(kind) is not null)
            .WithMessage(KindMessage);
    }
}

public class GetReviewReasonsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetReviewReasonsQuery, PagedList<ReviewReasonOfFirmDto>>
{
    public async Task<PagedList<ReviewReasonOfFirmDto>> Handle(GetReviewReasonsQuery request, CancellationToken cancellationToken)
    {
        var statuses = ScreeningHitFilters.Names<ReviewReasonStatus>(request.Status)
                       ?? throw new ValidationException([new ValidationFailure("Status", GetReviewReasonsQueryValidator.StatusMessage)]);
        var readable = ReviewReasonAccess.Readable(currentUser);
        var kinds = (ScreeningHitFilters.Names<ReviewReasonKind>(request.Kind)
                     ?? throw new ValidationException([new ValidationFailure("Kind", GetReviewReasonsQueryValidator.KindMessage)]))
            .Where(readable.Contains).ToList();

        // Customers R17: the Tenant's filter keeps the list to the caller's firm; an Adviser reads their own Customers.
        var adviserId = CustomerScope.AssignedAdviserInternalId(currentUser);
        var customers = db.Users.AsNoTracking()
            .Where(user => user.Role == UserRole.Customer
                           && user.TenantId == currentUser.TenantId
                           && (adviserId == null || user.AdviserId == adviserId));
        var records = db.DueDiligenceRecords.AsNoTracking()
            .Where(record => customers.Any(user => user.Id == record.CustomerId));
        var query = db.DueDiligenceReviewReasons.AsNoTracking()
            .Where(reason => statuses.Contains(reason.Status)
                             && kinds.Contains(reason.Kind)
                             && records.Any(record => record.Id == reason.RecordId));
        var total = await query.CountAsync(cancellationToken);
        var reasons = await query
            .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var recordIds = reasons.Select(reason => reason.RecordId).Distinct().ToList();
        var owners = await db.DueDiligenceRecords.AsNoTracking()
            .Where(record => recordIds.Contains(record.Id))
            .Join(db.Users.AsNoTracking(), record => record.CustomerId, user => user.Id,
                (record, user) => new { record.Id, user.PublicId, user.Name })
            .ToDictionaryAsync(row => row.Id, row => new ReviewCustomerDto(row.PublicId, row.Name), cancellationToken);
        var view = await ReviewReasonView.CreateAsync(db, reasons, cancellationToken);
        return new PagedList<ReviewReasonOfFirmDto>
        {
            Items = reasons
                .Select(reason =>
                {
                    var item = view.Item(reason);
                    return new ReviewReasonOfFirmDto(
                        item.Id, item.Kind, item.Status, item.RaisedAt, item.RaisedBy, item.Note, item.Submission,
                        item.Detail, item.AnsweredBy, item.Closed, owners[reason.RecordId]);
                })
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
