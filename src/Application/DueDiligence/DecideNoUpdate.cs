using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R25 to R27: <c>POST /users/customers/{customerId}/due-diligence/review/no-update</c>. A
/// class whose <see cref="ToString"/> names the Customer only, never the note (R44).</summary>
[Authorize(Policy = Policies.DueDiligenceApprove)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DecideNoUpdateCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public IReadOnlyList<Guid>? Reasons { get; init; }

    public string? Note { get; init; }

    public override string ToString() => string.Empty;
}

public class DecideNoUpdateCommandValidator : AbstractValidator<DecideNoUpdateCommand>
{
}

public class DecideNoUpdateCommandHandler : IRequestHandler<DecideNoUpdateCommand, Guid>
{
    public Task<Guid> Handle(DecideNoUpdateCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
