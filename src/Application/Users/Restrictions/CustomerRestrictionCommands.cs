using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Users.Restrictions;

/// <summary>Due-diligence-decision R30: <c>POST /users/customers/{customerId}/restrictions</c>. A class whose
/// <see cref="ToString"/> names the Customer only, never the reason (R46).</summary>
[Authorize(Policy = Policies.CustomersRestrict)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RestrictCustomerCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Reason { get; init; }

    public override string ToString() => $"{nameof(RestrictCustomerCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>Due-diligence-decision R31: <c>POST /users/customers/{customerId}/restrictions/{id}/lift</c>. A class
/// whose <see cref="ToString"/> names the Customer and the restriction only, never the note (R46).</summary>
[Authorize(Policy = Policies.CustomersRestrict)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class LiftCustomerRestrictionCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid RestrictionId { get; set; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(LiftCustomerRestrictionCommand)} {{ CustomerId = {CustomerId}, RestrictionId = {RestrictionId} }}";
}

/// <summary>Due-diligence-decision R38: <c>GET /users/customers/{customerId}/restrictions</c>, newest first.</summary>
[Authorize(Policy = Policies.CustomersRestrict)]
public record GetCustomerRestrictionsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<CustomerRestrictionDto>>;

/// <summary>R38: a person as the restriction kept them.</summary>
public sealed record RestrictionPersonDto(Guid Id, string Name);

/// <summary>R38: a lift of a restriction.</summary>
public sealed record RestrictionLiftDto(RestrictionPersonDto By, DateTimeOffset At, string Note);

/// <summary>R38: a restriction with its reason, who set it and its lift.</summary>
public sealed record CustomerRestrictionDto(
    Guid Id,
    string Reason,
    RestrictionPersonDto SetBy,
    DateTimeOffset SetAt,
    RestrictionLiftDto? Lifted);

public class RestrictCustomerCommandHandler : IRequestHandler<RestrictCustomerCommand, Guid>
{
    public Task<Guid> Handle(RestrictCustomerCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class LiftCustomerRestrictionCommandHandler : IRequestHandler<LiftCustomerRestrictionCommand>
{
    public Task Handle(LiftCustomerRestrictionCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class GetCustomerRestrictionsQueryHandler
    : IRequestHandler<GetCustomerRestrictionsQuery, PagedList<CustomerRestrictionDto>>
{
    public Task<PagedList<CustomerRestrictionDto>> Handle(GetCustomerRestrictionsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
