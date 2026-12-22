using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R19, R21 to R29: <c>POST …/advice-records/{adviceRecordId}/give</c>. A person says that the advice was
/// given to the Customer: the record keeps what it rests on, and its content never changes again.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class GiveAdviceRecordCommand : AdviceRecordCommand
{
    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? GivenOn { get; init; }

    public string? Channel { get; init; }
}

public class GiveAdviceRecordCommandValidator : AdviceRecordCommandValidator<GiveAdviceRecordCommand>
{
    public GiveAdviceRecordCommandValidator(TimeProvider time)
    {
        _ = time;
    }
}

public class GiveAdviceRecordCommandHandler
    : IRequestHandler<GiveAdviceRecordCommand>
{
    public Task Handle(GiveAdviceRecordCommand request, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
