using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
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
}

public class SaveAdviceRecordCommandValidator : AdviceRecordCommandValidator<SaveAdviceRecordCommand>
{
    public SaveAdviceRecordCommandValidator(TimeProvider time)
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

public class SaveAdviceRecordCommandHandler
    : IRequestHandler<SaveAdviceRecordCommand>
{
    public Task Handle(SaveAdviceRecordCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
