using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R21: <c>POST /users/customers/{customerId}/due-diligence/review/check</c>, the check of
/// R19 for this record, in the request.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CheckDueDiligenceReviewCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public override string ToString() => $"{nameof(CheckDueDiligenceReviewCommand)} {{ CustomerId = {CustomerId} }}";
}

public class CheckDueDiligenceReviewCommandHandler : IRequestHandler<CheckDueDiligenceReviewCommand>
{
    public Task Handle(CheckDueDiligenceReviewCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
