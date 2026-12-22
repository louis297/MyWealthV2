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
        _ = time;
    }
}

public class RecordAdviceDecisionCommandHandler
    : IRequestHandler<RecordAdviceDecisionCommand>
{
    public Task Handle(RecordAdviceDecisionCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
