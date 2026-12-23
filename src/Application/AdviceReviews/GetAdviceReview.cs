using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R8, R37: <c>GET /users/customers/{customerId}/advice-review</c>. A Customer with nothing gets an
/// empty item: a 404 means that the caller cannot see the Customer.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public sealed record GetAdviceReviewQuery(Guid CustomerId) : IRequest<AdviceReviewDto>;

public class GetAdviceReviewQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviceReviewQuery, AdviceReviewDto>
{
    public async Task<AdviceReviewDto> Handle(GetAdviceReviewQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var open = await db.AdviceReviewReasons.AsNoTracking()
            .Where(reason => reason.CustomerId == customer.Id && reason.Status == AdviceReviewReasonStatus.Open)
            .OrderBy(reason => reason.RaisedAt).ThenBy(reason => reason.Id)
            .ToListAsync(cancellationToken);
        var tenantId = customer.TenantId!.Value;
        var settings = await AdviceReviewReader.SettingsAsync(db, tenantId, cancellationToken);
        var lastDecisionAt = await AdviceReviewReader.LatestDecisionAtAsync(db, tenantId, customer.Id, cancellationToken);
        var records = await AdviceReviewReader.RecordsAsync(
            db, tenantId, customer.Id, settings, lastDecisionAt, cancellationToken);
        var assessment = await AdviceReviewReader.AssessmentAsync(db, tenantId, customer.Id, cancellationToken);
        var checkedAt = await db.AdviceReviewChecks.AsNoTracking()
            .Where(check => check.CustomerId == customer.Id)
            .Select(check => (DateTimeOffset?)check.CheckedAt)
            .SingleOrDefaultAsync(cancellationToken);
        var view = await AdviceReviewReasonView.CreateAsync(db, open, cancellationToken);
        return new AdviceReviewDto(
            open.Count > 0,
            open.FirstOrDefault()?.RaisedAt,
            checkedAt,
            lastDecisionAt,
            open.Select(view.Item).ToList(),
            records
                .Select(record => new ReviewedAdviceRecordDto(
                    record.PublicId, record.Title, record.GivenOn, record.LastReviewedOn, record.NextReviewOn))
                .ToList(),
            assessment is null
                ? null
                : new ReviewedRiskProfileDto(
                    assessment.PublicId, assessment.Profile, assessment.StatedOn,
                    AdviceReviewSchedule.NextOn(assessment.StatedOn, settings.RiskProfileMonths)));
    }
}
