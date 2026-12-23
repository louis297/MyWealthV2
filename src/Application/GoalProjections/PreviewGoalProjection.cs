using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>
/// Goal-projections R1, R11 to R26: <c>POST /users/customers/{customerId}/goal-projections/preview</c>, what a projection gives
/// at this moment. It stores nothing. A class, not a record, with a <see cref="ToString"/> that names the Customer only, so the
/// request log prints no amount (R41).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class PreviewGoalProjectionQuery : GoalProjectionBody, IRequest<GoalProjectionDto>
{
    // Not public, so that a body that names it is refused.
    internal Guid CustomerId { get; private set; }

    /// <summary>Takes the Customer from the route.</summary>
    public PreviewGoalProjectionQuery For(Guid customerId)
    {
        CustomerId = customerId;
        return this;
    }

    public override string ToString() => $"{nameof(PreviewGoalProjectionQuery)} {{ CustomerId = {CustomerId} }}";
}

public class PreviewGoalProjectionQueryValidator : AbstractValidator<PreviewGoalProjectionQuery>
{
    public PreviewGoalProjectionQueryValidator(ICurrencyCatalog catalog)
    {
        // Every message names the field and the rule, never the value sent (R41).
        RuleFor(query => query).Custom((query, context) =>
        {
            foreach (var refusal in GoalProjectionInputChecks.Refusals(query.Inputs(), catalog))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

public class PreviewGoalProjectionQueryHandler(
    IApplicationDbContext db, ICurrentUser currentUser, GoalProjectionReader projections)
    : IRequestHandler<PreviewGoalProjectionQuery, GoalProjectionDto>
{
    public async Task<GoalProjectionDto> Handle(PreviewGoalProjectionQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var inputs = request.Inputs();
        var (references, refusals) = await GoalProjectionReferenceReader.ReadAsync(db, customer, [inputs], cancellationToken);
        return refusals.Count == 0
            ? await projections.PreviewAsync(customer, inputs, references, cancellationToken)
            : throw new Common.Exceptions.ValidationException(
                refusals.Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)));
    }
}
