using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R21: <c>POST /users/customers/{customerId}/due-diligence/review/check</c>, the check of
/// R19 for this record, in the request.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CheckDueDiligenceReviewCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public override string ToString() => $"{nameof(CheckDueDiligenceReviewCommand)} {{ CustomerId = {CustomerId} }}";
}

public class CheckDueDiligenceReviewCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ReviewChecks checks,
    TimeProvider timeProvider)
    : IRequestHandler<CheckDueDiligenceReviewCommand>
{
    public async Task Handle(CheckDueDiligenceReviewCommand request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var approved = await ReviewReader.ApprovedAsync(db, customer.Id, cancellationToken)
                       ?? throw DueDiligenceActions.StatusRefused(DueDiligenceReviewReason.NotApprovedMessage);
        await checks.CheckAsync(approved.RecordId, timeProvider.GetUtcNow(), cancellationToken);
    }
}
