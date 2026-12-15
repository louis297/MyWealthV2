using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-review R16: <c>POST /users/customers/{customerId}/due-diligence/review/reasons</c>, a reason a person
/// raises, with a note. A class whose <see cref="ToString"/> names the Customer only, never the note (R44).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RaiseReviewReasonCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Note { get; init; }

    public override string ToString() => string.Empty;
}

public class RaiseReviewReasonCommandValidator : AbstractValidator<RaiseReviewReasonCommand>
{
}

public class RaiseReviewReasonCommandHandler : IRequestHandler<RaiseReviewReasonCommand, Guid>
{
    public Task<Guid> Handle(RaiseReviewReasonCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
