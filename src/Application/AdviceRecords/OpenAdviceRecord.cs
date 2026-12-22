using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>
/// Advice-records R3, R4, R9 to R17: <c>POST /users/customers/{customerId}/advice-records</c>, a record in preparation. A field
/// the spec does not name is refused. A class, not a record, with a <see cref="ToString"/> that names the Customer only (R46).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class OpenAdviceRecordCommand : IRequest<Guid>, IAdviceRecordDocument
{
    // Not public, so that a body that names it is refused.
    internal Guid CustomerId { get; private set; }

    public string? Title { get; init; }

    public AdviceScopeBody? Scope { get; init; }

    public Guid? Replaces { get; init; }

    public string? ChangeFromEarlier { get; init; }

    public List<AdviceRecommendationBody?>? Recommendations { get; init; }

    public string? OtherAdvice { get; init; }

    public AdviceConductBody? Conduct { get; init; }

    /// <summary>Takes the Customer from the route.</summary>
    public OpenAdviceRecordCommand For(Guid customerId)
    {
        CustomerId = customerId;
        return this;
    }

    public override string ToString() => $"{nameof(OpenAdviceRecordCommand)} {{ CustomerId = {CustomerId} }}";
}

public class OpenAdviceRecordCommandValidator : AbstractValidator<OpenAdviceRecordCommand>
{
    public OpenAdviceRecordCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R46).
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in AdviceRecordDocuments.Refusals(command, time))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

public class OpenAdviceRecordCommandHandler
    : IRequestHandler<OpenAdviceRecordCommand, Guid>
{
    public Task<Guid> Handle(OpenAdviceRecordCommand request, CancellationToken cancellationToken) => Task.FromResult(Guid.NewGuid());
}
