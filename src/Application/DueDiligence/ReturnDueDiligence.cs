using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R10, R13: <c>POST /users/customers/{customerId}/due-diligence/return</c>. A class whose
/// <see cref="ToString"/> names the Customer only, never the note (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ReturnDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(ReturnDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class ReturnDueDiligenceCommandValidator : AbstractValidator<ReturnDueDiligenceCommand>
{
    public ReturnDueDiligenceCommandValidator()
    {
        RuleFor(command => command.Note).Must(DueDiligenceActions.IsNote).WithMessage(DueDiligenceRecord.NoteMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class ReturnDueDiligenceCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<ReturnDueDiligenceCommand>
{
    public async Task Handle(ReturnDueDiligenceCommand request, CancellationToken cancellationToken)
    {
        var (_, record) = await DueDiligenceActions.LoadAsync(
            db, currentUser, request.CustomerId, request.RowVersion, cancellationToken);
        var caller = DueDiligenceActions.Caller(currentUser);
        DueDiligenceActions.Act(() => record.Return(caller, timeProvider.GetUtcNow(), request.Note));
        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
    }
}
