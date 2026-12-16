using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R35: <c>GET /users/customers/{customerId}/due-diligence/review</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public sealed record GetDueDiligenceReviewQuery(Guid CustomerId) : IRequest<DueDiligenceReviewDto>;

public class GetDueDiligenceReviewQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetDueDiligenceReviewQuery, DueDiligenceReviewDto>
{
    public async Task<DueDiligenceReviewDto> Handle(GetDueDiligenceReviewQuery request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var readsRating = DueDiligenceReader.ReadsRating(currentUser);
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);

        // R3, R35: a record that is not approved has an empty review.
        if (record?.Status != DueDiligenceSubmissionStatus.Approved || record.ApprovedSubmission is not { } approved)
        {
            return readsRating
                ? new DueDiligenceReviewWithNextDto(null, false, null, null, null, null, [], [])
                : new DueDiligenceReviewDto(null, false, null, null, null, [], []);
        }

        var open = await ReviewReader.OpenAsync(db, record.Id, cancellationToken);
        var kinds = ReviewReasonAccess.Readable(currentUser);
        var readable = open.Where(reason => kinds.Contains(reason.Kind)).ToList();
        var view = await ReviewReasonView.CreateAsync(db, readable, cancellationToken);
        var dates = await ReviewReader.DatesAsync(db, record.TenantId, record.Id, approved, cancellationToken);
        var checkedAt = await db.DueDiligenceReviewChecks.AsNoTracking()
            .Where(check => check.RecordId == record.Id)
            .Select(check => (DateTimeOffset?)check.CheckedAt)
            .SingleOrDefaultAsync(cancellationToken);
        var expired = await ExpiredAsync(record, approved, cancellationToken);
        var dueSince = open.Count == 0 ? (DateTimeOffset?)null : open.Min(reason => reason.RaisedAt);
        var reasons = readable.Select(view.Item).ToList();
        return readsRating
            ? new DueDiligenceReviewWithNextDto(
                approved.Number, open.Count > 0, dueSince, dates.LastReviewedAt, dates.NextReviewOn, checkedAt, reasons, expired)
            : new DueDiligenceReviewDto(approved.Number, open.Count > 0, dueSince, dates.LastReviewedAt, checkedAt, reasons, expired);
    }

    /// <summary>R18: each document, not removed, on which a verification rests that the approved submission rests on,
    /// and whose expiry date is before the current UTC day.</summary>
    private async Task<IReadOnlyList<ExpiredDocumentDto>> ExpiredAsync(
        Domain.Entities.DueDiligenceRecord record,
        Domain.Entities.DueDiligenceSubmission approved,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var verificationIds = approved.RestsOn.Select(row => row.VerificationId).ToList();
        var documentIds = db.IdentityVerificationDocuments.AsNoTracking()
            .Where(row => verificationIds.Contains(row.VerificationId))
            .Select(row => row.DocumentId);
        var documents = await db.IdentityDocuments.AsNoTracking()
            .Where(document => documentIds.Contains(document.Id)
                               && document.RemovedAt == null
                               && document.ExpiryDate != null
                               && document.ExpiryDate < today)
            .OrderBy(document => document.ExpiryDate).ThenBy(document => document.Id)
            .Select(document => new { document.PublicId, document.PartyId, document.Type, document.ExpiryDate })
            .ToListAsync(cancellationToken);
        var parties = record.Parties.ToDictionary(party => party.Id, party => party.PublicId);
        return documents
            .Select(document => new ExpiredDocumentDto(
                document.PublicId, parties[document.PartyId], document.Type.ToString(), document.ExpiryDate!.Value))
            .ToList();
    }
}
