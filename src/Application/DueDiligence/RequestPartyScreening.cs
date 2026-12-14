using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-screening R1, R10, R12: <c>POST …/due-diligence/parties/{partyId}/screenings/request</c>, a new
/// screening of the party by the Tenant's provider. A class whose <see cref="ToString"/> names the Customer and the
/// party only (R57).
/// </summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RequestPartyScreeningCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    /// <summary>R12: the row version of the record that the staff read returned.</summary>
    public string? RowVersion { get; init; }

    public override string ToString() =>
        $"{nameof(RequestPartyScreeningCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

public class RequestPartyScreeningCommandValidator : AbstractValidator<RequestPartyScreeningCommand>;

public class RequestPartyScreeningCommandHandler : IRequestHandler<RequestPartyScreeningCommand, Guid>
{
    public Task<Guid> Handle(RequestPartyScreeningCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
