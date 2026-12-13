using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R10, R13: <c>POST /users/customers/{customerId}/due-diligence/return</c>. A class whose
/// <see cref="ToString"/> names the Customer only, never the note (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ReturnDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(ReturnDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class ReturnDueDiligenceCommandHandler
    : IRequestHandler<ReturnDueDiligenceCommand>
{
    public Task Handle(ReturnDueDiligenceCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
