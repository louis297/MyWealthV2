using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R19, R20: <c>POST …/advice-records/{adviceRecordId}/discard</c>. A record in preparation is a working
/// paper: it is removed with its recommendations.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DiscardAdviceRecordCommand : AdviceRecordCommand;

public class DiscardAdviceRecordCommandValidator : AdviceRecordCommandValidator<DiscardAdviceRecordCommand>;

public class DiscardAdviceRecordCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DiscardAdviceRecordCommand>
{
    public async Task Handle(DiscardAdviceRecordCommand request, CancellationToken cancellationToken)
    {
        var (_, record) = await AdviceRecordWrites.LoadAsync(db, currentUser, request, cancellationToken);
        AdviceRecordWrites.ThrowIfAny(record.StatusRefusal(AdviceRecordStatus.InPreparation, "discarded"));

        db.AdviceRecords.Remove(record);
        await AdviceRecordWrites.SaveAsync(db, cancellationToken);
    }
}
