using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.GoalProjections;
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

    public List<GoalProjectionBody?>? Projections { get; init; }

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
    public OpenAdviceRecordCommandValidator(TimeProvider time, ICurrencyCatalog catalog)
    {
        // Every message names the field and the rule, never the value sent (R46).
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in AdviceRecordDocuments.Refusals(command, time, catalog))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

public class OpenAdviceRecordCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<OpenAdviceRecordCommand, Guid>
{
    public async Task<Guid> Handle(OpenAdviceRecordCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var content = AdviceRecordDocuments.Content(request);
        var (references, refusals) = await AdviceReferenceReader.ReadAsync(db, customer, content, cancellationToken);
        AdviceRecordWrites.ThrowIfAny([.. refusals, AdviceRecord.NewRecordIdRefusal(content)]);

        var record = AdviceRecord.Open(
            customer.TenantId!.Value, customer.Id, content, references, currentUser.Person!.Id, time.GetUtcNow());
        db.AdviceRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return record.PublicId;
    }
}
