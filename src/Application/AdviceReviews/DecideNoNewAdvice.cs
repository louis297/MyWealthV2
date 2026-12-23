using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>
/// Advice-review R29 to R31: <c>POST /users/customers/{customerId}/advice-review/decisions</c>, the statement of a person that
/// they looked at the advice of the Customer again and gave no new advice. A class whose <see cref="ToString"/> names the
/// Customer only, never the note (R51).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DecideNoNewAdviceCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public IReadOnlyList<Guid>? Reasons { get; init; }

    public string? Note { get; init; }

    public override string ToString() => $"{nameof(DecideNoNewAdviceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class DecideNoNewAdviceCommandValidator : AbstractValidator<DecideNoNewAdviceCommand>
{
    public DecideNoNewAdviceCommandValidator()
    {
    }
}

public class DecideNoNewAdviceCommandHandler : IRequestHandler<DecideNoNewAdviceCommand, Guid>
{
    public Task<Guid> Handle(DecideNoNewAdviceCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
