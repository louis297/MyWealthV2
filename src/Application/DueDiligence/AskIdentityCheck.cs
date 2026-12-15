using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-identity-checks R1, R10 to R13: <c>POST …/due-diligence/parties/{partyId}/identity-checks</c>, one
/// check of the party by the Tenant's identity check provider. A class whose <see cref="ToString"/> names the Customer
/// and the party only, never the consent (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AskIdentityCheckCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    /// <summary>R11: the id of one identity document of the party, or null.</summary>
    public Guid? Document { get; init; }

    /// <summary>R12.</summary>
    public IdentityCheckConsentBody? Consent { get; init; }

    /// <summary>R10: the row version of the record that the staff read returned.</summary>
    public string? RowVersion { get; init; }

    public override string ToString() =>
        $"{nameof(AskIdentityCheckCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

/// <summary>R12: <c>consent</c> as it is sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class IdentityCheckConsentBody
{
    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? GivenOn { get; init; }

    public string? How { get; init; }

    public override string ToString() => nameof(IdentityCheckConsentBody);
}

public class AskIdentityCheckCommandValidator : AbstractValidator<AskIdentityCheckCommand>
{
    public AskIdentityCheckCommandValidator(TimeProvider time)
    {
    }
}

public class AskIdentityCheckCommandHandler : IRequestHandler<AskIdentityCheckCommand, Guid>
{
    public Task<Guid> Handle(AskIdentityCheckCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
