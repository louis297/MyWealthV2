using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1, R27: <c>POST …/due-diligence/verifications/{verificationId}/withdraw</c>. Anyone of R2
/// withdraws, not only the person who recorded it. A class whose <see cref="ToString"/> names the Customer and the
/// verification, never the reason (R38).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawIdentityVerificationCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    public string? Reason { get; init; }

    public override string ToString() =>
        $"{nameof(WithdrawIdentityVerificationCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

public class WithdrawIdentityVerificationCommandValidator : AbstractValidator<WithdrawIdentityVerificationCommand>
{
    public WithdrawIdentityVerificationCommandValidator()
    {
        RuleFor(command => command.Reason)
            .Must(reason => PersonParticulars.Normalise(reason) is { Length: <= IdentityVerification.ReasonMaxLength })
            .WithMessage(IdentityVerification.ReasonMessage);
    }
}

public class WithdrawIdentityVerificationCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<WithdrawIdentityVerificationCommand>
{
    public async Task Handle(WithdrawIdentityVerificationCommand request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var partyIds = EvidenceReader.PartyIdsOf(db, customer.Id);
        var verification = await db.IdentityVerifications
                               .SingleOrDefaultAsync(
                                   row => row.PublicId == request.VerificationId && partyIds.Contains(row.PartyId),
                                   cancellationToken)
                           ?? throw new NotFoundException("Verification", request.VerificationId);

        // Due-diligence-decision R8: the evidence of a submitted record does not move.
        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: false, cancellationToken);
        if (record?.EvidenceRefusal() is { } refusal)
        {
            throw DueDiligenceActions.StatusRefused(refusal);
        }

        if (!verification.IsInForce)
        {
            throw new Common.Exceptions.ValidationException(
                [new ValidationFailure("Verification", IdentityVerification.WithdrawnMessage)]);
        }

        verification.Withdraw(currentUser.Person!.Id, timeProvider.GetUtcNow(), request.Reason);
        await db.SaveChangesAsync(cancellationToken);
    }
}
