using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R9, R13: <c>POST /users/customers/{customerId}/due-diligence/submit</c>. A class whose
/// <see cref="ToString"/> names the Customer only (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SubmitDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(SubmitDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class SubmitDueDiligenceCommandValidator : AbstractValidator<SubmitDueDiligenceCommand>
{
    public SubmitDueDiligenceCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class SubmitDueDiligenceCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IScreeningConnections screeningConnections)
    : IRequestHandler<SubmitDueDiligenceCommand>
{
    public async Task Handle(SubmitDueDiligenceCommand request, CancellationToken cancellationToken)
    {
        var (_, record) = await DueDiligenceActions.LoadOrNoneAsync(
            db, currentUser, request.CustomerId, request.RowVersion, cancellationToken);

        // R13: with no record everything is missing.
        if (record is null)
        {
            throw new DueDiligenceNotReadyException();
        }

        var (anythingUnverified, covering) = await DueDiligenceActions.EvidenceAsync(db, record, cancellationToken);
        if (record.CurrentSubmission.Status == DueDiligenceSubmissionStatus.InPreparation && !record.IsReady(anythingUnverified))
        {
            throw new DueDiligenceNotReadyException();
        }

        var caller = DueDiligenceActions.Caller(currentUser);
        var at = timeProvider.GetUtcNow();
        // Due-diligence-review R23: every reason of the record that is open at this moment, also one the caller may
        // not read.
        var answers = await db.DueDiligenceReviewReasons
            .Where(reason => reason.RecordId == record.Id && reason.Status == ReviewReasonStatus.Open)
            .Select(reason => reason.Id)
            .ToListAsync(cancellationToken);
        DueDiligenceActions.Act(() => record.Submit(caller, at, anythingUnverified, covering, answers));

        // Due-diligence-screening R11: in the same transaction, a screening of each party the Tenant's provider has not
        // covered. A submit never waits for it and is never refused because of it.
        var connection = await db.Tenants.AsNoTracking()
            .Where(tenant => tenant.Id == record.TenantId)
            .Select(tenant => tenant.ScreeningConnection)
            .SingleAsync(cancellationToken);
        if (connection is not null && screeningConnections.IsConfigured(connection))
        {
            await ScreeningRequests.AddAsync(
                db, record, record.CurrentSubmission, connection, ScreeningTrigger.Submission, at, cancellationToken);
        }

        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
    }
}
