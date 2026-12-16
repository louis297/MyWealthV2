using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-review R16: <c>POST /users/customers/{customerId}/due-diligence/review/reasons</c>, a reason a person
/// raises, with a note. A class whose <see cref="ToString"/> names the Customer only, never the note (R44).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RaiseReviewReasonCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Note { get; init; }

    public override string ToString() => $"{nameof(RaiseReviewReasonCommand)} {{ CustomerId = {CustomerId} }}";
}

public class RaiseReviewReasonCommandValidator : AbstractValidator<RaiseReviewReasonCommand>
{
    public RaiseReviewReasonCommandValidator()
    {
        RuleFor(command => command.Note).Must(DueDiligenceActions.IsNote).WithMessage(DueDiligenceRecord.NoteMessage);
    }
}

public class RaiseReviewReasonCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RaiseReviewReasonCommand, Guid>
{
    public async Task<Guid> Handle(RaiseReviewReasonCommand request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var approved = await ReviewReader.ApprovedAsync(db, customer.Id, cancellationToken)
                       ?? throw DueDiligenceActions.StatusRefused(DueDiligenceReviewReason.NotApprovedMessage);
        var reason = DueDiligenceReviewReason.RaiseByPerson(
            approved.TenantId,
            approved.RecordId,
            approved.SubmissionId,
            DueDiligenceActions.Caller(currentUser),
            request.Note,
            timeProvider.GetUtcNow());
        db.DueDiligenceReviewReasons.Add(reason);
        await db.SaveChangesAsync(cancellationToken);
        return reason.PublicId;
    }
}
