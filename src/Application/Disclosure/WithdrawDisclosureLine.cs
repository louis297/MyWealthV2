using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure R2, R22: <c>POST …/disclosures/{disclosureId}/withdraw</c>, for a line that was recorded by mistake. A class,
/// not a record, with a <see cref="ToString"/> that names the ids only, so the request log does not print the note (R40).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawDisclosureLineCommand : IRequest
{
    // Not public, so that a body that names them is refused.
    internal Guid CustomerId { get; private set; }

    internal Guid DisclosureId { get; private set; }

    public string? Note { get; init; }

    /// <summary>Takes the Customer and the line from the route.</summary>
    public WithdrawDisclosureLineCommand For(Guid customerId, Guid disclosureId)
    {
        CustomerId = customerId;
        DisclosureId = disclosureId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(WithdrawDisclosureLineCommand)} {{ CustomerId = {CustomerId}, DisclosureId = {DisclosureId} }}";
}

public class WithdrawDisclosureLineCommandValidator : AbstractValidator<WithdrawDisclosureLineCommand>
{
    public WithdrawDisclosureLineCommandValidator()
    {
        RuleFor(command => command.Note)
            .Must(note => DisclosureStatementContent.Normalise(note) is { Length: <= DisclosureLineContent.NoteMaxLength })
            .WithMessage(DisclosureLine.WithdrawalNoteMessage);
    }
}

public class WithdrawDisclosureLineCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WithdrawDisclosureLineCommand>
{
    public async Task Handle(WithdrawDisclosureLineCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var by = new AdvicePerson(currentUser.Person!.Id, currentUser.Person.Name);
        await DisclosureLineWrites.ChangeAsync(
            db,
            customer,
            request.DisclosureId,
            line => line.StatusRefusal(),
            line => line.Withdraw(request.Note, by, time.GetUtcNow()),
            cancellationToken);
    }
}
