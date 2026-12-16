using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Users;
using MyWealthV2.Application.Users.Queries.GetCustomerById;
using MyWealthV2.Application.Users.RelationshipEnds;
using MyWealthV2.Application.Users.Restrictions;

namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>
/// Due-diligence-file-and-register R18, R20: the items a file is built from. Each is what the route of an earlier spec
/// gives: the reader asks that route's handler, with the caller of the request, who holds every part (R18), and with no
/// paging, so that a file and a route print the same fields. The alerts are read through the view of the alert route
/// without the suspicion records that name them (R19). Each is read once.
/// </summary>
public sealed class DueDiligenceFileReader(
    IServiceProvider services,
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog currencies,
    TimeProvider timeProvider)
{
    /// <summary>Large enough that a paged route gives every row in one page.</summary>
    private const int AllRows = 100_000;

    public async Task<DueDiligenceFileItems> ReadAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var customer = await Ask<GetCustomerByIdQuery, CustomerDto>(new(customerId), cancellationToken);
        var internalId = await db.Users.AsNoTracking()
            .Where(user => user.PublicId == customerId)
            .Select(user => new { user.Id, user.TenantId, user.AdviserId })
            .SingleAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == internalId.TenantId, cancellationToken);
        var adviserName = await db.Users.AsNoTracking()
            .Where(user => user.Id == internalId.AdviserId)
            .Select(user => user.Name)
            .SingleOrDefaultAsync(cancellationToken);
        var taxResidency = await db.CustomerTaxProfiles.AsNoTracking()
            .Where(profile => profile.UserId == internalId.Id)
            .Select(profile => (Domain.Enums.TaxResidency?)profile.TaxResidency)
            .SingleOrDefaultAsync(cancellationToken);

        var record = await Ask<GetCustomerDueDiligenceQuery, DueDiligenceDto>(new(customerId), cancellationToken);
        var lines = await Ask<GetDueDiligenceSubmissionsQuery, Common.Models.PagedList<DueDiligenceSubmissionDto>>(
            new(customerId, 1, AllRows), cancellationToken);
        var submissions = new List<DueDiligenceSubmissionItemDto>();
        foreach (var line in lines.Items.OrderBy(row => row.Number))
        {
            submissions.Add(await Ask<GetDueDiligenceSubmissionQuery, DueDiligenceSubmissionItemDto>(
                new(customerId, line.Number), cancellationToken));
        }

        var evidence = await Ask<GetCustomerEvidenceQuery, CustomerEvidenceDto>(new(customerId), cancellationToken);
        var screening = await Ask<GetCustomerScreeningQuery, ScreeningReadDto>(new(customerId), cancellationToken);
        var screenings = await Ask<GetCustomerScreeningsQuery, Common.Models.PagedList<ScreeningItemDto>>(
            new(customerId, 1, AllRows), cancellationToken);
        var review = await Ask<GetDueDiligenceReviewQuery, DueDiligenceReviewDto>(new(customerId), cancellationToken);
        var reasons = await Ask<GetCustomerReviewReasonsQuery, Common.Models.PagedList<ReviewReasonDto>>(
            new(customerId, null, 1, AllRows), cancellationToken);
        var decisions = await Ask<GetNoUpdateDecisionsQuery, Common.Models.PagedList<NoUpdateDecisionDto>>(
            new(customerId, 1, AllRows), cancellationToken);
        var restrictions = await Ask<GetCustomerRestrictionsQuery, Common.Models.PagedList<CustomerRestrictionDto>>(
            new(customerId, 1, AllRows), cancellationToken);
        var ends = await Ask<GetRelationshipEndsQuery, Common.Models.PagedList<RelationshipEndDto>>(
            new(customerId, 1, AllRows), cancellationToken);
        var exports = await Ask<GetDueDiligenceFileExportsQuery, Common.Models.PagedList<DueDiligenceFileExportDto>>(
            new(customerId, 1, AllRows), cancellationToken);

        // Account-monitoring R34, through the view of the alert route; never the suspicion records (R19).
        var alerts = await MonitoringAlertReads.OfTenant(db, currentUser)
            .Where(alert => alert.CustomerId == internalId.Id)
            .OrderBy(alert => alert.RaisedAt).ThenBy(alert => alert.Id)
            .ToListAsync(cancellationToken);
        var view = await MonitoringAlertView.CreateAsync(db, alerts, cancellationToken);

        return new DueDiligenceFileItems(
            tenant.Name,
            tenant.FirmDetails,
            tenant.RecordKeeping,
            customer,
            adviserName ?? DueDiligenceFile.NotProvided,
            taxResidency?.ToString(),
            record,
            submissions,
            evidence,
            screening,
            screenings.Items,
            review as DueDiligenceReviewWithNextDto
                ?? new DueDiligenceReviewWithNextDto(review.Approved, review.Due, review.DueSince, review.LastReviewedAt, null, review.CheckedAt, review.Reasons, review.ExpiredDocuments),
            reasons.Items,
            decisions.Items,
            restrictions.Items,
            alerts.Select(view.Item).ToList(),
            ends.Items,
            exports.Items,
            currencies.List().ToDictionary(currency => currency.Code, currency => currency.DecimalPlaces),
            DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime));
    }

    private Task<TResult> Ask<TRequest, TResult>(TRequest request, CancellationToken cancellationToken)
        where TRequest : IRequest<TResult> =>
        services.GetRequiredService<IRequestHandler<TRequest, TResult>>().Handle(request, cancellationToken);
}
