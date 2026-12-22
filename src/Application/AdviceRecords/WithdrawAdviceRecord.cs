using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R19, R35: <c>POST …/advice-records/{adviceRecordId}/withdraw</c>, for a record that was given by
/// mistake. It keeps everything it holds, and a withdrawal is not taken back.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawAdviceRecordCommand : AdviceRecordCommand
{
    public string? Note { get; init; }
}

public class WithdrawAdviceRecordCommandValidator : AdviceRecordCommandValidator<WithdrawAdviceRecordCommand>
{
    public WithdrawAdviceRecordCommandValidator()
    {
    }
}

public class WithdrawAdviceRecordCommandHandler
    : IRequestHandler<WithdrawAdviceRecordCommand>
{
    public Task Handle(WithdrawAdviceRecordCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
}
