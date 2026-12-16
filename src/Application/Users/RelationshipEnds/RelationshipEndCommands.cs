using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Users.RelationshipEnds;

/// <summary>Due-diligence-file-and-register R5: <c>POST /users/customers/{customerId}/relationship-ends</c>. A class
/// whose <see cref="ToString"/> names the Customer only, never the note (R55).</summary>
[Authorize(Policy = Policies.CustomersManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class StateRelationshipEndCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public DateOnly? EndedOn { get; init; }

    public string? Note { get; init; }

    public override string ToString() => $"{nameof(StateRelationshipEndCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>Due-diligence-file-and-register R6: <c>POST /users/customers/{customerId}/relationship-ends/{id}/withdraw</c>.
/// A class whose <see cref="ToString"/> names the Customer and the end only, never the note (R55).</summary>
[Authorize(Policy = Policies.CustomersManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawRelationshipEndCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid EndId { get; set; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(WithdrawRelationshipEndCommand)} {{ CustomerId = {CustomerId}, EndId = {EndId} }}";
}

/// <summary>Due-diligence-file-and-register R10: <c>GET /users/customers/{customerId}/relationship-ends</c>, newest
/// first.</summary>
[Authorize(Policy = Policies.CustomersManage)]
public record GetRelationshipEndsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<RelationshipEndDto>>;

/// <summary>R10: a person as the end kept them.</summary>
public sealed record RelationshipEndPersonDto(Guid Id, string Name);

/// <summary>R10: the withdrawal of an end.</summary>
public sealed record RelationshipEndWithdrawalDto(RelationshipEndPersonDto By, DateTimeOffset At, string Note);

/// <summary>R10: an end with its day, its note, who stated it and its withdrawal.</summary>
public sealed record RelationshipEndDto(
    Guid Id,
    DateOnly EndedOn,
    string Note,
    RelationshipEndPersonDto RecordedBy,
    DateTimeOffset RecordedAt,
    RelationshipEndWithdrawalDto? Withdrawn);

public class StateRelationshipEndCommandValidator : AbstractValidator<StateRelationshipEndCommand>
{
}

public class WithdrawRelationshipEndCommandValidator : AbstractValidator<WithdrawRelationshipEndCommand>
{
}

public class GetRelationshipEndsQueryValidator : AbstractValidator<GetRelationshipEndsQuery>
{
    public GetRelationshipEndsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class StateRelationshipEndCommandHandler
    : IRequestHandler<StateRelationshipEndCommand, Guid>
{
    public Task<Guid> Handle(StateRelationshipEndCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class WithdrawRelationshipEndCommandHandler
    : IRequestHandler<WithdrawRelationshipEndCommand>
{
    public Task Handle(WithdrawRelationshipEndCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class GetRelationshipEndsQueryHandler
    : IRequestHandler<GetRelationshipEndsQuery, PagedList<RelationshipEndDto>>
{
    public Task<PagedList<RelationshipEndDto>> Handle(GetRelationshipEndsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
