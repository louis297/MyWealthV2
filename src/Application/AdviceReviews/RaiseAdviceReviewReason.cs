using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>
/// Advice-review R20: <c>POST /users/customers/{customerId}/advice-review/reasons</c>, a reason a person raises, with a note. A
/// class whose <see cref="ToString"/> names the Customer only, never the note (R51).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RaiseAdviceReviewReasonCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Note { get; init; }

    public override string ToString() => $"{nameof(RaiseAdviceReviewReasonCommand)} {{ CustomerId = {CustomerId} }}";
}

public class RaiseAdviceReviewReasonCommandValidator : AbstractValidator<RaiseAdviceReviewReasonCommand>
{
    public RaiseAdviceReviewReasonCommandValidator()
    {
        RuleFor(command => command.Note).Must(AdviceReviewReason.IsNote).WithMessage(AdviceReviewReason.NoteMessage);
    }
}

public class RaiseAdviceReviewReasonCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<RaiseAdviceReviewReasonCommand, Guid>
{
    public async Task<Guid> Handle(RaiseAdviceReviewReasonCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var by = currentUser.Person!;
        var reason = AdviceReviewReason.RaiseByPerson(
            customer.TenantId!.Value, customer.Id, new AdvicePerson(by.Id, by.Name), request.Note, time.GetUtcNow());
        db.AdviceReviewReasons.Add(reason);
        await db.SaveChangesAsync(cancellationToken);
        return reason.PublicId;
    }
}
