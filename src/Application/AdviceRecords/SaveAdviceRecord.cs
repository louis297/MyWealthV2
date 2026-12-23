using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R9 to R16, R18, R19: <c>PUT …/advice-records/{adviceRecordId}</c>, the whole document of a record in
/// preparation. What the body does not carry is cleared.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SaveAdviceRecordCommand : AdviceRecordCommand, IAdviceRecordDocument
{
    public string? Title { get; init; }

    public AdviceScopeBody? Scope { get; init; }

    public Guid? Replaces { get; init; }

    public string? ChangeFromEarlier { get; init; }

    public List<AdviceRecommendationBody?>? Recommendations { get; init; }

    public string? OtherAdvice { get; init; }

    public AdviceConductBody? Conduct { get; init; }

    public List<GoalProjectionBody?>? Projections { get; init; }
}

public class SaveAdviceRecordCommandValidator : AdviceRecordCommandValidator<SaveAdviceRecordCommand>
{
    public SaveAdviceRecordCommandValidator(TimeProvider time, ICurrencyCatalog catalog)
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

public class SaveAdviceRecordCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<SaveAdviceRecordCommand>
{
    public async Task Handle(SaveAdviceRecordCommand request, CancellationToken cancellationToken)
    {
        var (customer, record) = await AdviceRecordWrites.LoadAsync(db, currentUser, request, cancellationToken);
        AdviceRecordWrites.ThrowIfAny(record.StatusRefusal(AdviceRecordStatus.InPreparation, "saved"));

        var content = AdviceRecordDocuments.Content(request);
        var (references, refusals) = await AdviceReferenceReader.ReadAsync(db, customer, content, cancellationToken);
        AdviceRecordWrites.ThrowIfAny([.. refusals, record.RecommendationIdRefusal(content)]);

        record.Write(content, references, currentUser.Person!.Id, time.GetUtcNow());

        // R19: the token is the record's; a write that changes only its recommendations still changes it.
        db.MarkModified(record);
        await AdviceRecordWrites.SaveAsync(db, cancellationToken);
    }
}
