using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R9, R13: <c>POST /users/customers/{customerId}/due-diligence/submit</c>. A class whose
/// <see cref="ToString"/> names the Customer only (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SubmitDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(SubmitDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class SubmitDueDiligenceCommandHandler
    : IRequestHandler<SubmitDueDiligenceCommand>
{
    public Task Handle(SubmitDueDiligenceCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
