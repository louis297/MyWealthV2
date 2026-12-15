using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-identity-checks R1, R14: <c>POST …/due-diligence/identity-checks/{checkId}/cancel</c> with an
/// empty object. It carries the ids of the path only.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CancelIdentityCheckCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid CheckId { get; set; }

    public override string ToString() =>
        $"{nameof(CancelIdentityCheckCommand)} {{ CustomerId = {CustomerId}, CheckId = {CheckId} }}";
}

public class CancelIdentityCheckCommandHandler : IRequestHandler<CancelIdentityCheckCommand>
{
    public Task Handle(CancelIdentityCheckCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
