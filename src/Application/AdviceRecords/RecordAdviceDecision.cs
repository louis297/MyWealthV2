using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R19, R32, R33: <c>POST …/advice-records/{adviceRecordId}/decisions</c>, what the Customer decided. It
/// adds a line and changes nothing else: it assigns no portfolio, opens no account and proposes no rebalance.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordAdviceDecisionCommand : AdviceRecordCommand
{
    public string? Outcome { get; init; }

    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? DecidedOn { get; init; }

    public string? Channel { get; init; }

    public string? Understanding { get; init; }

    public string? Note { get; init; }
}

public class RecordAdviceDecisionCommandValidator : AdviceRecordCommandValidator<RecordAdviceDecisionCommand>
{
    public RecordAdviceDecisionCommandValidator(TimeProvider time)
    {
        RuleFor(command => command.Outcome)
            .Must(outcome => AdviceRecordDocuments.Name<AdviceOutcome>(outcome) is not null)
            .WithMessage(AdviceDecision.OutcomeMessage);
        RuleFor(command => command.DecidedOn)
            .Must(sent => AdviceRecordDocuments.Day(sent) <= AdviceRecordDocuments.LatestDay(time))
            .WithMessage(AdviceDecision.DecidedOnMessage);
        RuleFor(command => command.Channel)
            .Must(channel => AdviceRecordDocuments.Name<AdviceChannel>(channel) is not null)
            .WithMessage(AdviceRecord.ChannelMessage);
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in AdviceDecision.TextRefusals(
                         AdviceRecordDocuments.Name<AdviceOutcome>(command.Outcome), command.Understanding, command.Note))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

public class RecordAdviceDecisionCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<RecordAdviceDecisionCommand>
{
    public async Task Handle(RecordAdviceDecisionCommand request, CancellationToken cancellationToken)
    {
        var (_, record) = await AdviceRecordWrites.LoadAsync(db, currentUser, request, cancellationToken);
        var decidedOn = AdviceRecordDocuments.Day(request.DecidedOn)!.Value;
        AdviceRecordWrites.ThrowIfAny(record.DecisionRefusal(decidedOn));

        var by = currentUser.Person!;
        record.Decide(
            AdviceRecordDocuments.Name<AdviceOutcome>(request.Outcome)!.Value,
            decidedOn,
            AdviceRecordDocuments.Name<AdviceChannel>(request.Channel)!.Value,
            request.Understanding,
            request.Note,
            new AdvicePerson(by.Id, by.Name),
            time.GetUtcNow());

        // R19: the token is the record's, and a line of its own table moves it.
        db.MarkModified(record);
        await AdviceRecordWrites.SaveAsync(db, cancellationToken);
    }
}
