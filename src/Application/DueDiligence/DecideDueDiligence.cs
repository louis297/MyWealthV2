using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R15, R17 to R20: <c>POST /users/customers/{customerId}/due-diligence/approve</c>. A class
/// whose <see cref="ToString"/> names the Customer only, never the rating, its reason or the note (R46).
/// </summary>
[Authorize(Policy = Policies.DueDiligenceApprove)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ApproveDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Level { get; init; }

    public string? RiskRating { get; init; }

    public string? RiskRatingReason { get; init; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(ApproveDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>
/// Due-diligence-decision R16, R17, R20: <c>POST /users/customers/{customerId}/due-diligence/decline</c>. A class whose
/// <see cref="ToString"/> names the Customer only, never the note (R46).
/// </summary>
[Authorize(Policy = Policies.DueDiligenceApprove)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DeclineDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(DeclineDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class ApproveDueDiligenceCommandValidator : AbstractValidator<ApproveDueDiligenceCommand>;

public class DeclineDueDiligenceCommandValidator : AbstractValidator<DeclineDueDiligenceCommand>;

public class ApproveDueDiligenceCommandHandler : IRequestHandler<ApproveDueDiligenceCommand>
{
    public Task Handle(ApproveDueDiligenceCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class DeclineDueDiligenceCommandHandler : IRequestHandler<DeclineDueDiligenceCommand>
{
    public Task Handle(DeclineDueDiligenceCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
